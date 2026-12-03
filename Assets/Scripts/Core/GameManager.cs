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
    /// Central coordinator for Solo, UDP Host, and UDP Client matches across all 4 modes:
    /// Deathmatch, Gun Game (10 guns), Team Deathmatch (Blue vs Red), and Matrix Laptop Capture (3 captures to win).
    /// Handles server-authoritative lag-compensated hitboxes (2x Headshot), Katana 3-hit melee,
    /// 5s dropped weapon pickups, team switching, and coin rewards (+50$).
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public const int MaxPerTeam = 6;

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
        public MatchMode Mode { get; private set; } = MatchMode.Deathmatch;
        public ArenaMapId CurrentMap { get; private set; } = ArenaMapId.SakuraRiverfront;
        public MatchTimeOfDay CurrentTimeOfDay { get; private set; } = MatchTimeOfDay.Sunset;
        public bool IsTeamMode => Mode == MatchMode.TeamDeathmatch || Mode == MatchMode.LaptopCapture;
        public int TargetKills { get; private set; } = 15;
        public ushort BlueScore { get; private set; }
        public ushort RedScore { get; private set; }
        public bool IsMatchOver => Phase == MatchPhase.MatchOver;
        public string WinnerName { get; private set; } = "";
        public int LastWinCoinsAwarded { get; private set; }
        public string LastDeathBanner { get; private set; } = "";
        public string EventBannerText { get; private set; } = "";
        public float EventBannerTimer { get; private set; }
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
        private uint _nextDropId = 1;
        private float _snapshotTimer;
        private float _poseRecordTimer;
        private int _configuredBotCount;
        private byte _configuredLocalTeam = 1;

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
            EconomyManager.EnsureLoaded();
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

            CurrentMap = (ArenaMapId)Mathf.Clamp(GameSettings.LastMapIndex, 0, 1);
            CurrentTimeOfDay = (MatchTimeOfDay)Mathf.Clamp(GameSettings.LastTimeOfDayIndex, 0, 2);
            ArenaMapBuilder.BuildArena(CurrentMap, CurrentTimeOfDay);
            LaptopObjective.EnsureInstance().MoveToSpot(0);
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
            net.OnClientDropPickupRequest += HandleHostClientDropPickup;
            net.OnClientTeamChangeRequest += HandleHostClientTeamChange;
            net.OnWorldSnapshot += HandleClientWorldSnapshot;
            net.OnDamageFeedback += HandleNetworkDamageFeedback;
            net.OnKillEvent += HandleNetworkKillEvent;
            net.OnWeaponPickupGranted += HandleNetworkWeaponPickupGranted;
            net.OnWeaponDropSpawn += HandleNetworkWeaponDropSpawn;
            net.OnWeaponDropPickupGranted += HandleNetworkWeaponDropPickupGranted;
            net.OnMatchStateEvent += HandleNetworkMatchState;
            net.OnWorldShotEffect += HandleNetworkWorldShotEffect;
            net.OnRocketExplosion += HandleNetworkRocketExplosion;
            net.OnPropDestroyed += HandleNetworkPropDestroyed;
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
            net.OnClientDropPickupRequest -= HandleHostClientDropPickup;
            net.OnClientTeamChangeRequest -= HandleHostClientTeamChange;
            net.OnWorldSnapshot -= HandleClientWorldSnapshot;
            net.OnDamageFeedback -= HandleNetworkDamageFeedback;
            net.OnKillEvent -= HandleNetworkKillEvent;
            net.OnWeaponPickupGranted -= HandleNetworkWeaponPickupGranted;
            net.OnWeaponDropSpawn -= HandleNetworkWeaponDropSpawn;
            net.OnWeaponDropPickupGranted -= HandleNetworkWeaponDropPickupGranted;
            net.OnMatchStateEvent -= HandleNetworkMatchState;
            net.OnWorldShotEffect -= HandleNetworkWorldShotEffect;
            net.OnRocketExplosion -= HandleNetworkRocketExplosion;
            net.OnPropDestroyed -= HandleNetworkPropDestroyed;
        }

        // --- Public Match Launch API ---

        public void PreviewMenuEnvironment(ArenaMapId mapId, MatchTimeOfDay timeOfDay)
        {
            if (Phase != MatchPhase.Menu) return;
            CurrentMap = mapId;
            CurrentTimeOfDay = timeOfDay;
            ArenaMapBuilder.BuildArena(CurrentMap, CurrentTimeOfDay);
            LaptopObjective.EnsureInstance().MoveToSpot(0);
        }

        public void StartSoloMatch(
            int botCount,
            int targetKills,
            MatchMode mode = MatchMode.Deathmatch,
            byte preferredTeam = 1,
            ArenaMapId? mapId = null,
            MatchTimeOfDay? timeOfDay = null)
        {
            CleanupMatchEntities();
            CurrentMap = mapId ?? CurrentMap;
            CurrentTimeOfDay = timeOfDay ?? CurrentTimeOfDay;
            ArenaMapBuilder.BuildArena(CurrentMap, CurrentTimeOfDay);
            LaptopObjective.EnsureInstance().MoveToSpot(0);

            Mode = mode;
            TargetKills = ResolveTargetKills(mode, targetKills);
            _configuredBotCount = Mathf.Clamp(botCount, 1, 9);
            _configuredLocalTeam = preferredTeam == 2 ? (byte)2 : (byte)1;
            BlueScore = 0;
            RedScore = 0;

            UdpNetworkManager.Instance.StartSolo();
            byte localTeam = IsTeamMode ? _configuredLocalTeam : (byte)0;
            SpawnLocalPlayer(1, GameSettings.PlayerName, localTeam);
            SpawnBots(_configuredBotCount);

            EnterPlayingPhase();
        }

        public bool StartHostMatch(int port, int botCount, int targetKills, out string error)
        {
            return StartHostMatch(port, botCount, targetKills, MatchMode.Deathmatch, 1, out error);
        }

        public bool StartHostMatch(
            int port,
            int botCount,
            int targetKills,
            MatchMode mode,
            byte preferredTeam,
            out string error,
            string relayServer = null,
            ArenaMapId? mapId = null,
            MatchTimeOfDay? timeOfDay = null)
        {
            CleanupMatchEntities();
            CurrentMap = mapId ?? CurrentMap;
            CurrentTimeOfDay = timeOfDay ?? CurrentTimeOfDay;
            ArenaMapBuilder.BuildArena(CurrentMap, CurrentTimeOfDay);
            LaptopObjective.EnsureInstance().MoveToSpot(0);

            Mode = mode;
            TargetKills = ResolveTargetKills(mode, targetKills);
            _configuredBotCount = Mathf.Clamp(botCount, 0, 8);
            _configuredLocalTeam = preferredTeam == 2 ? (byte)2 : (byte)1;
            BlueScore = 0;
            RedScore = 0;

            GameSettings.LastPort = port;
            GameSettings.LastRelayServer = relayServer ?? "";
            GameSettings.SaveAndApply();

            if (!UdpNetworkManager.Instance.StartHost(port, out error, relayServer))
            {
                PositionCameraForMenu();
                return false;
            }

            byte localTeam = IsTeamMode ? _configuredLocalTeam : (byte)0;
            SpawnLocalPlayer(1, GameSettings.PlayerName, localTeam);
            if (_configuredBotCount > 0) SpawnBots(_configuredBotCount);

            EnterPlayingPhase();
            return true;
        }

        public bool StartClientConnect(
            string hostIp,
            int port,
            byte preferredTeam,
            out string error,
            int localBindPort = 0,
            TransportMode transport = TransportMode.AutoUdp,
            string roomCode = null)
        {
            CleanupMatchEntities();
            ArenaMapBuilder.BuildArena();
            LaptopObjective.EnsureInstance().MoveToSpot(0);
            Phase = MatchPhase.Connecting;
            _configuredLocalTeam = preferredTeam == 2 ? (byte)2 : (byte)1;
            BlueScore = 0;
            RedScore = 0;

            GameSettings.PreferredTransport = (int)transport;
            if (transport == TransportMode.RelayRoom)
            {
                GameSettings.LastRelayServer = hostIp;
                GameSettings.LastRoomCode = roomCode ?? "";
            }
            else
            {
                GameSettings.LastHostIp = hostIp;
                GameSettings.LastPort = port;
            }
            GameSettings.SaveAndApply();

            if (!UdpNetworkManager.Instance.StartClient(hostIp, port, GameSettings.PlayerName, out error, localBindPort, _configuredLocalTeam, transport, roomCode))
            {
                Phase = MatchPhase.Menu;
                PositionCameraForMenu();
                return false;
            }

            return true;
        }

        public void CancelConnecting()
        {
            if (Phase != MatchPhase.Connecting) return;
            UdpNetworkManager.Instance?.CancelConnecting(true);
            Phase = MatchPhase.Menu;
            SetCursorLocked(false);
            PositionCameraForMenu();
        }

        private static int ResolveTargetKills(MatchMode mode, int requested)
        {
            if (mode == MatchMode.GunGame) return WeaponDatabase.GunGameOrder.Length;
            if (mode == MatchMode.LaptopCapture) return 3;
            return Mathf.Clamp(requested, 5, 100);
        }

        public void RestartOrRematch()
        {
            if (UdpNetworkManager.Instance.Role == NetworkRole.Solo)
            {
                StartSoloMatch(_configuredBotCount, TargetKills, Mode, _configuredLocalTeam);
            }
            else if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                KillFeed.Clear();
                WinnerName = "";
                LastWinCoinsAwarded = 0;
                BlueScore = 0;
                RedScore = 0;
                ClearAllDrops();
                LaptopObjective.EnsureInstance().MoveToSpot(0);

                foreach (PlayerAvatar av in _avatars.Values)
                {
                    av.Kills = 0;
                    av.Deaths = 0;
                    RespawnAvatar(av);
                }
                Phase = MatchPhase.Playing;
                if (LocalController != null) LocalController.ControlsLocked = false;
                SetCursorLocked(true);
                UdpNetworkManager.Instance.BroadcastMatchState(false, 0, "");
            }
        }

        public int CountTeamMembers(byte team)
        {
            int count = 0;
            foreach (PlayerAvatar av in _avatars.Values)
            {
                if (av != null && av.Team == team) count++;
            }
            return count;
        }

        public bool CanSwitchLocalTeam(out byte otherTeam)
        {
            otherTeam = 0;
            if (!IsTeamMode || LocalAvatar == null || Phase != MatchPhase.Paused) return false;
            otherTeam = LocalAvatar.Team == 1 ? (byte)2 : (byte)1;
            return CountTeamMembers(otherTeam) < MaxPerTeam;
        }

        public void TrySwitchLocalTeam()
        {
            if (!CanSwitchLocalTeam(out byte otherTeam)) return;
            if (UdpNetworkManager.Instance.Role == NetworkRole.Client)
            {
                UdpNetworkManager.Instance.SendClientTeamChangeRequest(otherTeam);
            }
            else
            {
                ServerHandleTeamChange(LocalAvatar.PlayerId, otherTeam);
            }
        }

        private void ServerHandleTeamChange(byte playerId, byte desiredTeam)
        {
            if (!IsTeamMode || (desiredTeam != 1 && desiredTeam != 2)) return;
            if (!_avatars.TryGetValue(playerId, out PlayerAvatar av) || av == null) return;
            if (av.Team == desiredTeam) return;
            if (CountTeamMembers(desiredTeam) >= MaxPerTeam) return;

            av.SetTeam(desiredTeam);
            RespawnAvatar(av);
            ShowEventBanner($"{av.PlayerName} joined {(desiredTeam == 1 ? "BLUE" : "RED")} TEAM");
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
            LaptopObjective.EnsureInstance().MoveToSpot(0);
            Phase = MatchPhase.Menu;
            SetCursorLocked(false);
            PositionCameraForMenu();
        }

        private void EnterPlayingPhase()
        {
            KillFeed.Clear();
            WinnerName = "";
            LastWinCoinsAwarded = 0;
            LastDeathBanner = "";
            EventBannerText = "";
            EventBannerTimer = 0f;
            LocalRespawnRemaining = 0f;
            Phase = MatchPhase.Playing;
            if (LocalController != null) LocalController.ControlsLocked = false;
            SetCursorLocked(true);
        }

        private void ShowEventBanner(string text, float duration = 3.2f)
        {
            EventBannerText = text;
            EventBannerTimer = duration;
        }

        private void Update()
        {
            GameSettings.SetMenuPowerSaveMode(Phase != MatchPhase.Playing);

            for (int i = KillFeed.Count - 1; i >= 0; i--)
            {
                if (Time.time >= KillFeed[i].ExpireAt)
                    KillFeed.RemoveAt(i);
            }

            if (EventBannerTimer > 0f)
            {
                EventBannerTimer -= Time.deltaTime;
                if (EventBannerTimer <= 0f) EventBannerText = "";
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

            if (LocalAvatar != null && LocalAvatar.IsDead)
            {
                LocalRespawnRemaining = Mathf.Max(0f, LocalRespawnRemaining - Time.deltaTime);
            }
            else
            {
                LocalRespawnRemaining = 0f;
            }

            NetworkRole role = UdpNetworkManager.Instance.Role;
            if (role == NetworkRole.Host || role == NetworkRole.Solo)
            {
                _poseRecordTimer += Time.deltaTime;
                if (_poseRecordTimer >= 1f / 30f)
                {
                    _poseRecordTimer = 0f;
                    foreach (PlayerAvatar av in _avatars.Values)
                    {
                        if (av != null && !av.IsDead) av.RecordPose(Time.time);
                    }
                }

                if (Phase != MatchPhase.MatchOver)
                {
                    foreach (PlayerAvatar av in _avatars.Values)
                    {
                        if (av == null) continue;
                        if (av.IsDead && Time.time >= av.RespawnAtTime)
                        {
                            RespawnAvatar(av);
                        }
                        else if (!av.IsDead && Phase == MatchPhase.Playing)
                        {
                            av.TickHealthRegeneration(Time.deltaTime);
                        }
                    }
                }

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

        // --- Server-Authoritative Shot & Katana Melee Evaluation ---

        public void ServerProcessShot(byte shooterId, WeaponId weapon, Vector3 origin, Vector3 baseDirection, bool isAds, double lagSeconds)
        {
            if (Phase == MatchPhase.MatchOver) return;
            if (!_avatars.TryGetValue(shooterId, out PlayerAvatar shooter) || shooter == null || shooter.IsDead)
                return;

            WeaponSpec spec = WeaponDatabase.Get(weapon);

            bool shooterIsLocal = LocalAvatar != null && LocalAvatar.PlayerId == shooterId;
            if (!shooterIsLocal)
            {
                ProceduralAudio.Instance?.PlayWeaponFire(weapon, shooter.transform.position, false);
            }

            Vector3 muzzleStart = (shooterIsLocal && LocalController != null && !LocalController.IsThirdPerson)
                ? LocalController.ViewmodelMuzzleWorldPos
                : shooter.MuzzleWorldPos;

            if (spec.IsProjectile)
            {
                Vector3 flyDir = baseDirection.sqrMagnitude > 0.0001f ? baseDirection.normalized : shooter.transform.forward;
                RocketProjectile.Spawn(shooterId, muzzleStart, flyDir, authoritative: true, ServerDetonateRocket);
                if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
                {
                    UdpNetworkManager.Instance.BroadcastWorldShotEffect(shooterId, weapon, muzzleStart, flyDir, muzzleStart, false);
                }
                return;
            }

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
            Vector3 firstTracerEnd = origin + baseDirection.normalized * spec.MaxRange;

            try
            {
                int pellets = spec.PelletsPerShot;
                for (int i = 0; i < pellets; i++)
                {
                    Vector3 dir = pellets == 1
                        ? baseDirection.normalized
                        : FirstPersonController.ApplySpread(baseDirection, spec.BaseSpread * (isAds ? spec.AdsSpreadMultiplier : 1f));

                    Vector3 tracerEnd = origin + dir * spec.MaxRange;

                    if (spec.IsMelee)
                    {
                        EvaluateKatanaMelee(shooterId, shooter, origin, dir, spec, damagePerVictim);
                    }
                    else
                    {
                        RaycastHit[] hits = Physics.RaycastAll(origin, dir, spec.MaxRange, ~0, QueryTriggerInteraction.Ignore);
                        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                        foreach (RaycastHit hit in hits)
                        {
                            if (hit.collider.transform.IsChildOf(shooter.transform)) continue;

                            Hitbox hb = hit.collider.GetComponent<Hitbox>();
                            if (hb != null)
                            {
                                if (hb.OwnerPlayerId == shooterId) continue;

                                // No friendly fire in team modes
                                if (IsTeamMode && _avatars.TryGetValue(hb.OwnerPlayerId, out PlayerAvatar targetAv) &&
                                    targetAv != null && shooter.Team != 0 && shooter.Team == targetAv.Team)
                                {
                                    continue;
                                }

                                int dmg = WeaponDatabase.ComputeDamage(weapon, hb.IsHeadshot, hit.distance);
                                tracerEnd = hit.point == Vector3.zero ? origin + dir * hit.distance : hit.point;
                                FirstPersonController.SpawnImpactSparks(tracerEnd, hit.normal, hb.IsHeadshot, true);

                                if (damagePerVictim.TryGetValue(hb.OwnerPlayerId, out var prev))
                                {
                                    damagePerVictim[hb.OwnerPlayerId] = (prev.totalDmg + dmg, prev.anyHeadshot || hb.IsHeadshot, tracerEnd);
                                }
                                else
                                {
                                    damagePerVictim[hb.OwnerPlayerId] = (dmg, hb.IsHeadshot, tracerEnd);
                                }
                                break;
                            }
                            else
                            {
                                if (hit.collider is CharacterController || hit.collider.GetComponentInParent<PlayerAvatar>() != null)
                                    continue;

                                DestructibleProp dp = hit.collider.GetComponentInParent<DestructibleProp>();
                                if (dp != null)
                                {
                                    dp.Shatter(UdpNetworkManager.Instance.Role == NetworkRole.Host);
                                    continue;
                                }

                                tracerEnd = hit.point;
                                FirstPersonController.SpawnImpactSparks(hit.point, hit.normal, false, false);
                                break;
                            }
                        }

                        if (i == 0) firstTracerEnd = tracerEnd;
                        FirstPersonController.SpawnTracer(muzzleStart, tracerEnd, spec.AccentColor);
                    }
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

            if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                UdpNetworkManager.Instance.BroadcastWorldShotEffect(
                    shooterId, weapon, muzzleStart, baseDirection.normalized, firstTracerEnd, !spec.IsMelee);
            }

            foreach (var kv in damagePerVictim)
            {
                byte victimId = kv.Key;
                if (!_avatars.TryGetValue(victimId, out PlayerAvatar victim) || victim == null || victim.IsDead)
                    continue;

                int dmg = kv.Value.totalDmg;
                bool isHead = kv.Value.anyHeadshot;
                Vector3 hitPt = kv.Value.hitPt;

                byte newHp = (byte)Mathf.Max(0, victim.Health - dmg);
                victim.SetHealth(newHp);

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

        private void ServerDetonateRocket(byte shooterId, Vector3 impactPos, Vector3 normal)
        {
            if (Phase == MatchPhase.MatchOver) return;

            if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                UdpNetworkManager.Instance.BroadcastRocketExplosion(shooterId, impactPos, normal);
            }

            _avatars.TryGetValue(shooterId, out PlayerAvatar shooter);
            WeaponSpec rpgSpec = WeaponDatabase.Get(WeaponId.RPG);
            float radius = rpgSpec.ExplosionRadius > 0.1f ? rpgSpec.ExplosionRadius : 8.2f;
            Vector3 blastCheckOrigin = impactPos + normal.normalized * 0.25f;

            DestructibleProp.BreakInRadius(impactPos, radius, UdpNetworkManager.Instance.Role == NetworkRole.Host);

            var victims = new List<PlayerAvatar>(_avatars.Values);
            foreach (PlayerAvatar victim in victims)
            {
                if (victim == null || victim.IsDead) continue;

                bool isSelf = victim.PlayerId == shooterId;
                if (!isSelf && IsTeamMode && shooter != null && shooter.Team != 0 && shooter.Team == victim.Team)
                    continue;

                Vector3 chestPos = victim.transform.position + Vector3.up * 1.05f;
                float dist = Vector3.Distance(impactPos, chestPos);
                if (dist > radius) continue;

                // Check line-of-sight so solid concrete walls shield targets
                Vector3 toVictim = chestPos - blastCheckOrigin;
                float checkLen = toVictim.magnitude;
                bool blockedByWall = false;
                if (checkLen > 0.25f)
                {
                    RaycastHit[] wallHits = Physics.RaycastAll(blastCheckOrigin, toVictim / checkLen, checkLen - 0.1f, ~0, QueryTriggerInteraction.Ignore);
                    foreach (RaycastHit wh in wallHits)
                    {
                        if (wh.collider is CharacterController || wh.collider.GetComponentInParent<PlayerAvatar>() != null)
                            continue;
                        if (wh.collider.GetComponent<WeaponSpawner>() != null || wh.collider.GetComponent<DroppedWeaponPickup>() != null)
                            continue;
                        blockedByWall = true;
                        break;
                    }
                }
                if (blockedByWall) continue;

                int dmg = dist <= 2.2f
                    ? rpgSpec.BaseDamage
                    : Mathf.RoundToInt(Mathf.Lerp(120f, 35f, (dist - 2.2f) / Mathf.Max(0.1f, radius - 2.2f)));

                if (isSelf)
                {
                    if (dist > 4.0f) continue;
                    dmg = Mathf.RoundToInt(dmg * 0.45f);
                }

                if (dmg <= 0) continue;

                byte newHp = (byte)Mathf.Max(0, victim.Health - dmg);
                victim.SetHealth(newHp);

                TriggerLocalDamageUiFeedback(shooterId, victim.PlayerId, false, dmg, impactPos, newHp);
                if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
                {
                    UdpNetworkManager.Instance.BroadcastDamageFeedback(
                        shooterId, victim.PlayerId, WeaponId.RPG, (ushort)dmg, false, impactPos, chestPos, newHp);
                }

                if (newHp == 0 && shooter != null)
                {
                    ProcessKillAuthoritative(shooter, victim, WeaponId.RPG, false);
                }
            }
        }

        private void EvaluateKatanaMelee(
            byte shooterId,
            PlayerAvatar shooter,
            Vector3 origin,
            Vector3 dir,
            WeaponSpec spec,
            Dictionary<byte, (int totalDmg, bool anyHeadshot, Vector3 hitPt)> damagePerVictim)
        {
            // 1. Try precise center raycast first (gives accurate headshot if aiming cleanly at helmet)
            RaycastHit[] rayHits = Physics.RaycastAll(origin, dir, spec.MaxRange, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(rayHits, (a, b) => a.distance.CompareTo(b.distance));
            foreach (RaycastHit hit in rayHits)
            {
                if (hit.collider.transform.IsChildOf(shooter.transform)) continue;
                Hitbox hb = hit.collider.GetComponent<Hitbox>();
                if (hb == null)
                {
                    if (hit.collider is CharacterController || hit.collider.GetComponentInParent<PlayerAvatar>() != null)
                        continue;

                    DestructibleProp dp = hit.collider.GetComponentInParent<DestructibleProp>();
                    if (dp != null)
                    {
                        dp.Shatter(UdpNetworkManager.Instance.Role == NetworkRole.Host);
                        continue;
                    }

                    FirstPersonController.SpawnImpactSparks(hit.point, hit.normal, false, false);
                    break;
                }

                if (hb.OwnerPlayerId == shooterId) continue;
                if (IsTeamMode && _avatars.TryGetValue(hb.OwnerPlayerId, out PlayerAvatar tAv) &&
                    tAv != null && shooter.Team != 0 && shooter.Team == tAv.Team)
                    continue;

                int dmg = WeaponDatabase.ComputeDamage(WeaponId.Katana, hb.IsHeadshot, hit.distance);
                FirstPersonController.SpawnImpactSparks(hit.point, hit.normal, hb.IsHeadshot, true);
                damagePerVictim[hb.OwnerPlayerId] = (dmg, hb.IsHeadshot, hit.point);
                return;
            }

            // 2. Generous close-range katana slash arc fallback (OverlapSphere)
            Collider[] nearby = Physics.OverlapSphere(origin + dir * (spec.MaxRange * 0.45f), spec.MaxRange * 0.65f, ~0, QueryTriggerInteraction.Ignore);
            Hitbox bestHb = null;
            float bestDist = spec.MaxRange + 0.1f;
            Vector3 bestPt = origin + dir;

            foreach (Collider col in nearby)
            {
                if (col == null || col.transform.IsChildOf(shooter.transform)) continue;
                DestructibleProp dp = col.GetComponentInParent<DestructibleProp>();
                if (dp != null)
                {
                    dp.Shatter(UdpNetworkManager.Instance.Role == NetworkRole.Host);
                    continue;
                }
                Hitbox hb = col.GetComponent<Hitbox>();
                if (hb == null || hb.OwnerPlayerId == shooterId) continue;
                if (IsTeamMode && _avatars.TryGetValue(hb.OwnerPlayerId, out PlayerAvatar tAv) &&
                    tAv != null && shooter.Team != 0 && shooter.Team == tAv.Team)
                    continue;

                Vector3 pt = col.ClosestPoint(origin);
                Vector3 toPt = pt - origin;
                float dist = toPt.magnitude;
                if (dist > spec.MaxRange) continue;
                if (dist > 0.25f && Vector3.Dot(dir, toPt / dist) < 0.35f) continue;

                // Ensure no solid wall blocks the slash
                bool wallBlocked = false;
                if (dist > 0.1f)
                {
                    RaycastHit[] wallCheck = Physics.RaycastAll(origin, toPt / dist, dist, ~0, QueryTriggerInteraction.Ignore);
                    foreach (RaycastHit wh in wallCheck)
                    {
                        if (wh.collider.transform.IsChildOf(shooter.transform)) continue;
                        if (wh.collider.GetComponent<Hitbox>() != null) continue;
                        if (wh.collider is CharacterController || wh.collider.GetComponentInParent<PlayerAvatar>() != null) continue;
                        wallBlocked = true;
                        break;
                    }
                }
                if (wallBlocked) continue;

                // Prefer headshot if distance tied/close or closer enemy
                float scoreDist = dist - (hb.IsHeadshot ? 0.15f : 0f);
                if (scoreDist < bestDist)
                {
                    bestDist = dist;
                    bestHb = hb;
                    bestPt = pt;
                }
            }

            if (bestHb != null)
            {
                int dmg = WeaponDatabase.ComputeDamage(WeaponId.Katana, bestHb.IsHeadshot, bestDist);
                FirstPersonController.SpawnImpactSparks(bestPt, -dir, bestHb.IsHeadshot, true);
                damagePerVictim[bestHb.OwnerPlayerId] = (dmg, bestHb.IsHeadshot, bestPt);
            }
        }

        private void ProcessKillAuthoritative(PlayerAvatar killer, PlayerAvatar victim, WeaponId weapon, bool isHeadshot)
        {
            WeaponId victimHeldWeapon = victim.CurrentWeapon;
            victim.SetDead(true);
            victim.Deaths++;
            victim.RespawnAtTime = Time.time + 3.0f;

            if (killer != victim)
            {
                killer.Kills++;
                if (Mode == MatchMode.TeamDeathmatch)
                {
                    if (killer.Team == 1) BlueScore++;
                    else if (killer.Team == 2) RedScore++;
                }
            }

            RecordKillFeed(killer.PlayerName, victim.PlayerName, weapon, isHeadshot);

            if (Mode != MatchMode.GunGame)
            {
                uint dropId = _nextDropId++;
                Vector3 dropPos = victim.transform.position;
                DroppedWeaponPickup.Spawn(dropId, victimHeldWeapon, dropPos, DroppedWeaponPickup.DefaultLifetime);
                if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
                {
                    UdpNetworkManager.Instance.BroadcastWeaponDropSpawn(dropId, victimHeldWeapon, dropPos, DroppedWeaponPickup.DefaultLifetime);
                }
            }
            else if (killer != victim && killer.Kills < WeaponDatabase.GunGameOrder.Length)
            {
                WeaponId nextWep = GetGunGameWeaponForKills(killer.Kills);
                killer.SetEquippedWeapon(nextWep);
                if (LocalAvatar != null && killer.PlayerId == LocalAvatar.PlayerId && LocalController != null)
                {
                    LocalController.ForceEquipGunGameWeapon(nextWep);
                    ProceduralAudio.Instance?.PlayPickup();
                }
            }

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

            // Win check for FFA / GunGame / TeamDeathmatch
            if (Mode == MatchMode.TeamDeathmatch)
            {
                if (BlueScore >= TargetKills) EndMatchAuthoritative(1, "BLUE TEAM");
                else if (RedScore >= TargetKills) EndMatchAuthoritative(2, "RED TEAM");
            }
            else if (Mode == MatchMode.Deathmatch || Mode == MatchMode.GunGame)
            {
                if (killer.Kills >= TargetKills)
                    EndMatchAuthoritative(killer.PlayerId, killer.PlayerName);
            }
        }

        public void ServerHandleLaptopCaptured(byte team)
        {
            if (Mode != MatchMode.LaptopCapture || Phase != MatchPhase.Playing) return;
            if (team == 1) BlueScore++;
            else if (team == 2) RedScore++;

            int teamScore = team == 1 ? BlueScore : RedScore;
            string teamLabel = team == 1 ? "BLUE TEAM" : "RED TEAM";
            ProceduralAudio.Instance?.PlayKill();
            ShowEventBanner($"{teamLabel} HACKED THE LAPTOP! ({teamScore} / {TargetKills})", 3.5f);

            if (teamScore >= TargetKills)
            {
                EndMatchAuthoritative(team, teamLabel);
                return;
            }

            byte nextSpot = (byte)((LaptopObjective.Instance.ActiveSpotIndex + 1) % Mathf.Max(1, ArenaMapBuilder.LaptopSpawnPoints.Count));
            LaptopObjective.Instance.MoveToSpot(nextSpot);
        }

        private void EndMatchAuthoritative(byte winnerIdOrTeam, string winnerDisplay)
        {
            Phase = MatchPhase.MatchOver;
            WinnerName = winnerDisplay;
            if (LocalController != null) LocalController.ControlsLocked = true;
            SetCursorLocked(false);

            AwardMatchWinCoins(winnerIdOrTeam);

            if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                UdpNetworkManager.Instance.BroadcastMatchState(true, winnerIdOrTeam, winnerDisplay);
            }
        }

        private void AwardMatchWinCoins(byte winnerIdOrTeam)
        {
            LastWinCoinsAwarded = 0;
            if (LocalAvatar == null) return;

            bool localWon = IsTeamMode
                ? (LocalAvatar.Team == winnerIdOrTeam)
                : (LocalAvatar.PlayerId == winnerIdOrTeam);

            if (localWon)
            {
                EconomyManager.AddCoins(EconomyManager.WinRewardCoins);
                LastWinCoinsAwarded = EconomyManager.WinRewardCoins;
            }
        }

        public static WeaponId GetGunGameWeaponForKills(int kills)
        {
            int idx = Mathf.Clamp(kills, 0, WeaponDatabase.GunGameOrder.Length - 1);
            return WeaponDatabase.GunGameOrder[idx];
        }

        public void ServerGrantSpawnerPickup(byte playerId, byte spawnerId, byte replacedWeaponByte = 255)
        {
            if (Mode == MatchMode.GunGame) return;
            WeaponSpawner spawner = WeaponSpawner.AllSpawners.Find(s => s.SpawnerId == spawnerId);
            if (spawner == null || !spawner.IsAvailable) return;
            if (!_avatars.TryGetValue(playerId, out PlayerAvatar av) || av == null || av.IsDead) return;

            spawner.Consume();
            SpawnDroppedWeaponIfReplaced(av, spawner.Weapon, replacedWeaponByte);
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

        public void ServerGrantDroppedWeaponPickup(byte playerId, uint dropId, byte replacedWeaponByte = 255)
        {
            if (Mode == MatchMode.GunGame) return;
            DroppedWeaponPickup drop = DroppedWeaponPickup.AllDrops.Find(d => d.DropId == dropId);
            if (drop == null) return;
            if (!_avatars.TryGetValue(playerId, out PlayerAvatar av) || av == null || av.IsDead) return;

            WeaponId weapon = drop.Weapon;
            Destroy(drop.gameObject);
            SpawnDroppedWeaponIfReplaced(av, weapon, replacedWeaponByte);
            av.SetEquippedWeapon(weapon);

            if (LocalAvatar != null && LocalAvatar.PlayerId == playerId && LocalController != null)
            {
                LocalController.GrantPickedUpWeapon(weapon);
                ProceduralAudio.Instance?.PlayPickup();
            }

            if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                UdpNetworkManager.Instance.BroadcastWeaponDropPickupGranted(playerId, dropId, weapon);
            }
        }

        private void SpawnDroppedWeaponIfReplaced(PlayerAvatar av, WeaponId incomingWeapon, byte replacedWeaponByte)
        {
            if (av == null || replacedWeaponByte >= 255) return;
            WeaponId prevWeapon = (WeaponId)replacedWeaponByte;
            if (prevWeapon == incomingWeapon || prevWeapon == WeaponId.Pistol) return;

            uint dropId = _nextDropId++;
            Vector3 dropPos = av.transform.position + av.transform.forward * 0.85f + av.transform.right * 0.35f;
            DroppedWeaponPickup.Spawn(dropId, prevWeapon, dropPos, DroppedWeaponPickup.DefaultLifetime);
            if (UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                UdpNetworkManager.Instance.BroadcastWeaponDropSpawn(dropId, prevWeapon, dropPos, DroppedWeaponPickup.DefaultLifetime);
            }
        }

        // --- Network Event Handlers ---

        private void HandleHostPeerConnected(RemotePeerInfo peer)
        {
            byte assignedTeam = 0;
            if (IsTeamMode)
            {
                if ((peer.PreferredTeam == 1 || peer.PreferredTeam == 2) && CountTeamMembers(peer.PreferredTeam) < MaxPerTeam)
                    assignedTeam = peer.PreferredTeam;
                else
                    assignedTeam = CountTeamMembers(1) <= CountTeamMembers(2) ? (byte)1 : (byte)2;
            }
            PlayerAvatar av = SpawnRemoteAvatar(peer.PlayerId, peer.Name, false, assignedTeam, peer.CharSkinIndex, peer.HatIndex, peer.GlassesIndex);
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

        private void HandleHostClientInput(
            byte playerId,
            Vector3 pos,
            float yaw,
            float pitch,
            WeaponId weapon,
            bool crouching,
            bool prone,
            byte charSkinIndex,
            byte hatIndex,
            byte glassesIndex)
        {
            if (_avatars.TryGetValue(playerId, out PlayerAvatar av) && av != null && !av.IsDead)
            {
                av.SetPoseImmediate(pos, yaw, pitch, crouching, prone);
                av.SetEquippedWeapon(weapon);
                av.SetCosmetics(charSkinIndex, hatIndex, glassesIndex);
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

        private void HandleHostClientPickup(byte playerId, byte spawnerId, byte replacedWeapon) => ServerGrantSpawnerPickup(playerId, spawnerId, replacedWeapon);
        private void HandleHostClientDropPickup(byte playerId, uint dropId, byte replacedWeapon) => ServerGrantDroppedWeaponPickup(playerId, dropId, replacedWeapon);
        private void HandleHostClientTeamChange(byte playerId, byte desiredTeam) => ServerHandleTeamChange(playerId, desiredTeam);

        private void HandleClientConnectAccepted(
            byte localId,
            ushort targetKills,
            MatchMode mode,
            byte hostId,
            string hostName,
            ArenaMapId mapId,
            MatchTimeOfDay timeOfDay)
        {
            CurrentMap = mapId;
            CurrentTimeOfDay = timeOfDay;
            ArenaMapBuilder.BuildArena(CurrentMap, CurrentTimeOfDay);
            LaptopObjective.EnsureInstance().MoveToSpot(0);

            TargetKills = targetKills;
            Mode = mode;
            byte localTeam = (mode == MatchMode.TeamDeathmatch || mode == MatchMode.LaptopCapture) ? _configuredLocalTeam : (byte)0;
            byte hostTeam = (mode == MatchMode.TeamDeathmatch || mode == MatchMode.LaptopCapture) ? (byte)1 : (byte)0;
            SpawnLocalPlayer(localId, GameSettings.PlayerName, localTeam);
            SpawnRemoteAvatar(hostId, hostName, false, hostTeam);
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

        private void HandleClientWorldSnapshot(WorldSnapshotMeta meta, List<PlayerNetState> players, List<SpawnerNetState> spawners)
        {
            TargetKills = meta.TargetKills;
            Mode = meta.Mode;
            BlueScore = meta.BlueScore;
            RedScore = meta.RedScore;

            if (Mode == MatchMode.LaptopCapture)
            {
                LaptopObjective.EnsureInstance().ApplyNetworkState(meta.LaptopSpotIndex, meta.LaptopCapturingTeam, meta.LaptopProgress);
            }

            var activeIds = new HashSet<byte>();
            foreach (PlayerNetState st in players)
            {
                activeIds.Add(st.PlayerId);
                if (LocalAvatar != null && st.PlayerId == LocalAvatar.PlayerId)
                {
                    bool wasDead = LocalAvatar.IsDead;
                    if (st.Team != LocalAvatar.Team) LocalAvatar.SetTeam(st.Team);
                    LocalAvatar.Kills = st.Kills;
                    LocalAvatar.Deaths = st.Deaths;
                    LocalAvatar.SetHealth(st.Health);

                    if (wasDead && !st.IsDead)
                    {
                        LocalAvatar.SetDead(false);
                        if (Mode == MatchMode.GunGame)
                            LocalController?.ForceEquipGunGameWeapon(GetGunGameWeaponForKills(st.Kills));
                        else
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
                    av = SpawnRemoteAvatar(st.PlayerId, st.Name, st.IsBot, st.Team, st.CharSkinIndex, st.HatIndex, st.GlassesIndex);
                }
                av.ApplyRemoteSnapshot(st);
            }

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
                    if (weapon != WeaponId.RPG)
                    {
                        FirstPersonController.SpawnImpactSparks(hitPt, Vector3.up, isHeadshot, true);
                    }
                }
            }
            TriggerLocalDamageUiFeedback(shooterId, victimId, isHeadshot, dmg, origin, newHp);
        }

        private void HandleNetworkWorldShotEffect(byte shooterId, WeaponId weapon, Vector3 origin, Vector3 dir, Vector3 hitEnd, bool drawTracer)
        {
            if (LocalAvatar != null && shooterId == LocalAvatar.PlayerId) return;

            ProceduralAudio.Instance?.PlayWeaponFire(weapon, origin, false);

            if (weapon == WeaponId.RPG)
            {
                RocketProjectile.Spawn(shooterId, origin, dir, authoritative: false, null);
                return;
            }

            if (drawTracer)
            {
                FirstPersonController.SpawnTracer(origin, hitEnd, WeaponDatabase.Get(weapon).AccentColor);
                FirstPersonController.SpawnImpactSparks(hitEnd, Vector3.up, false, false);
            }
        }

        private void HandleNetworkRocketExplosion(byte shooterId, Vector3 impactPos, Vector3 normal)
        {
            if (RocketProjectile.HasRecentExplosionNear(impactPos, 5.0f)) return;
            RocketProjectile.SpawnExplosionEffect(impactPos, normal);
        }

        private void HandleNetworkPropDestroyed(ushort propId)
        {
            if (DestructibleProp.AllById.TryGetValue(propId, out DestructibleProp dp) && dp != null)
            {
                dp.Shatter(false);
            }
        }

        private void HandleNetworkKillEvent(byte killerId, string killerName, byte victimId, string victimName, WeaponId weapon, bool isHeadshot, ushort kKills, ushort vDeaths)
        {
            RecordKillFeed(killerName, victimName, weapon, isHeadshot);
            if (_avatars.TryGetValue(killerId, out PlayerAvatar k) && k != null) k.Kills = kKills;
            if (_avatars.TryGetValue(victimId, out PlayerAvatar v) && v != null) v.Deaths = vDeaths;

            if (LocalAvatar != null)
            {
                if (killerId == LocalAvatar.PlayerId)
                {
                    ProceduralAudio.Instance?.PlayKill();
                    if (Mode == MatchMode.GunGame && kKills < WeaponDatabase.GunGameOrder.Length)
                    {
                        WeaponId nextW = GetGunGameWeaponForKills(kKills);
                        LocalController?.ForceEquipGunGameWeapon(nextW);
                        ProceduralAudio.Instance?.PlayPickup();
                    }
                }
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

        private void HandleNetworkWeaponDropSpawn(uint dropId, WeaponId weapon, Vector3 pos, float lifetime)
        {
            if (DroppedWeaponPickup.AllDrops.Exists(d => d.DropId == dropId)) return;
            DroppedWeaponPickup.Spawn(dropId, weapon, pos, lifetime);
        }

        private void HandleNetworkWeaponDropPickupGranted(byte playerId, uint dropId, WeaponId weapon)
        {
            DroppedWeaponPickup drop = DroppedWeaponPickup.AllDrops.Find(d => d.DropId == dropId);
            if (drop != null) Destroy(drop.gameObject);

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

        private void HandleNetworkMatchState(bool over, byte winnerIdOrTeam, string winnerName)
        {
            if (over)
            {
                Phase = MatchPhase.MatchOver;
                WinnerName = winnerName;
                if (LocalController != null) LocalController.ControlsLocked = true;
                SetCursorLocked(false);
                AwardMatchWinCoins(winnerIdOrTeam);
            }
            else
            {
                KillFeed.Clear();
                WinnerName = "";
                LastWinCoinsAwarded = 0;
                BlueScore = 0;
                RedScore = 0;
                ClearAllDrops();
                if (Mode == MatchMode.GunGame)
                    LocalController?.ForceEquipGunGameWeapon(GetGunGameWeaponForKills(0));
                else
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

                _snapshotPlayersBuffer.Add(new PlayerNetState
                {
                    PlayerId = av.PlayerId,
                    Name = av.PlayerName,
                    Team = av.Team,
                    Position = av.transform.position,
                    Yaw = av.transform.eulerAngles.y,
                    Pitch = av.CurrentPitch,
                    Health = av.Health,
                    Kills = av.Kills,
                    Deaths = av.Deaths,
                    Weapon = av.CurrentWeapon,
                    IsDead = av.IsDead,
                    IsCrouching = av.IsCrouching,
                    IsProne = av.IsProne,
                    IsBot = av.IsBot,
                    PingMs = ping,
                    CharSkinIndex = av.CharSkinIndex,
                    HatIndex = av.HatIndex,
                    GlassesIndex = av.GlassesIndex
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

            LaptopObjective lap = LaptopObjective.Instance;
            var meta = new WorldSnapshotMeta
            {
                Tick = ++_serverTick,
                TargetKills = (ushort)TargetKills,
                Mode = Mode,
                BlueScore = BlueScore,
                RedScore = RedScore,
                LaptopSpotIndex = lap != null ? lap.ActiveSpotIndex : (byte)0,
                LaptopCapturingTeam = lap != null ? lap.CapturingTeam : (byte)0,
                LaptopProgress = lap != null ? lap.CaptureProgress : 0f
            };

            UdpNetworkManager.Instance.BroadcastWorldSnapshot(meta, _snapshotPlayersBuffer, _snapshotSpawnersBuffer);
        }

        // --- Entity Spawning & Cleanup ---

        private void SpawnLocalPlayer(byte playerId, string playerName, byte team)
        {
            var go = new GameObject("LocalPlayer");
            PlayerAvatar av = go.AddComponent<PlayerAvatar>();
            av.Initialize(
                playerId,
                playerName,
                true,
                false,
                SuitPalette[playerId % SuitPalette.Length],
                team,
                EconomyManager.GetEquippedCharSkinIndex(),
                EconomyManager.GetEquippedHatIndex(),
                EconomyManager.GetEquippedGlassesIndex());
            _avatars[playerId] = av;
            LocalAvatar = av;

            FirstPersonController fpc = go.AddComponent<FirstPersonController>();
            fpc.Initialize(av, _mainCam);
            LocalController = fpc;

            RespawnAvatar(av);
        }

        private PlayerAvatar SpawnRemoteAvatar(
            byte playerId,
            string playerName,
            bool isBot,
            byte team,
            byte charSkinIndex = 0,
            byte hatIndex = 0,
            byte glassesIndex = 0)
        {
            var go = new GameObject($"RemotePlayer_{playerId}");
            PlayerAvatar av = go.AddComponent<PlayerAvatar>();
            av.Initialize(playerId, playerName, false, isBot, SuitPalette[playerId % SuitPalette.Length], team, charSkinIndex, hatIndex, glassesIndex);
            _avatars[playerId] = av;
            return av;
        }

        private void SpawnBots(int count)
        {
            for (int i = 0; i < count; i++)
            {
                byte botId = (byte)(200 + i);
                string botName = BotNames[i % BotNames.Length] + " [BOT]";
                byte botTeam = 0;
                if (IsTeamMode)
                {
                    botTeam = CountTeamMembers(1) <= CountTeamMembers(2) ? (byte)1 : (byte)2;
                }
                byte bSkin = (byte)(i % EconomyManager.CharacterSkins.Count);
                byte bHat = (byte)((i * 2) % EconomyManager.Hats.Count);
                byte bGlass = (byte)((i * 3) % EconomyManager.Glasses.Count);
                PlayerAvatar av = SpawnRemoteAvatar(botId, botName, true, botTeam, bSkin, bHat, bGlass);
                BotController bot = av.gameObject.AddComponent<BotController>();
                bot.Initialize(av);
                _bots[botId] = bot;
                RespawnAvatar(av);
            }
        }

        private void RespawnAvatar(PlayerAvatar av)
        {
            if (av == null) return;
            SpawnPointData sp = ChooseSafeSpawnPoint(av);
            WeaponId spawnWeapon = Mode == MatchMode.GunGame ? GetGunGameWeaponForKills(av.Kills) : WeaponId.Pistol;
            av.ResetHealthForRespawn();
            av.SetDead(false);
            av.SetEquippedWeapon(spawnWeapon);

            if (LocalAvatar != null && av.PlayerId == LocalAvatar.PlayerId && LocalController != null)
            {
                if (Mode == MatchMode.GunGame)
                    LocalController.ForceEquipGunGameWeapon(spawnWeapon);
                else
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

        private SpawnPointData ChooseSafeSpawnPoint(PlayerAvatar forAvatar)
        {
            if (ArenaMapBuilder.SpawnPoints.Count == 0)
                return new SpawnPointData { Position = Vector3.up * 0.5f, Yaw = 0f };

            // In Team modes, Blue spawns predominantly on North bank (z > 0), Red on South bank (z < 0)
            SpawnPointData best = ArenaMapBuilder.SpawnPoints[UnityEngine.Random.Range(0, ArenaMapBuilder.SpawnPoints.Count)];
            float bestScore = -9999f;

            foreach (SpawnPointData candidate in ArenaMapBuilder.SpawnPoints)
            {
                float nearestEnemy = 999f;
                foreach (PlayerAvatar other in _avatars.Values)
                {
                    if (other == null || other.PlayerId == forAvatar.PlayerId || other.IsDead) continue;
                    if (IsTeamMode && forAvatar.Team != 0 && other.Team == forAvatar.Team) continue;
                    float d = Vector3.Distance(candidate.Position, other.transform.position);
                    if (d < nearestEnemy) nearestEnemy = d;
                }

                float sideBonus = 0f;
                if (IsTeamMode)
                {
                    if (forAvatar.Team == 1 && candidate.Position.z > 0f) sideBonus = 18f;
                    else if (forAvatar.Team == 2 && candidate.Position.z < 0f) sideBonus = 18f;
                }

                float score = nearestEnemy + sideBonus;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = candidate;
                }
            }

            return best;
        }

        private void CleanupMatchEntities()
        {
            if (_mainCam != null)
            {
                for (int i = _mainCam.transform.childCount - 1; i >= 0; i--)
                {
                    GameObject child = _mainCam.transform.GetChild(i).gameObject;
                    child.SetActive(false);
                    Destroy(child);
                }
                _mainCam.transform.SetParent(null, false);
            }
            ClearAllDrops();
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

        private static void ClearAllDrops()
        {
            for (int i = DroppedWeaponPickup.AllDrops.Count - 1; i >= 0; i--)
            {
                DroppedWeaponPickup d = DroppedWeaponPickup.AllDrops[i];
                if (d != null) Destroy(d.gameObject);
            }
            DroppedWeaponPickup.AllDrops.Clear();
        }

        private void PositionCameraForMenu()
        {
            if (_menuOrbitCam == null) return;
            _menuOrbitCam.fieldOfView = 62f;
            _menuOrbitCam.transform.position = new Vector3(28f, 17f, -30f);
            _menuOrbitCam.transform.LookAt(new Vector3(0f, 2f, 0f));
        }

        private void OrbitMenuCamera()
        {
            if (_menuOrbitCam == null) return;
            float angle = Time.time * 0.12f;
            _menuOrbitCam.transform.position = new Vector3(Mathf.Cos(angle) * 34f, 18f, Mathf.Sin(angle) * 34f);
            _menuOrbitCam.transform.LookAt(new Vector3(0f, 2.5f, 0f));
        }

        public static void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
