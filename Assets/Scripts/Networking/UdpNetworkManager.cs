using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Networking
{
    public enum NetworkRole
    {
        None,
        Solo,
        Host,
        Client
    }

    public struct WorldSnapshotMeta
    {
        public uint Tick;
        public ushort TargetKills;
        public MatchMode Mode;
        public ushort BlueScore;
        public ushort RedScore;
        public byte LaptopSpotIndex;
        public byte LaptopCapturingTeam;
        public float LaptopProgress;
    }

    public sealed class RemotePeerInfo
    {
        public byte PlayerId;
        public string Name;
        public byte PreferredTeam;
        public byte CharSkinIndex;
        public byte HatIndex;
        public byte GlassesIndex;
        public IPEndPoint EndPoint;
        public double LastHeardTime;
        public uint LastInputSeq;
        public ushort PingMs;
    }

    /// <summary>
    /// Thread-safe custom UDP multiplayer transport supporting LAN & Online play,
    /// reliable sequenced control events with ACKs/retries, 30 Hz unreliable snapshots,
    /// STUN public endpoint discovery on the bound socket, UPnP port forwarding, and UDP hole punching.
    /// </summary>
    public sealed class UdpNetworkManager : MonoBehaviour
    {
        public static UdpNetworkManager Instance { get; private set; }

        private struct IncomingRaw
        {
            public byte[] Data;
            public int Length;
            public IPEndPoint Sender;
        }

        private sealed class PendingReliable
        {
            public uint Seq;
            public IPEndPoint Target;
            public byte[] Payload;
            public double LastSentTime;
            public int Attempts;
        }

        private const double ReliableRetryInterval = 0.14;
        private const int MaxReliableAttempts = 14;
        private const double PeerTimeoutSeconds = 10.0;
        private const double PingIntervalSeconds = 1.0;

        public NetworkRole Role { get; private set; } = NetworkRole.None;
        public byte LocalPlayerId { get; private set; } = 1;
        public int BoundPort { get; private set; } = 7777;
        public string LocalLanIp { get; private set; } = "127.0.0.1";
        public string PublicEndPointText { get; private set; } = "Detecting...";
        public string UpnpStatusText { get; private set; } = "";
        public bool IsConnectedToHost { get; private set; }
        public ushort CurrentPingMs { get; private set; }
        public string LastStatusMessage { get; private set; } = "";

        private Socket _socket;
        private Thread _recvThread;
        private volatile bool _running;

        private readonly ConcurrentQueue<IncomingRaw> _inbox = new ConcurrentQueue<IncomingRaw>();
        private readonly Dictionary<string, RemotePeerInfo> _peersByEndpoint = new Dictionary<string, RemotePeerInfo>();
        private readonly Dictionary<byte, RemotePeerInfo> _peersById = new Dictionary<byte, RemotePeerInfo>();
        private readonly Dictionary<uint, PendingReliable> _pendingReliable = new Dictionary<uint, PendingReliable>();
        private readonly HashSet<string> _receivedReliableKeys = new HashSet<string>();
        private readonly Queue<string> _receivedReliableOrder = new Queue<string>();

        private IPEndPoint _hostEndPoint;
        private double _hostLastHeardTime;
        private double _nextPingTime;
        private double _nextConnectRetryTime;
        private int _connectAttempts;
        private string _pendingClientName;
        private byte _pendingPreferredTeam;
        private uint _nextReliableSeq = 1;
        private uint _nextStateSeq = 1;
        private uint _lastServerSnapshotTick;
        private byte _nextAssignablePlayerId = 2;

        // Events consumed by GameManager / UI
        public event Action<byte, ushort, MatchMode, byte, string> OnConnectAccepted; // localId, targetKills, mode, hostId, hostName
        public event Action<string> OnConnectRejected;
        public event Action<string> OnDisconnected;
        public event Action<RemotePeerInfo> OnPeerConnected;
        public event Action<byte> OnPeerDisconnected;
        public event Action<byte, Vector3, float, float, WeaponId, bool, bool, byte, byte, byte> OnClientInputState;
        public event Action<byte, WeaponId, Vector3, Vector3, bool> OnClientFireEvent;
        public event Action<byte, byte, byte> OnClientPickupRequest;
        public event Action<byte, uint, byte> OnClientDropPickupRequest;
        public event Action<byte, byte> OnClientTeamChangeRequest;
        public event Action<WorldSnapshotMeta, List<PlayerNetState>, List<SpawnerNetState>> OnWorldSnapshot;
        public event Action<byte, byte, WeaponId, ushort, bool, Vector3, Vector3, byte> OnDamageFeedback;
        public event Action<byte, string, byte, string, WeaponId, bool, ushort, ushort> OnKillEvent;
        public event Action<byte, byte, WeaponId> OnWeaponPickupGranted;
        public event Action<uint, WeaponId, Vector3, float> OnWeaponDropSpawn;
        public event Action<byte, uint, WeaponId> OnWeaponDropPickupGranted;
        public event Action<bool, byte, string> OnMatchStateEvent;
        public event Action OnNatInfoUpdated;

        public IReadOnlyDictionary<byte, RemotePeerInfo> Peers => _peersById;

        public static UdpNetworkManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("UdpNetworkManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<UdpNetworkManager>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LocalLanIp = NatHelper.GetLocalLanIp();
        }

        private void OnDestroy()
        {
            Shutdown();
        }

        private void OnApplicationQuit()
        {
            Shutdown();
        }

        public void StartSolo()
        {
            Shutdown();
            Role = NetworkRole.Solo;
            LocalPlayerId = 1;
            IsConnectedToHost = true;
            CurrentPingMs = 0;
            LastStatusMessage = "Solo Practice";
        }

        public bool StartHost(int port, out string error)
        {
            Shutdown();
            error = null;

            if (port < 1024 || port > 65535)
            {
                error = "Port must be between 1024 and 65535.";
                return false;
            }

            try
            {
                _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                _socket.ReceiveBufferSize = 1024 * 512;
                _socket.SendBufferSize = 1024 * 512;
                // Disable Windows ICMP Port Unreachable SocketException (SIO_UDP_CONNRESET)
                try
                {
                    const int SIO_UDP_CONNRESET = -1744830452;
                    _socket.IOControl((IOControlCode)SIO_UDP_CONNRESET, new byte[] { 0, 0, 0, 0 }, null);
                }
                catch { /* Non-Windows or unsupported */ }

                _socket.Bind(new IPEndPoint(IPAddress.Any, port));
                BoundPort = ((IPEndPoint)_socket.LocalEndPoint).Port;
                Role = NetworkRole.Host;
                LocalPlayerId = 1;
                IsConnectedToHost = true;
                _nextAssignablePlayerId = 2;
                LocalLanIp = NatHelper.GetLocalLanIp();
                PublicEndPointText = "Probing STUN...";
                UpnpStatusText = "Attempting UPnP port map...";
                LastStatusMessage = $"Hosting UDP on {LocalLanIp}:{BoundPort}";

                StartReceiveThread();
                ProbeStunOnActiveSocket();
                ProbeUpnpAsync(BoundPort, LocalLanIp);
                return true;
            }
            catch (Exception ex)
            {
                error = "Failed to bind UDP port " + port + ": " + ex.Message;
                Shutdown();
                return false;
            }
        }

        public bool StartClient(string hostAddress, int port, string playerName, out string error, int localBindPort = 0, byte preferredTeam = 0)
        {
            Shutdown();
            error = null;

            if (!NatHelper.TryResolveEndPoint(hostAddress, port, out IPEndPoint targetEp, out error))
            {
                return false;
            }

            try
            {
                _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                _socket.ReceiveBufferSize = 1024 * 512;
                _socket.SendBufferSize = 1024 * 512;
                try
                {
                    const int SIO_UDP_CONNRESET = -1744830452;
                    _socket.IOControl((IOControlCode)SIO_UDP_CONNRESET, new byte[] { 0, 0, 0, 0 }, null);
                }
                catch { }

                _socket.Bind(new IPEndPoint(IPAddress.Any, localBindPort));
                BoundPort = ((IPEndPoint)_socket.LocalEndPoint).Port;
                Role = NetworkRole.Client;
                _hostEndPoint = targetEp;
                _hostLastHeardTime = Time.realtimeSinceStartupAsDouble;
                _pendingClientName = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;
                _pendingPreferredTeam = preferredTeam;
                IsConnectedToHost = false;
                _connectAttempts = 0;
                _nextConnectRetryTime = 0;
                _lastServerSnapshotTick = 0;
                PublicEndPointText = "Probing STUN...";
                LastStatusMessage = $"Connecting to {targetEp}...";

                StartReceiveThread();
                ProbeStunOnActiveSocket();
                SendConnectRequest();
                return true;
            }
            catch (Exception ex)
            {
                error = "Failed to open UDP socket: " + ex.Message;
                Shutdown();
                return false;
            }
        }

        /// <summary>
        /// Opens a temporary or active hole-punch target so two NATed players can connect directly
        /// over the internet without router port forwarding.
        /// </summary>
        public bool SendPunchPacket(string ipAndPort, out string status)
        {
            if (_socket == null)
            {
                status = "Start Host or Connect first so the UDP socket is open.";
                return false;
            }

            if (!NatHelper.TryResolveEndPoint(ipAndPort, BoundPort, out IPEndPoint ep, out string err))
            {
                status = err;
                return false;
            }

            byte[] punch = UdpPacket.BuildPunchHello();
            SendRaw(punch, ep);
            SendRaw(punch, ep);
            status = "Sent UDP hole-punch packets to " + ep;
            return true;
        }

        public void Shutdown()
        {
            if (Role == NetworkRole.Client && IsConnectedToHost && _socket != null && _hostEndPoint != null)
            {
                try
                {
                    byte[] bye = UdpPacket.BuildDisconnect(0, LocalPlayerId);
                    SendRaw(bye, _hostEndPoint);
                }
                catch { }
            }
            else if (Role == NetworkRole.Host && _socket != null)
            {
                foreach (RemotePeerInfo peer in _peersById.Values)
                {
                    try
                    {
                        byte[] bye = UdpPacket.BuildDisconnect(0, 1);
                        SendRaw(bye, peer.EndPoint);
                    }
                    catch { }
                }
            }

            _running = false;
            try { _socket?.Close(); } catch { }
            _socket = null;

            if (_recvThread != null && _recvThread.IsAlive)
            {
                try { _recvThread.Join(150); } catch { }
            }
            _recvThread = null;

            while (_inbox.TryDequeue(out _)) { }
            _peersByEndpoint.Clear();
            _peersById.Clear();
            _pendingReliable.Clear();
            _receivedReliableKeys.Clear();
            _receivedReliableOrder.Clear();

            Role = NetworkRole.None;
            IsConnectedToHost = false;
            _hostEndPoint = null;
            CurrentPingMs = 0;
            _lastServerSnapshotTick = 0;
        }

        private void StartReceiveThread()
        {
            _running = true;
            _recvThread = new Thread(ReceiveLoop)
            {
                IsBackground = true,
                Name = "IronSight_UDP_Recv"
            };
            _recvThread.Start();
        }

        private void ReceiveLoop()
        {
            byte[] buffer = new byte[4096];
            while (_running && _socket != null)
            {
                try
                {
                    EndPoint senderEp = new IPEndPoint(IPAddress.Any, 0);
                    int received = _socket.ReceiveFrom(buffer, ref senderEp);
                    if (received > 0 && senderEp is IPEndPoint ipEp)
                    {
                        byte[] copy = new byte[received];
                        Buffer.BlockCopy(buffer, 0, copy, 0, received);
                        _inbox.Enqueue(new IncomingRaw
                        {
                            Data = copy,
                            Length = received,
                            Sender = ipEp
                        });
                    }
                }
                catch (SocketException)
                {
                    if (!_running) break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch
                {
                    if (!_running) break;
                }
            }
        }

        private void Update()
        {
            if (Role == NetworkRole.None || Role == NetworkRole.Solo) return;

            double now = Time.realtimeSinceStartupAsDouble;

            // Drain incoming UDP packets
            int safety = 0;
            while (safety++ < 256 && _inbox.TryDequeue(out IncomingRaw raw))
            {
                ProcessIncoming(raw, now);
            }

            // Resend unacked reliable events
            UpdateReliableResends(now);

            if (Role == NetworkRole.Client)
            {
                if (!IsConnectedToHost)
                {
                    if (now >= _nextConnectRetryTime)
                    {
                        if (_connectAttempts >= 12)
                        {
                            string msg = "Connection timed out. Check Host IP/Port or Firewall/NAT.";
                            Shutdown();
                            OnDisconnected?.Invoke(msg);
                            return;
                        }
                        SendConnectRequest();
                    }
                }
                else
                {
                    if (now >= _nextPingTime)
                    {
                        _nextPingTime = now + PingIntervalSeconds;
                        SendRaw(UdpPacket.BuildPing(now), _hostEndPoint);
                    }

                    if (now - _hostLastHeardTime > PeerTimeoutSeconds)
                    {
                        Shutdown();
                        OnDisconnected?.Invoke("Lost connection to host (timeout).");
                        return;
                    }
                }
            }
            else if (Role == NetworkRole.Host)
            {
                // Timeout inactive clients
                var timedOut = new List<byte>();
                foreach (var kv in _peersById)
                {
                    if (now - kv.Value.LastHeardTime > PeerTimeoutSeconds)
                        timedOut.Add(kv.Key);
                }

                foreach (byte pid in timedOut)
                {
                    RemovePeer(pid);
                }
            }
        }

        private void ProcessIncoming(IncomingRaw raw, double now)
        {
            // Check STUN Binding Response first (RFC 5389 responses arrive on the same socket)
            if (NatHelper.TryParseStunBindingResponse(raw.Data, raw.Length, out IPEndPoint stunMapped))
            {
                PublicEndPointText = $"{stunMapped.Address}:{stunMapped.Port}";
                OnNatInfoUpdated?.Invoke();
                return;
            }

            if (!UdpPacket.TryReadHeader(raw.Data, raw.Length, out PacketType type, out uint reliableSeq, out BinaryReader br))
                return;

            using (br)
            {
                if (type == PacketType.Ack)
                {
                    uint acked = br.ReadUInt32();
                    _pendingReliable.Remove(acked);
                    return;
                }

                if (type == PacketType.PunchHello)
                {
                    // NAT hole punch packet simply opens the stateful firewall mapping
                    return;
                }

                // Send immediate ACK for reliable packets and deduplicate
                if (reliableSeq != 0)
                {
                    SendRaw(UdpPacket.BuildAck(reliableSeq), raw.Sender);
                    string dedupKey = $"{raw.Sender}_{reliableSeq}_{type}";
                    if (_receivedReliableKeys.Contains(dedupKey))
                        return;

                    _receivedReliableKeys.Add(dedupKey);
                    _receivedReliableOrder.Enqueue(dedupKey);
                    if (_receivedReliableOrder.Count > 512)
                    {
                        string old = _receivedReliableOrder.Dequeue();
                        _receivedReliableKeys.Remove(old);
                    }
                }

                if (Role == NetworkRole.Host)
                {
                    HandleHostPacket(type, br, raw.Sender, now);
                }
                else if (Role == NetworkRole.Client)
                {
                    if (_hostEndPoint != null && raw.Sender.Equals(_hostEndPoint))
                    {
                        _hostLastHeardTime = now;
                    }
                    HandleClientPacket(type, br, raw.Sender, now);
                }
            }
        }

        private void HandleHostPacket(PacketType type, BinaryReader br, IPEndPoint sender, double now)
        {
            string epKey = sender.ToString();

            if (type == PacketType.ConnectRequest)
            {
                ushort ver = br.ReadUInt16();
                string pName = br.ReadString();
                byte prefTeam = br.BaseStream.Position < br.BaseStream.Length ? br.ReadByte() : (byte)0;
                byte cSkin = br.BaseStream.Position < br.BaseStream.Length ? br.ReadByte() : (byte)0;
                byte cHat = br.BaseStream.Position < br.BaseStream.Length ? br.ReadByte() : (byte)0;
                byte cGlass = br.BaseStream.Position < br.BaseStream.Length ? br.ReadByte() : (byte)0;
                if (ver != UdpPacket.ProtocolVersion)
                {
                    SendReliable(UdpPacket.BuildConnectReject(NextSeq(), "Protocol version mismatch."), sender);
                    return;
                }

                ushort targetKills = Core.GameManager.Instance != null ? (ushort)Core.GameManager.Instance.TargetKills : (ushort)15;
                MatchMode mode = Core.GameManager.Instance != null ? Core.GameManager.Instance.Mode : MatchMode.Deathmatch;

                if (_peersByEndpoint.TryGetValue(epKey, out RemotePeerInfo existing))
                {
                    existing.LastHeardTime = now;
                    SendReliable(UdpPacket.BuildConnectAccept(NextSeq(), existing.PlayerId, targetKills, mode, 1, Core.GameSettings.PlayerName), sender);
                    return;
                }

                if (_peersById.Count >= 11)
                {
                    SendReliable(UdpPacket.BuildConnectReject(NextSeq(), "Server is full."), sender);
                    return;
                }

                byte newId = AllocatePlayerId();
                var info = new RemotePeerInfo
                {
                    PlayerId = newId,
                    Name = Core.GameSettings.SanitizeName(pName),
                    PreferredTeam = prefTeam,
                    CharSkinIndex = cSkin,
                    HatIndex = cHat,
                    GlassesIndex = cGlass,
                    EndPoint = sender,
                    LastHeardTime = now
                };
                _peersByEndpoint[epKey] = info;
                _peersById[newId] = info;

                SendReliable(UdpPacket.BuildConnectAccept(NextSeq(), newId, targetKills, mode, 1, Core.GameSettings.PlayerName), sender);
                OnPeerConnected?.Invoke(info);
                return;
            }

            if (!_peersByEndpoint.TryGetValue(epKey, out RemotePeerInfo peer))
                return;

            peer.LastHeardTime = now;

            switch (type)
            {
                case PacketType.Disconnect:
                    RemovePeer(peer.PlayerId);
                    break;

                case PacketType.Ping:
                {
                    double t = br.ReadDouble();
                    SendRaw(UdpPacket.BuildPong(t), sender);
                    break;
                }

                case PacketType.ClientInputState:
                {
                    uint seq = br.ReadUInt32();
                    if (seq <= peer.LastInputSeq && peer.LastInputSeq - seq < 10000) return;
                    peer.LastInputSeq = seq;

                    Vector3 pos = UdpPacket.ReadVector3(br);
                    float yaw = br.ReadSingle();
                    float pitch = br.ReadSingle();
                    WeaponId weapon = (WeaponId)br.ReadByte();
                    bool crouching = br.ReadBoolean();
                    bool prone = br.BaseStream.Position < br.BaseStream.Length && br.ReadBoolean();
                    byte cSkin = br.BaseStream.Position < br.BaseStream.Length ? br.ReadByte() : peer.CharSkinIndex;
                    byte cHat = br.BaseStream.Position < br.BaseStream.Length ? br.ReadByte() : peer.HatIndex;
                    byte cGlass = br.BaseStream.Position < br.BaseStream.Length ? br.ReadByte() : peer.GlassesIndex;
                    OnClientInputState?.Invoke(peer.PlayerId, pos, yaw, pitch, weapon, crouching, prone, cSkin, cHat, cGlass);
                    break;
                }

                case PacketType.FireEvent:
                {
                    WeaponId weapon = (WeaponId)br.ReadByte();
                    Vector3 origin = UdpPacket.ReadVector3(br);
                    Vector3 dir = UdpPacket.ReadVector3(br);
                    bool isAds = br.ReadBoolean();
                    OnClientFireEvent?.Invoke(peer.PlayerId, weapon, origin, dir, isAds);
                    break;
                }

                case PacketType.WeaponPickupRequest:
                {
                    byte spawnerId = br.ReadByte();
                    byte replacedWep = br.BaseStream.Position < br.BaseStream.Length ? br.ReadByte() : (byte)255;
                    OnClientPickupRequest?.Invoke(peer.PlayerId, spawnerId, replacedWep);
                    break;
                }

                case PacketType.WeaponDropPickupRequest:
                {
                    uint dropId = br.ReadUInt32();
                    byte replacedWep = br.BaseStream.Position < br.BaseStream.Length ? br.ReadByte() : (byte)255;
                    OnClientDropPickupRequest?.Invoke(peer.PlayerId, dropId, replacedWep);
                    break;
                }

                case PacketType.TeamChangeRequest:
                {
                    byte desiredTeam = br.ReadByte();
                    OnClientTeamChangeRequest?.Invoke(peer.PlayerId, desiredTeam);
                    break;
                }
            }
        }

        private void HandleClientPacket(PacketType type, BinaryReader br, IPEndPoint sender, double now)
        {
            switch (type)
            {
                case PacketType.ConnectAccept:
                {
                    byte assignedId = br.ReadByte();
                    ushort targetKills = br.ReadUInt16();
                    MatchMode mode = (MatchMode)br.ReadByte();
                    byte hostId = br.ReadByte();
                    string hostName = br.ReadString();

                    LocalPlayerId = assignedId;
                    IsConnectedToHost = true;
                    _hostLastHeardTime = now;
                    LastStatusMessage = $"Connected to {sender}";
                    OnConnectAccepted?.Invoke(assignedId, targetKills, mode, hostId, hostName);
                    break;
                }

                case PacketType.ConnectReject:
                {
                    string reason = br.ReadString();
                    Shutdown();
                    OnConnectRejected?.Invoke(reason);
                    break;
                }

                case PacketType.Disconnect:
                {
                    Shutdown();
                    OnDisconnected?.Invoke("Host closed the server.");
                    break;
                }

                case PacketType.Pong:
                {
                    double sentTime = br.ReadDouble();
                    int rtt = Mathf.Clamp((int)((now - sentTime) * 1000.0), 0, 999);
                    CurrentPingMs = (ushort)rtt;
                    break;
                }

                case PacketType.WorldSnapshot:
                {
                    uint tick = br.ReadUInt32();
                    if (tick <= _lastServerSnapshotTick && _lastServerSnapshotTick - tick < 10000) return;
                    _lastServerSnapshotTick = tick;

                    var meta = new WorldSnapshotMeta
                    {
                        Tick = tick,
                        TargetKills = br.ReadUInt16(),
                        Mode = (MatchMode)br.ReadByte(),
                        BlueScore = br.ReadUInt16(),
                        RedScore = br.ReadUInt16(),
                        LaptopSpotIndex = br.ReadByte(),
                        LaptopCapturingTeam = br.ReadByte(),
                        LaptopProgress = br.ReadSingle()
                    };
                    byte pCount = br.ReadByte();
                    var players = new List<PlayerNetState>(pCount);
                    for (int i = 0; i < pCount; i++)
                    {
                        var p = new PlayerNetState
                        {
                            PlayerId = br.ReadByte(),
                            Name = br.ReadString(),
                            Team = br.ReadByte(),
                            Position = UdpPacket.ReadVector3(br),
                            Yaw = br.ReadSingle(),
                            Pitch = br.ReadSingle(),
                            Health = br.ReadByte(),
                            Kills = br.ReadUInt16(),
                            Deaths = br.ReadUInt16(),
                            Weapon = (WeaponId)br.ReadByte()
                        };
                        byte flags = br.ReadByte();
                        p.IsDead = (flags & 1) != 0;
                        p.IsCrouching = (flags & 2) != 0;
                        p.IsBot = (flags & 4) != 0;
                        p.IsProne = (flags & 8) != 0;
                        p.PingMs = br.ReadUInt16();
                        if (br.BaseStream.Position < br.BaseStream.Length)
                        {
                            p.CharSkinIndex = br.ReadByte();
                            p.HatIndex = br.ReadByte();
                            p.GlassesIndex = br.ReadByte();
                        }
                        players.Add(p);
                    }

                    byte sCount = br.ReadByte();
                    var spawners = new List<SpawnerNetState>(sCount);
                    for (int i = 0; i < sCount; i++)
                    {
                        spawners.Add(new SpawnerNetState
                        {
                            SpawnerId = br.ReadByte(),
                            IsAvailable = br.ReadBoolean(),
                            RespawnRemaining = br.ReadSingle()
                        });
                    }

                    OnWorldSnapshot?.Invoke(meta, players, spawners);
                    break;
                }

                case PacketType.DamageFeedback:
                {
                    byte shooterId = br.ReadByte();
                    byte victimId = br.ReadByte();
                    WeaponId weapon = (WeaponId)br.ReadByte();
                    ushort dmg = br.ReadUInt16();
                    bool isHeadshot = br.ReadBoolean();
                    Vector3 origin = UdpPacket.ReadVector3(br);
                    Vector3 hitPt = UdpPacket.ReadVector3(br);
                    byte newHp = br.ReadByte();
                    OnDamageFeedback?.Invoke(shooterId, victimId, weapon, dmg, isHeadshot, origin, hitPt, newHp);
                    break;
                }

                case PacketType.KillEvent:
                {
                    byte killerId = br.ReadByte();
                    string killerName = br.ReadString();
                    byte victimId = br.ReadByte();
                    string victimName = br.ReadString();
                    WeaponId weapon = (WeaponId)br.ReadByte();
                    bool isHeadshot = br.ReadBoolean();
                    ushort kKills = br.ReadUInt16();
                    ushort vDeaths = br.ReadUInt16();
                    OnKillEvent?.Invoke(killerId, killerName, victimId, victimName, weapon, isHeadshot, kKills, vDeaths);
                    break;
                }

                case PacketType.WeaponPickupGranted:
                {
                    byte pid = br.ReadByte();
                    byte spawnerId = br.ReadByte();
                    WeaponId w = (WeaponId)br.ReadByte();
                    OnWeaponPickupGranted?.Invoke(pid, spawnerId, w);
                    break;
                }

                case PacketType.MatchStateEvent:
                {
                    bool over = br.ReadBoolean();
                    byte winnerId = br.ReadByte();
                    string winnerName = br.ReadString();
                    OnMatchStateEvent?.Invoke(over, winnerId, winnerName);
                    break;
                }

                case PacketType.WeaponDropSpawn:
                {
                    uint dropId = br.ReadUInt32();
                    WeaponId w = (WeaponId)br.ReadByte();
                    Vector3 pos = UdpPacket.ReadVector3(br);
                    float life = br.ReadSingle();
                    OnWeaponDropSpawn?.Invoke(dropId, w, pos, life);
                    break;
                }

                case PacketType.WeaponDropPickupGranted:
                {
                    byte pid = br.ReadByte();
                    uint dropId = br.ReadUInt32();
                    WeaponId w = (WeaponId)br.ReadByte();
                    OnWeaponDropPickupGranted?.Invoke(pid, dropId, w);
                    break;
                }
            }
        }

        // --- Outbound helpers ---

        public void SendClientState(
            Vector3 pos,
            float yaw,
            float pitch,
            WeaponId weapon,
            bool crouching,
            bool prone = false,
            byte charSkinIndex = 0,
            byte hatIndex = 0,
            byte glassesIndex = 0)
        {
            if (Role != NetworkRole.Client || !IsConnectedToHost || _hostEndPoint == null) return;
            byte[] pkt = UdpPacket.BuildClientInputState(_nextStateSeq++, pos, yaw, pitch, weapon, crouching, prone, charSkinIndex, hatIndex, glassesIndex);
            SendRaw(pkt, _hostEndPoint);
        }

        public void SendClientFire(WeaponId weapon, Vector3 origin, Vector3 direction, bool isAds)
        {
            if (Role != NetworkRole.Client || !IsConnectedToHost || _hostEndPoint == null) return;
            uint seq = NextSeq();
            byte[] pkt = UdpPacket.BuildFireEvent(seq, weapon, origin, direction, isAds);
            SendReliable(pkt, seq, _hostEndPoint);
        }

        public void SendClientPickupRequest(byte spawnerId, byte replacedWeapon = 255)
        {
            if (Role != NetworkRole.Client || !IsConnectedToHost || _hostEndPoint == null) return;
            uint seq = NextSeq();
            byte[] pkt = UdpPacket.BuildWeaponPickupRequest(seq, spawnerId, replacedWeapon);
            SendReliable(pkt, seq, _hostEndPoint);
        }

        public void SendClientDropPickupRequest(uint dropId, byte replacedWeapon = 255)
        {
            if (Role != NetworkRole.Client || !IsConnectedToHost || _hostEndPoint == null) return;
            uint seq = NextSeq();
            byte[] pkt = UdpPacket.BuildWeaponDropPickupRequest(seq, dropId, replacedWeapon);
            SendReliable(pkt, seq, _hostEndPoint);
        }

        public void SendClientTeamChangeRequest(byte desiredTeam)
        {
            if (Role != NetworkRole.Client || !IsConnectedToHost || _hostEndPoint == null) return;
            uint seq = NextSeq();
            byte[] pkt = UdpPacket.BuildTeamChangeRequest(seq, desiredTeam);
            SendReliable(pkt, seq, _hostEndPoint);
        }

        public void BroadcastWorldSnapshot(WorldSnapshotMeta meta, List<PlayerNetState> players, List<SpawnerNetState> spawners)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            byte[] pkt = UdpPacket.BuildWorldSnapshot(
                meta.Tick, meta.TargetKills, meta.Mode,
                meta.BlueScore, meta.RedScore,
                meta.LaptopSpotIndex, meta.LaptopCapturingTeam, meta.LaptopProgress,
                players, spawners);
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                SendRaw(pkt, peer.EndPoint);
            }
        }

        public void BroadcastDamageFeedback(byte shooterId, byte victimId, WeaponId weapon, ushort dmg, bool isHeadshot, Vector3 origin, Vector3 hitPt, byte victimNewHp)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                uint seq = NextSeq();
                byte[] pkt = UdpPacket.BuildDamageFeedback(seq, shooterId, victimId, weapon, dmg, isHeadshot, origin, hitPt, victimNewHp);
                SendReliable(pkt, seq, peer.EndPoint);
            }
        }

        public void BroadcastKillEvent(byte killerId, string killerName, byte victimId, string victimName, WeaponId weapon, bool isHeadshot, ushort kKills, ushort vDeaths)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                uint seq = NextSeq();
                byte[] pkt = UdpPacket.BuildKillEvent(seq, killerId, killerName, victimId, victimName, weapon, isHeadshot, kKills, vDeaths);
                SendReliable(pkt, seq, peer.EndPoint);
            }
        }

        public void BroadcastWeaponPickupGranted(byte playerId, byte spawnerId, WeaponId weapon)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                uint seq = NextSeq();
                byte[] pkt = UdpPacket.BuildWeaponPickupGranted(seq, playerId, spawnerId, weapon);
                SendReliable(pkt, seq, peer.EndPoint);
            }
        }

        public void BroadcastMatchState(bool matchOver, byte winnerId, string winnerName)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                uint seq = NextSeq();
                byte[] pkt = UdpPacket.BuildMatchStateEvent(seq, matchOver, winnerId, winnerName);
                SendReliable(pkt, seq, peer.EndPoint);
            }
        }

        public void BroadcastWeaponDropSpawn(uint dropId, WeaponId weapon, Vector3 pos, float lifetime)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                uint seq = NextSeq();
                byte[] pkt = UdpPacket.BuildWeaponDropSpawn(seq, dropId, weapon, pos, lifetime);
                SendReliable(pkt, seq, peer.EndPoint);
            }
        }

        public void BroadcastWeaponDropPickupGranted(byte playerId, uint dropId, WeaponId weapon)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                uint seq = NextSeq();
                byte[] pkt = UdpPacket.BuildWeaponDropPickupGranted(seq, playerId, dropId, weapon);
                SendReliable(pkt, seq, peer.EndPoint);
            }
        }

        private void SendConnectRequest()
        {
            _connectAttempts++;
            _nextConnectRetryTime = Time.realtimeSinceStartupAsDouble + 0.55;
            uint seq = NextSeq();
            byte[] pkt = UdpPacket.BuildConnectRequest(
                seq,
                _pendingClientName,
                _pendingPreferredTeam,
                Core.EconomyManager.GetEquippedCharSkinIndex(),
                Core.EconomyManager.GetEquippedHatIndex(),
                Core.EconomyManager.GetEquippedGlassesIndex());
            SendReliable(pkt, seq, _hostEndPoint);
        }

        private void SendReliable(byte[] data, IPEndPoint target)
        {
            // Overload used when seq was already baked into data at bytes 3..6
            uint seq = BitConverter.ToUInt32(data, 3);
            SendReliable(data, seq, target);
        }

        private void SendReliable(byte[] data, uint seq, IPEndPoint target)
        {
            SendRaw(data, target);
            _pendingReliable[seq] = new PendingReliable
            {
                Seq = seq,
                Target = target,
                Payload = data,
                LastSentTime = Time.realtimeSinceStartupAsDouble,
                Attempts = 1
            };
        }

        private void UpdateReliableResends(double now)
        {
            if (_pendingReliable.Count == 0) return;

            var toRemove = new List<uint>();
            foreach (PendingReliable pr in _pendingReliable.Values)
            {
                if (now - pr.LastSentTime >= ReliableRetryInterval)
                {
                    if (pr.Attempts >= MaxReliableAttempts)
                    {
                        toRemove.Add(pr.Seq);
                        continue;
                    }
                    pr.Attempts++;
                    pr.LastSentTime = now;
                    SendRaw(pr.Payload, pr.Target);
                }
            }

            foreach (uint seq in toRemove)
                _pendingReliable.Remove(seq);
        }

        private void SendRaw(byte[] data, IPEndPoint target)
        {
            if (_socket == null || target == null) return;
            try
            {
                _socket.SendTo(data, data.Length, SocketFlags.None, target);
            }
            catch
            {
                // Ignore transient send errors
            }
        }

        private void RemovePeer(byte pid)
        {
            if (_peersById.TryGetValue(pid, out RemotePeerInfo info))
            {
                _peersById.Remove(pid);
                _peersByEndpoint.Remove(info.EndPoint.ToString());
                OnPeerDisconnected?.Invoke(pid);
            }
        }

        private byte AllocatePlayerId()
        {
            for (int i = 0; i < 200; i++)
            {
                byte candidate = _nextAssignablePlayerId++;
                if (_nextAssignablePlayerId < 2 || _nextAssignablePlayerId > 100)
                    _nextAssignablePlayerId = 2;
                if (!_peersById.ContainsKey(candidate))
                    return candidate;
            }
            return 2;
        }

        private uint NextSeq()
        {
            uint s = _nextReliableSeq++;
            if (_nextReliableSeq == 0) _nextReliableSeq = 1;
            return s;
        }

        private void ProbeStunOnActiveSocket()
        {
            Task.Run(() =>
            {
                try
                {
                    List<IPEndPoint> stuns = NatHelper.GetStunTargetsForSocket();
                    byte[] req = NatHelper.BuildStunBindingRequest(out _);
                    foreach (IPEndPoint ep in stuns)
                    {
                        SendRaw(req, ep);
                    }
                }
                catch { }
            });
        }

        private async void ProbeUpnpAsync(int port, string localIp)
        {
            var res = await NatHelper.TryUpnpForwardUdpAsync(port, localIp);
            UpnpStatusText = res.status;
            OnNatInfoUpdated?.Invoke();
        }
    }
}
