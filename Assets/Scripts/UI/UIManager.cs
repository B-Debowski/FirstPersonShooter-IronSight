using System;
using System.Collections.Generic;
using IronSight.Core;
using IronSight.Map;
using IronSight.Networking;
using IronSight.Player;
using IronSight.Weapons;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace IronSight.UI
{
    /// <summary>
    /// Builds and drives the entire IronSight UI:
    /// Main Menu (Solo, Host UDP, Join UDP), Settings Modal, Controls/Arsenal Guide,
    /// In-Game HUD (Kill Counter, Kill Feed, Health, Ammo, Dynamic Crosshair, Sniper Scope,
    /// Headshot x2 Hitmarker, Pickup Prompt, Respawn Banner, TAB Scoreboard), Pause Menu (with NAT info),
    /// and Match Over screen.
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        private static readonly Color BgDark = new Color(0.06f, 0.08f, 0.11f, 0.92f);
        private static readonly Color CardBg = new Color(0.11f, 0.14f, 0.19f, 0.96f);
        private static readonly Color AccentAmber = new Color(0.96f, 0.64f, 0.16f, 1f);
        private static readonly Color AccentCyan = new Color(0.18f, 0.82f, 0.95f, 1f);
        private static readonly Color AccentRed = new Color(0.88f, 0.25f, 0.25f, 1f);
        private static readonly Color AccentGreen = new Color(0.24f, 0.85f, 0.44f, 1f);

        private Font _font;
        private Canvas _canvas;

        // Major panels
        private GameObject _mainMenuPanel;
        private GameObject _soloTabBody;
        private GameObject _hostTabBody;
        private GameObject _joinTabBody;
        private GameObject _settingsPanel;
        private GameObject _guidePanel;
        private GameObject _hudPanel;
        private GameObject _pausePanel;
        private GameObject _scoreboardPanel;
        private GameObject _matchOverPanel;

        // Main menu inputs & state
        private InputField _playerNameInput;
        private InputField _hostPortInput;
        private InputField _joinIpInput;
        private InputField _joinPortInput;
        private Text _menuStatusText;
        private Text _soloBotsLabel;
        private Text _soloKillsLabel;
        private Text _soloModeBtnText;
        private Text _hostBotsLabel;
        private Text _hostKillsLabel;
        private Text _hostModeBtnText;
        private int _soloBots = 4;
        private int _soloKills = 15;
        private MatchMode _soloMode = MatchMode.Deathmatch;
        private int _hostBots = 0;
        private int _hostKills = 15;
        private MatchMode _hostMode = MatchMode.Deathmatch;

        // Settings controls
        private Slider _sensSlider;
        private Text _sensValText;
        private Toggle _invertYToggle;
        private Slider _fovSlider;
        private Text _fovValText;
        private Slider _masterVolSlider;
        private Text _masterVolValText;
        private Slider _sfxVolSlider;
        private Text _sfxVolValText;
        private Slider _musicVolSlider;
        private Text _musicVolValText;
        private Toggle _fullscreenToggle;
        private Text _qualityBtnText;
        private Text _crosshairBtnText;
        private int _tempQuality;
        private int _tempCrosshairIdx;

        // HUD elements
        private RectTransform[] _crosshairTicks = new RectTransform[4];
        private GameObject _crosshairRoot;
        private GameObject _sniperScopeRoot;
        private GameObject _hitmarkerRoot;
        private Image[] _hitmarkerBars = new Image[4];
        private Text _headshotToastText;
        private Image _damageFlashImg;
        private Image[] _lowHpEdges = new Image[4];
        private Image[] _dirDmgEdges = new Image[4];
        private float[] _dirDmgAlphas = new float[4];
        private Text _damageTakenToastText;
        private float _damageTakenToastTimer;
        private Text _killCounterText;
        private Text _netBadgeText;
        private Text _killFeedText;
        private Image _hpBarFill;
        private Text _hpText;
        private Text _stanceText;
        private Text _weaponNameText;
        private Text _slotsText;
        private Text _ammoText;
        private GameObject _reloadBarRoot;
        private Image _reloadBarFill;
        private Text _pickupPromptText;
        private GameObject _deathOverlay;
        private Text _deathReasonText;
        private Text _respawnCountdownText;
        private Text _scoreboardBodyText;
        private Text _matchOverWinnerText;
        private Text _matchOverBoardText;
        private Button _rematchBtn;

        // Pause NAT info
        private Text _pauseNetInfoText;
        private InputField _punchPeerInput;
        private Text _punchStatusText;

        private float _hitmarkerTimer;
        private float _damageFlashAlpha;
        private bool _wasHeadshotHit;
        private bool _settingsOpen;
        private bool _guideOpen;

        public static UIManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("UIManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<UIManager>();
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

            _font = ResolveUiFont();
            EnsureEventSystem();
            BuildCanvas();
            BuildMainMenu();
            BuildSettingsModal();
            BuildGuideModal();
            BuildHud();
            BuildPausePanel();
            BuildScoreboardPanel();
            BuildMatchOverPanel();

            if (UdpNetworkManager.Instance != null)
            {
                UdpNetworkManager.Instance.OnNatInfoUpdated += RefreshPauseNetInfo;
            }
        }

        private void OnDestroy()
        {
            if (UdpNetworkManager.Instance != null)
            {
                UdpNetworkManager.Instance.OnNatInfoUpdated -= RefreshPauseNetInfo;
            }
        }

        private static Font ResolveUiFont()
        {
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null) return f;
            f = Font.CreateDynamicFontFromOSFont("Segoe UI", 18);
            if (f != null) return f;
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }

        private void EnsureEventSystem()
        {
            if (FindFirstObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            DontDestroyOnLoad(es);
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        private void BuildCanvas()
        {
            var go = new GameObject("MainCanvas");
            go.transform.SetParent(transform, false);
            _canvas = go.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            go.AddComponent<GraphicRaycaster>();
        }

        // --- MAIN MENU ---

        private void BuildMainMenu()
        {
            _mainMenuPanel = CreatePanel(_canvas.transform, "MainMenu", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.04f, 0.06f, 0.09f, 0.72f));

            // Center card
            GameObject card = CreatePanel(_mainMenuPanel.transform, "MenuCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-460f, -380f), new Vector2(460f, 380f), CardBg);

            CreateText(card.transform, "Title", "IRONSIGHT", 48, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(30f, -85f), new Vector2(-30f, -20f), TextAnchor.MiddleLeft);
            CreateText(card.transform, "Sub", "TACTICAL FIRST-PERSON SHOOTER  |  UDP LAN & ONLINE", 18, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -115f), new Vector2(-30f, -85f), TextAnchor.MiddleLeft);

            // Callsign input
            CreateText(card.transform, "NameLbl", "OPERATOR CALLSIGN:", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -165f), new Vector2(260f, -128f), TextAnchor.MiddleLeft);
            _playerNameInput = CreateInputField(card.transform, "NameInput", GameSettings.PlayerName,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(270f, -165f), new Vector2(-32f, -128f));
            _playerNameInput.onEndEdit.AddListener(val =>
            {
                GameSettings.PlayerName = GameSettings.SanitizeName(val);
                GameSettings.SaveAndApply();
            });

            // Mode Tabs
            Button tabSolo = CreateButton(card.transform, "TabSolo", "SOLO PRACTICE", AccentCyan,
                new Vector2(0f, 1f), new Vector2(0.33f, 1f), new Vector2(32f, -225f), new Vector2(-6f, -180f),
                () => SelectMenuTab(0));
            Button tabHost = CreateButton(card.transform, "TabHost", "HOST UDP (ONLINE)", AccentAmber,
                new Vector2(0.33f, 1f), new Vector2(0.67f, 1f), new Vector2(6f, -225f), new Vector2(-6f, -180f),
                () => SelectMenuTab(1));
            Button tabJoin = CreateButton(card.transform, "TabJoin", "JOIN UDP (ONLINE)", AccentGreen,
                new Vector2(0.67f, 1f), new Vector2(1f, 1f), new Vector2(6f, -225f), new Vector2(-32f, -180f),
                () => SelectMenuTab(2));
            _ = tabSolo; _ = tabHost; _ = tabJoin;

            // Tab Body Container
            GameObject body = CreatePanel(card.transform, "TabBody",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(32f, -595f), new Vector2(-32f, -240f), BgDark);

            BuildSoloTab(body.transform);
            BuildHostTab(body.transform);
            BuildJoinTab(body.transform);

            // Status bar
            _menuStatusText = CreateText(card.transform, "StatusText", "Headshots deal 2x damage. Weapons spawn across the arena.", 17, FontStyle.Normal, new Color(0.85f, 0.90f, 0.95f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(32f, 92f), new Vector2(-32f, 130f), TextAnchor.MiddleCenter);

            // Bottom buttons
            CreateButton(card.transform, "BtnSettings", "SETTINGS", new Color(0.24f, 0.30f, 0.38f),
                new Vector2(0f, 0f), new Vector2(0.33f, 0f), new Vector2(32f, 26f), new Vector2(-6f, 78f),
                OpenSettings);
            CreateButton(card.transform, "BtnGuide", "CONTROLS & GUNS", new Color(0.24f, 0.30f, 0.38f),
                new Vector2(0.33f, 0f), new Vector2(0.67f, 0f), new Vector2(6f, 26f), new Vector2(-6f, 78f),
                OpenGuide);
            CreateButton(card.transform, "BtnQuit", "QUIT", AccentRed,
                new Vector2(0.67f, 0f), new Vector2(1f, 0f), new Vector2(6f, 26f), new Vector2(-32f, 78f),
                QuitGame);

            SelectMenuTab(0);
        }

        private void BuildSoloTab(Transform parent)
        {
            _soloTabBody = CreatePanel(parent, "SoloTab", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);

            CreateText(_soloTabBody.transform, "Desc", "Practice offline vs AI bots in Deathmatch (10 guns + 5s drops) or Gun Game (10-gun ladder).", 17, FontStyle.Normal, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -55f), new Vector2(-24f, -14f), TextAnchor.MiddleLeft);

            CreateText(_soloTabBody.transform, "ModeLbl", "GAME MODE:", 19, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.42f, 1f), new Vector2(24f, -104f), new Vector2(0f, -66f), TextAnchor.MiddleLeft);
            Button soloModeBtn = CreateButton(_soloTabBody.transform, "SoloModeBtn", "DEATHMATCH", new Color(0.24f, 0.34f, 0.46f),
                new Vector2(0.45f, 1f), new Vector2(0.84f, 1f), new Vector2(0f, -104f), new Vector2(0f, -66f),
                () =>
                {
                    _soloMode = _soloMode == MatchMode.Deathmatch ? MatchMode.GunGame : MatchMode.Deathmatch;
                    _soloModeBtnText.text = _soloMode == MatchMode.GunGame ? "GUN GAME (10 GUNS)" : "DEATHMATCH";
                    _soloKillsLabel.text = _soloMode == MatchMode.GunGame ? "GUN GAME: 10 GUNS" : "TARGET KILLS: " + _soloKills;
                });
            _soloModeBtnText = soloModeBtn.GetComponentInChildren<Text>();

            _soloBotsLabel = CreateText(_soloTabBody.transform, "BotsLbl", "AI BOTS: 4", 19, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(24f, -158f), new Vector2(-10f, -118f), TextAnchor.MiddleLeft);
            CreateButton(_soloTabBody.transform, "BotsDec", "-", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.5f, 1f), new Vector2(0.65f, 1f), new Vector2(10f, -158f), new Vector2(-4f, -118f),
                () => { _soloBots = Mathf.Max(1, _soloBots - 1); _soloBotsLabel.text = "AI BOTS: " + _soloBots; });
            CreateButton(_soloTabBody.transform, "BotsInc", "+", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.65f, 1f), new Vector2(0.80f, 1f), new Vector2(4f, -158f), new Vector2(-10f, -118f),
                () => { _soloBots = Mathf.Min(7, _soloBots + 1); _soloBotsLabel.text = "AI BOTS: " + _soloBots; });

            _soloKillsLabel = CreateText(_soloTabBody.transform, "KillsLbl", "TARGET KILLS: 15", 19, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(24f, -212f), new Vector2(-10f, -172f), TextAnchor.MiddleLeft);
            CreateButton(_soloTabBody.transform, "KillsDec", "-", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.5f, 1f), new Vector2(0.65f, 1f), new Vector2(10f, -212f), new Vector2(-4f, -172f),
                () =>
                {
                    if (_soloMode == MatchMode.GunGame) return;
                    _soloKills = Mathf.Max(5, _soloKills - 5);
                    _soloKillsLabel.text = "TARGET KILLS: " + _soloKills;
                });
            CreateButton(_soloTabBody.transform, "KillsInc", "+", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.65f, 1f), new Vector2(0.80f, 1f), new Vector2(4f, -212f), new Vector2(-10f, -172f),
                () =>
                {
                    if (_soloMode == MatchMode.GunGame) return;
                    _soloKills = Mathf.Min(50, _soloKills + 5);
                    _soloKillsLabel.text = "TARGET KILLS: " + _soloKills;
                });

            CreateButton(_soloTabBody.transform, "StartSolo", "DEPLOY SOLO MATCH", AccentGreen,
                new Vector2(0.2f, 0f), new Vector2(0.8f, 0f), new Vector2(0f, 24f), new Vector2(0f, 82f),
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    GameSettings.PlayerName = GameSettings.SanitizeName(_playerNameInput.text);
                    GameSettings.SaveAndApply();
                    GameManager.Instance.StartSoloMatch(_soloBots, _soloKills, _soloMode);
                });
        }

        private void BuildHostTab(Transform parent)
        {
            _hostTabBody = CreatePanel(parent, "HostTab", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);

            string lan = NatHelper.GetLocalLanIp();
            CreateText(_hostTabBody.transform, "HostDesc",
                $"Host a UDP server (LAN IP: {lan}). UPnP & STUN run automatically. Use Pause -> Punch NAT if needed.",
                15, FontStyle.Normal, new Color(0.85f, 0.9f, 0.95f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -48f), new Vector2(-24f, -10f), TextAnchor.MiddleLeft);

            CreateText(_hostTabBody.transform, "HModeLbl", "GAME MODE:", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.35f, 1f), new Vector2(24f, -92f), new Vector2(0f, -56f), TextAnchor.MiddleLeft);
            Button hostModeBtn = CreateButton(_hostTabBody.transform, "HostModeBtn", "DEATHMATCH", new Color(0.24f, 0.34f, 0.46f),
                new Vector2(0.35f, 1f), new Vector2(0.80f, 1f), new Vector2(0f, -92f), new Vector2(-10f, -56f),
                () =>
                {
                    _hostMode = _hostMode == MatchMode.Deathmatch ? MatchMode.GunGame : MatchMode.Deathmatch;
                    _hostModeBtnText.text = _hostMode == MatchMode.GunGame ? "GUN GAME (10 GUNS)" : "DEATHMATCH";
                    _hostKillsLabel.text = _hostMode == MatchMode.GunGame ? "GUN GAME: 10 GUNS" : "TARGET KILLS: " + _hostKills;
                });
            _hostModeBtnText = hostModeBtn.GetComponentInChildren<Text>();

            CreateText(_hostTabBody.transform, "PortLbl", "UDP PORT:", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.35f, 1f), new Vector2(24f, -138f), new Vector2(0f, -102f), TextAnchor.MiddleLeft);
            _hostPortInput = CreateInputField(_hostTabBody.transform, "HostPort", GameSettings.LastPort.ToString(),
                new Vector2(0.35f, 1f), new Vector2(0.65f, 1f), new Vector2(0f, -138f), new Vector2(-10f, -102f));

            _hostBotsLabel = CreateText(_hostTabBody.transform, "HBotsLbl", "FILL BOTS: 0", 18, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(24f, -186f), new Vector2(-10f, -150f), TextAnchor.MiddleLeft);
            CreateButton(_hostTabBody.transform, "HBotsDec", "-", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.5f, 1f), new Vector2(0.65f, 1f), new Vector2(10f, -186f), new Vector2(-4f, -150f),
                () => { _hostBots = Mathf.Max(0, _hostBots - 1); _hostBotsLabel.text = "FILL BOTS: " + _hostBots; });
            CreateButton(_hostTabBody.transform, "HBotsInc", "+", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.65f, 1f), new Vector2(0.80f, 1f), new Vector2(4f, -186f), new Vector2(-10f, -150f),
                () => { _hostBots = Mathf.Min(6, _hostBots + 1); _hostBotsLabel.text = "FILL BOTS: " + _hostBots; });

            _hostKillsLabel = CreateText(_hostTabBody.transform, "HKillsLbl", "TARGET KILLS: 15", 18, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(24f, -234f), new Vector2(-10f, -198f), TextAnchor.MiddleLeft);
            CreateButton(_hostTabBody.transform, "HKillsDec", "-", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.5f, 1f), new Vector2(0.65f, 1f), new Vector2(10f, -234f), new Vector2(-4f, -198f),
                () =>
                {
                    if (_hostMode == MatchMode.GunGame) return;
                    _hostKills = Mathf.Max(5, _hostKills - 5);
                    _hostKillsLabel.text = "TARGET KILLS: " + _hostKills;
                });
            CreateButton(_hostTabBody.transform, "HKillsInc", "+", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.65f, 1f), new Vector2(0.80f, 1f), new Vector2(4f, -234f), new Vector2(-10f, -198f),
                () =>
                {
                    if (_hostMode == MatchMode.GunGame) return;
                    _hostKills = Mathf.Min(50, _hostKills + 5);
                    _hostKillsLabel.text = "TARGET KILLS: " + _hostKills;
                });

            CreateButton(_hostTabBody.transform, "StartHost", "START UDP HOST SERVER", AccentAmber,
                new Vector2(0.2f, 0f), new Vector2(0.8f, 0f), new Vector2(0f, 20f), new Vector2(0f, 76f),
                OnStartHostClicked);
        }

        private void BuildJoinTab(Transform parent)
        {
            _joinTabBody = CreatePanel(parent, "JoinTab", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);

            CreateText(_joinTabBody.transform, "JoinDesc",
                "Enter the Host's Public IP, LAN IP, or Hostname and UDP Port to connect.",
                17, FontStyle.Normal, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -65f), new Vector2(-24f, -20f), TextAnchor.MiddleLeft);

            CreateText(_joinTabBody.transform, "IpLbl", "HOST IP / DOMAIN:", 19, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.36f, 1f), new Vector2(24f, -125f), new Vector2(0f, -85f), TextAnchor.MiddleLeft);
            _joinIpInput = CreateInputField(_joinTabBody.transform, "JoinIp", GameSettings.LastHostIp,
                new Vector2(0.36f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -125f), new Vector2(-10f, -85f));

            CreateText(_joinTabBody.transform, "PortLbl", "UDP PORT:", 19, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.36f, 1f), new Vector2(24f, -185f), new Vector2(0f, -145f), TextAnchor.MiddleLeft);
            _joinPortInput = CreateInputField(_joinTabBody.transform, "JoinPort", GameSettings.LastPort.ToString(),
                new Vector2(0.36f, 1f), new Vector2(0.65f, 1f), new Vector2(0f, -185f), new Vector2(-10f, -145f));

            CreateButton(_joinTabBody.transform, "StartJoin", "CONNECT VIA UDP", AccentGreen,
                new Vector2(0.2f, 0f), new Vector2(0.8f, 0f), new Vector2(0f, 28f), new Vector2(0f, 88f),
                OnJoinClicked);
        }

        private void SelectMenuTab(int index)
        {
            ProceduralAudio.Instance?.PlayUiClick();
            _soloTabBody.SetActive(index == 0);
            _hostTabBody.SetActive(index == 1);
            _joinTabBody.SetActive(index == 2);
        }

        private void OnStartHostClicked()
        {
            ProceduralAudio.Instance?.PlayUiClick();
            GameSettings.PlayerName = GameSettings.SanitizeName(_playerNameInput.text);
            GameSettings.SaveAndApply();

            if (!int.TryParse(_hostPortInput.text, out int port))
            {
                ShowConnectionStatus("Invalid UDP port number.", true);
                return;
            }

            if (!GameManager.Instance.StartHostMatch(port, _hostBots, _hostKills, _hostMode, out string err))
            {
                ShowConnectionStatus(err, true);
            }
        }

        private void OnJoinClicked()
        {
            ProceduralAudio.Instance?.PlayUiClick();
            GameSettings.PlayerName = GameSettings.SanitizeName(_playerNameInput.text);
            GameSettings.SaveAndApply();

            if (!int.TryParse(_joinPortInput.text, out int port))
            {
                ShowConnectionStatus("Invalid UDP port number.", true);
                return;
            }

            ShowConnectionStatus("Connecting to UDP server...", false);
            if (!GameManager.Instance.StartClientConnect(_joinIpInput.text, port, out string err))
            {
                ShowConnectionStatus(err, true);
            }
        }

        public void ShowConnectionStatus(string msg, bool isError)
        {
            if (_menuStatusText == null) return;
            _menuStatusText.text = msg;
            _menuStatusText.color = isError ? AccentRed : AccentCyan;
        }

        // --- SETTINGS MODAL ---

        private void BuildSettingsModal()
        {
            _settingsPanel = CreatePanel(_canvas.transform, "SettingsModal", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.78f));
            GameObject card = CreatePanel(_settingsPanel.transform, "SettingsCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-380f, -365f), new Vector2(380f, 365f), CardBg);

            CreateText(card.transform, "Title", "SETTINGS", 32, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -65f), new Vector2(-28f, -18f), TextAnchor.MiddleLeft);

            float y = -85f;
            _sensSlider = CreateSliderRow(card.transform, "Mouse Sensitivity", 0.2f, 5.0f, ref y, out _sensValText,
                v => { _sensValText.text = v.ToString("0.00"); });
            _invertYToggle = CreateToggleRow(card.transform, "Invert Y-Axis", ref y);
            _fovSlider = CreateSliderRow(card.transform, "Field of View", 60f, 110f, ref y, out _fovValText,
                v => { _fovValText.text = Mathf.RoundToInt(v).ToString(); });
            _masterVolSlider = CreateSliderRow(card.transform, "Master Volume", 0f, 1f, ref y, out _masterVolValText,
                v => { _masterVolValText.text = Mathf.RoundToInt(v * 100f) + "%"; });
            _sfxVolSlider = CreateSliderRow(card.transform, "SFX Volume", 0f, 1f, ref y, out _sfxVolValText,
                v => { _sfxVolValText.text = Mathf.RoundToInt(v * 100f) + "%"; });
            _musicVolSlider = CreateSliderRow(card.transform, "Music Volume", 0f, 1f, ref y, out _musicVolValText,
                v => { _musicVolValText.text = Mathf.RoundToInt(v * 100f) + "%"; });
            _fullscreenToggle = CreateToggleRow(card.transform, "Fullscreen Window", ref y);

            // Quality & Crosshair color cyclers
            CreateText(card.transform, "QualLbl", "Graphics Quality", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(28f, y - 36f), new Vector2(0f, y), TextAnchor.MiddleLeft);
            Button qBtn = CreateButton(card.transform, "QualBtn", "Medium", new Color(0.22f, 0.28f, 0.36f),
                new Vector2(0.48f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, y - 36f), new Vector2(-10f, y),
                () =>
                {
                    int maxQ = Mathf.Max(1, QualitySettings.names.Length);
                    _tempQuality = (_tempQuality + 1) % maxQ;
                    _qualityBtnText.text = QualitySettings.names[_tempQuality];
                });
            _qualityBtnText = qBtn.GetComponentInChildren<Text>();
            y -= 50f;

            CreateText(card.transform, "ChLbl", "Crosshair Color", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(28f, y - 36f), new Vector2(0f, y), TextAnchor.MiddleLeft);
            Button cBtn = CreateButton(card.transform, "ChBtn", "Cyan", new Color(0.22f, 0.28f, 0.36f),
                new Vector2(0.48f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, y - 36f), new Vector2(-10f, y),
                () =>
                {
                    _tempCrosshairIdx = (_tempCrosshairIdx + 1) % GameSettings.CrosshairColorNames.Length;
                    _crosshairBtnText.text = GameSettings.CrosshairColorNames[_tempCrosshairIdx];
                });
            _crosshairBtnText = cBtn.GetComponentInChildren<Text>();

            CreateButton(card.transform, "ResetDef", "RESET DEFAULTS", new Color(0.35f, 0.24f, 0.24f),
                new Vector2(0f, 0f), new Vector2(0.42f, 0f), new Vector2(28f, 24f), new Vector2(-8f, 76f),
                () => { GameSettings.ResetToDefaults(); SyncSettingsUiFromData(); });

            CreateButton(card.transform, "SaveClose", "SAVE & CLOSE", AccentGreen,
                new Vector2(0.45f, 0f), new Vector2(1f, 0f), new Vector2(8f, 24f), new Vector2(-28f, 76f),
                SaveAndCloseSettings);

            _settingsPanel.SetActive(false);
        }

        private void OpenSettings()
        {
            ProceduralAudio.Instance?.PlayUiClick();
            SyncSettingsUiFromData();
            _settingsOpen = true;
            _settingsPanel.SetActive(true);
        }

        private void SyncSettingsUiFromData()
        {
            _sensSlider.value = GameSettings.MouseSensitivity;
            _sensValText.text = GameSettings.MouseSensitivity.ToString("0.00");
            _invertYToggle.isOn = GameSettings.InvertY;
            _fovSlider.value = GameSettings.FieldOfView;
            _fovValText.text = Mathf.RoundToInt(GameSettings.FieldOfView).ToString();
            _masterVolSlider.value = GameSettings.MasterVolume;
            _masterVolValText.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%";
            _sfxVolSlider.value = GameSettings.SfxVolume;
            _sfxVolValText.text = Mathf.RoundToInt(GameSettings.SfxVolume * 100f) + "%";
            _musicVolSlider.value = GameSettings.MusicVolume;
            _musicVolValText.text = Mathf.RoundToInt(GameSettings.MusicVolume * 100f) + "%";
            _fullscreenToggle.isOn = GameSettings.Fullscreen;
            _tempQuality = Mathf.Clamp(GameSettings.QualityLevel, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            _qualityBtnText.text = QualitySettings.names.Length > 0 ? QualitySettings.names[_tempQuality] : "Default";
            _tempCrosshairIdx = GameSettings.CrosshairColorIndex;
            _crosshairBtnText.text = GameSettings.CrosshairColorNames[_tempCrosshairIdx];
        }

        private void SaveAndCloseSettings()
        {
            ProceduralAudio.Instance?.PlayUiClick();
            GameSettings.MouseSensitivity = _sensSlider.value;
            GameSettings.InvertY = _invertYToggle.isOn;
            GameSettings.FieldOfView = _fovSlider.value;
            GameSettings.MasterVolume = _masterVolSlider.value;
            GameSettings.SfxVolume = _sfxVolSlider.value;
            GameSettings.MusicVolume = _musicVolSlider.value;
            GameSettings.Fullscreen = _fullscreenToggle.isOn;
            GameSettings.QualityLevel = _tempQuality;
            GameSettings.CrosshairColorIndex = _tempCrosshairIdx;
            GameSettings.SaveAndApply();
            _settingsOpen = false;
            _settingsPanel.SetActive(false);
        }

        // --- CONTROLS & ARSENAL MODAL ---

        private void BuildGuideModal()
        {
            _guidePanel = CreatePanel(_canvas.transform, "GuideModal", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.78f));
            GameObject card = CreatePanel(_guidePanel.transform, "GuideCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-455f, -355f), new Vector2(455f, 355f), CardBg);

            CreateText(card.transform, "Title", "CONTROLS & 10-WEAPON ARSENAL", 28, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -60f), new Vector2(-28f, -16f), TextAnchor.MiddleLeft);

            string body =
                "CONTROLS: WASD Move | Shift Sprint | Space Jump | C/Ctrl Crouch | LMB Fire | RMB Aim/Scope | R Reload | 1/2/Wheel Swap | E Pickup | TAB Board | ESC Pause\n" +
                "MODES: DEATHMATCH (map pads + 5s dropped gun pickup on kill)  |  GUN GAME (advance through all 10 guns — 1 kill per weapon!)\n\n" +
                "ARSENAL (HEADSHOTS = 2x DAMAGE | REALISTIC RANGE FALLOFF):\n" +
                "  1. Sidearm P9      | 20 Body / 40 Head   | Range 65m  (SW Courtyard)\n" +
                "  2. Deagle .50      | 38 Body / 76 Head   | Range 80m  (West Wood Bridge)\n" +
                "  3. Kestrel SMG     | 14 Body / 28 Head   | Range 52m  (West Catwalk & East Yard)\n" +
                "  4. Vector-9 PDW    | 17 Body / 34 Head   | Range 58m  (NW Forest Flank)\n" +
                "  5. Breacher-12     | 15x9 / 30x9 Head    | Close 18m  (South Warehouse)\n" +
                "  6. Sweeper-12 Auto | 11x8 / 22x8 Head    | Close 18m  (SE Bunker Flank)\n" +
                "  7. VX-47 Carbine   | 24 Body / 48 Head   | Range 115m (Main Bridge & NE Yard)\n" +
                "  8. Titan LMG       | 21 Body / 42 Head   | Range 105m (North Mid Courtyard)\n" +
                "  9. Valkyrie DMR    | 42 Body / 84 Head   | Range 140m (East Steel Bridge)\n" +
                " 10. Longshot Mk.II  | 68 Body / 136 Head! | MAX 260m   (North Sniper Tower - 1-Tap Headshot!)";

            CreateText(card.transform, "GuideBody", body, 16, FontStyle.Normal, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(26f, 82f), new Vector2(-26f, -66f), TextAnchor.UpperLeft);

            CreateButton(card.transform, "CloseGuide", "CLOSE", AccentCyan,
                new Vector2(0.3f, 0f), new Vector2(0.7f, 0f), new Vector2(0f, 24f), new Vector2(0f, 74f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); _guideOpen = false; _guidePanel.SetActive(false); });

            _guidePanel.SetActive(false);
        }

        private void OpenGuide()
        {
            ProceduralAudio.Instance?.PlayUiClick();
            _guideOpen = true;
            _guidePanel.SetActive(true);
        }

        // --- IN-GAME HUD ---

        private void BuildHud()
        {
            _hudPanel = CreatePanel(_canvas.transform, "HUD", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);

            // Damage flash vignette
            GameObject flashGo = CreatePanel(_hudPanel.transform, "DamageFlash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.85f, 0.08f, 0.08f, 0f));
            _damageFlashImg = flashGo.GetComponent<Image>();
            _damageFlashImg.raycastTarget = false;

            // Low-HP subtle red screen-edge glow (Top, Right, Bottom, Left)
            _lowHpEdges[0] = CreateEdgeStrip(_hudPanel.transform, "LowHpTop", new Vector2(0f, 0.93f), new Vector2(1f, 1f), new Color(0.88f, 0.06f, 0.06f, 0f));
            _lowHpEdges[1] = CreateEdgeStrip(_hudPanel.transform, "LowHpRight", new Vector2(0.955f, 0f), new Vector2(1f, 1f), new Color(0.88f, 0.06f, 0.06f, 0f));
            _lowHpEdges[2] = CreateEdgeStrip(_hudPanel.transform, "LowHpBot", new Vector2(0f, 0f), new Vector2(1f, 0.07f), new Color(0.88f, 0.06f, 0.06f, 0f));
            _lowHpEdges[3] = CreateEdgeStrip(_hudPanel.transform, "LowHpLeft", new Vector2(0f, 0f), new Vector2(0.045f, 1f), new Color(0.88f, 0.06f, 0.06f, 0f));

            // Directional incoming hit indicators (Front=Top, Right, Back=Bot, Left)
            _dirDmgEdges[0] = CreateEdgeStrip(_hudPanel.transform, "DirDmgTop", new Vector2(0.28f, 0.91f), new Vector2(0.72f, 1f), new Color(1.0f, 0.14f, 0.10f, 0f));
            _dirDmgEdges[1] = CreateEdgeStrip(_hudPanel.transform, "DirDmgRight", new Vector2(0.93f, 0.25f), new Vector2(1f, 0.75f), new Color(1.0f, 0.14f, 0.10f, 0f));
            _dirDmgEdges[2] = CreateEdgeStrip(_hudPanel.transform, "DirDmgBot", new Vector2(0.28f, 0f), new Vector2(0.72f, 0.09f), new Color(1.0f, 0.14f, 0.10f, 0f));
            _dirDmgEdges[3] = CreateEdgeStrip(_hudPanel.transform, "DirDmgLeft", new Vector2(0f, 0.25f), new Vector2(0.07f, 0.75f), new Color(1.0f, 0.14f, 0.10f, 0f));

            _damageTakenToastText = CreateText(_hudPanel.transform, "DmgTakenToast", "", 20, FontStyle.Bold, AccentRed,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180f, -92f), new Vector2(180f, -56f), TextAnchor.MiddleCenter);

            // Sniper Scope Overlay
            _sniperScopeRoot = CreatePanel(_hudPanel.transform, "SniperScope", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            // Outer dark bands framing center square
            CreatePanel(_sniperScopeRoot.transform, "Top", new Vector2(0f, 0.78f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, Color.black);
            CreatePanel(_sniperScopeRoot.transform, "Bot", new Vector2(0f, 0f), new Vector2(1f, 0.22f), Vector2.zero, Vector2.zero, Color.black);
            CreatePanel(_sniperScopeRoot.transform, "Left", new Vector2(0f, 0.22f), new Vector2(0.32f, 0.78f), Vector2.zero, Vector2.zero, Color.black);
            CreatePanel(_sniperScopeRoot.transform, "Right", new Vector2(0.68f, 0.22f), new Vector2(1f, 0.78f), Vector2.zero, Vector2.zero, Color.black);
            CreatePanel(_sniperScopeRoot.transform, "HLine", new Vector2(0.32f, 0.5f), new Vector2(0.68f, 0.5f), new Vector2(0f, -1f), new Vector2(0f, 1f), new Color(0f, 0f, 0f, 0.9f));
            CreatePanel(_sniperScopeRoot.transform, "VLine", new Vector2(0.5f, 0.22f), new Vector2(0.5f, 0.78f), new Vector2(-1f, 0f), new Vector2(1f, 0f), new Color(0f, 0f, 0f, 0.9f));
            CreatePanel(_sniperScopeRoot.transform, "Dot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-3f, -3f), new Vector2(3f, 3f), AccentRed);
            _sniperScopeRoot.SetActive(false);

            // Dynamic Crosshair
            _crosshairRoot = CreatePanel(_hudPanel.transform, "Crosshair", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-40f, -40f), new Vector2(40f, 40f), Color.clear);
            _crosshairTicks[0] = CreatePanel(_crosshairRoot.transform, "Up", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, 8f), new Vector2(1.5f, 20f), Color.cyan).GetComponent<RectTransform>();
            _crosshairTicks[1] = CreatePanel(_crosshairRoot.transform, "Down", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, -20f), new Vector2(1.5f, -8f), Color.cyan).GetComponent<RectTransform>();
            _crosshairTicks[2] = CreatePanel(_crosshairRoot.transform, "Left", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-20f, -1.5f), new Vector2(-8f, 1.5f), Color.cyan).GetComponent<RectTransform>();
            _crosshairTicks[3] = CreatePanel(_crosshairRoot.transform, "Right", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8f, -1.5f), new Vector2(20f, 1.5f), Color.cyan).GetComponent<RectTransform>();
            CreatePanel(_crosshairRoot.transform, "CenterDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2f, -2f), new Vector2(2f, 2f), Color.white);

            // Hitmarker X
            _hitmarkerRoot = CreatePanel(_hudPanel.transform, "Hitmarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-30f, -30f), new Vector2(30f, 30f), Color.clear);
            float[] angles = { 45f, -45f, 135f, -135f };
            for (int i = 0; i < 4; i++)
            {
                GameObject bar = CreatePanel(_hitmarkerRoot.transform, "HM_" + i, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, 8f), new Vector2(1.5f, 22f), Color.white);
                bar.transform.localRotation = Quaternion.Euler(0f, 0f, angles[i]);
                _hitmarkerBars[i] = bar.GetComponent<Image>();
            }
            _hitmarkerRoot.SetActive(false);

            _headshotToastText = CreateText(_hudPanel.transform, "HeadshotToast", "", 22, FontStyle.Bold, AccentAmber,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180f, 34f), new Vector2(180f, 70f), TextAnchor.MiddleCenter);

            // Top-Left Kill Counter & Net Badge
            GameObject tlBox = CreatePanel(_hudPanel.transform, "KillBox", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -124f), new Vector2(410f, -20f), BgDark);
            _killCounterText = CreateText(tlBox.transform, "KillCounter", "KILLS: 0 / 15   |   DEATHS: 0", 23, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -6f), TextAnchor.MiddleLeft);
            _netBadgeText = CreateText(tlBox.transform, "NetBadge", "SOLO PRACTICE  |  [TAB] SCOREBOARD  |  [ESC] MENU", 15, FontStyle.Normal, AccentCyan,
                new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(16f, 6f), new Vector2(-16f, 0f), TextAnchor.MiddleLeft);

            // Top-Right Kill Feed
            GameObject trBox = CreatePanel(_hudPanel.transform, "KillFeedBox", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-460f, -190f), new Vector2(-24f, -20f), new Color(0.05f, 0.07f, 0.1f, 0.55f));
            _killFeedText = CreateText(trBox.transform, "KillFeedText", "", 17, FontStyle.Bold, Color.white,
                Vector2.zero, Vector2.one, new Vector2(12f, 8f), new Vector2(-12f, -8f), TextAnchor.UpperRight);

            // Bottom-Left Health & Stance
            GameObject blBox = CreatePanel(_hudPanel.transform, "HealthBox", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(345f, 118f), BgDark);
            _hpText = CreateText(blBox.transform, "HpNum", "HP  100", 28, FontStyle.Bold, Color.white,
                new Vector2(0f, 0.42f), new Vector2(0.62f, 1f), new Vector2(16f, 0f), new Vector2(0f, -6f), TextAnchor.MiddleLeft);
            _stanceText = CreateText(blBox.transform, "StanceTxt", "STAND", 15, FontStyle.Bold, AccentCyan,
                new Vector2(0.60f, 0.44f), new Vector2(1f, 1f), new Vector2(0f, 0f), new Vector2(-16f, -6f), TextAnchor.MiddleRight);
            GameObject hpTrack = CreatePanel(blBox.transform, "HpTrack", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 16f), new Vector2(-16f, 34f), new Color(0.15f, 0.17f, 0.2f));
            GameObject hpFill = CreatePanel(hpTrack.transform, "HpFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentGreen);
            _hpBarFill = hpFill.GetComponent<Image>();

            // Bottom-Right Weapon & Ammo
            GameObject brBox = CreatePanel(_hudPanel.transform, "AmmoBox", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-390f, 24f), new Vector2(-24f, 134f), BgDark);
            _weaponNameText = CreateText(brBox.transform, "WepName", "SIDEARM P9", 22, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 0.62f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -6f), TextAnchor.MiddleRight);
            _slotsText = CreateText(brBox.transform, "Slots", "[1] ---   [2] PISTOL", 15, FontStyle.Normal, new Color(0.75f, 0.8f, 0.88f),
                new Vector2(0f, 0.36f), new Vector2(0.52f, 0.68f), new Vector2(16f, 0f), new Vector2(0f, 0f), TextAnchor.MiddleLeft);
            _ammoText = CreateText(brBox.transform, "AmmoNum", "12 / 60", 34, FontStyle.Bold, Color.white,
                new Vector2(0.45f, 0.08f), new Vector2(1f, 0.68f), new Vector2(0f, 8f), new Vector2(-16f, 0f), TextAnchor.MiddleRight);

            _reloadBarRoot = CreatePanel(brBox.transform, "ReloadTrack", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 8f), new Vector2(-16f, 18f), new Color(0.2f, 0.22f, 0.26f));
            GameObject rFill = CreatePanel(_reloadBarRoot.transform, "ReloadFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentCyan);
            _reloadBarFill = rFill.GetComponent<Image>();
            _reloadBarRoot.SetActive(false);

            // Pickup Prompt
            _pickupPromptText = CreateText(_hudPanel.transform, "PickupPrompt", "", 22, FontStyle.Bold, AccentCyan,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-280f, 120f), new Vector2(280f, 165f), TextAnchor.MiddleCenter);

            // Death Overlay
            _deathOverlay = CreatePanel(_hudPanel.transform, "DeathOverlay", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340f, -90f), new Vector2(340f, 90f), BgDark);
            _deathReasonText = CreateText(_deathOverlay.transform, "DeathReason", "ELIMINATED", 24, FontStyle.Bold, AccentRed,
                new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -10f), TextAnchor.MiddleCenter);
            _respawnCountdownText = CreateText(_deathOverlay.transform, "RespawnTimer", "Respawning in 3.0s...", 20, FontStyle.Normal, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(16f, 10f), new Vector2(-16f, 0f), TextAnchor.MiddleCenter);
            _deathOverlay.SetActive(false);

            _hudPanel.SetActive(false);
        }

        // --- PAUSE PANEL ---

        private void BuildPausePanel()
        {
            _pausePanel = CreatePanel(_canvas.transform, "PauseModal", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.70f));
            GameObject card = CreatePanel(_pausePanel.transform, "PauseCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-330f, -290f), new Vector2(330f, 290f), CardBg);

            CreateText(card.transform, "Title", "MATCH PAUSED", 32, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -65f), new Vector2(-24f, -18f), TextAnchor.MiddleCenter);

            _pauseNetInfoText = CreateText(card.transform, "NetInfo", "", 16, FontStyle.Normal, AccentCyan,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -155f), new Vector2(-24f, -72f), TextAnchor.UpperCenter);

            // Optional NAT Hole Punch helper row
            _punchPeerInput = CreateInputField(card.transform, "PunchPeerIp", "Peer Public IP:Port",
                new Vector2(0f, 1f), new Vector2(0.66f, 1f), new Vector2(24f, -205f), new Vector2(-6f, -165f));
            CreateButton(card.transform, "BtnPunch", "PUNCH NAT", new Color(0.24f, 0.42f, 0.52f),
                new Vector2(0.66f, 1f), new Vector2(1f, 1f), new Vector2(6f, -205f), new Vector2(-24f, -165f),
                () =>
                {
                    if (UdpNetworkManager.Instance.SendPunchPacket(_punchPeerInput.text, out string st))
                        _punchStatusText.text = st;
                    else
                        _punchStatusText.text = st;
                });
            _punchStatusText = CreateText(card.transform, "PunchSt", "", 14, FontStyle.Normal, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -230f), new Vector2(-24f, -207f), TextAnchor.MiddleCenter);

            CreateButton(card.transform, "BtnResume", "RESUME MATCH", AccentGreen,
                new Vector2(0.15f, 0f), new Vector2(0.85f, 0f), new Vector2(0f, 250f), new Vector2(0f, 302f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.TogglePause(); });

            CreateButton(card.transform, "BtnPauseSettings", "SETTINGS", new Color(0.24f, 0.30f, 0.38f),
                new Vector2(0.15f, 0f), new Vector2(0.85f, 0f), new Vector2(0f, 186f), new Vector2(0f, 238f),
                OpenSettings);

            CreateButton(card.transform, "BtnPauseGuide", "CONTROLS & GUNS", new Color(0.24f, 0.30f, 0.38f),
                new Vector2(0.15f, 0f), new Vector2(0.85f, 0f), new Vector2(0f, 122f), new Vector2(0f, 174f),
                OpenGuide);

            CreateButton(card.transform, "BtnLeave", "LEAVE TO MENU", AccentAmber,
                new Vector2(0.15f, 0f), new Vector2(0.49f, 0f), new Vector2(0f, 40f), new Vector2(-6f, 94f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.LeaveMatchToMenu(); });

            CreateButton(card.transform, "BtnQuitPause", "QUIT GAME", AccentRed,
                new Vector2(0.51f, 0f), new Vector2(0.85f, 0f), new Vector2(6f, 40f), new Vector2(0f, 94f),
                QuitGame);

            _pausePanel.SetActive(false);
        }

        private void RefreshPauseNetInfo()
        {
            if (_pauseNetInfoText == null || UdpNetworkManager.Instance == null) return;
            UdpNetworkManager net = UdpNetworkManager.Instance;
            if (net.Role == NetworkRole.Host)
            {
                _pauseNetInfoText.text =
                    $"HOSTING UDP PORT {net.BoundPort}  |  Players: {GameManager.Instance.AllAvatars.Count}\n" +
                    $"LAN IP: {net.LocalLanIp}:{net.BoundPort}  |  STUN Public: {net.PublicEndPointText}\n" +
                    $"{net.UpnpStatusText}";
            }
            else if (net.Role == NetworkRole.Client)
            {
                _pauseNetInfoText.text =
                    $"CONNECTED TO HOST VIA UDP  |  Ping: {net.CurrentPingMs} ms\n" +
                    $"Your STUN Endpoint: {net.PublicEndPointText}";
            }
            else
            {
                _pauseNetInfoText.text = "SOLO PRACTICE MODE";
            }
        }

        // --- TAB SCOREBOARD ---

        private void BuildScoreboardPanel()
        {
            _scoreboardPanel = CreatePanel(_canvas.transform, "Scoreboard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-380f, -240f), new Vector2(380f, 240f), BgDark);

            CreateText(_scoreboardPanel.transform, "SbTitle", "SCOREBOARD  (HEADSHOTS = 2x DAMAGE)", 22, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -52f), new Vector2(-20f, -12f), TextAnchor.MiddleCenter);

            _scoreboardBodyText = CreateText(_scoreboardPanel.transform, "SbBody", "", 19, FontStyle.Normal, Color.white,
                Vector2.zero, Vector2.one, new Vector2(24f, 20f), new Vector2(-24f, -60f), TextAnchor.UpperLeft);

            _scoreboardPanel.SetActive(false);
        }

        // --- MATCH OVER PANEL ---

        private void BuildMatchOverPanel()
        {
            _matchOverPanel = CreatePanel(_canvas.transform, "MatchOverModal", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.78f));
            GameObject card = CreatePanel(_matchOverPanel.transform, "MatchOverCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-380f, -290f), new Vector2(380f, 290f), CardBg);

            _matchOverWinnerText = CreateText(card.transform, "WinnerTxt", "MATCH COMPLETE", 34, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -80f), new Vector2(-24f, -20f), TextAnchor.MiddleCenter);

            _matchOverBoardText = CreateText(card.transform, "FinalBoard", "", 19, FontStyle.Normal, Color.white,
                Vector2.zero, Vector2.one, new Vector2(30f, 100f), new Vector2(-30f, -90f), TextAnchor.UpperLeft);

            _rematchBtn = CreateButton(card.transform, "BtnRematch", "PLAY AGAIN", AccentGreen,
                new Vector2(0.12f, 0f), new Vector2(0.48f, 0f), new Vector2(0f, 26f), new Vector2(0f, 82f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.RestartOrRematch(); });

            CreateButton(card.transform, "BtnReturnMenu", "MAIN MENU", AccentCyan,
                new Vector2(0.52f, 0f), new Vector2(0.88f, 0f), new Vector2(0f, 26f), new Vector2(0f, 82f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.LeaveMatchToMenu(); });

            _matchOverPanel.SetActive(false);
        }

        // --- FRAME UPDATE ---

        private void Update()
        {
            if (GameManager.Instance == null) return;

            MatchPhase phase = GameManager.Instance.Phase;
            bool inMenu = phase == MatchPhase.Menu || phase == MatchPhase.Connecting;
            bool inGame = phase == MatchPhase.Playing || phase == MatchPhase.Paused;

            _mainMenuPanel.SetActive(inMenu && !_settingsOpen && !_guideOpen);
            _hudPanel.SetActive(inGame);
            _pausePanel.SetActive(phase == MatchPhase.Paused && !_settingsOpen && !_guideOpen);
            _matchOverPanel.SetActive(phase == MatchPhase.MatchOver);

            if (phase == MatchPhase.Paused)
            {
                RefreshPauseNetInfo();
                bool showPunch = UdpNetworkManager.Instance != null && UdpNetworkManager.Instance.Role != NetworkRole.Solo;
                _punchPeerInput.gameObject.SetActive(showPunch);
            }

            if (inGame)
            {
                UpdateHud();
                bool showBoard = Input.GetKey(KeyCode.Tab) && phase == MatchPhase.Playing;
                _scoreboardPanel.SetActive(showBoard);
                if (showBoard) _scoreboardBodyText.text = BuildScoreboardString();
            }
            else
            {
                _scoreboardPanel.SetActive(false);
            }

            if (phase == MatchPhase.MatchOver)
            {
                _matchOverWinnerText.text = $"WINNER: {GameManager.Instance.WinnerName.ToUpperInvariant()}";
                _matchOverBoardText.text = BuildScoreboardString();
                bool canRematch = UdpNetworkManager.Instance.Role != NetworkRole.Client;
                _rematchBtn.gameObject.SetActive(canRematch);
            }
        }

        private void UpdateHud()
        {
            PlayerAvatar local = GameManager.Instance.LocalAvatar;
            FirstPersonController ctrl = GameManager.Instance.LocalController;

            // Hitmarker fade
            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer -= Time.deltaTime;
                if (_hitmarkerTimer <= 0f)
                {
                    _hitmarkerRoot.SetActive(false);
                    _headshotToastText.text = "";
                }
            }

            // Damage flash & directional hit fade
            if (_damageFlashAlpha > 0f)
            {
                _damageFlashAlpha = Mathf.MoveTowards(_damageFlashAlpha, 0f, 1.8f * Time.deltaTime);
                Color fc = _damageFlashImg.color;
                fc.a = _damageFlashAlpha;
                _damageFlashImg.color = fc;
            }

            for (int i = 0; i < 4; i++)
            {
                if (_dirDmgAlphas[i] > 0f)
                {
                    _dirDmgAlphas[i] = Mathf.MoveTowards(_dirDmgAlphas[i], 0f, 1.35f * Time.deltaTime);
                    Color c = _dirDmgEdges[i].color;
                    c.a = _dirDmgAlphas[i];
                    _dirDmgEdges[i].color = c;
                }
            }

            if (_damageTakenToastTimer > 0f)
            {
                _damageTakenToastTimer -= Time.deltaTime;
                if (_damageTakenToastTimer <= 0f) _damageTakenToastText.text = "";
            }

            if (local != null)
            {
                // Low-HP subtle red edge pulse when health <= 40
                float lowHpAlpha = 0f;
                if (!local.IsDead && local.Health > 0 && local.Health <= 40)
                {
                    float severity = Mathf.InverseLerp(40f, 10f, local.Health);
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 6.5f);
                    lowHpAlpha = (0.14f + 0.24f * severity) * pulse;
                }
                for (int i = 0; i < 4; i++)
                {
                    Color lc = _lowHpEdges[i].color;
                    lc.a = lowHpAlpha;
                    _lowHpEdges[i].color = lc;
                }
                // Kill counter
                int leaderKills = 0;
                string leaderName = local.PlayerName;
                foreach (PlayerAvatar av in GameManager.Instance.AllAvatars)
                {
                    if (av != null && av.Kills > leaderKills)
                    {
                        leaderKills = av.Kills;
                        leaderName = av.PlayerName;
                    }
                }
                bool isGunGame = GameManager.Instance.Mode == MatchMode.GunGame;
                _killCounterText.text = isGunGame
                    ? $"GUN GAME: {local.Kills + 1} / {GameManager.Instance.TargetKills}   |   DEATHS: {local.Deaths}"
                    : $"KILLS: {local.Kills} / {GameManager.Instance.TargetKills}   |   DEATHS: {local.Deaths}";

                UdpNetworkManager net = UdpNetworkManager.Instance;
                string modeTag = isGunGame ? "GUN GAME" : "DM";
                if (net.Role == NetworkRole.Host)
                    _netBadgeText.text = $"[{modeTag}] HOST :{net.BoundPort}  |  LEADER: {leaderName} ({leaderKills})  |  [TAB] BOARD";
                else if (net.Role == NetworkRole.Client)
                    _netBadgeText.text = $"[{modeTag}] PING: {net.CurrentPingMs} ms  |  LEADER: {leaderName} ({leaderKills})  |  [TAB] BOARD";
                else
                    _netBadgeText.text = $"[{modeTag}] SOLO  |  LEADER: {leaderName} ({leaderKills})  |  [TAB] BOARD  |  [ESC] PAUSE";

                // Health & stance
                _hpText.text = $"HP  {local.Health}";
                float hpRatio = Mathf.Clamp01(local.Health / 100f);
                _hpBarFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
                _hpBarFill.color = local.Health > 50 ? AccentGreen : (local.Health > 25 ? AccentAmber : AccentRed);

                if (ctrl != null && !local.IsDead)
                {
                    _stanceText.text = ctrl.IsCrouching ? "CROUCH" : (ctrl.IsSprinting ? "SPRINT" : "STAND");
                    _stanceText.color = ctrl.IsCrouching ? AccentAmber : (ctrl.IsSprinting ? AccentGreen : AccentCyan);
                }
                else
                {
                    _stanceText.text = "---";
                }

                // Death overlay
                _deathOverlay.SetActive(local.IsDead);
                if (local.IsDead)
                {
                    _deathReasonText.text = GameManager.Instance.LastDeathBanner;
                    _respawnCountdownText.text = $"Respawning in {GameManager.Instance.LocalRespawnRemaining:0.0}s...";
                }
            }

            // Kill feed
            if (GameManager.Instance.KillFeed.Count > 0)
            {
                var sb = new System.Text.StringBuilder();
                foreach (KillFeedItem item in GameManager.Instance.KillFeed)
                {
                    string hs = item.IsHeadshot ? " <color=#FFB830>[HEADSHOT x2]</color>" : "";
                    sb.AppendLine($"{item.KillerName}  [{item.WeaponTag}]{hs}  {item.VictimName}");
                }
                _killFeedText.text = sb.ToString();
            }
            else
            {
                _killFeedText.text = "";
            }

            // Weapon, Ammo, Scope, Dynamic Crosshair & Pickup prompt
            if (ctrl != null && local != null && !local.IsDead)
            {
                WeaponSpec spec = ctrl.CurrentSpec;
                _weaponNameText.text = spec.DisplayName.ToUpperInvariant();
                if (GameManager.Instance.Mode == MatchMode.GunGame)
                {
                    int tier = local.Kills + 1;
                    string nextTag = tier < WeaponDatabase.GunGameOrder.Length
                        ? WeaponDatabase.Get(WeaponDatabase.GunGameOrder[tier]).ShortTag
                        : "VICTORY!";
                    _slotsText.text = $"TIER {tier}/10  |  NEXT: {nextTag}";
                }
                else
                {
                    string p1 = ctrl.PrimarySlotState != null ? WeaponDatabase.Get(ctrl.PrimarySlotState.Id).ShortTag : "---";
                    string p2 = ctrl.SecondarySlotState != null ? WeaponDatabase.Get(ctrl.SecondarySlotState.Id).ShortTag : "PISTOL";
                    _slotsText.text = $"[1] {p1}   [2] {p2}";
                }

                var active = ctrl.ActiveSlotState;
                _ammoText.text = active != null ? $"{active.Mag} / {active.Reserve}" : "0 / 0";

                _reloadBarRoot.SetActive(ctrl.IsReloading);
                if (ctrl.IsReloading)
                {
                    _reloadBarFill.rectTransform.anchorMax = new Vector2(ctrl.ReloadProgress, 1f);
                    _ammoText.text = "RELOADING...";
                }

                bool scoped = ctrl.IsSniperScoped;
                bool showHipCrosshair = !scoped && !ctrl.IsAds;
                _sniperScopeRoot.SetActive(scoped);
                _crosshairRoot.SetActive(showHipCrosshair);

                if (showHipCrosshair)
                {
                    Color chCol = GameSettings.CurrentCrosshairColor;
                    float gap = 8f + ctrl.CurrentSpreadFactor * 16f + (ctrl.IsAds ? -4f : 0f);
                    gap = Mathf.Max(4f, gap);
                    float len = 11f;
                    _crosshairTicks[0].anchoredPosition = new Vector2(0f, gap + len * 0.5f);
                    _crosshairTicks[1].anchoredPosition = new Vector2(0f, -(gap + len * 0.5f));
                    _crosshairTicks[2].anchoredPosition = new Vector2(-(gap + len * 0.5f), 0f);
                    _crosshairTicks[3].anchoredPosition = new Vector2(gap + len * 0.5f, 0f);
                    foreach (RectTransform rt in _crosshairTicks)
                    {
                        rt.GetComponent<Image>().color = chCol;
                    }
                }

                // Nearby spawner or 5-second dropped weapon prompt
                string prompt = "";
                if (GameManager.Instance.Mode == MatchMode.Deathmatch)
                {
                    foreach (DroppedWeaponPickup drop in DroppedWeaponPickup.AllDrops)
                    {
                        if (drop == null) continue;
                        if (Vector3.Distance(local.transform.position, drop.transform.position) <= 2.4f)
                        {
                            WeaponSpec dSpec = WeaponDatabase.Get(drop.Weapon);
                            prompt = $"Walk over / [E] Take {dSpec.DisplayName} ({drop.TimeRemaining:0.0}s)";
                            break;
                        }
                    }

                    if (string.IsNullOrEmpty(prompt))
                    {
                        foreach (WeaponSpawner ws in WeaponSpawner.AllSpawners)
                        {
                            if (!ws.IsAvailable) continue;
                            if (Vector3.Distance(local.transform.position, ws.transform.position) <= 2.6f)
                            {
                                WeaponSpec wsSpec = WeaponDatabase.Get(ws.Weapon);
                                prompt = ctrl.HasWeaponEquippedOrSlotted(ws.Weapon)
                                    ? $"[E] Refill {wsSpec.DisplayName} Ammo"
                                    : $"Walk over / [E] Pick up {wsSpec.DisplayName} (Headshot: {wsSpec.HeadshotDamage} dmg)";
                                break;
                            }
                        }
                    }
                }
                _pickupPromptText.text = prompt;
            }
            else
            {
                _sniperScopeRoot.SetActive(false);
                _crosshairRoot.SetActive(false);
                _pickupPromptText.text = "";
            }
        }

        private string BuildScoreboardString()
        {
            var list = new List<PlayerAvatar>(GameManager.Instance.AllAvatars);
            list.Sort((a, b) =>
            {
                int cmp = b.Kills.CompareTo(a.Kills);
                return cmp != 0 ? cmp : a.Deaths.CompareTo(b.Deaths);
            });

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"{"#",-3} {"OPERATOR",-20} {"KILLS",7} {"DEATHS",8} {"K/D",7} {"PING",7}");
            sb.AppendLine(new string('-', 58));

            for (int i = 0; i < list.Count; i++)
            {
                PlayerAvatar av = list[i];
                if (av == null) continue;
                float kd = av.Deaths == 0 ? av.Kills : (float)av.Kills / av.Deaths;
                string pingStr = av.IsBot ? "BOT" : (av.IsLocal && UdpNetworkManager.Instance.Role == NetworkRole.Client
                    ? UdpNetworkManager.Instance.CurrentPingMs + "ms"
                    : av.PingMs + "ms");
                string marker = av.IsLocal ? "*" : " ";
                sb.AppendLine($"{i + 1,-3} {marker + av.PlayerName,-20} {av.Kills,7} {av.Deaths,8} {kd,7:0.00} {pingStr,7}");
            }
            return sb.ToString();
        }

        public void TriggerHitmarker(bool isHeadshot, int damage)
        {
            _wasHeadshotHit = isHeadshot;
            _hitmarkerTimer = isHeadshot ? 0.28f : 0.14f;
            _hitmarkerRoot.SetActive(true);
            Color col = _wasHeadshotHit ? AccentAmber : Color.white;
            foreach (Image img in _hitmarkerBars)
            {
                img.color = col;
                img.rectTransform.sizeDelta = _wasHeadshotHit ? new Vector2(4.5f, 18f) : new Vector2(3f, 13f);
            }
            _headshotToastText.text = isHeadshot ? $"HEADSHOT x2! (-{damage})" : "";
        }

        public void TriggerDamageFlash(Vector3 attackerWorldPos, int damage, bool isHeadshot)
        {
            _damageFlashAlpha = isHeadshot ? 0.56f : 0.42f;
            _damageTakenToastText.text = isHeadshot ? $"HEADSHOT HIT! (-{damage})" : $"HIT! (-{damage})";
            _damageTakenToastTimer = 0.75f;

            FirstPersonController ctrl = GameManager.Instance != null ? GameManager.Instance.LocalController : null;
            if (ctrl != null)
            {
                Vector3 toAttacker = attackerWorldPos - ctrl.transform.position;
                toAttacker.y = 0f;
                if (toAttacker.sqrMagnitude > 0.01f)
                {
                    float angle = Vector3.SignedAngle(ctrl.transform.forward, toAttacker.normalized, Vector3.up);
                    // 0 = Front(Top), +90 = Right, +/-180 = Back(Bot), -90 = Left
                    if (angle >= -45f && angle <= 45f) _dirDmgAlphas[0] = 0.72f;
                    else if (angle > 45f && angle < 135f) _dirDmgAlphas[1] = 0.72f;
                    else if (angle <= -45f && angle > -135f) _dirDmgAlphas[3] = 0.72f;
                    else _dirDmgAlphas[2] = 0.72f;
                }
            }
        }

        private static Image CreateEdgeStrip(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color)
        {
            GameObject go = CreatePanel(parent, name, anchorMin, anchorMax, Vector2.zero, Vector2.zero, color);
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        private static void QuitGame()
        {
            ProceduralAudio.Instance?.PlayUiClick();
            Application.Quit();
        }

        // --- UI FACTORY HELPERS ---

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var img = go.AddComponent<Image>();
            img.color = color;
            img.raycastTarget = color.a > 0.01f;
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, FontStyle style, Color color,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, TextAnchor align)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.supportRichText = true;
            txt.raycastTarget = false;
            return txt;
        }

        private Button CreateButton(Transform parent, string name, string label, Color bgColor,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Action onClick)
        {
            GameObject go = CreatePanel(parent, name, anchorMin, anchorMax, offsetMin, offsetMax, bgColor);
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            ColorBlock cb = btn.colors;
            cb.highlightedColor = Color.Lerp(bgColor, Color.white, 0.22f);
            cb.pressedColor = Color.Lerp(bgColor, Color.black, 0.22f);
            btn.colors = cb;
            btn.onClick.AddListener(() => onClick?.Invoke());

            CreateText(go.transform, "Label", label, 18, FontStyle.Bold, Color.white,
                Vector2.zero, Vector2.one, new Vector2(8f, 4f), new Vector2(-8f, -4f), TextAnchor.MiddleCenter);
            return btn;
        }

        private InputField CreateInputField(Transform parent, string name, string initialText,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            GameObject go = CreatePanel(parent, name, anchorMin, anchorMax, offsetMin, offsetMax, new Color(0.05f, 0.07f, 0.10f, 1f));
            Text txt = CreateText(go.transform, "Text", initialText, 18, FontStyle.Normal, Color.white,
                Vector2.zero, Vector2.one, new Vector2(10f, 4f), new Vector2(-10f, -4f), TextAnchor.MiddleLeft);
            txt.supportRichText = false;

            var input = go.AddComponent<InputField>();
            input.targetGraphic = go.GetComponent<Image>();
            input.textComponent = txt;
            input.text = initialText;
            return input;
        }

        private Slider CreateSliderRow(Transform parent, string label, float min, float max, ref float y, out Text valueText, Action<float> onChanged)
        {
            CreateText(parent, label + "_Lbl", label, 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(28f, y - 34f), new Vector2(0f, y), TextAnchor.MiddleLeft);

            var sliderGo = new GameObject(label + "_Slider");
            sliderGo.transform.SetParent(parent, false);
            var rt = sliderGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.46f, 1f);
            rt.anchorMax = new Vector2(0.84f, 1f);
            rt.offsetMin = new Vector2(0f, y - 28f);
            rt.offsetMax = new Vector2(0f, y - 6f);

            GameObject bg = CreatePanel(sliderGo.transform, "Bg", Vector2.zero, Vector2.one, new Vector2(0f, 6f), new Vector2(0f, -6f), new Color(0.2f, 0.24f, 0.3f));
            GameObject fillArea = CreatePanel(sliderGo.transform, "FillArea", Vector2.zero, Vector2.one, new Vector2(0f, 6f), new Vector2(0f, -6f), Color.clear);
            GameObject fill = CreatePanel(fillArea.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentCyan);
            GameObject handleArea = CreatePanel(sliderGo.transform, "HandleArea", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            GameObject handle = CreatePanel(handleArea.transform, "Handle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-9f, -12f), new Vector2(9f, 12f), AccentAmber);

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min;
            slider.maxValue = max;
            _ = bg;

            valueText = CreateText(parent, label + "_Val", "", 17, FontStyle.Bold, AccentCyan,
                new Vector2(0.85f, 1f), new Vector2(0.97f, 1f), new Vector2(4f, y - 34f), new Vector2(-10f, y), TextAnchor.MiddleRight);

            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            y -= 48f;
            return slider;
        }

        private Toggle CreateToggleRow(Transform parent, string label, ref float y)
        {
            CreateText(parent, label + "_Lbl", label, 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(28f, y - 34f), new Vector2(0f, y), TextAnchor.MiddleLeft);

            GameObject box = CreatePanel(parent, label + "_Toggle", new Vector2(0.46f, 1f), new Vector2(0.46f, 1f), new Vector2(0f, y - 30f), new Vector2(32f, y - 2f), new Color(0.2f, 0.24f, 0.3f));
            GameObject check = CreatePanel(box.transform, "Check", new Vector2(0.18f, 0.18f), new Vector2(0.82f, 0.82f), Vector2.zero, Vector2.zero, AccentGreen);

            var toggle = box.AddComponent<Toggle>();
            toggle.targetGraphic = box.GetComponent<Image>();
            toggle.graphic = check.GetComponent<Image>();

            y -= 48f;
            return toggle;
        }
    }
}
