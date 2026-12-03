using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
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

    public enum TransportMode
    {
        AutoUdp = 0,
        DirectTcp = 1,
        RelayRoom = 2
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
        public const int MaxConnectAttemptCount = 45;

        public NetworkRole Role { get; private set; } = NetworkRole.None;
        public TransportMode ActiveTransport { get; private set; } = TransportMode.AutoUdp;
        public byte LocalPlayerId { get; private set; } = 1;
        public int BoundPort { get; private set; } = 7777;
        public string LocalLanIp { get; private set; } = "127.0.0.1";
        public string PrimaryVpnIp { get; private set; } = "";
        public string VpnAndLanSummary { get; private set; } = "";
        public string ActiveRelayServer { get; private set; } = "";
        public string ActiveRelayRoomCode { get; private set; } = "";
        public string RelayStatusText { get; private set; } = "";
        public string PublicEndPointText { get; private set; } = "Not bound";
        public string NatTypeText { get; private set; } = "Open Host or Check STUN first";
        public bool IsSymmetricNat { get; private set; }
        public string UpnpStatusText { get; private set; } = "";
        public bool IsConnectedToHost { get; private set; }
        public bool IsConnecting => Role == NetworkRole.Client && _isConnecting && !IsConnectedToHost;
        public int ConnectAttemptCount => _connectAttempts;
        public string TargetHostDisplay => _hostEndPoint != null
            ? (ActiveTransport == TransportMode.RelayRoom ? $"Relay Room {ActiveRelayRoomCode} @ {ActiveRelayServer}" : _hostEndPoint.ToString())
            : "";
        public ushort CurrentPingMs { get; private set; }
        public string LastStatusMessage { get; private set; } = "";

        private sealed class TcpConnState
        {
            public TcpClient Client;
            public NetworkStream Stream;
            public ClientWebSocket WebSocket;
            public CancellationTokenSource WsCts;
            public readonly ConcurrentQueue<byte[]> WsOutgoing = new ConcurrentQueue<byte[]>();
            public readonly SemaphoreSlim WsSendSignal = new SemaphoreSlim(0);
            public IPEndPoint SyntheticOrRemoteEndPoint;
            public readonly object WriteLock = new object();

            public void CloseQuietly()
            {
                try { WsCts?.Cancel(); } catch { }
                try { WsSendSignal.Release(); } catch { }
                try { WebSocket?.Abort(); WebSocket?.Dispose(); } catch { }
                try { Client?.Close(); } catch { }
            }
        }

        private Socket _socket;
        private Socket _socketV6;
        private TcpListener _tcpListener;
        private Thread _recvThread;
        private Thread _recvV6Thread;
        private Thread _tcpAcceptThread;
        private TcpConnState _directTcpClient;
        private TcpConnState _relayConn;
        private volatile bool _running;
        private volatile bool _tcpStreamConnecting;
        private volatile string _pendingAsyncDisconnectMsg;
        private int _tcpAcceptSeq;

        private readonly ConcurrentDictionaryStub _tcpPeers = new ConcurrentDictionaryStub();
        private sealed class ConcurrentDictionaryStub
        {
            private readonly object _sync = new object();
            private readonly Dictionary<string, TcpConnState> _map = new Dictionary<string, TcpConnState>();

            public void Set(string key, TcpConnState conn)
            {
                lock (_sync) { _map[key] = conn; }
            }

            public bool TryGet(string key, out TcpConnState conn)
            {
                lock (_sync) { return _map.TryGetValue(key, out conn); }
            }

            public void Remove(string key)
            {
                lock (_sync) { _map.Remove(key); }
            }

            public void CloseAll()
            {
                List<TcpConnState> list;
                lock (_sync)
                {
                    list = new List<TcpConnState>(_map.Values);
                    _map.Clear();
                }
                foreach (TcpConnState c in list)
                {
                    try { c.Client?.Close(); } catch { }
                }
            }
        }

        private readonly ConcurrentQueue<IncomingRaw> _inbox = new ConcurrentQueue<IncomingRaw>();
        private readonly Dictionary<string, RemotePeerInfo> _peersByEndpoint = new Dictionary<string, RemotePeerInfo>();
        private readonly Dictionary<byte, RemotePeerInfo> _peersById = new Dictionary<byte, RemotePeerInfo>();
        private readonly Dictionary<uint, PendingReliable> _pendingReliable = new Dictionary<uint, PendingReliable>();
        private readonly HashSet<string> _receivedReliableKeys = new HashSet<string>();
        private readonly Queue<string> _receivedReliableOrder = new Queue<string>();
        private readonly Dictionary<string, IPEndPoint> _stunObservedByServer = new Dictionary<string, IPEndPoint>();
        private readonly Dictionary<string, (IPEndPoint ep, double expiresAt)> _punchTargets = new Dictionary<string, (IPEndPoint, double)>();

        private IPEndPoint _hostEndPoint;
        private bool _isConnecting;
        private double _hostLastHeardTime;
        private double _nextPingTime;
        private double _nextConnectRetryTime;
        private double _nextPunchPulseTime;
        private double _nextStunKeepaliveTime;
        private int _connectAttempts;
        private string _pendingClientName;
        private byte _pendingPreferredTeam;
        private uint _nextReliableSeq = 1;
        private uint _nextStateSeq = 1;
        private uint _lastServerSnapshotTick;
        private byte _nextAssignablePlayerId = 2;

        // Events consumed by GameManager / UI
        public event Action<byte, ushort, MatchMode, byte, string, Core.ArenaMapId, Core.MatchTimeOfDay> OnConnectAccepted; // localId, targetKills, mode, hostId, hostName, map, tod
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
        public event Action<byte, WeaponId, Vector3, Vector3, Vector3, bool> OnWorldShotEffect;
        public event Action<byte, Vector3, Vector3> OnRocketExplosion;
        public event Action<ushort> OnPropDestroyed;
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

        private void OpenAndBindSocket(int bindPort)
        {
            _socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            _socket.ReceiveBufferSize = 1024 * 512;
            _socket.SendBufferSize = 1024 * 512;
            try
            {
                const int SIO_UDP_CONNRESET = -1744830452;
                _socket.IOControl((IOControlCode)SIO_UDP_CONNRESET, new byte[] { 0, 0, 0, 0 }, null);
            }
            catch { /* Non-Windows or unsupported */ }

            _socket.Bind(new IPEndPoint(IPAddress.Any, bindPort));
            BoundPort = ((IPEndPoint)_socket.LocalEndPoint).Port;

            // Optional parallel IPv6 UDP socket so IPv6 hosts/clients work without breaking IPv4 STUN
            try
            {
                if (Socket.OSSupportsIPv6)
                {
                    _socketV6 = new Socket(AddressFamily.InterNetworkV6, SocketType.Dgram, ProtocolType.Udp);
                    _socketV6.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, true);
                    _socketV6.ReceiveBufferSize = 1024 * 256;
                    _socketV6.SendBufferSize = 1024 * 256;
                    _socketV6.Bind(new IPEndPoint(IPAddress.IPv6Any, bindPort == 0 ? 0 : BoundPort));
                }
            }
            catch
            {
                try { _socketV6?.Close(); } catch { }
                _socketV6 = null;
            }

            _stunObservedByServer.Clear();
            IsSymmetricNat = false;
            PublicEndPointText = "Probing STUN...";
            NatTypeText = "Probing STUN servers...";
            _nextStunKeepaliveTime = Time.realtimeSinceStartupAsDouble + 12.0;
        }

        public bool StartHost(int port, out string error, string relayServer = null)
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
                OpenAndBindSocket(port);
                StartTcpHostListener(port);

                Role = NetworkRole.Host;
                ActiveTransport = TransportMode.AutoUdp;
                LocalPlayerId = 1;
                IsConnectedToHost = true;
                _isConnecting = false;
                _nextAssignablePlayerId = 2;
                LocalLanIp = NatHelper.GetLocalLanIp();
                PrimaryVpnIp = NatHelper.GetPrimaryVpnIp() ?? "";
                VpnAndLanSummary = NatHelper.FormatHostAddressSummary(BoundPort);
                UpnpStatusText = "Attempting UPnP TCP+UDP map...";
                ActiveRelayServer = string.IsNullOrWhiteSpace(relayServer) ? "" : relayServer.Trim();
                ActiveRelayRoomCode = "";
                RelayStatusText = string.IsNullOrEmpty(ActiveRelayServer) ? "" : "Connecting to Relay...";
                LastStatusMessage = $"Hosting UDP+TCP on {VpnAndLanSummary}";

                StartReceiveThread();
                ProbeStunOnActiveSocket();
                ProbeUpnpAsync(BoundPort, LocalLanIp);

                if (!string.IsNullOrEmpty(ActiveRelayServer))
                {
                    StartHostRelayAsync(ActiveRelayServer);
                }
                return true;
            }
            catch (Exception ex)
            {
                error = "Failed to bind port " + port + ": " + ex.Message;
                Shutdown();
                return false;
            }
        }

        private void StartTcpHostListener(int port)
        {
            try
            {
                if (Socket.OSSupportsIPv6)
                {
                    _tcpListener = new TcpListener(IPAddress.IPv6Any, port);
                    _tcpListener.Server.DualMode = true;
                }
                else
                {
                    _tcpListener = new TcpListener(IPAddress.Any, port);
                }
                _tcpListener.Start();
            }
            catch
            {
                try { _tcpListener?.Stop(); } catch { }
                _tcpListener = new TcpListener(IPAddress.Any, port);
                _tcpListener.Start();
            }
        }

        /// <summary>
        /// Pre-binds a Client UDP socket on the Join screen so the player can discover their own
        /// Public STUN IP:Port and NAT type BEFORE starting the connection handshake.
        /// </summary>
        public bool PrepareClientPreBind(int localBindPort, out string error)
        {
            error = null;
            if (Role == NetworkRole.Client && _socket != null && !IsConnectedToHost && !_isConnecting)
            {
                if (localBindPort <= 0 || localBindPort == BoundPort)
                {
                    ProbeStunOnActiveSocket();
                    return true;
                }
            }

            Shutdown();
            try
            {
                try
                {
                    OpenAndBindSocket(Mathf.Clamp(localBindPort, 0, 65535));
                }
                catch
                {
                    OpenAndBindSocket(0);
                }
                Role = NetworkRole.Client;
                IsConnectedToHost = false;
                _isConnecting = false;
                LocalLanIp = NatHelper.GetLocalLanIp();
                LastStatusMessage = $"Client UDP socket bound on local :{BoundPort}";
                StartReceiveThread();
                ProbeStunOnActiveSocket();
                return true;
            }
            catch (Exception ex)
            {
                error = "Failed to bind local client UDP port: " + ex.Message;
                Shutdown();
                return false;
            }
        }

        public bool StartClient(
            string hostAddress,
            int port,
            string playerName,
            out string error,
            int localBindPort = 0,
            byte preferredTeam = 0,
            TransportMode transport = TransportMode.AutoUdp,
            string roomCode = null)
        {
            error = null;

            if (transport == TransportMode.RelayRoom)
            {
                string cleanCode = string.IsNullOrWhiteSpace(roomCode) ? "" : roomCode.Trim().ToUpperInvariant();
                if (cleanCode.Length < 3)
                {
                    error = "Enter a valid Relay Room Code (e.g. 6 characters from Host).";
                    return false;
                }
                bool isWs = TryBuildWebSocketRelayUri(hostAddress, out Uri wsUri);
                IPEndPoint relayEp = null;
                if (!isWs && !NatHelper.TryResolveEndPoint(hostAddress, 7778, out relayEp, out error))
                    return false;

                Shutdown();
                Role = NetworkRole.Client;
                ActiveTransport = TransportMode.RelayRoom;
                ActiveRelayServer = hostAddress.Trim();
                ActiveRelayRoomCode = cleanCode;
                _hostEndPoint = RelaySlotToEndPoint(0);
                _hostLastHeardTime = Time.realtimeSinceStartupAsDouble;
                _pendingClientName = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;
                _pendingPreferredTeam = preferredTeam;
                IsConnectedToHost = false;
                _isConnecting = true;
                _tcpStreamConnecting = true;
                _running = true;
                _connectAttempts = 0;
                _nextConnectRetryTime = 0;
                _lastServerSnapshotTick = 0;
                LastStatusMessage = $"Joining Relay room {cleanCode}...";
                if (isWs)
                    StartWebSocketRelayAsync(wsUri, isHost: false, roomCode: cleanCode);
                else
                    StartClientRelayAsync(relayEp, cleanCode);
                return true;
            }

            if (!NatHelper.TryResolveEndPoint(hostAddress, port, out IPEndPoint targetEp, out error))
            {
                return false;
            }

            if (transport == TransportMode.DirectTcp)
            {
                Shutdown();
                Role = NetworkRole.Client;
                ActiveTransport = TransportMode.DirectTcp;
                _hostEndPoint = targetEp;
                _hostLastHeardTime = Time.realtimeSinceStartupAsDouble;
                _pendingClientName = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;
                _pendingPreferredTeam = preferredTeam;
                IsConnectedToHost = false;
                _isConnecting = true;
                _tcpStreamConnecting = true;
                _running = true;
                _connectAttempts = 0;
                _nextConnectRetryTime = 0;
                _lastServerSnapshotTick = 0;
                LastStatusMessage = $"Opening TCP stream to {targetEp}...";
                StartClientDirectTcpAsync(targetEp);
                return true;
            }

            bool reusePreBound = Role == NetworkRole.Client && ActiveTransport == TransportMode.AutoUdp
                && _socket != null && !IsConnectedToHost && !_isConnecting
                && (localBindPort <= 0 || localBindPort == BoundPort);

            try
            {
                if (!reusePreBound)
                {
                    Shutdown();
                    try
                    {
                        OpenAndBindSocket(Mathf.Clamp(localBindPort, 0, 65535));
                    }
                    catch
                    {
                        OpenAndBindSocket(0);
                    }
                    StartReceiveThread();
                    ProbeStunOnActiveSocket();
                }

                Role = NetworkRole.Client;
                ActiveTransport = TransportMode.AutoUdp;
                _hostEndPoint = targetEp;
                _hostLastHeardTime = Time.realtimeSinceStartupAsDouble;
                _pendingClientName = string.IsNullOrWhiteSpace(playerName) ? "Player" : playerName;
                _pendingPreferredTeam = preferredTeam;
                IsConnectedToHost = false;
                _isConnecting = true;
                _tcpStreamConnecting = false;
                _connectAttempts = 0;
                _nextConnectRetryTime = 0;
                _lastServerSnapshotTick = 0;
                _punchTargets[targetEp.ToString()] = (targetEp, Time.realtimeSinceStartupAsDouble + 30.0);
                SendRaw(UdpPacket.BuildPunchHello(), targetEp);
                LastStatusMessage = $"Connecting via UDP to {targetEp}...";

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

        public void CancelConnecting(bool keepPreBindSocket = true)
        {
            if (Role != NetworkRole.Client || IsConnectedToHost) return;
            _isConnecting = false;
            _connectAttempts = 0;
            _hostEndPoint = null;
            _pendingReliable.Clear();
            if (!keepPreBindSocket) Shutdown();
            else ProbeStunOnActiveSocket();
        }

        /// <summary>
        /// Registers a peer endpoint for continuous UDP hole-punch keepalive pulses (30s)
        /// and fires an immediate burst so NAT routers open their UDP mapping.
        /// </summary>
        public bool SendPunchPacket(string ipAndPort, out string status)
        {
            if (_socket == null)
            {
                status = "Open Host or Check STUN / Connect first so the UDP socket is bound.";
                return false;
            }

            if (!NatHelper.TryResolveEndPoint(ipAndPort, BoundPort, out IPEndPoint ep, out string err))
            {
                status = err;
                return false;
            }

            double now = Time.realtimeSinceStartupAsDouble;
            _punchTargets[ep.ToString()] = (ep, now + 30.0);
            byte[] punch = UdpPacket.BuildPunchHello();
            SendRaw(punch, ep);
            SendRaw(punch, ep);
            SendRaw(punch, ep);
            status = $"Punching {ep} (continuous 30s pulse active)";
            return true;
        }

        public void Shutdown()
        {
            if (Role == NetworkRole.Client && IsConnectedToHost && _hostEndPoint != null)
            {
                try
                {
                    byte[] bye = UdpPacket.BuildDisconnect(0, LocalPlayerId);
                    SendRaw(bye, _hostEndPoint);
                }
                catch { }
            }
            else if (Role == NetworkRole.Host)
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
            _tcpStreamConnecting = false;
            _pendingAsyncDisconnectMsg = null;

            try { _socket?.Close(); } catch { }
            _socket = null;

            try { _socketV6?.Close(); } catch { }
            _socketV6 = null;

            try { _tcpListener?.Stop(); } catch { }
            _tcpListener = null;

            try { _directTcpClient?.Client?.Close(); } catch { }
            _directTcpClient = null;

            _relayConn?.CloseQuietly();
            _relayConn = null;

            _tcpPeers.CloseAll();

            if (_recvThread != null && _recvThread.IsAlive)
            {
                try { _recvThread.Join(120); } catch { }
            }
            _recvThread = null;

            if (_recvV6Thread != null && _recvV6Thread.IsAlive)
            {
                try { _recvV6Thread.Join(120); } catch { }
            }
            _recvV6Thread = null;

            if (_tcpAcceptThread != null && _tcpAcceptThread.IsAlive)
            {
                try { _tcpAcceptThread.Join(120); } catch { }
            }
            _tcpAcceptThread = null;

            while (_inbox.TryDequeue(out _)) { }
            _peersByEndpoint.Clear();
            _peersById.Clear();
            _pendingReliable.Clear();
            _receivedReliableKeys.Clear();
            _receivedReliableOrder.Clear();
            _stunObservedByServer.Clear();
            _punchTargets.Clear();

            Role = NetworkRole.None;
            ActiveTransport = TransportMode.AutoUdp;
            IsConnectedToHost = false;
            _isConnecting = false;
            _hostEndPoint = null;
            CurrentPingMs = 0;
            _connectAttempts = 0;
            _lastServerSnapshotTick = 0;
            ActiveRelayRoomCode = "";
            RelayStatusText = "";
            PublicEndPointText = "Not bound";
            NatTypeText = "Open Host or Check STUN first";
            IsSymmetricNat = false;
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

            if (_socketV6 != null)
            {
                _recvV6Thread = new Thread(ReceiveV6Loop)
                {
                    IsBackground = true,
                    Name = "IronSight_UDP6_Recv"
                };
                _recvV6Thread.Start();
            }

            if (_tcpListener != null)
            {
                _tcpAcceptThread = new Thread(TcpAcceptLoop)
                {
                    IsBackground = true,
                    Name = "IronSight_TCP_Accept"
                };
                _tcpAcceptThread.Start();
            }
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

        private void ReceiveV6Loop()
        {
            byte[] buffer = new byte[4096];
            while (_running && _socketV6 != null)
            {
                try
                {
                    EndPoint senderEp = new IPEndPoint(IPAddress.IPv6Any, 0);
                    int received = _socketV6.ReceiveFrom(buffer, ref senderEp);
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

        private void TcpAcceptLoop()
        {
            while (_running && _tcpListener != null)
            {
                try
                {
                    TcpClient client = _tcpListener.AcceptTcpClient();
                    client.NoDelay = true;
                    int seq = Interlocked.Increment(ref _tcpAcceptSeq);
                    IPAddress remoteAddr = (client.Client.RemoteEndPoint as IPEndPoint)?.Address ?? IPAddress.Loopback;
                    if (remoteAddr.IsIPv4MappedToIPv6) remoteAddr = remoteAddr.MapToIPv4();
                    int syntheticPort = 58000 + (seq % 7000);
                    IPEndPoint keyEp = new IPEndPoint(remoteAddr, syntheticPort);

                    var conn = new TcpConnState
                    {
                        Client = client,
                        Stream = client.GetStream(),
                        SyntheticOrRemoteEndPoint = keyEp
                    };
                    string keyStr = keyEp.ToString();
                    _tcpPeers.Set(keyStr, conn);

                    var readerThread = new Thread(() => ReadTcpFramesLoop(conn, keyStr))
                    {
                        IsBackground = true,
                        Name = "IronSight_TCP_Peer_" + seq
                    };
                    readerThread.Start();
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

        private void ReadTcpFramesLoop(TcpConnState conn, string peerMapKey)
        {
            byte[] lenHdr = new byte[2];
            try
            {
                while (_running && conn.Stream != null)
                {
                    if (!ReadExactBytes(conn.Stream, lenHdr, 2)) break;
                    int payloadLen = lenHdr[0] | (lenHdr[1] << 8);
                    if (payloadLen <= 0 || payloadLen > 8192) break;

                    byte[] payload = new byte[payloadLen];
                    if (!ReadExactBytes(conn.Stream, payload, payloadLen)) break;

                    _inbox.Enqueue(new IncomingRaw
                    {
                        Data = payload,
                        Length = payloadLen,
                        Sender = conn.SyntheticOrRemoteEndPoint
                    });
                }
            }
            catch { }
            finally
            {
                if (!string.IsNullOrEmpty(peerMapKey)) _tcpPeers.Remove(peerMapKey);
                try { conn.Client?.Close(); } catch { }
            }
        }

        private async void StartClientDirectTcpAsync(IPEndPoint targetEp)
        {
            try
            {
                var client = new TcpClient(targetEp.AddressFamily);
                client.NoDelay = true;
                Task connTask = client.ConnectAsync(targetEp.Address, targetEp.Port);
                if (await Task.WhenAny(connTask, Task.Delay(5000)) != connTask || !client.Connected)
                {
                    try { client.Close(); } catch { }
                    if (_running)
                        _pendingAsyncDisconnectMsg = $"TCP connect to {targetEp} timed out (port blocked / closed or offline).";
                    return;
                }

                if (!_running)
                {
                    try { client.Close(); } catch { }
                    return;
                }

                var conn = new TcpConnState
                {
                    Client = client,
                    Stream = client.GetStream(),
                    SyntheticOrRemoteEndPoint = targetEp
                };
                _directTcpClient = conn;
                _tcpStreamConnecting = false;
                _hostLastHeardTime = Time.realtimeSinceStartupAsDouble;
                _nextConnectRetryTime = 0;

                var t = new Thread(() =>
                {
                    ReadTcpFramesLoop(conn, null);
                    if (_running && Role == NetworkRole.Client && !IsConnectedToHost)
                        _pendingAsyncDisconnectMsg = "TCP connection closed by remote host.";
                })
                {
                    IsBackground = true,
                    Name = "IronSight_TCP_Client"
                };
                t.Start();
            }
            catch (Exception ex)
            {
                if (_running)
                    _pendingAsyncDisconnectMsg = "TCP connection failed: " + ex.Message;
            }
        }

        public static bool TryBuildWebSocketRelayUri(string raw, out Uri wsUri)
        {
            wsUri = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim().Trim('"', '\'');

            if (s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                s = "wss://" + s.Substring(8);
            else if (s.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
                s = "ws://" + s.Substring(7);
            else if (!s.StartsWith("wss://", StringComparison.OrdinalIgnoreCase) &&
                     !s.StartsWith("ws://", StringComparison.OrdinalIgnoreCase))
            {
                string lower = s.ToLowerInvariant();
                if (lower.Contains(".trycloudflare.com") || lower.Contains(".onrender.com") ||
                    lower.Contains(".up.railway.app") || lower.Contains(".fly.dev"))
                {
                    s = "wss://" + s;
                }
                else
                {
                    return false;
                }
            }

            return Uri.TryCreate(s, UriKind.Absolute, out wsUri) &&
                (wsUri.Scheme == "ws" || wsUri.Scheme == "wss");
        }

        private async void StartWebSocketRelayAsync(Uri wsUri, bool isHost, string roomCode)
        {
            var cts = new CancellationTokenSource();
            var ws = new ClientWebSocket();
            ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);

            try
            {
                using (var connectTimeout = new CancellationTokenSource(7000))
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, connectTimeout.Token))
                {
                    await ws.ConnectAsync(wsUri, linked.Token);
                }

                if (!_running)
                {
                    try { ws.Abort(); ws.Dispose(); } catch { }
                    return;
                }

                string hello = isHost ? "HOST\n" : $"JOIN {roomCode}\n";
                byte[] helloBytes = Encoding.UTF8.GetBytes(hello);
                await ws.SendAsync(new ArraySegment<byte>(helloBytes), WebSocketMessageType.Text, true, cts.Token);

                string reply = await ReceiveWebSocketTextLineAsync(ws, cts.Token);
                if (string.IsNullOrEmpty(reply) || !reply.StartsWith("OK "))
                {
                    try { ws.Abort(); ws.Dispose(); } catch { }
                    string errText = reply ?? "closed";
                    if (isHost)
                    {
                        RelayStatusText = "Relay error: " + errText;
                        OnNatInfoUpdated?.Invoke();
                    }
                    else if (_running)
                    {
                        _pendingAsyncDisconnectMsg = "Relay join failed: " + errText;
                    }
                    return;
                }

                var conn = new TcpConnState
                {
                    WebSocket = ws,
                    WsCts = cts,
                    SyntheticOrRemoteEndPoint = RelaySlotToEndPoint(0)
                };
                _relayConn = conn;

                if (isHost)
                {
                    ActiveRelayRoomCode = reply.Substring(3).Trim().ToUpperInvariant();
                    RelayStatusText = $"RELAY ROOM CODE: {ActiveRelayRoomCode}";
                    OnNatInfoUpdated?.Invoke();
                }
                else
                {
                    _tcpStreamConnecting = false;
                    _hostLastHeardTime = Time.realtimeSinceStartupAsDouble;
                    _nextConnectRetryTime = 0;
                }

                _ = Task.Run(() => WebSocketSendLoopAsync(conn));
                _ = Task.Run(() => WebSocketReceiveLoopAsync(conn, isHost));
            }
            catch (Exception ex)
            {
                try { ws.Abort(); ws.Dispose(); } catch { }
                if (isHost)
                {
                    RelayStatusText = "Relay failed: " + ex.Message;
                    OnNatInfoUpdated?.Invoke();
                }
                else if (_running)
                {
                    _pendingAsyncDisconnectMsg = "Relay error: " + ex.Message;
                }
            }
        }

        private static async Task<string> ReceiveWebSocketTextLineAsync(ClientWebSocket ws, CancellationToken ct)
        {
            byte[] buf = new byte[1024];
            var ms = new MemoryStream(256);
            while (!ct.IsCancellationRequested)
            {
                WebSocketReceiveResult res = await ws.ReceiveAsync(new ArraySegment<byte>(buf), ct);
                if (res.MessageType == WebSocketMessageType.Close) return null;
                if (res.Count > 0) ms.Write(buf, 0, res.Count);
                if (res.EndOfMessage) break;
                if (ms.Length > 1024) return null;
            }
            return ms.Length == 0 ? null : Encoding.UTF8.GetString(ms.ToArray()).Trim();
        }

        private static async Task WebSocketSendLoopAsync(TcpConnState conn)
        {
            try
            {
                while (conn.WebSocket != null && conn.WebSocket.State == WebSocketState.Open && !conn.WsCts.IsCancellationRequested)
                {
                    await conn.WsSendSignal.WaitAsync(conn.WsCts.Token);
                    while (conn.WsOutgoing.TryDequeue(out byte[] frame))
                    {
                        if (conn.WebSocket == null || conn.WebSocket.State != WebSocketState.Open) return;
                        await conn.WebSocket.SendAsync(new ArraySegment<byte>(frame), WebSocketMessageType.Binary, true, conn.WsCts.Token);
                    }
                }
            }
            catch { }
        }

        private async Task WebSocketReceiveLoopAsync(TcpConnState conn, bool isHost)
        {
            byte[] recvBuf = new byte[16384];
            var msgStream = new MemoryStream(16384);
            var streamAcc = new List<byte>(8192);
            try
            {
                while (_running && conn.WebSocket != null && conn.WebSocket.State == WebSocketState.Open && !conn.WsCts.IsCancellationRequested)
                {
                    msgStream.SetLength(0);
                    WebSocketReceiveResult res;
                    do
                    {
                        res = await conn.WebSocket.ReceiveAsync(new ArraySegment<byte>(recvBuf), conn.WsCts.Token);
                        if (res.MessageType == WebSocketMessageType.Close) return;
                        if (res.Count > 0) msgStream.Write(recvBuf, 0, res.Count);
                        if (msgStream.Length > 65536) return;
                    }
                    while (!res.EndOfMessage);

                    if (res.MessageType != WebSocketMessageType.Binary) continue;
                    byte[] rawChunk = msgStream.GetBuffer();
                    int rawLen = (int)msgStream.Length;
                    for (int i = 0; i < rawLen; i++) streamAcc.Add(rawChunk[i]);

                    while (streamAcc.Count >= 4)
                    {
                        ushort slot = (ushort)(streamAcc[0] | (streamAcc[1] << 8));
                        int payloadLen = streamAcc[2] | (streamAcc[3] << 8);
                        if (payloadLen <= 0 || payloadLen > 8192) return;
                        if (streamAcc.Count < 4 + payloadLen) break;

                        byte[] payload = new byte[payloadLen];
                        streamAcc.CopyTo(4, payload, 0, payloadLen);
                        streamAcc.RemoveRange(0, 4 + payloadLen);

                        IPEndPoint sender = isHost ? RelaySlotToEndPoint(slot) : RelaySlotToEndPoint(0);
                        _inbox.Enqueue(new IncomingRaw
                        {
                            Data = payload,
                            Length = payloadLen,
                            Sender = sender
                        });
                    }
                }
            }
            catch { }
            finally
            {
                conn.CloseQuietly();
                if (_running && !isHost && Role == NetworkRole.Client && !IsConnectedToHost)
                {
                    _pendingAsyncDisconnectMsg = "Disconnected from Relay room.";
                }
            }
        }

        private async void StartHostRelayAsync(string relayServer)
        {
            if (TryBuildWebSocketRelayUri(relayServer, out Uri wsUri))
            {
                StartWebSocketRelayAsync(wsUri, isHost: true, roomCode: null);
                return;
            }

            if (!NatHelper.TryResolveEndPoint(relayServer, 7778, out IPEndPoint relayEp, out string err))
            {
                RelayStatusText = "Relay invalid: " + err;
                OnNatInfoUpdated?.Invoke();
                return;
            }

            try
            {
                var client = new TcpClient(relayEp.AddressFamily);
                client.NoDelay = true;
                Task connTask = client.ConnectAsync(relayEp.Address, relayEp.Port);
                if (await Task.WhenAny(connTask, Task.Delay(5000)) != connTask || !client.Connected)
                {
                    try { client.Close(); } catch { }
                    RelayStatusText = $"Relay {relayEp} unreachable";
                    OnNatInfoUpdated?.Invoke();
                    return;
                }

                if (!_running)
                {
                    try { client.Close(); } catch { }
                    return;
                }

                NetworkStream stream = client.GetStream();
                byte[] cmd = System.Text.Encoding.ASCII.GetBytes("HOST\n");
                await stream.WriteAsync(cmd, 0, cmd.Length);
                string reply = await Task.Run(() => ReadAsciiLine(stream));
                if (string.IsNullOrEmpty(reply) || !reply.StartsWith("OK "))
                {
                    try { client.Close(); } catch { }
                    RelayStatusText = "Relay error: " + (reply ?? "closed");
                    OnNatInfoUpdated?.Invoke();
                    return;
                }

                ActiveRelayRoomCode = reply.Substring(3).Trim().ToUpperInvariant();
                RelayStatusText = $"RELAY ROOM CODE: {ActiveRelayRoomCode}";
                _relayConn = new TcpConnState
                {
                    Client = client,
                    Stream = stream,
                    SyntheticOrRemoteEndPoint = relayEp
                };
                OnNatInfoUpdated?.Invoke();

                var t = new Thread(() => ReadRelayFramesLoop(_relayConn, isHost: true))
                {
                    IsBackground = true,
                    Name = "IronSight_Relay_Host"
                };
                t.Start();
            }
            catch (Exception ex)
            {
                RelayStatusText = "Relay failed: " + ex.Message;
                OnNatInfoUpdated?.Invoke();
            }
        }

        private async void StartClientRelayAsync(IPEndPoint relayEp, string roomCode)
        {
            try
            {
                var client = new TcpClient(relayEp.AddressFamily);
                client.NoDelay = true;
                Task connTask = client.ConnectAsync(relayEp.Address, relayEp.Port);
                if (await Task.WhenAny(connTask, Task.Delay(5000)) != connTask || !client.Connected)
                {
                    try { client.Close(); } catch { }
                    if (_running)
                        _pendingAsyncDisconnectMsg = $"Relay server {relayEp} unreachable.";
                    return;
                }

                if (!_running)
                {
                    try { client.Close(); } catch { }
                    return;
                }

                NetworkStream stream = client.GetStream();
                byte[] cmd = System.Text.Encoding.ASCII.GetBytes($"JOIN {roomCode}\n");
                await stream.WriteAsync(cmd, 0, cmd.Length);
                string reply = await Task.Run(() => ReadAsciiLine(stream));
                if (string.IsNullOrEmpty(reply) || !reply.StartsWith("OK "))
                {
                    try { client.Close(); } catch { }
                    if (_running)
                        _pendingAsyncDisconnectMsg = "Relay join failed: " + (reply ?? "Room not found");
                    return;
                }

                _relayConn = new TcpConnState
                {
                    Client = client,
                    Stream = stream,
                    SyntheticOrRemoteEndPoint = relayEp
                };
                _tcpStreamConnecting = false;
                _hostLastHeardTime = Time.realtimeSinceStartupAsDouble;
                _nextConnectRetryTime = 0;

                var t = new Thread(() =>
                {
                    ReadRelayFramesLoop(_relayConn, isHost: false);
                    if (_running && Role == NetworkRole.Client && !IsConnectedToHost)
                        _pendingAsyncDisconnectMsg = "Disconnected from Relay room.";
                })
                {
                    IsBackground = true,
                    Name = "IronSight_Relay_Client"
                };
                t.Start();
            }
            catch (Exception ex)
            {
                if (_running)
                    _pendingAsyncDisconnectMsg = "Relay error: " + ex.Message;
            }
        }

        private void ReadRelayFramesLoop(TcpConnState conn, bool isHost)
        {
            byte[] hdr = new byte[4];
            try
            {
                while (_running && conn.Stream != null)
                {
                    if (!ReadExactBytes(conn.Stream, hdr, 4)) break;
                    ushort slot = (ushort)(hdr[0] | (hdr[1] << 8));
                    int payloadLen = hdr[2] | (hdr[3] << 8);
                    if (payloadLen <= 0 || payloadLen > 8192) break;

                    byte[] payload = new byte[payloadLen];
                    if (!ReadExactBytes(conn.Stream, payload, payloadLen)) break;

                    IPEndPoint sender = isHost ? RelaySlotToEndPoint(slot) : RelaySlotToEndPoint(0);
                    _inbox.Enqueue(new IncomingRaw
                    {
                        Data = payload,
                        Length = payloadLen,
                        Sender = sender
                    });
                }
            }
            catch { }
            finally
            {
                try { conn.Client?.Close(); } catch { }
            }
        }

        private static string ReadAsciiLine(NetworkStream stream)
        {
            var bytes = new List<byte>(64);
            while (bytes.Count < 256)
            {
                int b = stream.ReadByte();
                if (b < 0) break;
                if (b == '\n') break;
                if (b != '\r') bytes.Add((byte)b);
            }
            return bytes.Count == 0 ? null : System.Text.Encoding.ASCII.GetString(bytes.ToArray());
        }

        public static bool ReadExactBytes(Stream stream, byte[] buf, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buf, offset, count - offset);
                if (read <= 0) return false;
                offset += read;
            }
            return true;
        }

        public static byte[] BuildFramedPacket(byte[] data, ushort relaySlot = 0, bool includeRelaySlot = false)
        {
            int hdr = includeRelaySlot ? 4 : 2;
            byte[] frame = new byte[hdr + data.Length];
            int idx = 0;
            if (includeRelaySlot)
            {
                frame[idx++] = (byte)(relaySlot & 0xFF);
                frame[idx++] = (byte)((relaySlot >> 8) & 0xFF);
            }
            frame[idx++] = (byte)(data.Length & 0xFF);
            frame[idx++] = (byte)((data.Length >> 8) & 0xFF);
            Buffer.BlockCopy(data, 0, frame, idx, data.Length);
            return frame;
        }

        public static IPEndPoint RelaySlotToEndPoint(ushort slot)
        {
            return new IPEndPoint(new IPAddress(new byte[] { 240, 0, (byte)((slot >> 8) & 0xFF), (byte)(slot & 0xFF) }), 7000);
        }

        public static bool IsRelaySyntheticEndpoint(IPEndPoint ep, out ushort slot)
        {
            slot = 0;
            if (ep == null || ep.AddressFamily != AddressFamily.InterNetwork) return false;
            byte[] b = ep.Address.GetAddressBytes();
            if (b.Length == 4 && b[0] == 240 && b[1] == 0)
            {
                slot = (ushort)((b[2] << 8) | b[3]);
                return true;
            }
            return false;
        }

        public static bool RunTcpFramingLoopbackSelfTest()
        {
            try
            {
                var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;

                using var client = new TcpClient();
                client.NoDelay = true;
                client.Connect(IPAddress.Loopback, port);
                using TcpClient serverClient = listener.AcceptTcpClient();
                listener.Stop();

                byte[] samplePayload = UdpPacket.BuildPing(12.345);
                byte[] framed = BuildFramedPacket(samplePayload, relaySlot: 42, includeRelaySlot: true);
                client.GetStream().Write(framed, 0, framed.Length);

                NetworkStream s = serverClient.GetStream();
                byte[] hdr = new byte[4];
                if (!ReadExactBytes(s, hdr, 4)) return false;
                ushort slot = (ushort)(hdr[0] | (hdr[1] << 8));
                int len = hdr[2] | (hdr[3] << 8);
                if (slot != 42 || len != samplePayload.Length) return false;
                byte[] rx = new byte[len];
                if (!ReadExactBytes(s, rx, len)) return false;
                return UdpPacket.TryReadHeader(rx, rx.Length, out PacketType t, out _, out BinaryReader br) && t == PacketType.Ping && br != null;
            }
            catch
            {
                return false;
            }
        }

        private void Update()
        {
            if (Role == NetworkRole.None || Role == NetworkRole.Solo) return;

            if (!string.IsNullOrEmpty(_pendingAsyncDisconnectMsg))
            {
                string err = _pendingAsyncDisconnectMsg;
                _pendingAsyncDisconnectMsg = null;
                Shutdown();
                OnDisconnected?.Invoke(err);
                return;
            }

            double now = Time.realtimeSinceStartupAsDouble;

            // Drain incoming UDP/TCP/Relay packets
            int safety = 0;
            while (safety++ < 256 && _inbox.TryDequeue(out IncomingRaw raw))
            {
                ProcessIncoming(raw, now);
            }

            // Resend unacked reliable events
            UpdateReliableResends(now);

            // Periodic hole-punch pulses to registered peer endpoints (UDP mode only)
            if (_punchTargets.Count > 0 && ActiveTransport == TransportMode.AutoUdp && now >= _nextPunchPulseTime)
            {
                _nextPunchPulseTime = now + 0.45;
                byte[] punchPkt = UdpPacket.BuildPunchHello();
                var expired = new List<string>();
                foreach (var kv in _punchTargets)
                {
                    if (now >= kv.Value.expiresAt)
                    {
                        expired.Add(kv.Key);
                        continue;
                    }
                    SendRaw(punchPkt, kv.Value.ep);
                }
                foreach (string k in expired) _punchTargets.Remove(k);
            }

            // Periodic STUN keepalive while hosting or waiting to connect via UDP
            if (_socket != null && (Role == NetworkRole.Host || (Role == NetworkRole.Client && ActiveTransport == TransportMode.AutoUdp && !IsConnectedToHost)) && now >= _nextStunKeepaliveTime)
            {
                _nextStunKeepaliveTime = now + 12.0;
                ProbeStunOnActiveSocket();
            }

            if (Role == NetworkRole.Client)
            {
                if (!IsConnectedToHost)
                {
                    if (_tcpStreamConnecting) return;

                    if (_isConnecting && now >= _nextConnectRetryTime)
                    {
                        if (_connectAttempts >= MaxConnectAttemptCount)
                        {
                            string msg = IsSymmetricNat
                                ? "Timed out (Symmetric NAT/CGNAT detected — use RELAY CODE tab, Direct TCP + Playit/Tunnel, or Mesh VPN!)."
                                : "Connection timed out. Check firewall, Host port, or switch Transport to TCP / RELAY CODE.";
                            _isConnecting = false;
                            _connectAttempts = 0;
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
                _stunObservedByServer[raw.Sender.ToString()] = stunMapped;
                PublicEndPointText = $"{stunMapped.Address}:{stunMapped.Port}";

                if (_stunObservedByServer.Count >= 2)
                {
                    int firstPort = -1;
                    bool diffPorts = false;
                    string portSummary = "";
                    foreach (IPEndPoint ep in _stunObservedByServer.Values)
                    {
                        if (firstPort == -1) firstPort = ep.Port;
                        else if (ep.Port != firstPort) diffPorts = true;
                        portSummary = string.IsNullOrEmpty(portSummary) ? ep.Port.ToString() : $"{portSummary}/{ep.Port}";
                    }
                    IsSymmetricNat = diffPorts;
                    NatTypeText = diffPorts
                        ? $"SYMMETRIC NAT (Ports {portSummary})! Direct STUN P2P blocked -> Use Port Forward / Radmin VPN / ZeroTier"
                        : "Cone NAT (P2P & Hole Punch Ready!)";
                }
                else
                {
                    NatTypeText = "STUN Online (Checking NAT symmetry...)";
                }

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
                    // Bidirectional UDP hole-punch: register sender & echo back so both NATs stay open
                    _punchTargets[raw.Sender.ToString()] = (raw.Sender, now + 20.0);
                    SendRaw(UdpPacket.BuildPunchHello(), raw.Sender);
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
                byte mapByte = Core.GameManager.Instance != null ? (byte)Core.GameManager.Instance.CurrentMap : (byte)0;
                byte todByte = Core.GameManager.Instance != null ? (byte)Core.GameManager.Instance.CurrentTimeOfDay : (byte)1;

                if (_peersByEndpoint.TryGetValue(epKey, out RemotePeerInfo existing))
                {
                    existing.LastHeardTime = now;
                    SendReliable(UdpPacket.BuildConnectAccept(NextSeq(), existing.PlayerId, targetKills, mode, 1, Core.GameSettings.PlayerName, mapByte, todByte), sender);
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

                SendReliable(UdpPacket.BuildConnectAccept(NextSeq(), newId, targetKills, mode, 1, Core.GameSettings.PlayerName, mapByte, todByte), sender);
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
                    Core.ArenaMapId mapId = br.BaseStream.Position < br.BaseStream.Length
                        ? (Core.ArenaMapId)br.ReadByte()
                        : Core.ArenaMapId.SakuraRiverfront;
                    Core.MatchTimeOfDay tod = br.BaseStream.Position < br.BaseStream.Length
                        ? (Core.MatchTimeOfDay)br.ReadByte()
                        : Core.MatchTimeOfDay.Sunset;

                    LocalPlayerId = assignedId;
                    IsConnectedToHost = true;
                    _isConnecting = false;
                    _hostLastHeardTime = now;
                    LastStatusMessage = $"Connected to {sender}";
                    OnConnectAccepted?.Invoke(assignedId, targetKills, mode, hostId, hostName, mapId, tod);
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

                case PacketType.WorldShotEffect:
                {
                    byte shooterId = br.ReadByte();
                    WeaponId w = (WeaponId)br.ReadByte();
                    Vector3 origin = UdpPacket.ReadVector3(br);
                    Vector3 dir = UdpPacket.ReadVector3(br);
                    Vector3 hitEnd = UdpPacket.ReadVector3(br);
                    bool drawTracer = br.ReadBoolean();
                    OnWorldShotEffect?.Invoke(shooterId, w, origin, dir, hitEnd, drawTracer);
                    break;
                }

                case PacketType.RocketExplosion:
                {
                    byte shooterId = br.ReadByte();
                    Vector3 pos = UdpPacket.ReadVector3(br);
                    Vector3 normal = UdpPacket.ReadVector3(br);
                    OnRocketExplosion?.Invoke(shooterId, pos, normal);
                    break;
                }

                case PacketType.PropDestroyed:
                {
                    ushort propId = br.ReadUInt16();
                    OnPropDestroyed?.Invoke(propId);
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

        public void BroadcastWorldShotEffect(byte shooterId, WeaponId weapon, Vector3 origin, Vector3 dir, Vector3 hitEnd, bool drawTracer)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            byte[] pkt = UdpPacket.BuildWorldShotEffect(shooterId, weapon, origin, dir, hitEnd, drawTracer);
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                SendRaw(pkt, peer.EndPoint);
            }
        }

        public void BroadcastRocketExplosion(byte shooterId, Vector3 impactPos, Vector3 normal)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                uint seq = NextSeq();
                byte[] pkt = UdpPacket.BuildRocketExplosion(seq, shooterId, impactPos, normal);
                SendReliable(pkt, seq, peer.EndPoint);
            }
        }

        public void BroadcastPropDestroyed(ushort propId)
        {
            if (Role != NetworkRole.Host || _peersById.Count == 0) return;
            foreach (RemotePeerInfo peer in _peersById.Values)
            {
                uint seq = NextSeq();
                byte[] pkt = UdpPacket.BuildPropDestroyed(seq, propId);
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
            if (data == null || data.Length == 0 || target == null) return;
            try
            {
                if (_relayConn != null && IsRelaySyntheticEndpoint(target, out ushort relaySlot))
                {
                    byte[] frame = BuildFramedPacket(data, relaySlot, includeRelaySlot: true);
                    if (_relayConn.WebSocket != null)
                    {
                        _relayConn.WsOutgoing.Enqueue(frame);
                        _relayConn.WsSendSignal.Release();
                    }
                    else
                    {
                        lock (_relayConn.WriteLock)
                        {
                            _relayConn.Stream?.Write(frame, 0, frame.Length);
                        }
                    }
                    return;
                }

                if (_tcpPeers.TryGet(target.ToString(), out TcpConnState peerConn))
                {
                    byte[] frame = BuildFramedPacket(data);
                    lock (peerConn.WriteLock)
                    {
                        peerConn.Stream?.Write(frame, 0, frame.Length);
                    }
                    return;
                }

                if (_directTcpClient != null && Role == NetworkRole.Client && ActiveTransport == TransportMode.DirectTcp)
                {
                    byte[] frame = BuildFramedPacket(data);
                    lock (_directTcpClient.WriteLock)
                    {
                        _directTcpClient.Stream?.Write(frame, 0, frame.Length);
                    }
                    return;
                }

                if (target.AddressFamily == AddressFamily.InterNetworkV6 && _socketV6 != null)
                {
                    _socketV6.SendTo(data, data.Length, SocketFlags.None, target);
                    return;
                }

                if (_socket != null)
                {
                    _socket.SendTo(data, data.Length, SocketFlags.None, target);
                }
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
