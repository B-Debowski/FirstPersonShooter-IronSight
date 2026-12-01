using System;
using System.Collections.Generic;
using IronSight.Map;
using IronSight.Networking;
using IronSight.Player;
using IronSight.UI;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Core
{
    public enum MatchPhase
    {
        Menu,
        Connecting,
        Playing,
        Paused,
        MatchOver
    }

    public struct KillFeedItem
    {
        public string KillerName;
        public string VictimName;
        public string WeaponTag;
        public bool IsHeadshot;
        public float ExpireAt;
    }

    /// <summary>
    /// Central coordinator for Solo, UDP Host, and UDP Client matches:
    /// spawns map & players, runs server-authoritative lag-compensated raycasts with 2x headshot damage,
    /// manages kill counters, kill feed, weapon spawners, bots, and match flow.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        private static readonly Color[] SuitPalette =
        {
            new Color(0.22f, 0.56f, 0.92f),
            new Color(0.88f, 0.28f, 0.24f),
            new Color(0.24f, 0.78f, 0.42f),
            new Color(0.92f, 0.65f, 0.18f),
            new Color(0.68f, 0.34f, 0.88f),
            new Color(0.20f, 0.80f, 0.82f)
        };

        private static readonly string[] BotNames =
        {
            "Viper", "Specter", "Kodiak", "Falcon", "Nomad", "Rook", "Echo", "Titan"
        };

        public MatchPhase Phase { get; private set; } = MatchPhase.Menu;
        public int TargetKills { get; private set; } = 15;
        public bool IsMatchOver => Phase == MatchPhase.MatchOver;
        public string WinnerName { get; private set; } = "";
        public string LastDeathBanner { get; private set; } = "";
        public float LocalRespawnRemaining { get; private set; }

        public FirstPersonController LocalController { get; private set; }
        public PlayerAvatar LocalAvatar { get; private set; }
        public IReadOnlyCollection<PlayerAvatar> AllAvatars => _avatars.Values;
        public readonly List<KillFeedItem> KillFeed = new List<KillFeedItem>(6);

        private readonly Dictionary<byte, PlayerAvatar> _avatars = new Dictionary<byte, PlayerAvatar>();
        private readonly Dictionary<byte, BotController> _bots = new Dictionary<byte, BotController>();
        private readonly List<PlayerNetState> _snapshotPlayersBuffer = new List<PlayerNetState>(16);
        private readonly List<SpawnerNetState> _snapshotSpawnersBuffer = new List<SpawnerNetState>(16);

        private Camera _mainCam;
        private Camera _menuOrbitCam;
        private uint _serverTick;
        private float _snapshotTimer;
        private float _poseRecordTimer;
        private int _configuredBotCount;
        private int _lastPortUsed = 7777;

        public static GameManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("GameManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<GameManager>();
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

            GameSettings.EnsureLoaded();
            ProceduralAudio.EnsureInstance();
            MusicManager.EnsureInstance();
            UdpNetworkManager.EnsureInstance();

            _mainCam = Camera.main;
            if (_mainCam == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                _mainCam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            _menuOrbitCam = _mainCam;

            ArenaMapBuilder.BuildArena();
            PositionCameraForMenu();

            SubscribeNetworkEvents();
            UIManager.EnsureInstance();
        }

        private void OnDestroy()
        {
            UnsubscribeNetworkEvents();
        }

        private void SubscribeNetworkEvents()
        {
            UdpNetworkManager net = UdpNetworkManager.Instance;
            if (net == null) return;

            net.OnConnectAccepted += HandleClientConnectAccepted;
            net.OnConnectRejected += HandleClientConnectRejected;
            net.OnDisconnected += HandleNetworkDisconnected;
            net.OnPeerConnected += HandleHostPeerConnected;
            net.OnPeerDisconnected += HandleHostPeerDisconnected;
            net.OnClientInputState += HandleHostClientInput;
            net.OnClientFireEvent += HandleHostClientFire;
            net.OnClientPickupRequest += HandleHostClientPickup;
            net.OnWorldSnapshot += HandleClientWorldSnapshot;
            net.OnDamageFeedback += HandleNetworkDamageFeedback;
            net.OnKillEvent += HandleNetworkKillEvent;
            net.OnWeaponPickupGranted += HandleNetworkWeaponPickupGranted;
            net.OnMatchStateEvent += HandleNetworkMatchState;
        }

        private void UnsubscribeNetworkEvents()
        {
            UdpNetworkManager net = UdpNetworkManager.Instance;
            if (net == null) return;

            net.OnConnectAccepted -= HandleClientConnectAccepted;
            net.OnConnectRejected -= HandleClientConnectRejected;
            net.OnDisconnected -= HandleNetworkDisconnected;
            net.OnPeerConnected -= HandleHostPeerConnected;
            net.OnPeerDisconnected -= HandleHostPeerDisconnected;
            net.OnClientInputState -= HandleHostClientInput;
            net.OnClientFireEvent -= HandleHostClientFire;
            net.OnClientPickupRequest -= HandleHostClientPickup;
            net.OnWorldSnapshot -= HandleClientWorldSnapshot;
            net.OnDamageFeedback -= HandleNetworkDamageFeedback;
            net.OnKillEvent -= HandleNetworkKillEvent;
            net.OnWeaponPickupGranted -= HandleNetworkWeaponPickupGranted;
            net.OnMatchStateEvent -= HandleNetworkMatchState;
        }

        // --- Public Match Launch API (Called by UI) ---

        public void StartSoloMatch(int botCount, int targetKills)
        {
            CleanupMatchEntities();
            ArenaMapBuilder.BuildArena();
            TargetKills = Mathf.Clamp(targetKills, 5, 100);
            _configuredBotCount = Mathf.Clamp(botCount, 1, 7);

            UdpNetworkManager.Instance.StartSolo();
            SpawnLocalPlayer(1, GameSettings.PlayerName);
            SpawnBots(_configuredBotCount);

            EnterPlayingPhase();
        }

        public bool StartHostMatch(int port, int botCount, int targetKills, out string error)
        {
            CleanupMatchEntities();
            ArenaMapBuilder.BuildArena();
            TargetKills = Mathf.Clamp(targetKills, 5, 100);
            _configuredBotCount = Mathf.Clamp(botCount, 0, 6);
            _lastPortUsed = port;

            if (!UdpNetworkManager.Instance.StartHost(port, out error))
            {
                PositionCameraForMenu();
                return false;
            }

            SpawnLocalPlayer(1, GameSettings.PlayerName);
            if (_configuredBotCount > 0) SpawnBots(_configuredBotCount);

            EnterPlayingPhase();
            return true;
        }

        public bool StartClientConnect(string hostIp, int port, out string error, int localBindPort = 0)
        {
            CleanupMatchEntities();
            ArenaMapBuilder.BuildArena();
            Phase = MatchPhase.Connecting;
            _lastPortUsed = port;
            GameSettings.LastHostIp = hostIp;
            GameSettings.LastPort = port;
            GameSettings.SaveAndApply();

            if (!UdpNetworkManager.Instance.StartClient(hostIp, port, GameSettings.PlayerName, out error, localBindPort))
            {
                Phase = MatchPhase.Menu;
                PositionCameraForMenu();
                return false;
            }

            return true;
        }

        public void RestartOrRematch()
        {
            if (UdpNetworkManager.Instance.Role == NetworkRole.Solo)
            {
                StartSoloMatch(_configuredBotCount, TargetKills);
            }
            else if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                KillFeed.Clear();
                WinnerName = "";
                foreach (PlayerAvatar av in _avatars.Values)
                {
                    av.Kills = 0;
                    av.Deaths = 0;
                    RespawnAvatar(av);
                }
                LocalController?.ResetLoadout();
                Phase = MatchPhase.Playing;
                SetCursorLocked(true);
                UdpNetworkManager.Instance.BroadcastMatchState(false, 0, "");
            }
        }

        public void TogglePause()
        {
            if (Phase == MatchPhase.Playing)
            {
                Phase = MatchPhase.Paused;
                if (LocalController != null) LocalController.ControlsLocked = true;
                SetCursorLocked(false);
            }
            else if (Phase == MatchPhase.Paused)
            {
                Phase = MatchPhase.Playing;
                if (LocalController != null) LocalController.ControlsLocked = false;
                SetCursorLocked(true);
            }
        }

        public void LeaveMatchToMenu()
        {
            UdpNetworkManager.Instance.Shutdown();
            CleanupMatchEntities();
            ArenaMapBuilder.BuildArena();
            Phase = MatchPhase.Menu;
            SetCursorLocked(false);
            PositionCameraForMenu();
        }

        private void EnterPlayingPhase()
        {
            KillFeed.Clear();
            WinnerName = "";
            LastDeathBanner = "";
            LocalRespawnRemaining = 0f;
            Phase = MatchPhase.Playing;
            if (LocalController != null) LocalController.ControlsLocked = false;
            SetCursorLocked(true);
        }

        private void Update()
        {
            // Prune expired kill feed items
            for (int i = KillFeed.Count - 1; i >= 0; i--)
            {
                if (Time.time >= KillFeed[i].ExpireAt)
                    KillFeed.RemoveAt(i);
            }

            if (Phase == MatchPhase.Menu || Phase == MatchPhase.Connecting)
            {
                OrbitMenuCamera();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape) && (Phase == MatchPhase.Playing || Phase == MatchPhase.Paused))
            {
                TogglePause();
            }

            // Local death respawn countdown display
            if (LocalAvatar != null && LocalAvatar.IsDead)
            {
                LocalRespawnRemaining = Mathf.Max(0f, LocalRespawnRemaining - Time.deltaTime);
            }
            else
            {
                LocalRespawnRemaining = 0f;
            }

            // Host / Solo authoritative loop
            NetworkRole role = UdpNetworkManager.Instance.Role;
            if (role == NetworkRole.Host || role == NetworkRole.Solo)
            {
                // Record pose history at 30 Hz for lag compensation
                _poseRecordTimer += Time.deltaTime;
                if (_poseRecordTimer >= 1f / 30f)
                {
                    _poseRecordTimer = 0f;
                    foreach (PlayerAvatar av in _avatars.Values)
                    {
                        if (av != null && !av.IsDead) av.RecordPose(Time.time);
                    }
                }

                // Process respawns
                if (Phase != MatchPhase.MatchOver)
                {
                    foreach (PlayerAvatar av in _avatars.Values)
                    {
                        if (av != null && av.IsDead && Time.time >= av.RespawnAtTime)
                        {
                            RespawnAvatar(av);
                        }
                    }
                }

                // Host snapshot broadcast at 30 Hz
                if (role == NetworkRole.Host)
                {
                    _snapshotTimer += Time.deltaTime;
                    if (_snapshotTimer >= 1f / 30f)
                    {
                        _snapshotTimer = 0f;
                        SendHostSnapshot();
                    }
                }
            }
        }

        // --- Server-Authoritative Shot Evaluation (Strict 2x Headshot Damage!) ---

        public void ServerProcessShot(byte shooterId, WeaponId weapon, Vector3 origin, Vector3 baseDirection, bool isAds, double lagSeconds)
        {
            if (Phase == MatchPhase.MatchOver) return;
            if (!_avatars.TryGetValue(shooterId, out PlayerAvatar shooter) || shooter == null || shooter.IsDead)
                return;

            WeaponSpec spec = WeaponDatabase.Get(weapon);

            // Visuals & audio on host
            bool shooterIsLocal = LocalAvatar != null && LocalAvatar.PlayerId == shooterId;
            if (!shooterIsLocal)
            {
                ProceduralAudio.Instance?.PlayWeaponFire(weapon, shooter.transform.position, false);
            }

            // Rewind remote avatars briefly for lag compensation on client shots
            bool didRewind = lagSeconds > 0.005;
            if (didRewind)
            {
                float targetTime = Time.time - Mathf.Min((float)lagSeconds, 0.22f);
                foreach (PlayerAvatar av in _avatars.Values)
                {
                    if (av != null && av.PlayerId != shooterId && !av.IsDead)
                        av.RewindToTime(targetTime);
                }
                Physics.SyncTransforms();
            }

            var damagePerVictim = new Dictionary<byte, (int totalDmg, bool anyHeadshot, Vector3 hitPt)>();

            try
            {
                int pellets = spec.PelletsPerShot;
                for (int i = 0; i < pellets; i++)
                {
                    Vector3 dir = pellets == 1
                        ? baseDirection.normalized
                        : FirstPersonController.ApplySpread(baseDirection, spec.BaseSpread * (isAds ? spec.AdsSpreadMultiplier : 1f));

                    Vector3 tracerStart = (shooterIsLocal && LocalController != null)
                        ? LocalController.ViewmodelMuzzleWorldPos
                        : shooter.MuzzleWorldPos;
                    Vector3 tracerEnd = origin + dir * spec.MaxRange;

                    RaycastHit[] hits = Physics.RaycastAll(origin, dir, spec.MaxRange, ~0, QueryTriggerInteraction.Ignore);
                    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                    foreach (RaycastHit hit in hits)
                    {
                        Hitbox hb = hit.collider.GetComponent<Hitbox>();
                        if (hb != null)
                        {
                            if (hb.OwnerPlayerId == shooterId) continue; // Ignore self

                            // Headshot strictly deals 2x BaseDamage!
                            int dmg = WeaponDatabase.ComputeDamage(weapon, hb.IsHeadshot);
                            tracerEnd = hit.point;
                            FirstPersonController.SpawnImpactSparks(hit.point, hit.normal, hb.IsHeadshot, true);

                            if (damagePerVictim.TryGetValue(hb.OwnerPlayerId, out var prev))
                            {
                                damagePerVictim[hb.OwnerPlayerId] = (prev.totalDmg + dmg, prev.anyHeadshot || hb.IsHeadshot, hit.point);
                            }
                            else
                            {
                                damagePerVictim[hb.OwnerPlayerId] = (dmg, hb.IsHeadshot, hit.point);
                            }
                            break;
                        }
                        else
                        {
                            // Hit map geometry
                            tracerEnd = hit.point;
                            FirstPersonController.SpawnImpactSparks(hit.point, hit.normal, false, false);
                            break;
                        }
                    }

                    FirstPersonController.SpawnTracer(tracerStart, tracerEnd, spec.AccentColor);
                }
            }
            finally
            {
                if (didRewind)
                {
                    foreach (PlayerAvatar av in _avatars.Values)
                    {
                        if (av != null && av.PlayerId != shooterId && !av.IsDead)
                            av.RestorePose();
                    }
                    Physics.SyncTransforms();
                }
            }

            // Apply damage & broadcast feedback
            foreach (var kv in damagePerVictim)
            {
                byte victimId = kv.Key;
                if (!_avatars.TryGetValue(victimId, out PlayerAvatar victim) || victim == null || victim.IsDead)
                    continue;

                int dmg = kv.Value.totalDmg;
                bool isHead = kv.Value.anyHeadshot;
                Vector3 hitPt = kv.Value.hitPt;

                int newHpInt = Mathf.Max(0, victim.Health - dmg);
                byte newHp = (byte)newHpInt;
                victim.SetHealth(newHp);

                // Notify local UI if local player shot or got shot
                TriggerLocalDamageUiFeedback(shooterId, victimId, isHead, dmg, origin, newHp);

                if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
                {
                    UdpNetworkManager.Instance.BroadcastDamageFeedback(
                        shooterId, victimId, weapon, (ushort)dmg, isHead, origin, hitPt, newHp);
                }

                if (newHp == 0)
                {
                    ProcessKillAuthoritative(shooter, victim, weapon, isHead);
                }
            }
        }

        private void ProcessKillAuthoritative(PlayerAvatar killer, PlayerAvatar victim, WeaponId weapon, bool isHeadshot)
        {
            victim.SetDead(true);
            victim.Deaths++;
            victim.RespawnAtTime = Time.time + 3.0f;

            if (killer != victim)
                killer.Kills++;

            RecordKillFeed(killer.PlayerName, victim.PlayerName, weapon, isHeadshot);

            if (LocalAvatar != null)
            {
                if (killer.PlayerId == LocalAvatar.PlayerId)
                    ProceduralAudio.Instance?.PlayKill();

                if (victim.PlayerId == LocalAvatar.PlayerId)
                {
                    ProceduralAudio.Instance?.PlayDeath();
                    LocalRespawnRemaining = 3.0f;
                    LastDeathBanner = isHeadshot
                        ? $"ELIMINATED BY {killer.PlayerName.ToUpperInvariant()} (HEADSHOT x2!)"
                        : $"ELIMINATED BY {killer.PlayerName.ToUpperInvariant()}";
                }
            }

            if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                UdpNetworkManager.Instance.BroadcastKillEvent(
                    killer.PlayerId, killer.PlayerName,
                    victim.PlayerId, victim.PlayerName,
                    weapon, isHeadshot, killer.Kills, victim.Deaths);
            }

            if (killer.Kills >= TargetKills)
            {
                Phase = MatchPhase.MatchOver;
                WinnerName = killer.PlayerName;
                if (LocalController != null) LocalController.ControlsLocked = true;
                SetCursorLocked(false);

                if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
                {
                    UdpNetworkManager.Instance.BroadcastMatchState(true, killer.PlayerId, killer.PlayerName);
                }
            }
        }

        public void ServerGrantSpawnerPickup(byte playerId, byte spawnerId)
        {
            WeaponSpawner spawner = WeaponSpawner.AllSpawners.Find(s => s.SpawnerId == spawnerId);
            if (spawner == null || !spawner.IsAvailable) return;
            if (!_avatars.TryGetValue(playerId, out PlayerAvatar av) || av == null || av.IsDead) return;

            spawner.Consume();
            av.SetEquippedWeapon(spawner.Weapon);

            if (LocalAvatar != null && LocalAvatar.PlayerId == playerId && LocalController != null)
            {
                LocalController.GrantPickedUpWeapon(spawner.Weapon);
                ProceduralAudio.Instance?.PlayPickup();
            }

            if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                UdpNetworkManager.Instance.BroadcastWeaponPickupGranted(playerId, spawnerId, spawner.Weapon);
            }
        }

        // --- Network Event Handlers ---

        private void HandleHostPeerConnected(RemotePeerInfo peer)
        {
            PlayerAvatar av = SpawnRemoteAvatar(peer.PlayerId, peer.Name, false);
            RespawnAvatar(av);
        }

        private void HandleHostPeerDisconnected(byte playerId)
        {
            if (_avatars.TryGetValue(playerId, out PlayerAvatar av))
            {
                if (av != null) Destroy(av.gameObject);
                _avatars.Remove(playerId);
            }
        }

        private void HandleHostClientInput(byte playerId, Vector3 pos, float yaw, float pitch, WeaponId weapon, bool crouching)
        {
            if (_avatars.TryGetValue(playerId, out PlayerAvatar av) && av != null && !av.IsDead)
            {
                av.SetPoseImmediate(pos, yaw, pitch, crouching);
                av.SetEquippedWeapon(weapon);
            }
        }

        private void HandleHostClientFire(byte playerId, WeaponId weapon, Vector3 origin, Vector3 dir, bool isAds)
        {
            double lag = 0.05;
            if (UdpNetworkManager.Instance.Peers.TryGetValue(playerId, out RemotePeerInfo info))
            {
                lag = info.PingMs * 0.0005;
            }
            ServerProcessShot(playerId, weapon, origin, dir, isAds, lag);
        }

        private void HandleHostClientPickup(byte playerId, byte spawnerId)
        {
            ServerGrantSpawnerPickup(playerId, spawnerId);
        }

        private void HandleClientConnectAccepted(byte localId, ushort targetKills, byte hostId, string hostName)
        {
            TargetKills = targetKills;
            SpawnLocalPlayer(localId, GameSettings.PlayerName);
            SpawnRemoteAvatar(hostId, hostName, false);
            EnterPlayingPhase();
        }

        private void HandleClientConnectRejected(string reason)
        {
            CleanupMatchEntities();
            Phase = MatchPhase.Menu;
            SetCursorLocked(false);
            PositionCameraForMenu();
            UIManager.Instance?.ShowConnectionStatus("Rejected: " + reason, true);
        }

        private void HandleNetworkDisconnected(string reason)
        {
            CleanupMatchEntities();
            Phase = MatchPhase.Menu;
            SetCursorLocked(false);
            PositionCameraForMenu();
            UIManager.Instance?.ShowConnectionStatus(reason, true);
        }

        private void HandleClientWorldSnapshot(uint tick, ushort targetKills, List<PlayerNetState> players, List<SpawnerNetState> spawners)
        {
            TargetKills = targetKills;

            var activeIds = new HashSet<byte>();
            foreach (PlayerNetState st in players)
            {
                activeIds.Add(st.PlayerId);
                if (LocalAvatar != null && st.PlayerId == LocalAvatar.PlayerId)
                {
                    bool wasDead = LocalAvatar.IsDead;
                    LocalAvatar.Kills = st.Kills;
                    LocalAvatar.Deaths = st.Deaths;
                    LocalAvatar.SetHealth(st.Health);

                    // Detect server respawn of local player
                    if (wasDead && !st.IsDead)
                    {
                        LocalAvatar.SetDead(false);
                        LocalController?.ResetLoadout();
                        LocalController?.TeleportTo(st.Position, st.Yaw);
                        LocalRespawnRemaining = 0f;
                    }
                    else if (!wasDead && st.IsDead)
                    {
                        LocalAvatar.SetDead(true);
                    }
                    continue;
                }

                if (!_avatars.TryGetValue(st.PlayerId, out PlayerAvatar av) || av == null)
                {
                    av = SpawnRemoteAvatar(st.PlayerId, st.Name, st.IsBot);
                }
                av.ApplyRemoteSnapshot(st);
            }

            // Remove players no longer in snapshot
            var toRemove = new List<byte>();
            foreach (byte id in _avatars.Keys)
            {
                if (!activeIds.Contains(id)) toRemove.Add(id);
            }
            foreach (byte id in toRemove)
            {
                if (_avatars[id] != null) Destroy(_avatars[id].gameObject);
                _avatars.Remove(id);
            }

            // Sync map spawners
            foreach (SpawnerNetState sn in spawners)
            {
                WeaponSpawner sp = WeaponSpawner.AllSpawners.Find(x => x.SpawnerId == sn.SpawnerId);
                if (sp != null) sp.ApplyNetworkState(sn.IsAvailable, sn.RespawnRemaining);
            }
        }

        private void HandleNetworkDamageFeedback(byte shooterId, byte victimId, WeaponId weapon, ushort dmg, bool isHeadshot, Vector3 origin, Vector3 hitPt, byte newHp)
        {
            if (LocalAvatar != null && shooterId != LocalAvatar.PlayerId)
            {
                if (_avatars.TryGetValue(shooterId, out PlayerAvatar shooter) && shooter != null)
                {
                    ProceduralAudio.Instance?.PlayWeaponFire(weapon, shooter.transform.position, false);
                    FirstPersonController.SpawnTracer(shooter.MuzzleWorldPos, hitPt, WeaponDatabase.Get(weapon).AccentColor);
                    FirstPersonController.SpawnImpactSparks(hitPt, Vector3.up, isHeadshot, true);
                }
            }
            TriggerLocalDamageUiFeedback(shooterId, victimId, isHeadshot, dmg, origin, newHp);
        }

        private void HandleNetworkKillEvent(byte killerId, string killerName, byte victimId, string victimName, WeaponId weapon, bool isHeadshot, ushort kKills, ushort vDeaths)
        {
            RecordKillFeed(killerName, victimName, weapon, isHeadshot);
            if (_avatars.TryGetValue(killerId, out PlayerAvatar k) && k != null) k.Kills = kKills;
            if (_avatars.TryGetValue(victimId, out PlayerAvatar v) && v != null) v.Deaths = vDeaths;

            if (LocalAvatar != null)
            {
                if (killerId == LocalAvatar.PlayerId) ProceduralAudio.Instance?.PlayKill();
                if (victimId == LocalAvatar.PlayerId)
                {
                    ProceduralAudio.Instance?.PlayDeath();
                    LocalRespawnRemaining = 3.0f;
                    LastDeathBanner = isHeadshot
                        ? $"ELIMINATED BY {killerName.ToUpperInvariant()} (HEADSHOT x2!)"
                        : $"ELIMINATED BY {killerName.ToUpperInvariant()}";
                }
            }
        }

        private void HandleNetworkWeaponPickupGranted(byte playerId, byte spawnerId, WeaponId weapon)
        {
            WeaponSpawner sp = WeaponSpawner.AllSpawners.Find(x => x.SpawnerId == spawnerId);
            if (sp != null) sp.Consume();

            if (LocalAvatar != null && playerId == LocalAvatar.PlayerId && LocalController != null)
            {
                LocalController.GrantPickedUpWeapon(weapon);
                ProceduralAudio.Instance?.PlayPickup();
            }
            else if (_avatars.TryGetValue(playerId, out PlayerAvatar av) && av != null)
            {
                av.SetEquippedWeapon(weapon);
            }
        }

        private void HandleNetworkMatchState(bool over, byte winnerId, string winnerName)
        {
            if (over)
            {
                Phase = MatchPhase.MatchOver;
                WinnerName = winnerName;
                if (LocalController != null) LocalController.ControlsLocked = true;
                SetCursorLocked(false);
            }
            else
            {
                KillFeed.Clear();
                WinnerName = "";
                LocalController?.ResetLoadout();
                Phase = MatchPhase.Playing;
                if (LocalController != null) LocalController.ControlsLocked = false;
                SetCursorLocked(true);
            }
        }

        private void TriggerLocalDamageUiFeedback(byte shooterId, byte victimId, bool isHeadshot, int dmg, Vector3 shotOrigin, byte victimNewHp)
        {
            if (LocalAvatar == null) return;

            if (shooterId == LocalAvatar.PlayerId)
            {
                ProceduralAudio.Instance?.PlayHitmarker(isHeadshot);
                UIManager.Instance?.TriggerHitmarker(isHeadshot, dmg);
            }

            if (victimId == LocalAvatar.PlayerId)
            {
                ProceduralAudio.Instance?.PlayDamageTaken(isHeadshot);
                LocalController?.TriggerDamageCameraPunch();
                UIManager.Instance?.TriggerDamageFlash(shotOrigin, dmg, isHeadshot);
            }
        }

        private void RecordKillFeed(string killer, string victim, WeaponId weapon, bool isHeadshot)
        {
            KillFeed.Insert(0, new KillFeedItem
            {
                KillerName = killer,
                VictimName = victim,
                WeaponTag = WeaponDatabase.Get(weapon).ShortTag,
                IsHeadshot = isHeadshot,
                ExpireAt = Time.time + 6.0f
            });
            if (KillFeed.Count > 5)
                KillFeed.RemoveAt(KillFeed.Count - 1);
        }

        private void SendHostSnapshot()
        {
            _snapshotPlayersBuffer.Clear();
            foreach (PlayerAvatar av in _avatars.Values)
            {
                if (av == null) continue;
                ushort ping = 0;
                if (UdpNetworkManager.Instance.Peers.TryGetValue(av.PlayerId, out RemotePeerInfo peer))
                    ping = peer.PingMs;

                float pitch = 0f;
                Transform head = av.transform.Find("BodyRoot/HeadPivot");
                if (head != null)
                {
                    pitch = head.localEulerAngles.x;
                    if (pitch > 180f) pitch -= 360f;
                }

                _snapshotPlayersBuffer.Add(new PlayerNetState
                {
                    PlayerId = av.PlayerId,
                    Name = av.PlayerName,
                    Position = av.transform.position,
                    Yaw = av.transform.eulerAngles.y,
                    Pitch = pitch,
                    Health = av.Health,
                    Kills = av.Kills,
                    Deaths = av.Deaths,
                    Weapon = av.CurrentWeapon,
                    IsDead = av.IsDead,
                    IsCrouching = av.IsCrouching,
                    IsBot = av.IsBot,
                    PingMs = ping
                });
            }

            _snapshotSpawnersBuffer.Clear();
            foreach (WeaponSpawner ws in WeaponSpawner.AllSpawners)
            {
                _snapshotSpawnersBuffer.Add(new SpawnerNetState
                {
                    SpawnerId = ws.SpawnerId,
                    IsAvailable = ws.IsAvailable,
                    RespawnRemaining = ws.RespawnRemaining
                });
            }

            UdpNetworkManager.Instance.BroadcastWorldSnapshot(++_serverTick, (ushort)TargetKills, _snapshotPlayersBuffer, _snapshotSpawnersBuffer);
        }

        // --- Entity Spawning & Cleanup ---

        private void SpawnLocalPlayer(byte playerId, string playerName)
        {
            var go = new GameObject("LocalPlayer");
            PlayerAvatar av = go.AddComponent<PlayerAvatar>();
            av.Initialize(playerId, playerName, true, false, SuitPalette[playerId % SuitPalette.Length]);
            _avatars[playerId] = av;
            LocalAvatar = av;

            FirstPersonController fpc = go.AddComponent<FirstPersonController>();
            fpc.Initialize(av, _mainCam);
            LocalController = fpc;

            RespawnAvatar(av);
        }

        private PlayerAvatar SpawnRemoteAvatar(byte playerId, string playerName, bool isBot)
        {
            var go = new GameObject($"RemotePlayer_{playerId}");
            PlayerAvatar av = go.AddComponent<PlayerAvatar>();
            av.Initialize(playerId, playerName, false, isBot, SuitPalette[playerId % SuitPalette.Length]);
            _avatars[playerId] = av;
            return av;
        }

        private void SpawnBots(int count)
        {
            for (int i = 0; i < count; i++)
            {
                byte botId = (byte)(200 + i);
                string botName = BotNames[i % BotNames.Length] + " [BOT]";
                PlayerAvatar av = SpawnRemoteAvatar(botId, botName, true);
                BotController bot = av.gameObject.AddComponent<BotController>();
                bot.Initialize(av);
                _bots[botId] = bot;
                RespawnAvatar(av);
            }
        }

        private void RespawnAvatar(PlayerAvatar av)
        {
            if (av == null) return;
            SpawnPointData sp = ChooseSafeSpawnPoint(av.PlayerId);
            av.SetHealth(100);
            av.SetDead(false);
            av.SetEquippedWeapon(WeaponId.Pistol);

            if (LocalAvatar != null && av.PlayerId == LocalAvatar.PlayerId && LocalController != null)
            {
                LocalController.ResetLoadout();
                LocalController.TeleportTo(sp.Position, sp.Yaw);
            }
            else if (_bots.TryGetValue(av.PlayerId, out BotController bot) && bot != null)
            {
                bot.TeleportTo(sp.Position, sp.Yaw);
            }
            else
            {
                av.SetPoseImmediate(sp.Position, sp.Yaw, 0f, false);
            }
        }

        private SpawnPointData ChooseSafeSpawnPoint(byte forPlayerId)
        {
            if (ArenaMapBuilder.SpawnPoints.Count == 0)
                return new SpawnPointData { Position = Vector3.up * 0.5f, Yaw = 0f };

            SpawnPointData best = ArenaMapBuilder.SpawnPoints[UnityEngine.Random.Range(0, ArenaMapBuilder.SpawnPoints.Count)];
            float bestMinDist = -1f;

            foreach (SpawnPointData candidate in ArenaMapBuilder.SpawnPoints)
            {
                float nearestEnemy = 999f;
                foreach (PlayerAvatar other in _avatars.Values)
                {
                    if (other == null || other.PlayerId == forPlayerId || other.IsDead) continue;
                    float d = Vector3.Distance(candidate.Position, other.transform.position);
                    if (d < nearestEnemy) nearestEnemy = d;
                }
                if (nearestEnemy > bestMinDist)
                {
                    bestMinDist = nearestEnemy;
                    best = candidate;
                }
            }

            return best;
        }

        private void CleanupMatchEntities()
        {
            if (_mainCam != null)
            {
                _mainCam.transform.SetParent(null, false);
            }
            foreach (PlayerAvatar av in _avatars.Values)
            {
                if (av != null) Destroy(av.gameObject);
            }
            _avatars.Clear();
            _bots.Clear();
            LocalAvatar = null;
            LocalController = null;
            KillFeed.Clear();
        }

        private void PositionCameraForMenu()
        {
            if (_menuOrbitCam == null) return;
            _menuOrbitCam.fieldOfView = 62f;
            _menuOrbitCam.transform.position = new Vector3(26f, 16f, -28f);
            _menuOrbitCam.transform.LookAt(new Vector3(0f, 2f, 0f));
        }

        private void OrbitMenuCamera()
        {
            if (_menuOrbitCam == null) return;
            float angle = Time.time * 0.12f;
            _menuOrbitCam.transform.position = new Vector3(Mathf.Cos(angle) * 32f, 17f, Mathf.Sin(angle) * 32f);
            _menuOrbitCam.transform.LookAt(new Vector3(0f, 2.5f, 0f));
        }

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
