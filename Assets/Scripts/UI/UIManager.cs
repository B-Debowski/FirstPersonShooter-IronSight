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
    /// Main Menu (Solo, Host UDP, Join UDP + 4 Game Modes + Team Select + Coins),
    /// Skin Shop Modal (with 20..100-win skins and Promo Code SHOGUN1000),
    /// Settings Modal, Controls/Arsenal Guide, In-Game HUD (Team/Laptop Matrix HUD, Katana melee,
    /// Kill Counter, Kill Feed, Low-HP & Directional Hit indicators), Pause Menu (with Team Switch & NAT),
    /// Scoreboard, and Match Over screen (+50$ win reward).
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
        private static readonly Color TeamBlueCol = new Color(0.24f, 0.58f, 0.98f, 1f);
        private static readonly Color TeamRedCol = new Color(0.92f, 0.26f, 0.24f, 1f);

        private static readonly string[] ModeLabels =
        {
            "DEATHMATCH (FFA)",
            "GUN GAME (10 GUNS)",
            "TEAM DEATHMATCH",
            "LAPTOP CAPTURE (MATRIX)"
        };

        private Font _font;
        private Canvas _canvas;

        // Major panels
        private GameObject _mainMenuPanel;
        private GameObject _soloTabBody;
        private GameObject _hostTabBody;
        private GameObject _joinTabBody;
        private GameObject _shopPanel;
        private GameObject _settingsPanel;
        private GameObject _guidePanel;
        private GameObject _hudPanel;
        private GameObject _pausePanel;
        private GameObject _scoreboardPanel;
        private GameObject _matchOverPanel;

        // Main menu inputs & state
        private Text _menuCoinsText;
        private InputField _playerNameInput;
        private InputField _hostPortInput;
        private InputField _joinIpInput;
        private InputField _joinPortInput;
        private Text _menuStatusText;
        private Text _soloBotsLabel;
        private Text _soloKillsLabel;
        private Text _soloModeBtnText;
        private Text _soloTeamBtnText;
        private Text _hostBotsLabel;
        private Text _hostKillsLabel;
        private Text _hostModeBtnText;
        private Text _hostTeamBtnText;
        private Text _joinTeamBtnText;

        private int _soloBots = 5;
        private int _soloKills = 15;
        private MatchMode _soloMode = MatchMode.Deathmatch;
        private byte _soloTeam = 1;
        private int _hostBots = 0;
        private int _hostKills = 15;
        private MatchMode _hostMode = MatchMode.Deathmatch;
        private byte _hostTeam = 1;
        private byte _joinTeam = 2;

        // Skin Shop controls
        private Text _shopCoinsText;
        private InputField _promoInput;
        private Text _shopStatusText;
        private readonly List<(string skinId, Button btn, Text btnText)> _shopButtons = new List<(string, Button, Text)>();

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
        private Text _matchOverCoinsText;
        private Text _matchOverBoardText;
        private Button _rematchBtn;

        // Laptop Capture & Event HUD
        private GameObject _laptopHudBox;
        private Text _laptopHudTitle;
        private Image _laptopHudFill;
        private GameObject _matrixRainOverlay;
        private Text _matrixRainText;
        private float _matrixUiTick;
        private Text _eventBannerText;

        // Pause controls
        private Text _pauseNetInfoText;
        private InputField _punchPeerInput;
        private Text _punchStatusText;
        private Button _switchTeamBtn;
        private Text _switchTeamBtnText;

        private float _hitmarkerTimer;
        private float _damageFlashAlpha;
        private bool _wasHeadshotHit;
        private bool _settingsOpen;
        private bool _guideOpen;
        private bool _shopOpen;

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
            BuildSkinShopModal();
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
            if (FindAnyObjectByType<EventSystem>() != null) return;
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

            GameObject card = CreatePanel(_mainMenuPanel.transform, "MenuCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-470f, -400f), new Vector2(470f, 400f), CardBg);

            CreateText(card.transform, "Title", "IRONSIGHT", 46, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(0.65f, 1f), new Vector2(30f, -82f), new Vector2(0f, -18f), TextAnchor.MiddleLeft);
            _menuCoinsText = CreateText(card.transform, "MenuCoins", "COINS: 0 $", 22, FontStyle.Bold, AccentGreen,
                new Vector2(0.62f, 1f), new Vector2(1f, 1f), new Vector2(0f, -72f), new Vector2(-30f, -24f), TextAnchor.MiddleRight);

            CreateText(card.transform, "Sub", "SAKURA RIVERFRONT  |  UDP ONLINE & LAN  |  11 WEAPONS & KATANA", 17, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(32f, -112f), new Vector2(-30f, -82f), TextAnchor.MiddleLeft);

            CreateText(card.transform, "NameLbl", "OPERATOR CALLSIGN:", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(32f, -162f), new Vector2(260f, -124f), TextAnchor.MiddleLeft);
            _playerNameInput = CreateInputField(card.transform, "NameInput", GameSettings.PlayerName,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(270f, -162f), new Vector2(-32f, -124f));
            _playerNameInput.onEndEdit.AddListener(val =>
            {
                GameSettings.PlayerName = GameSettings.SanitizeName(val);
                GameSettings.SaveAndApply();
            });

            CreateButton(card.transform, "TabSolo", "SOLO PRACTICE", AccentCyan,
                new Vector2(0f, 1f), new Vector2(0.33f, 1f), new Vector2(32f, -220f), new Vector2(-6f, -176f),
                () => SelectMenuTab(0));
            CreateButton(card.transform, "TabHost", "HOST UDP (ONLINE)", AccentAmber,
                new Vector2(0.33f, 1f), new Vector2(0.67f, 1f), new Vector2(6f, -220f), new Vector2(-6f, -176f),
                () => SelectMenuTab(1));
            CreateButton(card.transform, "TabJoin", "JOIN UDP (ONLINE)", AccentGreen,
                new Vector2(0.67f, 1f), new Vector2(1f, 1f), new Vector2(6f, -220f), new Vector2(-32f, -176f),
                () => SelectMenuTab(2));

            GameObject body = CreatePanel(card.transform, "TabBody",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(32f, -635f), new Vector2(-32f, -234f), BgDark);

            BuildSoloTab(body.transform);
            BuildHostTab(body.transform);
            BuildJoinTab(body.transform);

            _menuStatusText = CreateText(card.transform, "StatusText", "Win matches to earn +50 $ for Weapon Skins! Katana spawns in the central Japanese Pavilion.", 16, FontStyle.Normal, new Color(0.85f, 0.90f, 0.95f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(32f, 90f), new Vector2(-32f, 128f), TextAnchor.MiddleCenter);

            // Bottom 4-button row: Skin Shop, Settings, Controls, Quit
            CreateButton(card.transform, "BtnShop", "SKIN SHOP ($)", new Color(0.62f, 0.36f, 0.14f),
                new Vector2(0f, 0f), new Vector2(0.25f, 0f), new Vector2(32f, 24f), new Vector2(-6f, 78f),
                OpenSkinShop);
            CreateButton(card.transform, "BtnSettings", "SETTINGS", new Color(0.24f, 0.30f, 0.38f),
                new Vector2(0.25f, 0f), new Vector2(0.50f, 0f), new Vector2(6f, 24f), new Vector2(-6f, 78f),
                OpenSettings);
            CreateButton(card.transform, "BtnGuide", "ARSENAL & MODES", new Color(0.24f, 0.30f, 0.38f),
                new Vector2(0.50f, 0f), new Vector2(0.77f, 0f), new Vector2(6f, 24f), new Vector2(-6f, 78f),
                OpenGuide);
            CreateButton(card.transform, "BtnQuit", "QUIT", AccentRed,
                new Vector2(0.77f, 0f), new Vector2(1f, 0f), new Vector2(6f, 24f), new Vector2(-32f, 78f),
                QuitGame);

            SelectMenuTab(0);
        }

        private void BuildSoloTab(Transform parent)
        {
            _soloTabBody = CreatePanel(parent, "SoloTab", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);

            CreateText(_soloTabBody.transform, "ModeLbl", "GAME MODE:", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.36f, 1f), new Vector2(24f, -56f), new Vector2(0f, -18f), TextAnchor.MiddleLeft);
            Button modeBtn = CreateButton(_soloTabBody.transform, "SoloModeBtn", ModeLabels[0], new Color(0.24f, 0.34f, 0.46f),
                new Vector2(0.36f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -56f), new Vector2(-10f, -18f),
                () =>
                {
                    _soloMode = (MatchMode)(((int)_soloMode + 1) % 4);
                    RefreshSoloModeLabels();
                });
            _soloModeBtnText = modeBtn.GetComponentInChildren<Text>();

            CreateText(_soloTabBody.transform, "TeamLbl", "YOUR TEAM:", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.36f, 1f), new Vector2(24f, -104f), new Vector2(0f, -66f), TextAnchor.MiddleLeft);
            Button teamBtn = null;
            teamBtn = CreateButton(_soloTabBody.transform, "SoloTeamBtn", "BLUE TEAM", TeamBlueCol,
                new Vector2(0.36f, 1f), new Vector2(0.80f, 1f), new Vector2(0f, -104f), new Vector2(-10f, -66f),
                () =>
                {
                    _soloTeam = _soloTeam == 1 ? (byte)2 : (byte)1;
                    UpdateTeamButtonVisual(teamBtn, _soloTeamBtnText, _soloTeam);
                });
            _soloTeamBtnText = teamBtn.GetComponentInChildren<Text>();

            _soloBotsLabel = CreateText(_soloTabBody.transform, "BotsLbl", "AI BOTS: 5", 18, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(24f, -156f), new Vector2(-10f, -118f), TextAnchor.MiddleLeft);
            CreateButton(_soloTabBody.transform, "BotsDec", "-", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.5f, 1f), new Vector2(0.65f, 1f), new Vector2(10f, -156f), new Vector2(-4f, -118f),
                () => { _soloBots = Mathf.Max(1, _soloBots - 1); _soloBotsLabel.text = "AI BOTS: " + _soloBots; });
            CreateButton(_soloTabBody.transform, "BotsInc", "+", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.65f, 1f), new Vector2(0.80f, 1f), new Vector2(4f, -156f), new Vector2(-10f, -118f),
                () => { _soloBots = Mathf.Min(9, _soloBots + 1); _soloBotsLabel.text = "AI BOTS: " + _soloBots; });

            _soloKillsLabel = CreateText(_soloTabBody.transform, "KillsLbl", "TARGET KILLS: 15", 18, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(24f, -208f), new Vector2(-10f, -170f), TextAnchor.MiddleLeft);
            CreateButton(_soloTabBody.transform, "KillsDec", "-", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.5f, 1f), new Vector2(0.65f, 1f), new Vector2(10f, -208f), new Vector2(-4f, -170f),
                () =>
                {
                    if (_soloMode == MatchMode.GunGame || _soloMode == MatchMode.LaptopCapture) return;
                    _soloKills = Mathf.Max(5, _soloKills - 5);
                    RefreshSoloModeLabels();
                });
            CreateButton(_soloTabBody.transform, "KillsInc", "+", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.65f, 1f), new Vector2(0.80f, 1f), new Vector2(4f, -208f), new Vector2(-10f, -170f),
                () =>
                {
                    if (_soloMode == MatchMode.GunGame || _soloMode == MatchMode.LaptopCapture) return;
                    _soloKills = Mathf.Min(60, _soloKills + 5);
                    RefreshSoloModeLabels();
                });

            CreateButton(_soloTabBody.transform, "StartSolo", "DEPLOY SOLO MATCH", AccentGreen,
                new Vector2(0.2f, 0f), new Vector2(0.8f, 0f), new Vector2(0f, 22f), new Vector2(0f, 80f),
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    GameSettings.PlayerName = GameSettings.SanitizeName(_playerNameInput.text);
                    GameSettings.SaveAndApply();
                    GameManager.Instance.StartSoloMatch(_soloBots, _soloKills, _soloMode, _soloTeam);
                });
        }

        private void RefreshSoloModeLabels()
        {
            _soloModeBtnText.text = ModeLabels[(int)_soloMode];
            if (_soloMode == MatchMode.GunGame) _soloKillsLabel.text = "WIN: 10 WEAPONS";
            else if (_soloMode == MatchMode.LaptopCapture) _soloKillsLabel.text = "WIN: 3 LAPTOPS";
            else _soloKillsLabel.text = "TARGET KILLS: " + _soloKills;
        }

        private void BuildHostTab(Transform parent)
        {
            _hostTabBody = CreatePanel(parent, "HostTab", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);

            string lan = NatHelper.GetLocalLanIp();
            CreateText(_hostTabBody.transform, "HostDesc",
                $"LAN IP: {lan}  |  UPnP & STUN run automatically. Use ESC -> Punch NAT if needed.",
                15, FontStyle.Normal, new Color(0.85f, 0.9f, 0.95f),
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -38f), new Vector2(-24f, -8f), TextAnchor.MiddleLeft);

            CreateText(_hostTabBody.transform, "HModeLbl", "GAME MODE:", 17, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.35f, 1f), new Vector2(24f, -82f), new Vector2(0f, -46f), TextAnchor.MiddleLeft);
            Button hostModeBtn = CreateButton(_hostTabBody.transform, "HostModeBtn", ModeLabels[0], new Color(0.24f, 0.34f, 0.46f),
                new Vector2(0.35f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -82f), new Vector2(-10f, -46f),
                () =>
                {
                    _hostMode = (MatchMode)(((int)_hostMode + 1) % 4);
                    RefreshHostModeLabels();
                });
            _hostModeBtnText = hostModeBtn.GetComponentInChildren<Text>();

            CreateText(_hostTabBody.transform, "HTeamLbl", "HOST TEAM:", 17, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.35f, 1f), new Vector2(24f, -126f), new Vector2(0f, -90f), TextAnchor.MiddleLeft);
            Button hostTeamBtn = null;
            hostTeamBtn = CreateButton(_hostTabBody.transform, "HostTeamBtn", "BLUE TEAM", TeamBlueCol,
                new Vector2(0.35f, 1f), new Vector2(0.68f, 1f), new Vector2(0f, -126f), new Vector2(-10f, -90f),
                () =>
                {
                    _hostTeam = _hostTeam == 1 ? (byte)2 : (byte)1;
                    UpdateTeamButtonVisual(hostTeamBtn, _hostTeamBtnText, _hostTeam);
                });
            _hostTeamBtnText = hostTeamBtn.GetComponentInChildren<Text>();

            CreateText(_hostTabBody.transform, "PortLbl", "PORT:", 17, FontStyle.Bold, Color.white,
                new Vector2(0.69f, 1f), new Vector2(0.79f, 1f), new Vector2(0f, -126f), new Vector2(0f, -90f), TextAnchor.MiddleLeft);
            _hostPortInput = CreateInputField(_hostTabBody.transform, "HostPort", GameSettings.LastPort.ToString(),
                new Vector2(0.79f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -126f), new Vector2(-10f, -90f));

            _hostBotsLabel = CreateText(_hostTabBody.transform, "HBotsLbl", "FILL BOTS: 0", 17, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(24f, -174f), new Vector2(-10f, -138f), TextAnchor.MiddleLeft);
            CreateButton(_hostTabBody.transform, "HBotsDec", "-", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.5f, 1f), new Vector2(0.65f, 1f), new Vector2(10f, -174f), new Vector2(-4f, -138f),
                () => { _hostBots = Mathf.Max(0, _hostBots - 1); _hostBotsLabel.text = "FILL BOTS: " + _hostBots; });
            CreateButton(_hostTabBody.transform, "HBotsInc", "+", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.65f, 1f), new Vector2(0.80f, 1f), new Vector2(4f, -174f), new Vector2(-10f, -138f),
                () => { _hostBots = Mathf.Min(8, _hostBots + 1); _hostBotsLabel.text = "FILL BOTS: " + _hostBots; });

            _hostKillsLabel = CreateText(_hostTabBody.transform, "HKillsLbl", "TARGET KILLS: 15", 17, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(0.5f, 1f), new Vector2(24f, -222f), new Vector2(-10f, -186f), TextAnchor.MiddleLeft);
            CreateButton(_hostTabBody.transform, "HKillsDec", "-", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.5f, 1f), new Vector2(0.65f, 1f), new Vector2(10f, -222f), new Vector2(-4f, -186f),
                () =>
                {
                    if (_hostMode == MatchMode.GunGame || _hostMode == MatchMode.LaptopCapture) return;
                    _hostKills = Mathf.Max(5, _hostKills - 5);
                    RefreshHostModeLabels();
                });
            CreateButton(_hostTabBody.transform, "HKillsInc", "+", new Color(0.25f, 0.3f, 0.38f),
                new Vector2(0.65f, 1f), new Vector2(0.80f, 1f), new Vector2(4f, -222f), new Vector2(-10f, -186f),
                () =>
                {
                    if (_hostMode == MatchMode.GunGame || _hostMode == MatchMode.LaptopCapture) return;
                    _hostKills = Mathf.Min(60, _hostKills + 5);
                    RefreshHostModeLabels();
                });

            CreateButton(_hostTabBody.transform, "StartHost", "START UDP HOST SERVER", AccentAmber,
                new Vector2(0.2f, 0f), new Vector2(0.8f, 0f), new Vector2(0f, 20f), new Vector2(0f, 76f),
                OnStartHostClicked);
        }

        private void RefreshHostModeLabels()
        {
            _hostModeBtnText.text = ModeLabels[(int)_hostMode];
            if (_hostMode == MatchMode.GunGame) _hostKillsLabel.text = "WIN: 10 WEAPONS";
            else if (_hostMode == MatchMode.LaptopCapture) _hostKillsLabel.text = "WIN: 3 LAPTOPS";
            else _hostKillsLabel.text = "TARGET KILLS: " + _hostKills;
        }

        private void BuildJoinTab(Transform parent)
        {
            _joinTabBody = CreatePanel(parent, "JoinTab", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);

            CreateText(_joinTabBody.transform, "JoinDesc",
                "Enter Host Public IP, LAN IP, or Hostname and UDP Port. Choose your preferred team for team modes.",
                16, FontStyle.Normal, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -58f), new Vector2(-24f, -16f), TextAnchor.MiddleLeft);

            CreateText(_joinTabBody.transform, "IpLbl", "HOST IP / DOMAIN:", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.36f, 1f), new Vector2(24f, -112f), new Vector2(0f, -74f), TextAnchor.MiddleLeft);
            _joinIpInput = CreateInputField(_joinTabBody.transform, "JoinIp", GameSettings.LastHostIp,
                new Vector2(0.36f, 1f), new Vector2(0.95f, 1f), new Vector2(0f, -112f), new Vector2(-10f, -74f));

            CreateText(_joinTabBody.transform, "PortLbl", "UDP PORT:", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.36f, 1f), new Vector2(24f, -166f), new Vector2(0f, -128f), TextAnchor.MiddleLeft);
            _joinPortInput = CreateInputField(_joinTabBody.transform, "JoinPort", GameSettings.LastPort.ToString(),
                new Vector2(0.36f, 1f), new Vector2(0.65f, 1f), new Vector2(0f, -166f), new Vector2(-10f, -128f));

            CreateText(_joinTabBody.transform, "JTeamLbl", "PREFERRED TEAM:", 18, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.36f, 1f), new Vector2(24f, -220f), new Vector2(0f, -182f), TextAnchor.MiddleLeft);
            Button joinTeamBtn = null;
            joinTeamBtn = CreateButton(_joinTabBody.transform, "JoinTeamBtn", "RED TEAM", TeamRedCol,
                new Vector2(0.36f, 1f), new Vector2(0.74f, 1f), new Vector2(0f, -220f), new Vector2(-10f, -182f),
                () =>
                {
                    _joinTeam = _joinTeam == 1 ? (byte)2 : (byte)1;
                    UpdateTeamButtonVisual(joinTeamBtn, _joinTeamBtnText, _joinTeam);
                });
            _joinTeamBtnText = joinTeamBtn.GetComponentInChildren<Text>();

            CreateButton(_joinTabBody.transform, "StartJoin", "CONNECT VIA UDP", AccentGreen,
                new Vector2(0.2f, 0f), new Vector2(0.8f, 0f), new Vector2(0f, 24f), new Vector2(0f, 84f),
                OnJoinClicked);
        }

        private static void UpdateTeamButtonVisual(Button btn, Text lbl, byte team)
        {
            lbl.text = team == 1 ? "BLUE TEAM" : "RED TEAM";
            Color c = team == 1 ? TeamBlueCol : TeamRedCol;
            btn.GetComponent<Image>().color = c;
            ColorBlock cb = btn.colors;
            cb.highlightedColor = Color.Lerp(c, Color.white, 0.22f);
            cb.pressedColor = Color.Lerp(c, Color.black, 0.22f);
            btn.colors = cb;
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

            if (!GameManager.Instance.StartHostMatch(port, _hostBots, _hostKills, _hostMode, _hostTeam, out string err))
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
            if (!GameManager.Instance.StartClientConnect(_joinIpInput.text, port, _joinTeam, out string err))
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

        // --- SKIN SHOP MODAL ---

        private void BuildSkinShopModal()
        {
            _shopPanel = CreatePanel(_canvas.transform, "SkinShopModal", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.80f));
            GameObject card = CreatePanel(_shopPanel.transform, "ShopCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-460f, -380f), new Vector2(460f, 380f), CardBg);

            CreateText(card.transform, "Title", "WEAPON SKIN SHOP", 32, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(0.65f, 1f), new Vector2(28f, -65f), new Vector2(0f, -18f), TextAnchor.MiddleLeft);
            _shopCoinsText = CreateText(card.transform, "ShopCoins", "BALANCE: 0 $", 24, FontStyle.Bold, AccentGreen,
                new Vector2(0.60f, 1f), new Vector2(1f, 1f), new Vector2(0f, -65f), new Vector2(-28f, -18f), TextAnchor.MiddleRight);

            CreateText(card.transform, "SubInfo", "Win any match to earn +50 $. Skins apply to all weapons in your hand.", 16, FontStyle.Normal, AccentCyan,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -94f), new Vector2(-28f, -66f), TextAnchor.MiddleLeft);

            float y = -104f;
            _shopButtons.Clear();
            foreach (WeaponSkinSpec skin in EconomyManager.Skins)
            {
                GameObject row = CreatePanel(card.transform, "SkinRow_" + skin.Id,
                    new Vector2(0f, 1f), new Vector2(1f, 1f),
                    new Vector2(28f, y - 48f), new Vector2(-28f, y), BgDark);

                // Color swatch
                CreatePanel(row.transform, "Swatch",
                    new Vector2(0f, 0.15f), new Vector2(0f, 0.85f),
                    new Vector2(10f, 0f), new Vector2(44f, 0f), skin.PrimaryTint);

                CreateText(row.transform, "SkinName", $"{skin.DisplayName}  <color=#8FA4B8>[{skin.Rarity}]</color>", 17, FontStyle.Bold, Color.white,
                    new Vector2(0f, 0f), new Vector2(0.70f, 1f), new Vector2(58f, 0f), new Vector2(0f, 0f), TextAnchor.MiddleLeft);

                string capturedId = skin.Id;
                Button actBtn = CreateButton(row.transform, "ActBtn", "BUY", AccentAmber,
                    new Vector2(0.71f, 0.12f), new Vector2(0.98f, 0.88f), Vector2.zero, Vector2.zero,
                    () =>
                    {
                        ProceduralAudio.Instance?.PlayUiClick();
                        EconomyManager.TryBuyOrEquipSkin(capturedId, out string msg);
                        _shopStatusText.text = msg;
                        RefreshSkinShopUi();
                        GameManager.Instance?.LocalController?.RebuildViewmodel();
                    });
                _shopButtons.Add((capturedId, actBtn, actBtn.GetComponentInChildren<Text>()));
                y -= 54f;
            }

            // Promo Code row
            CreateText(card.transform, "PromoLbl", "PROMO CODE:", 17, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 0f), new Vector2(0.24f, 0f), new Vector2(28f, 92f), new Vector2(0f, 130f), TextAnchor.MiddleLeft);
            _promoInput = CreateInputField(card.transform, "PromoInput", "",
                new Vector2(0.24f, 0f), new Vector2(0.62f, 0f), new Vector2(0f, 92f), new Vector2(-8f, 130f));
            CreateButton(card.transform, "RedeemBtn", "REDEEM CODE", AccentGreen,
                new Vector2(0.63f, 0f), new Vector2(0.96f, 0f), new Vector2(0f, 92f), new Vector2(-28f, 130f),
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    EconomyManager.TryRedeemPromoCode(_promoInput.text, out string msg);
                    _shopStatusText.text = msg;
                    RefreshSkinShopUi();
                });

            _shopStatusText = CreateText(card.transform, "ShopStatus", "", 16, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 0f), new Vector2(0.66f, 0f), new Vector2(28f, 24f), new Vector2(0f, 76f), TextAnchor.MiddleLeft);

            CreateButton(card.transform, "CloseShop", "CLOSE", new Color(0.24f, 0.30f, 0.38f),
                new Vector2(0.68f, 0f), new Vector2(0.96f, 0f), new Vector2(0f, 24f), new Vector2(-28f, 76f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); _shopOpen = false; _shopPanel.SetActive(false); });

            _shopPanel.SetActive(false);
        }

        private void OpenSkinShop()
        {
            ProceduralAudio.Instance?.PlayUiClick();
            _shopStatusText.text = "";
            RefreshSkinShopUi();
            _shopOpen = true;
            _shopPanel.SetActive(true);
        }

        private void RefreshSkinShopUi()
        {
            EconomyManager.EnsureLoaded();
            _shopCoinsText.text = $"BALANCE: {EconomyManager.Coins} $";
            foreach (var (skinId, btn, lbl) in _shopButtons)
            {
                WeaponSkinSpec spec = EconomyManager.Skins.Find(s => s.Id == skinId);
                bool owned = EconomyManager.IsSkinUnlocked(skinId);
                bool equipped = EconomyManager.EquippedSkinId == skinId;
                Image img = btn.GetComponent<Image>();

                if (equipped)
                {
                    lbl.text = "EQUIPPED";
                    img.color = AccentGreen;
                }
                else if (owned)
                {
                    lbl.text = "EQUIP";
                    img.color = AccentCyan;
                }
                else
                {
                    lbl.text = $"BUY {spec.Price} $";
                    img.color = EconomyManager.Coins >= spec.Price ? AccentAmber : new Color(0.28f, 0.30f, 0.34f);
                }
            }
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
                new Vector2(-470f, -370f), new Vector2(470f, 370f), CardBg);

            CreateText(card.transform, "Title", "CONTROLS, MODES & ARSENAL", 28, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -60f), new Vector2(-28f, -16f), TextAnchor.MiddleLeft);

            string body =
                "CONTROLS: WASD Move | Shift Sprint | Space Jump | C/Ctrl Crouch | LMB Fire/Slash | RMB Aim/Scope | R Reload | 1/2 Swap | E Pickup | TAB Board | ESC Pause/Switch Team\n" +
                "HITBOXES: Clean 2-Zone System -> HEAD (Helmet) = 2x DAMAGE | BODY (Torso/Legs) = 1x DAMAGE (no limb gaps!)\n" +
                "MODES:\n" +
                "  * DEATHMATCH (FFA) & TEAM DEATHMATCH (Blue vs Red): Map spawns + 5s dropped guns on kill. Switch team anytime via ESC if space exists.\n" +
                "  * GUN GAME: Advance through all 10 firearms (1 kill = next gun!).\n" +
                "  * LAPTOP CAPTURE (Matrix): Stand near the Laptop (spawns in 3 places) to hack it. First team to 3 captures wins!\n\n" +
                "ARSENAL (RANGE FALLOFF | KATANA IN CENTRAL JAPANESE PAVILION = 3 HITS TO KILL!):\n" +
                "  0. Oni Katana      | 35 Body / 70 Head   | Melee 3.2m  (Central Japanese Pavilion - 3 hits!)\n" +
                "  1. Sidearm P9      | 20 Body / 40 Head   | Range 65m   (SW Courtyard)\n" +
                "  2. Deagle .50      | 38 Body / 76 Head   | Range 80m   (West Wood Bridge)\n" +
                "  3. Kestrel SMG     | 14 Body / 28 Head   | Range 52m   (West Catwalk & East Yard)\n" +
                "  4. Vector-9 PDW    | 17 Body / 34 Head   | Range 58m   (NW Bamboo Flank)\n" +
                "  5. Breacher-12     | 15x9 / 30x9 Head    | Close 18m   (South Dojo Warehouse)\n" +
                "  6. Sweeper-12 Auto | 11x8 / 22x8 Head    | Close 18m   (SE Flank)\n" +
                "  7. VX-47 Carbine   | 24 Body / 48 Head   | Range 115m  (NE & NW Courtyards)\n" +
                "  8. Titan LMG       | 21 Body / 42 Head   | Range 105m  (North Mid Courtyard)\n" +
                "  9. Valkyrie DMR    | 42 Body / 84 Head   | Range 140m  (East Red Bridge)\n" +
                " 10. Longshot Mk.II  | 68 Body / 136 Head! | MAX 260m    (North Sniper Pagoda - 1-Tap!)";

            CreateText(card.transform, "GuideBody", body, 15, FontStyle.Normal, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(24f, 78f), new Vector2(-24f, -64f), TextAnchor.UpperLeft);

            CreateButton(card.transform, "CloseGuide", "CLOSE", AccentCyan,
                new Vector2(0.3f, 0f), new Vector2(0.7f, 0f), new Vector2(0f, 22f), new Vector2(0f, 70f),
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

            // Matrix digital rain overlay on HUD edges when hacking the laptop
            _matrixRainOverlay = CreatePanel(_hudPanel.transform, "MatrixOverlay", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0.14f, 0.04f, 0.18f));
            _matrixRainOverlay.GetComponent<Image>().raycastTarget = false;
            _matrixRainText = CreateText(_matrixRainOverlay.transform, "MatrixText", "", 18, FontStyle.Bold, new Color(0.18f, 1.0f, 0.36f, 0.65f),
                Vector2.zero, Vector2.one, new Vector2(18f, 18f), new Vector2(-18f, -18f), TextAnchor.UpperLeft);
            _matrixRainOverlay.SetActive(false);

            GameObject flashGo = CreatePanel(_hudPanel.transform, "DamageFlash", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.85f, 0.08f, 0.08f, 0f));
            _damageFlashImg = flashGo.GetComponent<Image>();
            _damageFlashImg.raycastTarget = false;

            _lowHpEdges[0] = CreateEdgeStrip(_hudPanel.transform, "LowHpTop", new Vector2(0f, 0.93f), new Vector2(1f, 1f), new Color(0.88f, 0.06f, 0.06f, 0f));
            _lowHpEdges[1] = CreateEdgeStrip(_hudPanel.transform, "LowHpRight", new Vector2(0.955f, 0f), new Vector2(1f, 1f), new Color(0.88f, 0.06f, 0.06f, 0f));
            _lowHpEdges[2] = CreateEdgeStrip(_hudPanel.transform, "LowHpBot", new Vector2(0f, 0f), new Vector2(1f, 0.07f), new Color(0.88f, 0.06f, 0.06f, 0f));
            _lowHpEdges[3] = CreateEdgeStrip(_hudPanel.transform, "LowHpLeft", new Vector2(0f, 0f), new Vector2(0.045f, 1f), new Color(0.88f, 0.06f, 0.06f, 0f));

            _dirDmgEdges[0] = CreateEdgeStrip(_hudPanel.transform, "DirDmgTop", new Vector2(0.28f, 0.91f), new Vector2(0.72f, 1f), new Color(1.0f, 0.14f, 0.10f, 0f));
            _dirDmgEdges[1] = CreateEdgeStrip(_hudPanel.transform, "DirDmgRight", new Vector2(0.93f, 0.25f), new Vector2(1f, 0.75f), new Color(1.0f, 0.14f, 0.10f, 0f));
            _dirDmgEdges[2] = CreateEdgeStrip(_hudPanel.transform, "DirDmgBot", new Vector2(0.28f, 0f), new Vector2(0.72f, 0.09f), new Color(1.0f, 0.14f, 0.10f, 0f));
            _dirDmgEdges[3] = CreateEdgeStrip(_hudPanel.transform, "DirDmgLeft", new Vector2(0f, 0.25f), new Vector2(0.07f, 0.75f), new Color(1.0f, 0.14f, 0.10f, 0f));

            _damageTakenToastText = CreateText(_hudPanel.transform, "DmgTakenToast", "", 20, FontStyle.Bold, AccentRed,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180f, -92f), new Vector2(180f, -56f), TextAnchor.MiddleCenter);

            // Sniper Scope Overlay
            _sniperScopeRoot = CreatePanel(_hudPanel.transform, "SniperScope", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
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

            // Hitmarker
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

            // Top-Left Kill / Team Score Counter
            GameObject tlBox = CreatePanel(_hudPanel.transform, "KillBox", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -124f), new Vector2(455f, -20f), BgDark);
            _killCounterText = CreateText(tlBox.transform, "KillCounter", "KILLS: 0 / 15   |   DEATHS: 0", 22, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -6f), TextAnchor.MiddleLeft);
            _netBadgeText = CreateText(tlBox.transform, "NetBadge", "SOLO  |  [TAB] BOARD  |  [ESC] MENU", 15, FontStyle.Normal, AccentCyan,
                new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(16f, 6f), new Vector2(-16f, 0f), TextAnchor.MiddleLeft);

            // Top-Center Laptop Objective Bar
            _laptopHudBox = CreatePanel(_hudPanel.transform, "LaptopHudBox", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-230f, -96f), new Vector2(230f, -20f), BgDark);
            _laptopHudTitle = CreateText(_laptopHudBox.transform, "LapTitle", "LAPTOP #1", 18, FontStyle.Bold, AccentGreen,
                new Vector2(0f, 0.42f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-12f, -4f), TextAnchor.MiddleCenter);
            GameObject lTrack = CreatePanel(_laptopHudBox.transform, "LapTrack", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 12f), new Vector2(-14f, 28f), new Color(0.15f, 0.18f, 0.2f));
            _laptopHudFill = CreatePanel(lTrack.transform, "LapFill", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, AccentGreen).GetComponent<Image>();
            _laptopHudBox.SetActive(false);

            _eventBannerText = CreateText(_hudPanel.transform, "EventBanner", "", 24, FontStyle.Bold, AccentGreen,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-340f, -148f), new Vector2(340f, -102f), TextAnchor.MiddleCenter);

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
            GameObject brBox = CreatePanel(_hudPanel.transform, "AmmoBox", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-410f, 24f), new Vector2(-24f, 134f), BgDark);
            _weaponNameText = CreateText(brBox.transform, "WepName", "SIDEARM P9", 22, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 0.62f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -6f), TextAnchor.MiddleRight);
            _slotsText = CreateText(brBox.transform, "Slots", "[1] ---   [2] PISTOL", 15, FontStyle.Normal, new Color(0.75f, 0.8f, 0.88f),
                new Vector2(0f, 0.36f), new Vector2(0.56f, 0.68f), new Vector2(16f, 0f), new Vector2(0f, 0f), TextAnchor.MiddleLeft);
            _ammoText = CreateText(brBox.transform, "AmmoNum", "12 / 60", 30, FontStyle.Bold, Color.white,
                new Vector2(0.50f, 0.08f), new Vector2(1f, 0.68f), new Vector2(0f, 8f), new Vector2(-16f, 0f), TextAnchor.MiddleRight);

            _reloadBarRoot = CreatePanel(brBox.transform, "ReloadTrack", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 8f), new Vector2(-16f, 18f), new Color(0.2f, 0.22f, 0.26f));
            GameObject rFill = CreatePanel(_reloadBarRoot.transform, "ReloadFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentCyan);
            _reloadBarFill = rFill.GetComponent<Image>();
            _reloadBarRoot.SetActive(false);

            _pickupPromptText = CreateText(_hudPanel.transform, "PickupPrompt", "", 22, FontStyle.Bold, AccentCyan,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-320f, 120f), new Vector2(320f, 165f), TextAnchor.MiddleCenter);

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
                new Vector2(-340f, -330f), new Vector2(340f, 330f), CardBg);

            CreateText(card.transform, "Title", "MATCH PAUSED", 32, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -65f), new Vector2(-24f, -18f), TextAnchor.MiddleCenter);

            _pauseNetInfoText = CreateText(card.transform, "NetInfo", "", 15, FontStyle.Normal, AccentCyan,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -148f), new Vector2(-24f, -68f), TextAnchor.UpperCenter);

            _punchPeerInput = CreateInputField(card.transform, "PunchPeerIp", "Peer Public IP:Port",
                new Vector2(0f, 1f), new Vector2(0.66f, 1f), new Vector2(24f, -195f), new Vector2(-6f, -155f));
            CreateButton(card.transform, "BtnPunch", "PUNCH NAT", new Color(0.24f, 0.42f, 0.52f),
                new Vector2(0.66f, 1f), new Vector2(1f, 1f), new Vector2(6f, -195f), new Vector2(-24f, -155f),
                () =>
                {
                    UdpNetworkManager.Instance.SendPunchPacket(_punchPeerInput.text, out string st);
                    _punchStatusText.text = st;
                });
            _punchStatusText = CreateText(card.transform, "PunchSt", "", 14, FontStyle.Normal, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -220f), new Vector2(-24f, -197f), TextAnchor.MiddleCenter);

            CreateButton(card.transform, "BtnResume", "RESUME MATCH", AccentGreen,
                new Vector2(0.15f, 0f), new Vector2(0.85f, 0f), new Vector2(0f, 355f), new Vector2(0f, 405f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.TogglePause(); });

            _switchTeamBtn = CreateButton(card.transform, "BtnSwitchTeam", "SWITCH TEAM", TeamBlueCol,
                new Vector2(0.15f, 0f), new Vector2(0.85f, 0f), new Vector2(0f, 294f), new Vector2(0f, 344f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.TrySwitchLocalTeam(); });
            _switchTeamBtnText = _switchTeamBtn.GetComponentInChildren<Text>();

            CreateButton(card.transform, "BtnPauseShop", "SKIN SHOP ($)", new Color(0.62f, 0.36f, 0.14f),
                new Vector2(0.15f, 0f), new Vector2(0.85f, 0f), new Vector2(0f, 232f), new Vector2(0f, 282f),
                OpenSkinShop);

            CreateButton(card.transform, "BtnPauseSettings", "SETTINGS", new Color(0.24f, 0.30f, 0.38f),
                new Vector2(0.15f, 0f), new Vector2(0.85f, 0f), new Vector2(0f, 170f), new Vector2(0f, 220f),
                OpenSettings);

            CreateButton(card.transform, "BtnPauseGuide", "ARSENAL & MODES", new Color(0.24f, 0.30f, 0.38f),
                new Vector2(0.15f, 0f), new Vector2(0.85f, 0f), new Vector2(0f, 108f), new Vector2(0f, 158f),
                OpenGuide);

            CreateButton(card.transform, "BtnLeave", "LEAVE TO MENU", AccentAmber,
                new Vector2(0.15f, 0f), new Vector2(0.49f, 0f), new Vector2(0f, 36f), new Vector2(-6f, 90f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.LeaveMatchToMenu(); });

            CreateButton(card.transform, "BtnQuitPause", "QUIT GAME", AccentRed,
                new Vector2(0.51f, 0f), new Vector2(0.85f, 0f), new Vector2(6f, 36f), new Vector2(0f, 90f),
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

            if (GameManager.Instance != null && GameManager.Instance.IsTeamMode)
            {
                _switchTeamBtn.gameObject.SetActive(true);
                bool canSwitch = GameManager.Instance.CanSwitchLocalTeam(out byte otherTeam);
                _switchTeamBtn.interactable = canSwitch;
                if (canSwitch)
                {
                    _switchTeamBtnText.text = otherTeam == 1 ? "SWITCH TO BLUE TEAM" : "SWITCH TO RED TEAM";
                    _switchTeamBtn.GetComponent<Image>().color = otherTeam == 1 ? TeamBlueCol : TeamRedCol;
                }
                else
                {
                    _switchTeamBtnText.text = "OTHER TEAM IS FULL";
                    _switchTeamBtn.GetComponent<Image>().color = new Color(0.28f, 0.30f, 0.34f);
                }
            }
            else
            {
                _switchTeamBtn.gameObject.SetActive(false);
            }
        }

        // --- TAB SCOREBOARD ---

        private void BuildScoreboardPanel()
        {
            _scoreboardPanel = CreatePanel(_canvas.transform, "Scoreboard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-410f, -250f), new Vector2(410f, 250f), BgDark);

            CreateText(_scoreboardPanel.transform, "SbTitle", "SCOREBOARD  (HEADSHOTS = 2x DAMAGE)", 22, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -52f), new Vector2(-20f, -12f), TextAnchor.MiddleCenter);

            _scoreboardBodyText = CreateText(_scoreboardPanel.transform, "SbBody", "", 18, FontStyle.Normal, Color.white,
                Vector2.zero, Vector2.one, new Vector2(24f, 20f), new Vector2(-24f, -60f), TextAnchor.UpperLeft);

            _scoreboardPanel.SetActive(false);
        }

        // --- MATCH OVER PANEL ---

        private void BuildMatchOverPanel()
        {
            _matchOverPanel = CreatePanel(_canvas.transform, "MatchOverModal", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.78f));
            GameObject card = CreatePanel(_matchOverPanel.transform, "MatchOverCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-410f, -310f), new Vector2(410f, 310f), CardBg);

            _matchOverWinnerText = CreateText(card.transform, "WinnerTxt", "MATCH COMPLETE", 34, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -72f), new Vector2(-24f, -18f), TextAnchor.MiddleCenter);

            _matchOverCoinsText = CreateText(card.transform, "WinCoinsTxt", "", 22, FontStyle.Bold, AccentGreen,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -106f), new Vector2(-24f, -72f), TextAnchor.MiddleCenter);

            _matchOverBoardText = CreateText(card.transform, "FinalBoard", "", 18, FontStyle.Normal, Color.white,
                Vector2.zero, Vector2.one, new Vector2(30f, 100f), new Vector2(-30f, -112f), TextAnchor.UpperLeft);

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

            _mainMenuPanel.SetActive(inMenu && !_settingsOpen && !_guideOpen && !_shopOpen);
            _hudPanel.SetActive(inGame);
            _pausePanel.SetActive(phase == MatchPhase.Paused && !_settingsOpen && !_guideOpen && !_shopOpen);
            _matchOverPanel.SetActive(phase == MatchPhase.MatchOver);

            if (inMenu)
            {
                EconomyManager.EnsureLoaded();
                _menuCoinsText.text = $"COINS: {EconomyManager.Coins} $";
            }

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
                _matchOverCoinsText.text = GameManager.Instance.LastWinCoinsAwarded > 0
                    ? $"+{GameManager.Instance.LastWinCoinsAwarded} $ VICTORY REWARD!  (TOTAL: {EconomyManager.Coins} $)"
                    : $"BALANCE: {EconomyManager.Coins} $";
                _matchOverBoardText.text = BuildScoreboardString();
                bool canRematch = UdpNetworkManager.Instance.Role != NetworkRole.Client;
                _rematchBtn.gameObject.SetActive(canRematch);
            }
        }

        private void UpdateHud()
        {
            PlayerAvatar local = GameManager.Instance.LocalAvatar;
            FirstPersonController ctrl = GameManager.Instance.LocalController;

            if (_hitmarkerTimer > 0f)
            {
                _hitmarkerTimer -= Time.deltaTime;
                if (_hitmarkerTimer <= 0f)
                {
                    _hitmarkerRoot.SetActive(false);
                    _headshotToastText.text = "";
                }
            }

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

            _eventBannerText.text = GameManager.Instance.EventBannerText;

            if (local != null)
            {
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

                MatchMode mode = GameManager.Instance.Mode;
                if (mode == MatchMode.TeamDeathmatch)
                {
                    _killCounterText.text = $"BLUE: {GameManager.Instance.BlueScore}   |   RED: {GameManager.Instance.RedScore}   (WIN: {GameManager.Instance.TargetKills})";
                }
                else if (mode == MatchMode.LaptopCapture)
                {
                    _killCounterText.text = $"LAPTOPS — BLUE: {GameManager.Instance.BlueScore}/3   |   RED: {GameManager.Instance.RedScore}/3";
                }
                else if (mode == MatchMode.GunGame)
                {
                    _killCounterText.text = $"GUN GAME: {local.Kills + 1} / {GameManager.Instance.TargetKills}   |   DEATHS: {local.Deaths}";
                }
                else
                {
                    _killCounterText.text = $"KILLS: {local.Kills} / {GameManager.Instance.TargetKills}   |   DEATHS: {local.Deaths}";
                }

                UdpNetworkManager net = UdpNetworkManager.Instance;
                string teamTag = GameManager.Instance.IsTeamMode ? (local.Team == 1 ? "[BLUE] " : "[RED] ") : "";
                string modeTag = mode.ToString().ToUpperInvariant();
                if (net.Role == NetworkRole.Host)
                    _netBadgeText.text = $"{teamTag}[{modeTag}] HOST :{net.BoundPort}  |  [TAB] BOARD";
                else if (net.Role == NetworkRole.Client)
                    _netBadgeText.text = $"{teamTag}[{modeTag}] PING: {net.CurrentPingMs} ms  |  [TAB] BOARD";
                else
                    _netBadgeText.text = $"{teamTag}[{modeTag}]  |  LEADER: {leaderName} ({leaderKills})  |  [ESC] MENU";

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

                _deathOverlay.SetActive(local.IsDead);
                if (local.IsDead)
                {
                    _deathReasonText.text = GameManager.Instance.LastDeathBanner;
                    _respawnCountdownText.text = $"Respawning in {GameManager.Instance.LocalRespawnRemaining:0.0}s...";
                }
            }

            // Laptop Capture HUD & Matrix Screen Rain when near the laptop
            LaptopObjective lap = LaptopObjective.Instance;
            bool isLaptopMode = GameManager.Instance.Mode == MatchMode.LaptopCapture && lap != null;
            _laptopHudBox.SetActive(isLaptopMode);
            bool showMatrixRain = false;

            if (isLaptopMode)
            {
                int pct = Mathf.RoundToInt(lap.CaptureProgress * 100f);
                _laptopHudFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(lap.CaptureProgress), 1f);
                if (lap.IsContested)
                {
                    _laptopHudTitle.text = $"LAPTOP #{lap.ActiveSpotIndex + 1} — CONTESTED!";
                    _laptopHudTitle.color = AccentAmber;
                    _laptopHudFill.color = AccentAmber;
                }
                else if (lap.CapturingTeam == 1)
                {
                    _laptopHudTitle.text = $"LAPTOP #{lap.ActiveSpotIndex + 1} — BLUE HACKING {pct}%";
                    _laptopHudTitle.color = TeamBlueCol;
                    _laptopHudFill.color = TeamBlueCol;
                }
                else if (lap.CapturingTeam == 2)
                {
                    _laptopHudTitle.text = $"LAPTOP #{lap.ActiveSpotIndex + 1} — RED HACKING {pct}%";
                    _laptopHudTitle.color = TeamRedCol;
                    _laptopHudFill.color = TeamRedCol;
                }
                else
                {
                    _laptopHudTitle.text = $"LAPTOP #{lap.ActiveSpotIndex + 1} — READY TO HACK";
                    _laptopHudTitle.color = AccentGreen;
                    _laptopHudFill.color = AccentGreen;
                }

                if (local != null && !local.IsDead &&
                    Vector3.Distance(local.transform.position, lap.transform.position) <= LaptopObjective.CaptureRadius + 0.8f)
                {
                    showMatrixRain = true;
                }
            }

            _matrixRainOverlay.SetActive(showMatrixRain);
            if (showMatrixRain && Time.time >= _matrixUiTick)
            {
                _matrixUiTick = Time.time + 0.09f;
                _matrixRainText.text = BuildMatrixStreamString();
            }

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

                if (spec.IsMelee)
                {
                    _ammoText.text = "MELEE (3-HIT)";
                }
                else
                {
                    var active = ctrl.ActiveSlotState;
                    _ammoText.text = active != null ? $"{active.Mag} / {active.Reserve}" : "0 / 0";
                }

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
                    float gap = 8f + ctrl.CurrentSpreadFactor * 16f;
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

                string prompt = "";
                if (GameManager.Instance.Mode != MatchMode.GunGame)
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
                                    : (wsSpec.IsMelee
                                        ? $"Walk over / [E] Claim {wsSpec.DisplayName} (3-Hit Kill!)"
                                        : $"Walk over / [E] Pick up {wsSpec.DisplayName} (Headshot: {wsSpec.HeadshotDamage} dmg)");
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

        private static string BuildMatrixStreamString()
        {
            const string glyphs = "01XYZKATA79$#%&";
            var sb = new System.Text.StringBuilder();
            for (int r = 0; r < 14; r++)
            {
                for (int c = 0; c < 46; c++)
                {
                    sb.Append(UnityEngine.Random.value < 0.25f ? glyphs[UnityEngine.Random.Range(0, glyphs.Length)] : ' ');
                }
                sb.AppendLine();
            }
            return sb.ToString();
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
            sb.AppendLine($"{"#",-3} {"TEAM",-5} {"OPERATOR",-19} {"KILLS",6} {"DEATHS",7} {"K/D",6} {"PING",6}");
            sb.AppendLine(new string('-', 60));

            for (int i = 0; i < list.Count; i++)
            {
                PlayerAvatar av = list[i];
                if (av == null) continue;
                float kd = av.Deaths == 0 ? av.Kills : (float)av.Kills / av.Deaths;
                string teamStr = av.Team == 1 ? "BLUE" : (av.Team == 2 ? "RED" : "FFA");
                string pingStr = av.IsBot ? "BOT" : (av.IsLocal && UdpNetworkManager.Instance.Role == NetworkRole.Client
                    ? UdpNetworkManager.Instance.CurrentPingMs + "ms"
                    : av.PingMs + "ms");
                string marker = av.IsLocal ? "*" : " ";
                sb.AppendLine($"{i + 1,-3} {teamStr,-5} {marker + av.PlayerName,-19} {av.Kills,6} {av.Deaths,7} {kd,6:0.00} {pingStr,6}");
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

            CreateText(go.transform, "Label", label, 17, FontStyle.Bold, Color.white,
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
