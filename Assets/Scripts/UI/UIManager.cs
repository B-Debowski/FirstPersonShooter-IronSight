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
    /// Modern tactical UI system for IronSight FPS:
    /// - Main Menu Dashboard with 4 Mode Pills (team picker hidden for FFA/GunGame) + Live 3D Operator Showcase,
    /// - Tabbed Armory & Cosmetics Shop (Weapon Skins, Character Suits w/ Cow Costume, Hats, Glasses),
    /// - Glass HUD with Prone/Crouch/Sprint stance, 10s Regen indicator, Kill Feed, Matrix Laptop bar, & Hit indicators,
    /// - Adaptive Pause Menu, Settings, Guide, Scoreboard (team column hidden in non-team modes), & Match Over screen.
    /// </summary>
    public sealed class UIManager : MonoBehaviour
    {
        public static UIManager Instance { get; private set; }

        private static readonly Color BackdropCol = new Color(0.03f, 0.045f, 0.07f, 0.72f);
        private static readonly Color CardBg = new Color(0.08f, 0.105f, 0.155f, 0.96f);
        private static readonly Color SubCardBg = new Color(0.055f, 0.072f, 0.11f, 0.94f);
        private static readonly Color HudGlassBg = new Color(0.05f, 0.07f, 0.11f, 0.84f);
        private static readonly Color BorderSubtle = new Color(0.32f, 0.56f, 0.78f, 0.28f);
        private static readonly Color BtnNeutralBg = new Color(0.14f, 0.18f, 0.25f, 0.96f);

        private static readonly Color AccentAmber = new Color(0.98f, 0.66f, 0.16f, 1f);
        private static readonly Color AccentCyan = new Color(0.18f, 0.84f, 0.96f, 1f);
        private static readonly Color AccentRed = new Color(0.92f, 0.25f, 0.25f, 1f);
        private static readonly Color AccentGreen = new Color(0.22f, 0.86f, 0.46f, 1f);
        private static readonly Color AccentGold = new Color(0.74f, 0.46f, 0.14f, 1f);
        private static readonly Color TeamBlueCol = new Color(0.20f, 0.54f, 0.96f, 1f);
        private static readonly Color TeamRedCol = new Color(0.90f, 0.24f, 0.22f, 1f);

        private static readonly string[] ShortModeNames =
        {
            "DEATHMATCH",
            "GUN GAME",
            "TEAM DM",
            "LAPTOP MATRIX"
        };

        private enum ShopTab
        {
            WeaponSkins = 0,
            CharacterSuits = 1,
            Hats = 2,
            Glasses = 3
        }

        private Font _font;
        private Canvas _canvas;
        private CharacterPreviewRig _previewRig;

        // Major panels
        private GameObject _mainMenuPanel;
        private GameObject _soloTabBody;
        private GameObject _hostTabBody;
        private GameObject _joinTabBody;
        private GameObject _shopPanel;
        private GameObject _settingsPanel;
        private GameObject _guidePanel;
        private GameObject _hudPanel;
        private GameObject _connectingPanel;
        private GameObject _pausePanel;
        private GameObject _scoreboardPanel;
        private GameObject _matchOverPanel;

        // Top Menu Tabs
        private Button _tabSoloBtn;
        private Button _tabHostBtn;
        private Button _tabJoinBtn;

        // Main menu controls & dynamic team rows
        private Text _menuCoinsText;
        private Text _menuShowcaseGearText;
        private InputField _playerNameInput;
        private InputField _hostPortInput;
        private InputField _joinIpInput;
        private InputField _joinPortInput;
        private InputField _joinLocalPortInput;
        private Text _joinStunInfoText;
        private Text _connectingStatusText;
        private Text _connectingStunText;
        private Text _menuStatusText;

        private readonly Button[] _soloModeBtns = new Button[4];
        private GameObject _soloTeamRow;
        private Button _soloTeamBtn;
        private Text _soloTeamBtnText;
        private Text _soloBotsLabel;
        private Text _soloKillsLabel;

        private readonly Button[] _hostModeBtns = new Button[4];
        private GameObject _hostTeamRow;
        private Button _hostTeamBtn;
        private Text _hostTeamBtnText;
        private Text _hostBotsLabel;
        private Text _hostKillsLabel;

        private Button _joinTeamBtn;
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

        // Armory & Cosmetics Shop controls
        private ShopTab _activeShopTab = ShopTab.WeaponSkins;
        private readonly Button[] _shopTabBtns = new Button[4];
        private Transform _shopListContent;
        private ScrollRect _shopScrollRect;
        private Text _shopCoinsText;
        private Text _shopEquippedSummaryText;
        private InputField _promoInput;
        private Text _shopStatusText;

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
        private Text _botDiffBtnText;
        private int _tempQuality;
        private int _tempCrosshairIdx;
        private int _tempBotDifficulty;

        // HUD elements
        private RectTransform[] _crosshairTicks = new RectTransform[4];
        private GameObject _crosshairRoot;
        private GameObject _sniperScopeRoot;
        private GameObject _hitmarkerRoot;
        private Image[] _hitmarkerBars = new Image[4];
        private Text _headshotToastText;
        private Text _aimTargetText;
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
        private Text _regenBadgeText;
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
        private GameObject _pauseNatRow;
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
            BuildPreviewRig();
            BuildCanvas();
            BuildMainMenu();
            BuildSkinShopModal();
            BuildSettingsModal();
            BuildGuideModal();
            BuildHud();
            BuildConnectingModal();
            BuildPausePanel();
            BuildScoreboardPanel();
            BuildMatchOverPanel();
            RefreshSkinShopUi();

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

        private void BuildPreviewRig()
        {
            var rigGo = new GameObject("CharacterPreviewRig");
            DontDestroyOnLoad(rigGo);
            _previewRig = rigGo.AddComponent<CharacterPreviewRig>();
            _previewRig.Initialize();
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

        // --- MAIN MENU DASHBOARD ---

        private void BuildMainMenu()
        {
            _mainMenuPanel = UiStyleFactory.CreateFlatPanel(_canvas.transform, "MainMenu",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, BackdropCol);

            // Top sleek header bar
            GameObject topBar = UiStyleFactory.CreateCard(_mainMenuPanel.transform, "TopHeader",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-640f, 308f), new Vector2(640f, 396f), CardBg, BorderSubtle);

            UiStyleFactory.CreateFlatPanel(topBar.transform, "HeaderStripe",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -4f), Vector2.zero, AccentAmber, true);

            UiStyleFactory.CreateText(topBar.transform, _font, "Logo", "IRONSIGHT", 40, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 0f), new Vector2(0.32f, 1f), new Vector2(28f, 6f), new Vector2(0f, -4f), TextAnchor.MiddleLeft);
            UiStyleFactory.CreateText(topBar.transform, _font, "Tagline",
                "SAKURA RIVERFRONT  •  11 WEAPONS & ONI KATANA  •  UDP ONLINE", 15, FontStyle.Bold, AccentCyan,
                new Vector2(0.24f, 0f), new Vector2(0.75f, 1f), new Vector2(0f, 4f), new Vector2(0f, -4f), TextAnchor.MiddleCenter);

            GameObject coinPill = UiStyleFactory.CreateCard(topBar.transform, "CoinPill",
                new Vector2(0.76f, 0.18f), new Vector2(1f, 0.82f),
                new Vector2(0f, 0f), new Vector2(-22f, 0f), SubCardBg, new Color(0.22f, 0.86f, 0.46f, 0.55f));
            _menuCoinsText = UiStyleFactory.CreateText(coinPill.transform, _font, "MenuCoins", "COINS: 0 $", 21, FontStyle.Bold, AccentGreen,
                Vector2.zero, Vector2.one, new Vector2(10f, 2f), new Vector2(-10f, -2f), TextAnchor.MiddleCenter);

            // Left/Center Lobby Config Card
            GameObject lobbyCard = UiStyleFactory.CreateCard(_mainMenuPanel.transform, "LobbyCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-640f, -396f), new Vector2(210f, 294f), CardBg, BorderSubtle);

            UiStyleFactory.CreateText(lobbyCard.transform, _font, "NameLbl", "OPERATOR CALLSIGN", 15, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 1f), new Vector2(0.32f, 1f), new Vector2(26f, -58f), new Vector2(0f, -18f), TextAnchor.MiddleLeft);
            _playerNameInput = UiStyleFactory.CreateModernInput(lobbyCard.transform, _font, "NameInput",
                GameSettings.PlayerName, "Enter operator name...",
                new Vector2(0.30f, 1f), new Vector2(1f, 1f), new Vector2(0f, -58f), new Vector2(-26f, -18f));
            _playerNameInput.onEndEdit.AddListener(val =>
            {
                GameSettings.PlayerName = GameSettings.SanitizeName(val);
                GameSettings.SaveAndApply();
            });

            // 3 Sleek Connection Mode Tabs
            _tabSoloBtn = UiStyleFactory.CreateModernButton(lobbyCard.transform, _font, "TabSolo", "SOLO PRACTICE",
                BtnNeutralBg, AccentCyan, new Vector2(0f, 1f), new Vector2(0.333f, 1f),
                new Vector2(26f, -118f), new Vector2(-6f, -72f), () => SelectMenuTab(0), 16);
            _tabHostBtn = UiStyleFactory.CreateModernButton(lobbyCard.transform, _font, "TabHost", "HOST SERVER (UDP)",
                BtnNeutralBg, AccentAmber, new Vector2(0.333f, 1f), new Vector2(0.667f, 1f),
                new Vector2(6f, -118f), new Vector2(-6f, -72f), () => SelectMenuTab(1), 16);
            _tabJoinBtn = UiStyleFactory.CreateModernButton(lobbyCard.transform, _font, "TabJoin", "JOIN MATCH (UDP)",
                BtnNeutralBg, AccentGreen, new Vector2(0.667f, 1f), new Vector2(1f, 1f),
                new Vector2(6f, -118f), new Vector2(-26f, -72f), () => SelectMenuTab(2), 16);

            GameObject tabBody = UiStyleFactory.CreateCard(lobbyCard.transform, "TabBody",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(26f, 118f), new Vector2(-26f, -130f), SubCardBg, BorderSubtle);

            BuildSoloTab(tabBody.transform);
            BuildHostTab(tabBody.transform);
            BuildJoinTab(tabBody.transform);

            _menuStatusText = UiStyleFactory.CreateText(lobbyCard.transform, _font, "StatusText",
                "Press [Z] to go Prone  |  [F5] Toggle 3rd-Person View  |  HP regenerates after 10s out of combat", 14, FontStyle.Normal,
                new Color(0.78f, 0.86f, 0.94f),
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(26f, 80f), new Vector2(-26f, 110f), TextAnchor.MiddleCenter);

            // Bottom toolbar buttons
            UiStyleFactory.CreateModernButton(lobbyCard.transform, _font, "BtnShop", "ARMORY & SKINS ($)",
                new Color(0.24f, 0.16f, 0.08f, 0.98f), AccentAmber,
                new Vector2(0f, 0f), new Vector2(0.29f, 0f), new Vector2(26f, 20f), new Vector2(-6f, 74f), OpenSkinShop, 15);
            UiStyleFactory.CreateModernButton(lobbyCard.transform, _font, "BtnSettings", "SETTINGS",
                BtnNeutralBg, AccentCyan,
                new Vector2(0.29f, 0f), new Vector2(0.53f, 0f), new Vector2(6f, 20f), new Vector2(-6f, 74f), OpenSettings, 15);
            UiStyleFactory.CreateModernButton(lobbyCard.transform, _font, "BtnGuide", "ARSENAL & CONTROLS",
                BtnNeutralBg, AccentCyan,
                new Vector2(0.53f, 0f), new Vector2(0.82f, 0f), new Vector2(6f, 20f), new Vector2(-6f, 74f), OpenGuide, 15);
            UiStyleFactory.CreateModernButton(lobbyCard.transform, _font, "BtnQuit", "QUIT",
                new Color(0.26f, 0.09f, 0.10f, 0.98f), AccentRed,
                new Vector2(0.82f, 0f), new Vector2(1f, 0f), new Vector2(6f, 20f), new Vector2(-26f, 74f), QuitGame, 15);

            // Right Card: Live 3D Operator Showcase
            GameObject previewCard = UiStyleFactory.CreateCard(_mainMenuPanel.transform, "OperatorShowcase",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(226f, -396f), new Vector2(640f, 294f), CardBg, BorderSubtle);

            UiStyleFactory.CreateText(previewCard.transform, _font, "PrevTitle", "OPERATOR LOADOUT", 18, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(0.68f, 1f), new Vector2(20f, -46f), new Vector2(0f, -12f), TextAnchor.MiddleLeft);
            UiStyleFactory.CreateModernButton(previewCard.transform, _font, "PrevNextWep", "GUN VIEW",
                BtnNeutralBg, AccentCyan, new Vector2(0.65f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -46f), new Vector2(-16f, -14f), () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    _previewRig?.CyclePreviewWeapon();
                }, 13);

            GameObject rawFrame = UiStyleFactory.CreateCard(previewCard.transform, "PreviewFrame",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(18f, 178f), new Vector2(-18f, -54f), new Color(0.05f, 0.07f, 0.11f, 1f), new Color(0.18f, 0.84f, 0.96f, 0.35f));
            var rawGo = new GameObject("PreviewRaw");
            rawGo.transform.SetParent(rawFrame.transform, false);
            var rawRt = rawGo.AddComponent<RectTransform>();
            rawRt.anchorMin = Vector2.zero;
            rawRt.anchorMax = Vector2.one;
            rawRt.offsetMin = new Vector2(4f, 4f);
            rawRt.offsetMax = new Vector2(-4f, -4f);
            var rawImg = rawGo.AddComponent<RawImage>();
            rawImg.texture = _previewRig != null ? _previewRig.Texture : null;
            rawImg.raycastTarget = false;

            _menuShowcaseGearText = UiStyleFactory.CreateText(previewCard.transform, _font, "ShowcaseGear", "", 15, FontStyle.Bold, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(20f, 82f), new Vector2(-20f, 172f), TextAnchor.UpperLeft);

            UiStyleFactory.CreateModernButton(previewCard.transform, _font, "QuickCustomize", "CUSTOMIZE SUIT, HATS & SKINS",
                AccentGold, AccentAmber, new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(18f, 20f), new Vector2(-18f, 74f), OpenSkinShop, 15, true);

            SelectMenuTab(0);
            RefreshModeSelectionUi();
        }

        private void BuildSoloTab(Transform parent)
        {
            _soloTabBody = CreateCleanVerticalTab(parent, "SoloTab");

            UiStyleFactory.CreateText(_soloTabBody.transform, _font, "ModeHdr", "SELECT GAME MODE", 15, FontStyle.Bold, AccentCyan,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft).gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            BuildModePillGrid(_soloTabBody.transform, _soloModeBtns, m =>
            {
                _soloMode = m;
                RefreshModeSelectionUi();
            });

            // Team selection row — ONLY visible for TeamDeathmatch & LaptopCapture!
            _soloTeamRow = CreateSettingsRow(_soloTabBody.transform, "SoloTeamRow", "YOUR TEAM", out _);
            _soloTeamBtn = UiStyleFactory.CreateModernButton(_soloTeamRow.transform, _font, "SoloTeamBtn", "BLUE TEAM",
                TeamBlueCol, Color.white, new Vector2(0.42f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero,
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    _soloTeam = _soloTeam == 1 ? (byte)2 : (byte)1;
                    UpdateTeamButtonVisual(_soloTeamBtn, _soloTeamBtnText, _soloTeam);
                }, 15, true);
            _soloTeamBtnText = _soloTeamBtn.GetComponentInChildren<Text>();

            // Bots row
            GameObject botsRow = CreateSettingsRow(_soloTabBody.transform, "SoloBotsRow", "AI BOTS", out _soloBotsLabel);
            UiStyleFactory.CreateModernButton(botsRow.transform, _font, "BotsDec", "-", BtnNeutralBg, AccentCyan,
                new Vector2(0.56f, 0.08f), new Vector2(0.76f, 0.92f), Vector2.zero, new Vector2(-4f, 0f),
                () => { _soloBots = Mathf.Max(1, _soloBots - 1); RefreshModeSelectionUi(); }, 20);
            UiStyleFactory.CreateModernButton(botsRow.transform, _font, "BotsInc", "+", BtnNeutralBg, AccentCyan,
                new Vector2(0.76f, 0.08f), new Vector2(0.98f, 0.92f), new Vector2(4f, 0f), Vector2.zero,
                () => { _soloBots = Mathf.Min(9, _soloBots + 1); RefreshModeSelectionUi(); }, 20);

            // Target Kills row
            GameObject killsRow = CreateSettingsRow(_soloTabBody.transform, "SoloKillsRow", "MATCH GOAL", out _soloKillsLabel);
            UiStyleFactory.CreateModernButton(killsRow.transform, _font, "KillsDec", "-", BtnNeutralBg, AccentAmber,
                new Vector2(0.56f, 0.08f), new Vector2(0.76f, 0.92f), Vector2.zero, new Vector2(-4f, 0f),
                () => { if (_soloMode != MatchMode.GunGame && _soloMode != MatchMode.LaptopCapture) { _soloKills = Mathf.Max(5, _soloKills - 5); RefreshModeSelectionUi(); } }, 20);
            UiStyleFactory.CreateModernButton(killsRow.transform, _font, "KillsInc", "+", BtnNeutralBg, AccentAmber,
                new Vector2(0.76f, 0.08f), new Vector2(0.98f, 0.92f), new Vector2(4f, 0f), Vector2.zero,
                () => { if (_soloMode != MatchMode.GunGame && _soloMode != MatchMode.LaptopCapture) { _soloKills = Mathf.Min(60, _soloKills + 5); RefreshModeSelectionUi(); } }, 20);

            var spacer = new GameObject("Spacer");
            spacer.transform.SetParent(_soloTabBody.transform, false);
            spacer.AddComponent<LayoutElement>().flexibleHeight = 1f;

            Button deploy = UiStyleFactory.CreateModernButton(_soloTabBody.transform, _font, "StartSolo", "DEPLOY SOLO MATCH",
                new Color(0.14f, 0.66f, 0.34f, 1f), AccentGreen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    GameSettings.PlayerName = GameSettings.SanitizeName(_playerNameInput.text);
                    GameSettings.SaveAndApply();
                    GameManager.Instance.StartSoloMatch(_soloBots, _soloKills, _soloMode, _soloTeam);
                }, 19, true);
            deploy.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;
        }

        private void BuildHostTab(Transform parent)
        {
            _hostTabBody = CreateCleanVerticalTab(parent, "HostTab");

            string lan = NatHelper.GetLocalLanIp();
            Text info = UiStyleFactory.CreateText(_hostTabBody.transform, _font, "HostDesc",
                $"LAN IP: {lan}  |  Auto UPnP & STUN discovery  |  Press [ESC] in match for NAT Punch",
                14, FontStyle.Normal, AccentCyan, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
            info.gameObject.AddComponent<LayoutElement>().preferredHeight = 26f;

            BuildModePillGrid(_hostTabBody.transform, _hostModeBtns, m =>
            {
                _hostMode = m;
                RefreshModeSelectionUi();
            });

            // Host Team Row — ONLY visible for TeamDeathmatch & LaptopCapture!
            _hostTeamRow = CreateSettingsRow(_hostTabBody.transform, "HostTeamRow", "HOST TEAM", out _);
            _hostTeamBtn = UiStyleFactory.CreateModernButton(_hostTeamRow.transform, _font, "HostTeamBtn", "BLUE TEAM",
                TeamBlueCol, Color.white, new Vector2(0.42f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero,
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    _hostTeam = _hostTeam == 1 ? (byte)2 : (byte)1;
                    UpdateTeamButtonVisual(_hostTeamBtn, _hostTeamBtnText, _hostTeam);
                }, 15, true);
            _hostTeamBtnText = _hostTeamBtn.GetComponentInChildren<Text>();

            // Port row
            GameObject portRow = CreateSettingsRow(_hostTabBody.transform, "HostPortRow", "UDP PORT", out _);
            _hostPortInput = UiStyleFactory.CreateModernInput(portRow.transform, _font, "HostPort",
                GameSettings.LastPort.ToString(), "7777",
                new Vector2(0.42f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero);

            // Bots & Goal row
            GameObject hBotsRow = CreateSettingsRow(_hostTabBody.transform, "HostBotsRow", "FILL BOTS", out _hostBotsLabel);
            UiStyleFactory.CreateModernButton(hBotsRow.transform, _font, "HBotsDec", "-", BtnNeutralBg, AccentCyan,
                new Vector2(0.56f, 0.08f), new Vector2(0.76f, 0.92f), Vector2.zero, new Vector2(-4f, 0f),
                () => { _hostBots = Mathf.Max(0, _hostBots - 1); RefreshModeSelectionUi(); }, 20);
            UiStyleFactory.CreateModernButton(hBotsRow.transform, _font, "HBotsInc", "+", BtnNeutralBg, AccentCyan,
                new Vector2(0.76f, 0.08f), new Vector2(0.98f, 0.92f), new Vector2(4f, 0f), Vector2.zero,
                () => { _hostBots = Mathf.Min(8, _hostBots + 1); RefreshModeSelectionUi(); }, 20);

            GameObject hKillsRow = CreateSettingsRow(_hostTabBody.transform, "HostKillsRow", "MATCH GOAL", out _hostKillsLabel);
            UiStyleFactory.CreateModernButton(hKillsRow.transform, _font, "HKillsDec", "-", BtnNeutralBg, AccentAmber,
                new Vector2(0.56f, 0.08f), new Vector2(0.76f, 0.92f), Vector2.zero, new Vector2(-4f, 0f),
                () => { if (_hostMode != MatchMode.GunGame && _hostMode != MatchMode.LaptopCapture) { _hostKills = Mathf.Max(5, _hostKills - 5); RefreshModeSelectionUi(); } }, 20);
            UiStyleFactory.CreateModernButton(hKillsRow.transform, _font, "HKillsInc", "+", BtnNeutralBg, AccentAmber,
                new Vector2(0.76f, 0.08f), new Vector2(0.98f, 0.92f), new Vector2(4f, 0f), Vector2.zero,
                () => { if (_hostMode != MatchMode.GunGame && _hostMode != MatchMode.LaptopCapture) { _hostKills = Mathf.Min(60, _hostKills + 5); RefreshModeSelectionUi(); } }, 20);

            var spacer = new GameObject("Spacer");
            spacer.transform.SetParent(_hostTabBody.transform, false);
            spacer.AddComponent<LayoutElement>().flexibleHeight = 1f;

            Button hostBtn = UiStyleFactory.CreateModernButton(_hostTabBody.transform, _font, "StartHost", "LAUNCH UDP HOST SERVER",
                new Color(0.76f, 0.45f, 0.10f, 1f), AccentAmber, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                OnStartHostClicked, 18, true);
            hostBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;
        }

        private void BuildJoinTab(Transform parent)
        {
            _joinTabBody = CreateCleanVerticalTab(parent, "JoinTab");

            Text desc = UiStyleFactory.CreateText(_joinTabBody.transform, _font, "JoinDesc",
                "Same Wi-Fi/LAN -> enter Host LAN IP (192.168...). Online -> exchange STUN IP:Port & PUNCH NAT (or Radmin VPN).", 13, FontStyle.Normal, AccentCyan,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleLeft);
            desc.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

            GameObject ipRow = CreateSettingsRow(_joinTabBody.transform, "JoinIpRow", "HOST IP / DOMAIN", out _);
            _joinIpInput = UiStyleFactory.CreateModernInput(ipRow.transform, _font, "JoinIp",
                GameSettings.LastHostIp, "Host IP or IP:Port",
                new Vector2(0.42f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero);

            GameObject portRow = CreateSettingsRow(_joinTabBody.transform, "JoinPortRow", "HOST UDP PORT", out _);
            _joinPortInput = UiStyleFactory.CreateModernInput(portRow.transform, _font, "JoinPort",
                GameSettings.LastPort.ToString(), "7777",
                new Vector2(0.42f, 0.08f), new Vector2(0.65f, 0.92f), Vector2.zero, Vector2.zero);
            UiStyleFactory.CreateText(portRow.transform, _font, "LocPLbl", "MY LOCAL PORT:", 13, FontStyle.Bold, AccentCyan,
                new Vector2(0.66f, 0f), new Vector2(0.84f, 1f), Vector2.zero, Vector2.zero, TextAnchor.MiddleRight);
            _joinLocalPortInput = UiStyleFactory.CreateModernInput(portRow.transform, _font, "JoinLocalPort",
                "7778", "7778",
                new Vector2(0.85f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero);

            GameObject teamRow = CreateSettingsRow(_joinTabBody.transform, "JoinTeamRow", "TEAM (IF TEAM MODE)", out _);
            _joinTeamBtn = UiStyleFactory.CreateModernButton(teamRow.transform, _font, "JoinTeamBtn", "RED TEAM",
                TeamRedCol, Color.white, new Vector2(0.42f, 0.08f), new Vector2(0.98f, 0.92f), Vector2.zero, Vector2.zero,
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    _joinTeam = _joinTeam == 1 ? (byte)2 : (byte)1;
                    UpdateTeamButtonVisual(_joinTeamBtn, _joinTeamBtnText, _joinTeam);
                }, 15, true);
            _joinTeamBtnText = _joinTeamBtn.GetComponentInChildren<Text>();

            // Client NAT / STUN Diagnostic card right inside Join tab
            GameObject natCard = UiStyleFactory.CreateCard(_joinTabBody.transform, "JoinNatCard",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.07f, 0.095f, 0.145f, 0.96f), BorderSubtle);
            natCard.AddComponent<LayoutElement>().preferredHeight = 76f;

            _joinStunInfoText = UiStyleFactory.CreateText(natCard.transform, _font, "JoinStunTxt",
                "Click CHECK STUN to see your Public IP:Port before connecting.", 13, FontStyle.Bold, Color.white,
                new Vector2(0f, 0f), new Vector2(0.66f, 1f), new Vector2(12f, 6f), new Vector2(-6f, -6f), TextAnchor.MiddleLeft);

            UiStyleFactory.CreateModernButton(natCard.transform, _font, "BtnProbeClientStun", "CHECK STUN",
                BtnNeutralBg, AccentCyan, new Vector2(0.67f, 0.52f), new Vector2(0.98f, 0.90f), Vector2.zero, Vector2.zero,
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    int locPort = int.TryParse(_joinLocalPortInput.text, out int p) ? p : 7778;
                    if (!UdpNetworkManager.Instance.PrepareClientPreBind(locPort, out string err))
                        ShowConnectionStatus(err, true);
                    RefreshJoinNatInfo();
                }, 13);

            UiStyleFactory.CreateModernButton(natCard.transform, _font, "BtnCopyClientStun", "COPY MY STUN",
                BtnNeutralBg, AccentAmber, new Vector2(0.67f, 0.10f), new Vector2(0.98f, 0.48f), Vector2.zero, Vector2.zero,
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    if (UdpNetworkManager.Instance != null)
                    {
                        GUIUtility.systemCopyBuffer = UdpNetworkManager.Instance.PublicEndPointText;
                        ShowConnectionStatus("Copied your STUN IP:Port -> " + UdpNetworkManager.Instance.PublicEndPointText, false);
                    }
                }, 13);

            var spacer = new GameObject("Spacer");
            spacer.transform.SetParent(_joinTabBody.transform, false);
            spacer.AddComponent<LayoutElement>().flexibleHeight = 1f;

            Button connectBtn = UiStyleFactory.CreateModernButton(_joinTabBody.transform, _font, "StartJoin", "CONNECT TO SERVER",
                new Color(0.14f, 0.66f, 0.34f, 1f), AccentGreen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                OnJoinClicked, 18, true);
            connectBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 52f;
        }

        private void RefreshJoinNatInfo()
        {
            if (_joinStunInfoText == null || UdpNetworkManager.Instance == null) return;
            UdpNetworkManager net = UdpNetworkManager.Instance;
            if (net.Role == NetworkRole.Client)
            {
                string natCol = net.IsSymmetricNat ? "#FF5252" : "#38DE75";
                _joinStunInfoText.text =
                    $"<color=#2ED6F5>YOUR STUN:</color> {net.PublicEndPointText}  (Local :{net.BoundPort})\n" +
                    $"<color={natCol}>{net.NatTypeText}</color>";
            }
            else
            {
                _joinStunInfoText.text =
                    "Online Hole Punch needs BOTH players' STUN IP:Port!\n" +
                    "Click CHECK STUN, send your STUN to Host (for ESC -> PUNCH NAT), then CONNECT.";
            }
        }

        private GameObject CreateCleanVerticalTab(Transform parent, string name)
        {
            GameObject go = UiStyleFactory.CreateFlatPanel(parent, name, Vector2.zero, Vector2.one,
                new Vector2(20f, 16f), new Vector2(-20f, -16f), Color.clear);
            var vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            return go;
        }

        private void BuildModePillGrid(Transform parent, Button[] outButtons, Action<MatchMode> onPick)
        {
            GameObject row = UiStyleFactory.CreateFlatPanel(parent, "ModePillRow", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            row.AddComponent<LayoutElement>().preferredHeight = 52f;
            var hlg = row.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            for (int i = 0; i < 4; i++)
            {
                MatchMode captured = (MatchMode)i;
                outButtons[i] = UiStyleFactory.CreateModernButton(row.transform, _font, "ModePill_" + i,
                    ShortModeNames[i], BtnNeutralBg, AccentCyan, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                    () =>
                    {
                        ProceduralAudio.Instance?.PlayUiClick();
                        onPick(captured);
                    }, 14);
            }
        }

        private GameObject CreateSettingsRow(Transform parent, string name, string title, out Text valueLabel)
        {
            GameObject row = UiStyleFactory.CreateCard(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                new Color(0.08f, 0.11f, 0.16f, 0.90f), new Color(1f, 1f, 1f, 0.08f));
            row.AddComponent<LayoutElement>().preferredHeight = 46f;

            valueLabel = UiStyleFactory.CreateText(row.transform, _font, "Lbl", title, 16, FontStyle.Bold, Color.white,
                new Vector2(0f, 0f), new Vector2(0.54f, 1f), new Vector2(14f, 0f), Vector2.zero, TextAnchor.MiddleLeft);
            return row;
        }

        private void RefreshModeSelectionUi()
        {
            for (int i = 0; i < 4; i++)
            {
                bool sActive = (int)_soloMode == i;
                UiStyleFactory.SetButtonTheme(_soloModeBtns[i],
                    sActive ? new Color(0.14f, 0.34f, 0.50f, 1f) : BtnNeutralBg,
                    sActive ? AccentAmber : BorderSubtle);

                bool hActive = (int)_hostMode == i;
                UiStyleFactory.SetButtonTheme(_hostModeBtns[i],
                    hActive ? new Color(0.14f, 0.34f, 0.50f, 1f) : BtnNeutralBg,
                    hActive ? AccentAmber : BorderSubtle);
            }

            // Completely hide team selection rows for non-team modes (Deathmatch & GunGame)
            bool soloIsTeam = _soloMode == MatchMode.TeamDeathmatch || _soloMode == MatchMode.LaptopCapture;
            if (_soloTeamRow != null) _soloTeamRow.SetActive(soloIsTeam);

            bool hostIsTeam = _hostMode == MatchMode.TeamDeathmatch || _hostMode == MatchMode.LaptopCapture;
            if (_hostTeamRow != null) _hostTeamRow.SetActive(hostIsTeam);

            if (_soloBotsLabel != null) _soloBotsLabel.text = $"AI BOTS: <color=#2ED6F5>{_soloBots}</color>";
            if (_soloKillsLabel != null)
            {
                _soloKillsLabel.text = _soloMode == MatchMode.GunGame
                    ? "GOAL: <color=#FFB830>10 WEAPONS</color>"
                    : (_soloMode == MatchMode.LaptopCapture ? "GOAL: <color=#38DE75>3 LAPTOPS</color>" : $"TARGET KILLS: <color=#FFB830>{_soloKills}</color>");
            }

            if (_hostBotsLabel != null) _hostBotsLabel.text = $"FILL BOTS: <color=#2ED6F5>{_hostBots}</color>";
            if (_hostKillsLabel != null)
            {
                _hostKillsLabel.text = _hostMode == MatchMode.GunGame
                    ? "GOAL: <color=#FFB830>10 WEAPONS</color>"
                    : (_hostMode == MatchMode.LaptopCapture ? "GOAL: <color=#38DE75>3 LAPTOPS</color>" : $"TARGET KILLS: <color=#FFB830>{_hostKills}</color>");
            }
        }

        private static void UpdateTeamButtonVisual(Button btn, Text lbl, byte team)
        {
            lbl.text = team == 1 ? "BLUE TEAM" : "RED TEAM";
            Color c = team == 1 ? TeamBlueCol : TeamRedCol;
            UiStyleFactory.SetButtonTheme(btn, c, Color.white);
        }

        private void SelectMenuTab(int index)
        {
            ProceduralAudio.Instance?.PlayUiClick();
            _soloTabBody.SetActive(index == 0);
            _hostTabBody.SetActive(index == 1);
            _joinTabBody.SetActive(index == 2);

            UiStyleFactory.SetButtonTheme(_tabSoloBtn, index == 0 ? new Color(0.14f, 0.34f, 0.46f, 1f) : BtnNeutralBg, AccentCyan);
            UiStyleFactory.SetButtonTheme(_tabHostBtn, index == 1 ? new Color(0.36f, 0.24f, 0.10f, 1f) : BtnNeutralBg, AccentAmber);
            UiStyleFactory.SetButtonTheme(_tabJoinBtn, index == 2 ? new Color(0.12f, 0.34f, 0.20f, 1f) : BtnNeutralBg, AccentGreen);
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

            int localBindPort = (_joinLocalPortInput != null && int.TryParse(_joinLocalPortInput.text, out int lp)) ? lp : 7778;
            ShowConnectionStatus("Connecting to UDP server...", false);
            if (!GameManager.Instance.StartClientConnect(_joinIpInput.text, port, _joinTeam, out string err, localBindPort))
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

        // --- ARMORY & COSMETICS SHOP MODAL ---

        private void BuildSkinShopModal()
        {
            _shopPanel = UiStyleFactory.CreateFlatPanel(_canvas.transform, "SkinShopModal",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.85f));

            GameObject card = UiStyleFactory.CreateCard(_shopPanel.transform, "ShopCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-590f, -400f), new Vector2(590f, 400f), CardBg, BorderSubtle);

            UiStyleFactory.CreateText(card.transform, _font, "Title", "ARMORY & COSMETICS SHOP", 30, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(0.56f, 1f), new Vector2(28f, -64f), new Vector2(0f, -18f), TextAnchor.MiddleLeft);

            GameObject coinPill = UiStyleFactory.CreateCard(card.transform, "ShopCoinPill",
                new Vector2(0.58f, 1f), new Vector2(0.84f, 1f),
                new Vector2(0f, -62f), new Vector2(0f, -20f), SubCardBg, new Color(0.22f, 0.86f, 0.46f, 0.55f));
            _shopCoinsText = UiStyleFactory.CreateText(coinPill.transform, _font, "ShopCoins", "BALANCE: 0 $", 20, FontStyle.Bold, AccentGreen,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);

            UiStyleFactory.CreateModernButton(card.transform, _font, "CloseShop", "CLOSE", new Color(0.26f, 0.12f, 0.14f, 1f), AccentRed,
                new Vector2(0.855f, 1f), new Vector2(1f, 1f), new Vector2(0f, -62f), new Vector2(-24f, -20f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); _shopOpen = false; _shopPanel.SetActive(false); }, 15);

            // 4 Category Tabs
            string[] tabTitles = { "WEAPON SKINS", "CHARACTER SUITS", "HATS", "GLASSES" };
            for (int i = 0; i < 4; i++)
            {
                ShopTab tab = (ShopTab)i;
                float x0 = 0.024f + i * 0.165f;
                float x1 = x0 + 0.158f;
                _shopTabBtns[i] = UiStyleFactory.CreateModernButton(card.transform, _font, "ShopTab_" + i, tabTitles[i],
                    BtnNeutralBg, AccentCyan, new Vector2(x0, 1f), new Vector2(x1, 1f),
                    new Vector2(0f, -116f), new Vector2(0f, -74f),
                    () =>
                    {
                        ProceduralAudio.Instance?.PlayUiClick();
                        _activeShopTab = tab;
                        RebuildShopList();
                    }, 14);
            }

            // Scrollable Items List (left 67%)
            GameObject scrollCard = UiStyleFactory.CreateCard(card.transform, "ShopListCard",
                new Vector2(0f, 0f), new Vector2(0.68f, 1f),
                new Vector2(26f, 134f), new Vector2(-8f, -128f), SubCardBg, BorderSubtle);

            GameObject viewport = UiStyleFactory.CreateFlatPanel(scrollCard.transform, "Viewport",
                Vector2.zero, Vector2.one, new Vector2(8f, 8f), new Vector2(-8f, -8f), Color.clear);
            viewport.AddComponent<RectMask2D>();

            GameObject content = new GameObject("Content");
            content.transform.SetParent(viewport.transform, false);
            var contentRt = content.AddComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            var vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.padding = new RectOffset(4, 4, 4, 4);
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            var csf = content.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            _shopListContent = content.transform;

            _shopScrollRect = scrollCard.AddComponent<ScrollRect>();
            _shopScrollRect.viewport = viewport.GetComponent<RectTransform>();
            _shopScrollRect.content = contentRt;
            _shopScrollRect.horizontal = false;
            _shopScrollRect.vertical = true;
            _shopScrollRect.scrollSensitivity = 32f;

            // Right Live 3D Character Preview inside Shop
            GameObject shopPrevCard = UiStyleFactory.CreateCard(card.transform, "ShopPreviewCard",
                new Vector2(0.68f, 0f), new Vector2(1f, 1f),
                new Vector2(8f, 134f), new Vector2(-26f, -74f), SubCardBg, BorderSubtle);

            UiStyleFactory.CreateText(shopPrevCard.transform, _font, "PrevHdr", "LIVE 3D OPERATOR", 16, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 1f), new Vector2(0.66f, 1f), new Vector2(14f, -40f), new Vector2(0f, -10f), TextAnchor.MiddleLeft);
            UiStyleFactory.CreateModernButton(shopPrevCard.transform, _font, "ShopCycleGun", "SWAP GUN",
                BtnNeutralBg, AccentAmber, new Vector2(0.64f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -40f), new Vector2(-12f, -10f), () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    _previewRig?.CyclePreviewWeapon();
                }, 12);

            GameObject rawFrame = UiStyleFactory.CreateCard(shopPrevCard.transform, "ShopRawFrame",
                new Vector2(0f, 0f), new Vector2(1f, 1f),
                new Vector2(14f, 128f), new Vector2(-14f, -46f), new Color(0.05f, 0.07f, 0.11f, 1f), new Color(0.18f, 0.84f, 0.96f, 0.35f));
            var rawGo = new GameObject("ShopPreviewRaw");
            rawGo.transform.SetParent(rawFrame.transform, false);
            var rawRt = rawGo.AddComponent<RectTransform>();
            rawRt.anchorMin = Vector2.zero;
            rawRt.anchorMax = Vector2.one;
            rawRt.offsetMin = new Vector2(4f, 4f);
            rawRt.offsetMax = new Vector2(-4f, -4f);
            var rawImg = rawGo.AddComponent<RawImage>();
            rawImg.texture = _previewRig != null ? _previewRig.Texture : null;
            rawImg.raycastTarget = false;

            _shopEquippedSummaryText = UiStyleFactory.CreateText(shopPrevCard.transform, _font, "ShopEquipSum", "", 14, FontStyle.Bold, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(14f, 12f), new Vector2(-14f, 122f), TextAnchor.UpperLeft);

            // Promo Code Footer
            GameObject promoCard = UiStyleFactory.CreateCard(card.transform, "PromoRowCard",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(26f, 64f), new Vector2(-26f, 122f), SubCardBg, new Color(0.98f, 0.66f, 0.16f, 0.35f));

            UiStyleFactory.CreateText(promoCard.transform, _font, "PromoLbl", "PROMO CODE:", 16, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 0f), new Vector2(0.18f, 1f), new Vector2(16f, 0f), Vector2.zero, TextAnchor.MiddleLeft);
            _promoInput = UiStyleFactory.CreateModernInput(promoCard.transform, _font, "PromoInput", "",
                "Enter code",
                new Vector2(0.18f, 0.14f), new Vector2(0.54f, 0.86f), Vector2.zero, new Vector2(-8f, 0f));
            UiStyleFactory.CreateModernButton(promoCard.transform, _font, "RedeemBtn", "REDEEM +1000 $",
                new Color(0.16f, 0.64f, 0.34f, 1f), AccentGreen,
                new Vector2(0.54f, 0.14f), new Vector2(0.76f, 0.86f), new Vector2(6f, 0f), new Vector2(-12f, 0f),
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    EconomyManager.TryRedeemPromoCode(_promoInput.text, out string msg);
                    _shopStatusText.text = msg;
                    RefreshSkinShopUi();
                }, 15, true);
            UiStyleFactory.CreateText(promoCard.transform, _font, "WinNote", "Win any match -> +50 $", 14, FontStyle.Bold, AccentCyan,
                new Vector2(0.77f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-16f, 0f), TextAnchor.MiddleRight);

            _shopStatusText = UiStyleFactory.CreateText(card.transform, _font, "ShopStatus", "", 16, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(28f, 18f), new Vector2(-28f, 56f), TextAnchor.MiddleLeft);

            _shopPanel.SetActive(false);
        }

        private void OpenSkinShop()
        {
            ProceduralAudio.Instance?.PlayUiClick();
            _shopStatusText.text = "Select any Weapon Skin, Character Suit (try Cow Costume!), Hat, or Glasses!";
            _shopOpen = true;
            _shopPanel.SetActive(true);
            RebuildShopList();
            RefreshSkinShopUi();
        }

        private void RebuildShopList()
        {
            for (int i = 0; i < 4; i++)
            {
                bool active = (int)_activeShopTab == i;
                UiStyleFactory.SetButtonTheme(_shopTabBtns[i],
                    active ? new Color(0.16f, 0.36f, 0.52f, 1f) : BtnNeutralBg,
                    active ? AccentAmber : BorderSubtle);
            }

            for (int i = _shopListContent.childCount - 1; i >= 0; i--)
            {
                GameObject c = _shopListContent.GetChild(i).gameObject;
                c.transform.SetParent(null, false);
                Destroy(c);
            }

            EconomyManager.EnsureLoaded();

            if (_activeShopTab == ShopTab.WeaponSkins)
            {
                foreach (WeaponSkinSpec skin in EconomyManager.Skins)
                {
                    string id = skin.Id;
                    bool owned = EconomyManager.IsSkinUnlocked(id);
                    bool equipped = EconomyManager.EquippedSkinId == id;
                    BuildShopItemRow(
                        skin.DisplayName,
                        skin.Rarity,
                        skin.Price,
                        owned,
                        equipped,
                        skin.PrimaryTint,
                        skin.AccentEmission == Color.clear ? skin.SecondaryTint : skin.AccentEmission,
                        () =>
                        {
                            EconomyManager.TryBuyOrEquipSkin(id, out string msg);
                            _shopStatusText.text = msg;
                            GameManager.Instance?.LocalController?.RebuildViewmodel();
                            RebuildShopList();
                            RefreshSkinShopUi();
                        });
                }
            }
            else if (_activeShopTab == ShopTab.CharacterSuits)
            {
                foreach (CharacterSkinSpec suit in EconomyManager.CharacterSkins)
                {
                    string id = suit.Id;
                    bool owned = EconomyManager.IsCharSkinUnlocked(id);
                    bool equipped = EconomyManager.EquippedCharSkinId == id;
                    BuildShopItemRow(
                        suit.DisplayName,
                        suit.Rarity,
                        suit.Price,
                        owned,
                        equipped,
                        suit.TorsoColor,
                        suit.IsCowCostume ? new Color(0.98f, 0.62f, 0.74f) : suit.AccentColor,
                        () =>
                        {
                            EconomyManager.TryBuyOrEquipCharacterSkin(id, out string msg);
                            _shopStatusText.text = msg;
                            ApplyLocalCosmeticsImmediate();
                            RebuildShopList();
                            RefreshSkinShopUi();
                        });
                }
            }
            else if (_activeShopTab == ShopTab.Hats)
            {
                foreach (CosmeticSpec hat in EconomyManager.Hats)
                {
                    string id = hat.Id;
                    bool owned = EconomyManager.IsHatUnlocked(id);
                    bool equipped = EconomyManager.EquippedHatId == id;
                    BuildShopItemRow(
                        hat.DisplayName,
                        hat.Rarity,
                        hat.Price,
                        owned,
                        equipped,
                        hat.PrimaryColor,
                        hat.AccentColor,
                        () =>
                        {
                            EconomyManager.TryBuyOrEquipHat(id, out string msg);
                            _shopStatusText.text = msg;
                            ApplyLocalCosmeticsImmediate();
                            RebuildShopList();
                            RefreshSkinShopUi();
                        });
                }
            }
            else
            {
                foreach (CosmeticSpec gl in EconomyManager.Glasses)
                {
                    string id = gl.Id;
                    bool owned = EconomyManager.IsGlassesUnlocked(id);
                    bool equipped = EconomyManager.EquippedGlassesId == id;
                    BuildShopItemRow(
                        gl.DisplayName,
                        gl.Rarity,
                        gl.Price,
                        owned,
                        equipped,
                        gl.PrimaryColor,
                        gl.AccentColor,
                        () =>
                        {
                            EconomyManager.TryBuyOrEquipGlasses(id, out string msg);
                            _shopStatusText.text = msg;
                            ApplyLocalCosmeticsImmediate();
                            RebuildShopList();
                            RefreshSkinShopUi();
                        });
                }
            }

            if (_shopScrollRect != null) _shopScrollRect.verticalNormalizedPosition = 1f;
        }

        private void BuildShopItemRow(
            string displayName,
            string rarity,
            int price,
            bool owned,
            bool equipped,
            Color swatchPrimary,
            Color swatchAccent,
            Action onAction)
        {
            GameObject row = UiStyleFactory.CreateCard(_shopListContent, "Row_" + displayName,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                equipped ? new Color(0.11f, 0.22f, 0.18f, 0.96f) : new Color(0.10f, 0.13f, 0.18f, 0.94f),
                equipped ? AccentGreen : BorderSubtle);
            row.AddComponent<LayoutElement>().preferredHeight = 62f;

            // Dual swatch pill
            GameObject sw1 = UiStyleFactory.CreateFlatPanel(row.transform, "Sw1",
                new Vector2(0f, 0.16f), new Vector2(0f, 0.84f),
                new Vector2(12f, 0f), new Vector2(46f, 0f), swatchPrimary, true);
            sw1.GetComponent<Image>().raycastTarget = false;
            GameObject sw2 = UiStyleFactory.CreateFlatPanel(sw1.transform, "Sw2",
                new Vector2(0.55f, 0f), new Vector2(1f, 1f),
                Vector2.zero, Vector2.zero, swatchAccent, true);
            sw2.GetComponent<Image>().raycastTarget = false;

            UiStyleFactory.CreateText(row.transform, _font, "ItemTitle",
                $"{displayName}\n<color=#8FB2CE><size=13>{rarity}</size></color>",
                16, FontStyle.Bold, Color.white,
                new Vector2(0f, 0f), new Vector2(0.70f, 1f), new Vector2(60f, 4f), new Vector2(0f, -4f), TextAnchor.MiddleLeft);

            string btnLabel = equipped ? "EQUIPPED" : (owned ? "EQUIP" : $"BUY {price} $");
            Color btnCol = equipped
                ? new Color(0.16f, 0.65f, 0.34f, 1f)
                : (owned ? new Color(0.14f, 0.56f, 0.72f, 1f)
                    : (EconomyManager.Coins >= price ? new Color(0.78f, 0.48f, 0.12f, 1f) : new Color(0.24f, 0.26f, 0.30f, 1f)));

            UiStyleFactory.CreateModernButton(row.transform, _font, "BuyEquipBtn", btnLabel,
                btnCol, Color.white, new Vector2(0.71f, 0.14f), new Vector2(0.985f, 0.86f), Vector2.zero, Vector2.zero,
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    onAction?.Invoke();
                }, 14, true);
        }

        private static void ApplyLocalCosmeticsImmediate()
        {
            if (GameManager.Instance?.LocalAvatar != null)
            {
                GameManager.Instance.LocalAvatar.SetCosmetics(
                    EconomyManager.GetEquippedCharSkinIndex(),
                    EconomyManager.GetEquippedHatIndex(),
                    EconomyManager.GetEquippedGlassesIndex());
            }
        }

        private void RefreshSkinShopUi()
        {
            EconomyManager.EnsureLoaded();
            if (_shopCoinsText != null) _shopCoinsText.text = $"BALANCE: {EconomyManager.Coins} $";
            _previewRig?.RefreshPreview();

            string gearSummary =
                $"<color=#FFB830>WEAPON:</color> {EconomyManager.GetEquippedSkin().DisplayName}\n" +
                $"<color=#2ED6F5>SUIT:</color> {EconomyManager.GetEquippedCharacterSkin().DisplayName}\n" +
                $"<color=#38DE75>HAT:</color> {EconomyManager.GetEquippedHat().DisplayName}\n" +
                $"<color=#E68EFF>GLASSES:</color> {EconomyManager.GetEquippedGlasses().DisplayName}";

            if (_shopEquippedSummaryText != null) _shopEquippedSummaryText.text = gearSummary;
            if (_menuShowcaseGearText != null) _menuShowcaseGearText.text = gearSummary;
        }

        // --- SETTINGS MODAL ---

        private void BuildSettingsModal()
        {
            _settingsPanel = UiStyleFactory.CreateFlatPanel(_canvas.transform, "SettingsModal",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.82f));
            GameObject card = UiStyleFactory.CreateCard(_settingsPanel.transform, "SettingsCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-410f, -395f), new Vector2(410f, 395f), CardBg, BorderSubtle);

            UiStyleFactory.CreateText(card.transform, _font, "Title", "SETTINGS", 30, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -64f), new Vector2(-28f, -16f), TextAnchor.MiddleLeft);

            float y = -82f;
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

            UiStyleFactory.CreateText(card.transform, _font, "QualLbl", "Graphics Quality", 17, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(28f, y - 38f), new Vector2(0f, y), TextAnchor.MiddleLeft);
            Button qBtn = UiStyleFactory.CreateModernButton(card.transform, _font, "QualBtn", "Medium",
                BtnNeutralBg, AccentCyan, new Vector2(0.48f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, y - 38f), new Vector2(-10f, y),
                () =>
                {
                    int maxQ = Mathf.Max(1, QualitySettings.names.Length);
                    _tempQuality = (_tempQuality + 1) % maxQ;
                    _qualityBtnText.text = QualitySettings.names[_tempQuality];
                }, 15);
            _qualityBtnText = qBtn.GetComponentInChildren<Text>();
            y -= 52f;

            UiStyleFactory.CreateText(card.transform, _font, "ChLbl", "Crosshair Color", 17, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(28f, y - 38f), new Vector2(0f, y), TextAnchor.MiddleLeft);
            Button cBtn = UiStyleFactory.CreateModernButton(card.transform, _font, "ChBtn", "Cyan",
                BtnNeutralBg, AccentCyan, new Vector2(0.48f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, y - 38f), new Vector2(-10f, y),
                () =>
                {
                    _tempCrosshairIdx = (_tempCrosshairIdx + 1) % GameSettings.CrosshairColorNames.Length;
                    _crosshairBtnText.text = GameSettings.CrosshairColorNames[_tempCrosshairIdx];
                }, 15);
            _crosshairBtnText = cBtn.GetComponentInChildren<Text>();
            y -= 52f;

            UiStyleFactory.CreateText(card.transform, _font, "BotDiffLbl", "Bot Difficulty", 17, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(28f, y - 38f), new Vector2(0f, y), TextAnchor.MiddleLeft);
            Button bdBtn = UiStyleFactory.CreateModernButton(card.transform, _font, "BotDiffBtn", "Normal",
                BtnNeutralBg, AccentAmber, new Vector2(0.48f, 1f), new Vector2(0.95f, 1f),
                new Vector2(0f, y - 38f), new Vector2(-10f, y),
                () =>
                {
                    _tempBotDifficulty = (_tempBotDifficulty + 1) % GameSettings.BotDifficultyNames.Length;
                    _botDiffBtnText.text = GameSettings.BotDifficultyNames[_tempBotDifficulty];
                }, 15);
            _botDiffBtnText = bdBtn.GetComponentInChildren<Text>();

            UiStyleFactory.CreateModernButton(card.transform, _font, "ResetDef", "RESET DEFAULTS",
                new Color(0.30f, 0.16f, 0.16f, 1f), AccentRed,
                new Vector2(0f, 0f), new Vector2(0.42f, 0f), new Vector2(28f, 22f), new Vector2(-8f, 76f),
                () => { GameSettings.ResetToDefaults(); SyncSettingsUiFromData(); }, 15);

            UiStyleFactory.CreateModernButton(card.transform, _font, "SaveClose", "SAVE & APPLY",
                new Color(0.14f, 0.66f, 0.34f, 1f), AccentGreen,
                new Vector2(0.44f, 0f), new Vector2(1f, 0f), new Vector2(8f, 22f), new Vector2(-28f, 76f),
                SaveAndCloseSettings, 16, true);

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
            _tempBotDifficulty = Mathf.Clamp(GameSettings.BotDifficultyIndex, 0, GameSettings.BotDifficultyNames.Length - 1);
            if (_botDiffBtnText != null) _botDiffBtnText.text = GameSettings.BotDifficultyNames[_tempBotDifficulty];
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
            GameSettings.BotDifficultyIndex = _tempBotDifficulty;
            GameSettings.SaveAndApply();
            _settingsOpen = false;
            _settingsPanel.SetActive(false);
        }

        // --- CONTROLS & ARSENAL MODAL ---

        private void BuildGuideModal()
        {
            _guidePanel = UiStyleFactory.CreateFlatPanel(_canvas.transform, "GuideModal",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.82f));
            GameObject card = UiStyleFactory.CreateCard(_guidePanel.transform, "GuideCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-490f, -385f), new Vector2(490f, 385f), CardBg, BorderSubtle);

            UiStyleFactory.CreateText(card.transform, _font, "Title", "CONTROLS, MECHANICS & ARSENAL", 28, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -60f), new Vector2(-28f, -16f), TextAnchor.MiddleLeft);

            string body =
                "CONTROLS:\n" +
                "  WASD Move  |  Shift Sprint  |  Space Jump (or Stand up)  |  C / Ctrl Crouch  |  Z Prone (Lie Down)\n" +
                "  LMB Fire / Katana Slash  |  RMB Aim / Scope  |  R Reload  |  1 / 2 Swap  |  E Pickup  |  F5 3rd-Person View\n" +
                "  TAB Scoreboard  |  ESC Pause Menu / Switch Team (in Team Modes)\n\n" +
                "COMBAT & REGENERATION:\n" +
                "  * HITBOXES: HEAD (Helmet) = 2x DAMAGE  |  BODY = 1x DAMAGE (clean hitboxes, crouch & prone lower your profile!)\n" +
                "  * HEALTH REGENERATION: Avoid damage for 10 seconds to gradually regenerate back to 100 HP!\n" +
                "  * ONI KATANA: Spawns in Central Japanese Pavilion! Boosts movement speed by +42% and kills in 3 slashes!\n\n" +
                "ARSENAL (RANGE FALLOFF):\n" +
                "  0. Oni Katana      | 35 Body / 70 Head   | Melee 3.6m (+42% Move Speed!)\n" +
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

            UiStyleFactory.CreateText(card.transform, _font, "GuideBody", body, 15, FontStyle.Normal, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(28f, 82f), new Vector2(-28f, -66f), TextAnchor.UpperLeft);

            UiStyleFactory.CreateModernButton(card.transform, _font, "CloseGuide", "CLOSE",
                new Color(0.14f, 0.42f, 0.56f, 1f), AccentCyan,
                new Vector2(0.32f, 0f), new Vector2(0.68f, 0f), new Vector2(0f, 20f), new Vector2(0f, 70f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); _guideOpen = false; _guidePanel.SetActive(false); }, 16, true);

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
            _hudPanel = UiStyleFactory.CreateFlatPanel(_canvas.transform, "HUD",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);

            _matrixRainOverlay = UiStyleFactory.CreateFlatPanel(_hudPanel.transform, "MatrixOverlay",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0f, 0.14f, 0.04f, 0.18f));
            _matrixRainOverlay.GetComponent<Image>().raycastTarget = false;
            _matrixRainText = UiStyleFactory.CreateText(_matrixRainOverlay.transform, _font, "MatrixText", "", 18, FontStyle.Bold,
                new Color(0.18f, 1.0f, 0.36f, 0.65f), Vector2.zero, Vector2.one, new Vector2(18f, 18f), new Vector2(-18f, -18f), TextAnchor.UpperLeft, false);
            _matrixRainOverlay.SetActive(false);

            GameObject flashGo = UiStyleFactory.CreateFlatPanel(_hudPanel.transform, "DamageFlash",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.85f, 0.08f, 0.08f, 0f));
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

            _damageTakenToastText = UiStyleFactory.CreateText(_hudPanel.transform, _font, "DmgTakenToast", "", 20, FontStyle.Bold, AccentRed,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180f, -92f), new Vector2(180f, -56f), TextAnchor.MiddleCenter);

            // Sniper Scope
            _sniperScopeRoot = UiStyleFactory.CreateFlatPanel(_hudPanel.transform, "SniperScope",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            UiStyleFactory.CreateFlatPanel(_sniperScopeRoot.transform, "Top", new Vector2(0f, 0.78f), new Vector2(1f, 1f), Vector2.zero, Vector2.zero, Color.black);
            UiStyleFactory.CreateFlatPanel(_sniperScopeRoot.transform, "Bot", new Vector2(0f, 0f), new Vector2(1f, 0.22f), Vector2.zero, Vector2.zero, Color.black);
            UiStyleFactory.CreateFlatPanel(_sniperScopeRoot.transform, "Left", new Vector2(0f, 0.22f), new Vector2(0.32f, 0.78f), Vector2.zero, Vector2.zero, Color.black);
            UiStyleFactory.CreateFlatPanel(_sniperScopeRoot.transform, "Right", new Vector2(0.68f, 0.22f), new Vector2(1f, 0.78f), Vector2.zero, Vector2.zero, Color.black);
            UiStyleFactory.CreateFlatPanel(_sniperScopeRoot.transform, "HLine", new Vector2(0.32f, 0.5f), new Vector2(0.68f, 0.5f), new Vector2(0f, -1f), new Vector2(0f, 1f), new Color(0f, 0f, 0f, 0.9f));
            UiStyleFactory.CreateFlatPanel(_sniperScopeRoot.transform, "VLine", new Vector2(0.5f, 0.22f), new Vector2(0.5f, 0.78f), new Vector2(-1f, 0f), new Vector2(1f, 0f), new Color(0f, 0f, 0f, 0.9f));
            UiStyleFactory.CreateFlatPanel(_sniperScopeRoot.transform, "Dot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-3f, -3f), new Vector2(3f, 3f), AccentRed);
            _sniperScopeRoot.SetActive(false);

            // Dynamic Crosshair
            _crosshairRoot = UiStyleFactory.CreateFlatPanel(_hudPanel.transform, "Crosshair",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-40f, -40f), new Vector2(40f, 40f), Color.clear);
            _crosshairTicks[0] = UiStyleFactory.CreateFlatPanel(_crosshairRoot.transform, "Up", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, 8f), new Vector2(1.5f, 20f), Color.cyan).GetComponent<RectTransform>();
            _crosshairTicks[1] = UiStyleFactory.CreateFlatPanel(_crosshairRoot.transform, "Down", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, -20f), new Vector2(1.5f, -8f), Color.cyan).GetComponent<RectTransform>();
            _crosshairTicks[2] = UiStyleFactory.CreateFlatPanel(_crosshairRoot.transform, "Left", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-20f, -1.5f), new Vector2(-8f, 1.5f), Color.cyan).GetComponent<RectTransform>();
            _crosshairTicks[3] = UiStyleFactory.CreateFlatPanel(_crosshairRoot.transform, "Right", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(8f, -1.5f), new Vector2(20f, 1.5f), Color.cyan).GetComponent<RectTransform>();
            UiStyleFactory.CreateFlatPanel(_crosshairRoot.transform, "CenterDot", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-2f, -2f), new Vector2(2f, 2f), Color.white);

            // Hitmarker
            _hitmarkerRoot = UiStyleFactory.CreateFlatPanel(_hudPanel.transform, "Hitmarker",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-30f, -30f), new Vector2(30f, 30f), Color.clear);
            float[] angles = { 45f, -45f, 135f, -135f };
            for (int i = 0; i < 4; i++)
            {
                GameObject bar = UiStyleFactory.CreateFlatPanel(_hitmarkerRoot.transform, "HM_" + i,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-1.5f, 8f), new Vector2(1.5f, 22f), Color.white);
                bar.transform.localRotation = Quaternion.Euler(0f, 0f, angles[i]);
                _hitmarkerBars[i] = bar.GetComponent<Image>();
            }
            _hitmarkerRoot.SetActive(false);

            _headshotToastText = UiStyleFactory.CreateText(_hudPanel.transform, _font, "HeadshotToast", "", 22, FontStyle.Bold, AccentAmber,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-180f, 34f), new Vector2(180f, 70f), TextAnchor.MiddleCenter);

            _aimTargetText = UiStyleFactory.CreateText(_hudPanel.transform, _font, "AimTargetName", "", 17, FontStyle.Bold, AccentRed,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-220f, -58f), new Vector2(220f, -26f), TextAnchor.MiddleCenter);

            // Top-Left Match Score Card
            GameObject tlBox = UiStyleFactory.CreateCard(_hudPanel.transform, "KillBox",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -124f), new Vector2(490f, -20f), HudGlassBg, BorderSubtle, false);
            _killCounterText = UiStyleFactory.CreateText(tlBox.transform, _font, "KillCounter", "KILLS: 0 / 15   |   DEATHS: 0", 21, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -6f), TextAnchor.MiddleLeft);
            _netBadgeText = UiStyleFactory.CreateText(tlBox.transform, _font, "NetBadge", "SOLO  |  [TAB] BOARD  |  [ESC] MENU", 14, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(16f, 6f), new Vector2(-16f, 0f), TextAnchor.MiddleLeft);

            // Top-Center Laptop Objective Bar
            _laptopHudBox = UiStyleFactory.CreateCard(_hudPanel.transform, "LaptopHudBox",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-240f, -98f), new Vector2(240f, -20f), HudGlassBg, new Color(0.22f, 0.86f, 0.46f, 0.55f), false);
            _laptopHudTitle = UiStyleFactory.CreateText(_laptopHudBox.transform, _font, "LapTitle", "LAPTOP #1", 17, FontStyle.Bold, AccentGreen,
                new Vector2(0f, 0.42f), new Vector2(1f, 1f), new Vector2(12f, 0f), new Vector2(-12f, -4f), TextAnchor.MiddleCenter);
            GameObject lTrack = UiStyleFactory.CreateFlatPanel(_laptopHudBox.transform, "LapTrack",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(16f, 12f), new Vector2(-16f, 26f), new Color(0.14f, 0.17f, 0.22f), true);
            _laptopHudFill = UiStyleFactory.CreateFlatPanel(lTrack.transform, "LapFill", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero, AccentGreen, true).GetComponent<Image>();
            _laptopHudBox.SetActive(false);

            _eventBannerText = UiStyleFactory.CreateText(_hudPanel.transform, _font, "EventBanner", "", 24, FontStyle.Bold, AccentGreen,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-360f, -148f), new Vector2(360f, -102f), TextAnchor.MiddleCenter);

            // Top-Right Kill Feed Card
            GameObject trBox = UiStyleFactory.CreateCard(_hudPanel.transform, "KillFeedBox",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-470f, -196f), new Vector2(-24f, -20f),
                new Color(0.05f, 0.07f, 0.10f, 0.65f), new Color(1f, 1f, 1f, 0.08f), false);
            _killFeedText = UiStyleFactory.CreateText(trBox.transform, _font, "KillFeedText", "", 16, FontStyle.Bold, Color.white,
                Vector2.zero, Vector2.one, new Vector2(14f, 10f), new Vector2(-14f, -10f), TextAnchor.UpperRight);

            // Bottom-Left Health, Regen & Stance Module
            GameObject blBox = UiStyleFactory.CreateCard(_hudPanel.transform, "HealthBox",
                new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(24f, 24f), new Vector2(385f, 126f), HudGlassBg, BorderSubtle, false);
            _hpText = UiStyleFactory.CreateText(blBox.transform, _font, "HpNum", "HP  100", 28, FontStyle.Bold, Color.white,
                new Vector2(0f, 0.42f), new Vector2(0.52f, 1f), new Vector2(18f, 0f), new Vector2(0f, -6f), TextAnchor.MiddleLeft);
            _regenBadgeText = UiStyleFactory.CreateText(blBox.transform, _font, "RegenTxt", "", 14, FontStyle.Bold, AccentGreen,
                new Vector2(0.45f, 0.42f), new Vector2(0.72f, 1f), Vector2.zero, new Vector2(0f, -6f), TextAnchor.MiddleCenter);
            _stanceText = UiStyleFactory.CreateText(blBox.transform, _font, "StanceTxt", "STAND", 14, FontStyle.Bold, AccentCyan,
                new Vector2(0.66f, 0.42f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-16f, -6f), TextAnchor.MiddleRight);
            GameObject hpTrack = UiStyleFactory.CreateFlatPanel(blBox.transform, "HpTrack",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 18f), new Vector2(-18f, 34f), new Color(0.14f, 0.17f, 0.22f), true);
            _hpBarFill = UiStyleFactory.CreateFlatPanel(hpTrack.transform, "HpFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentGreen, true).GetComponent<Image>();

            // Bottom-Right Weapon & Ammo Module
            GameObject brBox = UiStyleFactory.CreateCard(_hudPanel.transform, "AmmoBox",
                new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-430f, 24f), new Vector2(-24f, 138f), HudGlassBg, BorderSubtle, false);
            _weaponNameText = UiStyleFactory.CreateText(brBox.transform, _font, "WepName", "SIDEARM P9", 22, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 0.62f), new Vector2(1f, 1f), new Vector2(18f, 0f), new Vector2(-18f, -6f), TextAnchor.MiddleRight);
            _slotsText = UiStyleFactory.CreateText(brBox.transform, _font, "Slots", "[1] ---   [2] PISTOL", 15, FontStyle.Bold, new Color(0.75f, 0.82f, 0.90f),
                new Vector2(0f, 0.34f), new Vector2(0.56f, 0.66f), new Vector2(18f, 0f), new Vector2(0f, 0f), TextAnchor.MiddleLeft);
            _ammoText = UiStyleFactory.CreateText(brBox.transform, _font, "AmmoNum", "12 / 60", 29, FontStyle.Bold, Color.white,
                new Vector2(0.50f, 0.12f), new Vector2(1f, 0.66f), new Vector2(0f, 8f), new Vector2(-18f, 0f), TextAnchor.MiddleRight);

            _reloadBarRoot = UiStyleFactory.CreateFlatPanel(brBox.transform, "ReloadTrack",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(18f, 8f), new Vector2(-18f, 18f), new Color(0.18f, 0.21f, 0.26f), true);
            _reloadBarFill = UiStyleFactory.CreateFlatPanel(_reloadBarRoot.transform, "ReloadFill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentCyan, true).GetComponent<Image>();
            _reloadBarRoot.SetActive(false);

            _pickupPromptText = UiStyleFactory.CreateText(_hudPanel.transform, _font, "PickupPrompt", "", 21, FontStyle.Bold, AccentCyan,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-340f, 128f), new Vector2(340f, 174f), TextAnchor.MiddleCenter);

            _deathOverlay = UiStyleFactory.CreateCard(_hudPanel.transform, "DeathOverlay",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-350f, -94f), new Vector2(350f, 94f), HudGlassBg, AccentRed, false);
            _deathReasonText = UiStyleFactory.CreateText(_deathOverlay.transform, _font, "DeathReason", "ELIMINATED", 24, FontStyle.Bold, AccentRed,
                new Vector2(0f, 0.45f), new Vector2(1f, 1f), new Vector2(16f, 0f), new Vector2(-16f, -10f), TextAnchor.MiddleCenter);
            _respawnCountdownText = UiStyleFactory.CreateText(_deathOverlay.transform, _font, "RespawnTimer", "Respawning in 3.0s...", 19, FontStyle.Normal, Color.white,
                new Vector2(0f, 0f), new Vector2(1f, 0.48f), new Vector2(16f, 10f), new Vector2(-16f, 0f), TextAnchor.MiddleCenter);
            _deathOverlay.SetActive(false);

            _hudPanel.SetActive(false);
        }

        // --- CONNECTING OVERLAY MODAL ---

        private void BuildConnectingModal()
        {
            _connectingPanel = UiStyleFactory.CreateFlatPanel(_canvas.transform, "ConnectingModal",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.85f));
            GameObject card = UiStyleFactory.CreateCard(_connectingPanel.transform, "ConnectingCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-360f, -210f), new Vector2(360f, 210f), CardBg, AccentCyan);

            UiStyleFactory.CreateText(card.transform, _font, "ConnTitle", "CONNECTING VIA UDP...", 28, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -64f), new Vector2(-24f, -16f), TextAnchor.MiddleCenter);

            _connectingStatusText = UiStyleFactory.CreateText(card.transform, _font, "ConnStatus", "", 17, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -148f), new Vector2(-24f, -68f), TextAnchor.MiddleCenter);

            _connectingStunText = UiStyleFactory.CreateText(card.transform, _font, "ConnStun", "", 15, FontStyle.Bold, AccentCyan,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -255f), new Vector2(-24f, -152f), TextAnchor.MiddleCenter);

            UiStyleFactory.CreateModernButton(card.transform, _font, "ConnCopyStun", "COPY MY STUN IP:PORT",
                BtnNeutralBg, AccentAmber, new Vector2(0.06f, 0f), new Vector2(0.52f, 0f), new Vector2(0f, 88f), new Vector2(-6f, 138f),
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    if (UdpNetworkManager.Instance != null)
                        GUIUtility.systemCopyBuffer = UdpNetworkManager.Instance.PublicEndPointText;
                }, 14);

            UiStyleFactory.CreateModernButton(card.transform, _font, "ConnPunch", "RESEND HOLE PUNCH",
                BtnNeutralBg, AccentCyan, new Vector2(0.52f, 0f), new Vector2(0.94f, 0f), new Vector2(6f, 88f), new Vector2(0f, 138f),
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    var net = UdpNetworkManager.Instance;
                    if (net != null && !string.IsNullOrEmpty(net.TargetHostDisplay))
                        net.SendPunchPacket(net.TargetHostDisplay, out _);
                }, 14);

            UiStyleFactory.CreateModernButton(card.transform, _font, "ConnCancel", "CANCEL",
                new Color(0.30f, 0.12f, 0.14f, 1f), AccentRed,
                new Vector2(0.24f, 0f), new Vector2(0.76f, 0f), new Vector2(0f, 22f), new Vector2(0f, 74f),
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    GameManager.Instance?.CancelConnecting();
                }, 16, true);

            _connectingPanel.SetActive(false);
        }

        // --- PAUSE PANEL ---

        private void BuildPausePanel()
        {
            _pausePanel = UiStyleFactory.CreateFlatPanel(_canvas.transform, "PauseModal",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.78f));
            GameObject card = UiStyleFactory.CreateCard(_pausePanel.transform, "PauseCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-320f, -340f), new Vector2(320f, 340f), CardBg, BorderSubtle);

            GameObject stack = UiStyleFactory.CreateFlatPanel(card.transform, "PauseStack",
                Vector2.zero, Vector2.one, new Vector2(28f, 24f), new Vector2(-28f, -22f), Color.clear);
            var vlg = stack.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            Text title = UiStyleFactory.CreateText(stack.transform, _font, "Title", "MATCH PAUSED", 30, FontStyle.Bold, AccentAmber,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
            title.gameObject.AddComponent<LayoutElement>().preferredHeight = 44f;

            _pauseNetInfoText = UiStyleFactory.CreateText(stack.transform, _font, "NetInfo", "", 13, FontStyle.Bold, AccentCyan,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
            _pauseNetInfoText.gameObject.AddComponent<LayoutElement>().preferredHeight = 76f;

            _pauseNatRow = UiStyleFactory.CreateFlatPanel(stack.transform, "NatRow", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            _pauseNatRow.AddComponent<LayoutElement>().preferredHeight = 42f;
            _punchPeerInput = UiStyleFactory.CreateModernInput(_pauseNatRow.transform, _font, "PunchPeerIp", "", "Peer Public IP:Port",
                new Vector2(0f, 0f), new Vector2(0.50f, 1f), Vector2.zero, new Vector2(-4f, 0f));
            UiStyleFactory.CreateModernButton(_pauseNatRow.transform, _font, "BtnPunch", "PUNCH NAT",
                BtnNeutralBg, AccentCyan, new Vector2(0.50f, 0f), new Vector2(0.76f, 1f), new Vector2(4f, 0f), new Vector2(-4f, 0f),
                () =>
                {
                    UdpNetworkManager.Instance.SendPunchPacket(_punchPeerInput.text, out string st);
                    _punchStatusText.text = st;
                }, 13);
            UiStyleFactory.CreateModernButton(_pauseNatRow.transform, _font, "BtnCopyMyStun", "COPY STUN",
                BtnNeutralBg, AccentAmber, new Vector2(0.76f, 0f), new Vector2(1f, 1f), new Vector2(4f, 0f), Vector2.zero,
                () =>
                {
                    ProceduralAudio.Instance?.PlayUiClick();
                    if (UdpNetworkManager.Instance != null)
                    {
                        GUIUtility.systemCopyBuffer = UdpNetworkManager.Instance.PublicEndPointText;
                        _punchStatusText.text = "Copied STUN -> " + UdpNetworkManager.Instance.PublicEndPointText;
                    }
                }, 12);

            _punchStatusText = UiStyleFactory.CreateText(stack.transform, _font, "PunchSt", "", 13, FontStyle.Normal, Color.white,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAnchor.MiddleCenter);
            _punchStatusText.gameObject.AddComponent<LayoutElement>().preferredHeight = 20f;

            Button resume = UiStyleFactory.CreateModernButton(stack.transform, _font, "BtnResume", "RESUME MATCH",
                new Color(0.14f, 0.66f, 0.34f, 1f), AccentGreen, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.TogglePause(); }, 16, true);
            resume.gameObject.AddComponent<LayoutElement>().preferredHeight = 50f;

            // Only shown in Team modes!
            _switchTeamBtn = UiStyleFactory.CreateModernButton(stack.transform, _font, "BtnSwitchTeam", "SWITCH TEAM",
                TeamBlueCol, Color.white, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero,
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.TrySwitchLocalTeam(); }, 15, true);
            _switchTeamBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;
            _switchTeamBtnText = _switchTeamBtn.GetComponentInChildren<Text>();

            Button pShop = UiStyleFactory.CreateModernButton(stack.transform, _font, "BtnPauseShop", "ARMORY & COSMETICS ($)",
                new Color(0.24f, 0.16f, 0.08f, 1f), AccentAmber, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, OpenSkinShop, 15);
            pShop.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            Button pSet = UiStyleFactory.CreateModernButton(stack.transform, _font, "BtnPauseSettings", "SETTINGS",
                BtnNeutralBg, AccentCyan, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, OpenSettings, 15);
            pSet.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            Button pGuide = UiStyleFactory.CreateModernButton(stack.transform, _font, "BtnPauseGuide", "ARSENAL & CONTROLS",
                BtnNeutralBg, AccentCyan, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, OpenGuide, 15);
            pGuide.gameObject.AddComponent<LayoutElement>().preferredHeight = 46f;

            var spacer = new GameObject("Spacer");
            spacer.transform.SetParent(stack.transform, false);
            spacer.AddComponent<LayoutElement>().flexibleHeight = 1f;

            GameObject bottomRow = UiStyleFactory.CreateFlatPanel(stack.transform, "BottomBtns", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            bottomRow.AddComponent<LayoutElement>().preferredHeight = 48f;
            UiStyleFactory.CreateModernButton(bottomRow.transform, _font, "BtnLeave", "LEAVE TO MENU",
                new Color(0.32f, 0.22f, 0.09f, 1f), AccentAmber,
                new Vector2(0f, 0f), new Vector2(0.49f, 1f), Vector2.zero, new Vector2(-5f, 0f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.LeaveMatchToMenu(); }, 14);
            UiStyleFactory.CreateModernButton(bottomRow.transform, _font, "BtnQuitPause", "QUIT GAME",
                new Color(0.28f, 0.10f, 0.12f, 1f), AccentRed,
                new Vector2(0.51f, 0f), new Vector2(1f, 1f), new Vector2(5f, 0f), Vector2.zero,
                QuitGame, 14);

            _pausePanel.SetActive(false);
        }

        private void RefreshPauseNetInfo()
        {
            if (_pauseNetInfoText == null || UdpNetworkManager.Instance == null) return;
            UdpNetworkManager net = UdpNetworkManager.Instance;
            bool showNat = net.Role != NetworkRole.Solo;
            if (_pauseNatRow != null) _pauseNatRow.SetActive(showNat);
            if (_punchStatusText != null) _punchStatusText.gameObject.SetActive(showNat);

            if (net.Role == NetworkRole.Host)
            {
                string natCol = net.IsSymmetricNat ? "#FF5252" : "#38DE75";
                _pauseNetInfoText.text =
                    $"HOSTING UDP :{net.BoundPort}  |  Players: {GameManager.Instance.AllAvatars.Count}  |  LAN: {net.LocalLanIp}:{net.BoundPort}\n" +
                    $"STUN Public: <color=#FFB830>{net.PublicEndPointText}</color>  |  {net.UpnpStatusText}\n" +
                    $"<color={natCol}>{net.NatTypeText}</color>";
            }
            else if (net.Role == NetworkRole.Client)
            {
                _pauseNetInfoText.text =
                    $"CONNECTED VIA UDP  |  Ping: {net.CurrentPingMs} ms\n" +
                    $"Your STUN: {net.PublicEndPointText}  |  {net.NatTypeText}";
            }
            else
            {
                _pauseNetInfoText.text = "SOLO PRACTICE SESSION";
            }

            if (GameManager.Instance != null && GameManager.Instance.IsTeamMode)
            {
                _switchTeamBtn.gameObject.SetActive(true);
                bool canSwitch = GameManager.Instance.CanSwitchLocalTeam(out byte otherTeam);
                _switchTeamBtn.interactable = canSwitch;
                if (canSwitch)
                {
                    _switchTeamBtnText.text = otherTeam == 1 ? "SWITCH TO BLUE TEAM" : "SWITCH TO RED TEAM";
                    UiStyleFactory.SetButtonTheme(_switchTeamBtn, otherTeam == 1 ? TeamBlueCol : TeamRedCol, Color.white);
                }
                else
                {
                    _switchTeamBtnText.text = "OTHER TEAM IS FULL";
                    UiStyleFactory.SetButtonTheme(_switchTeamBtn, BtnNeutralBg, BorderSubtle);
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
            _scoreboardPanel = UiStyleFactory.CreateCard(_canvas.transform, "Scoreboard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-420f, -260f), new Vector2(420f, 260f), HudGlassBg, BorderSubtle, false);

            UiStyleFactory.CreateText(_scoreboardPanel.transform, _font, "SbTitle", "SCOREBOARD  (HEADSHOTS = 2x DAMAGE)", 22, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(20f, -54f), new Vector2(-20f, -12f), TextAnchor.MiddleCenter);

            _scoreboardBodyText = UiStyleFactory.CreateText(_scoreboardPanel.transform, _font, "SbBody", "", 18, FontStyle.Normal, Color.white,
                Vector2.zero, Vector2.one, new Vector2(28f, 20f), new Vector2(-28f, -62f), TextAnchor.UpperLeft);

            _scoreboardPanel.SetActive(false);
        }

        // --- MATCH OVER PANEL ---

        private void BuildMatchOverPanel()
        {
            _matchOverPanel = UiStyleFactory.CreateFlatPanel(_canvas.transform, "MatchOverModal",
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.05f, 0.82f));
            GameObject card = UiStyleFactory.CreateCard(_matchOverPanel.transform, "MatchOverCard",
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-430f, -320f), new Vector2(430f, 320f), CardBg, AccentAmber);

            _matchOverWinnerText = UiStyleFactory.CreateText(card.transform, _font, "WinnerTxt", "MATCH COMPLETE", 34, FontStyle.Bold, AccentAmber,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -72f), new Vector2(-24f, -18f), TextAnchor.MiddleCenter);

            _matchOverCoinsText = UiStyleFactory.CreateText(card.transform, _font, "WinCoinsTxt", "", 21, FontStyle.Bold, AccentGreen,
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(24f, -108f), new Vector2(-24f, -74f), TextAnchor.MiddleCenter);

            _matchOverBoardText = UiStyleFactory.CreateText(card.transform, _font, "FinalBoard", "", 17, FontStyle.Normal, Color.white,
                Vector2.zero, Vector2.one, new Vector2(32f, 102f), new Vector2(-32f, -118f), TextAnchor.UpperLeft);

            _rematchBtn = UiStyleFactory.CreateModernButton(card.transform, _font, "BtnRematch", "PLAY AGAIN",
                new Color(0.14f, 0.66f, 0.34f, 1f), AccentGreen,
                new Vector2(0.12f, 0f), new Vector2(0.48f, 0f), new Vector2(0f, 24f), new Vector2(0f, 80f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.RestartOrRematch(); }, 16, true);

            UiStyleFactory.CreateModernButton(card.transform, _font, "BtnReturnMenu", "MAIN MENU",
                new Color(0.14f, 0.44f, 0.60f, 1f), AccentCyan,
                new Vector2(0.52f, 0f), new Vector2(0.88f, 0f), new Vector2(0f, 24f), new Vector2(0f, 80f),
                () => { ProceduralAudio.Instance?.PlayUiClick(); GameManager.Instance.LeaveMatchToMenu(); }, 16, true);

            _matchOverPanel.SetActive(false);
        }

        // --- FRAME UPDATE ---

        private void Update()
        {
            if (GameManager.Instance == null) return;

            MatchPhase phase = GameManager.Instance.Phase;
            bool inMenu = phase == MatchPhase.Menu;
            bool isConnecting = phase == MatchPhase.Connecting;
            bool inGame = phase == MatchPhase.Playing || phase == MatchPhase.Paused;

            _mainMenuPanel.SetActive(inMenu && !_settingsOpen && !_guideOpen && !_shopOpen);
            if (_connectingPanel != null) _connectingPanel.SetActive(isConnecting);
            _hudPanel.SetActive(inGame);
            _pausePanel.SetActive(phase == MatchPhase.Paused && !_settingsOpen && !_guideOpen && !_shopOpen);
            _matchOverPanel.SetActive(phase == MatchPhase.MatchOver);

            if (_previewRig != null)
            {
                bool needPreview = (inMenu && !_settingsOpen && !_guideOpen) || _shopOpen;
                _previewRig.SetActive(needPreview);
            }

            if (inMenu)
            {
                EconomyManager.EnsureLoaded();
                _menuCoinsText.text = $"COINS: {EconomyManager.Coins} $";
                RefreshJoinNatInfo();
            }

            if (isConnecting && UdpNetworkManager.Instance != null)
            {
                UdpNetworkManager net = UdpNetworkManager.Instance;
                _connectingStatusText.text =
                    $"Target Host: <color=#FFB830>{net.TargetHostDisplay}</color>\n" +
                    $"Sending handshake + hole-punch packets ({net.ConnectAttemptCount} / {UdpNetworkManager.MaxConnectAttemptCount})...";
                string natCol = net.IsSymmetricNat ? "#FF5252" : "#38DE75";
                _connectingStunText.text =
                    $"YOUR STUN IP:PORT: <color=#FFFFFF>{net.PublicEndPointText}</color>  (Local :{net.BoundPort})\n" +
                    $"<color={natCol}>{net.NatTypeText}</color>\n" +
                    $"<color=#B8C8D8><size=13>Tell the Host your STUN IP:Port so they can click ESC -> PUNCH NAT!</size></color>";
            }

            if (phase == MatchPhase.Paused)
            {
                RefreshPauseNetInfo();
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
                    _killCounterText.text = $"BLUE: {GameManager.Instance.BlueScore}   |   RED: {GameManager.Instance.RedScore}   (WIN: {GameManager.Instance.TargetKills})";
                else if (mode == MatchMode.LaptopCapture)
                    _killCounterText.text = $"LAPTOPS — BLUE: {GameManager.Instance.BlueScore}/3   |   RED: {GameManager.Instance.RedScore}/3";
                else if (mode == MatchMode.GunGame)
                    _killCounterText.text = $"GUN GAME: {local.Kills + 1} / {GameManager.Instance.TargetKills}   |   DEATHS: {local.Deaths}";
                else
                    _killCounterText.text = $"KILLS: {local.Kills} / {GameManager.Instance.TargetKills}   |   DEATHS: {local.Deaths}";

                UdpNetworkManager net = UdpNetworkManager.Instance;
                string teamTag = GameManager.Instance.IsTeamMode ? (local.Team == 1 ? "[BLUE] " : "[RED] ") : "";
                string modeTag = ShortModeNames[(int)mode];
                if (net.Role == NetworkRole.Host)
                    _netBadgeText.text = $"{teamTag}{modeTag}  |  HOST :{net.BoundPort}  |  [Z] PRONE  |  [F5] CAM";
                else if (net.Role == NetworkRole.Client)
                    _netBadgeText.text = $"{teamTag}{modeTag}  |  PING: {net.CurrentPingMs}ms  |  [Z] PRONE  |  [F5] CAM";
                else
                    _netBadgeText.text = $"{modeTag}  |  LEADER: {leaderName} ({leaderKills})  |  [Z] PRONE  |  [F5] CAM";

                _hpText.text = $"HP  {local.Health}";
                float hpRatio = Mathf.Clamp01(local.Health / 100f);
                _hpBarFill.rectTransform.anchorMax = new Vector2(hpRatio, 1f);
                _hpBarFill.color = local.Health > 50 ? AccentGreen : (local.Health > 25 ? AccentAmber : AccentRed);

                _regenBadgeText.text = (!local.IsDead && local.IsRegenerating && local.Health < 100) ? "REGEN +" : "";

                if (ctrl != null && !local.IsDead)
                {
                    if (ctrl.IsProne) { _stanceText.text = "PRONE"; _stanceText.color = AccentAmber; }
                    else if (ctrl.IsCrouching) { _stanceText.text = "CROUCH"; _stanceText.color = AccentAmber; }
                    else if (ctrl.IsSprinting) { _stanceText.text = "SPRINT"; _stanceText.color = AccentGreen; }
                    else { _stanceText.text = "STAND"; _stanceText.color = AccentCyan; }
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

            // Laptop Capture HUD & Matrix Rain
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
                    _ammoText.text = "KATANA (+42% SPD)";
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

                UpdateAimTargetLabel(ctrl, local);

                string prompt = "";
                if (GameManager.Instance.Mode != MatchMode.GunGame)
                {
                    foreach (DroppedWeaponPickup drop in DroppedWeaponPickup.AllDrops)
                    {
                        if (drop == null) continue;
                        if (Vector3.Distance(local.transform.position, drop.transform.position) <= 2.4f)
                        {
                            prompt = BuildPickupPromptText(ctrl, drop.Weapon, $" ({drop.TimeRemaining:0.0}s)");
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
                                prompt = BuildPickupPromptText(ctrl, ws.Weapon, "");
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
                if (_aimTargetText != null) _aimTargetText.text = "";
            }
        }

        private static string BuildPickupPromptText(FirstPersonController ctrl, WeaponId candidateWeapon, string suffix)
        {
            WeaponSpec spec = WeaponDatabase.Get(candidateWeapon);
            if (ctrl.HasWeaponEquippedOrSlotted(candidateWeapon) || candidateWeapon == WeaponId.Pistol)
                return $"[E] Refill {spec.DisplayName} Ammo{suffix}";
            if (ctrl.HasPrimaryWeapon && ctrl.PrimarySlotState != null)
            {
                string currentName = WeaponDatabase.Get(ctrl.PrimarySlotState.Id).DisplayName;
                return $"[E] Swap {currentName} -> {spec.DisplayName}{suffix}";
            }
            return spec.IsMelee
                ? $"Walk over / [E] Claim {spec.DisplayName} (3-Hit & Speed Boost!){suffix}"
                : $"Walk over / [E] Pick up {spec.DisplayName}{suffix}";
        }

        private void UpdateAimTargetLabel(FirstPersonController ctrl, PlayerAvatar local)
        {
            if (_aimTargetText == null || ctrl.PlayerCamera == null || local == null) return;

            Transform camTr = ctrl.PlayerCamera.transform;
            RaycastHit[] hits = Physics.RaycastAll(camTr.position, camTr.forward, 130f, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

            foreach (RaycastHit hit in hits)
            {
                if (hit.collider.transform.IsChildOf(local.transform)) continue;

                Hitbox hb = hit.collider.GetComponent<Hitbox>();
                if (hb == null)
                {
                    if (hit.collider is CharacterController || hit.collider.GetComponentInParent<PlayerAvatar>() != null)
                        continue;
                    break;
                }

                if (hb.OwnerPlayerId == local.PlayerId) continue;

                PlayerAvatar target = null;
                foreach (PlayerAvatar av in GameManager.Instance.AllAvatars)
                {
                    if (av != null && av.PlayerId == hb.OwnerPlayerId)
                    {
                        target = av;
                        break;
                    }
                }

                if (target != null && !target.IsDead)
                {
                    bool isEnemy = !GameManager.Instance.IsTeamMode || local.Team == 0 || target.Team != local.Team;
                    if (isEnemy)
                    {
                        _aimTargetText.text = $"{target.PlayerName}  [{target.Health} HP]";
                        _aimTargetText.color = target.Team == 1 ? TeamBlueCol : (target.Team == 2 ? TeamRedCol : AccentRed);
                        return;
                    }
                }
                break;
            }

            _aimTargetText.text = "";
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

            bool showTeams = GameManager.Instance.IsTeamMode;
            var sb = new System.Text.StringBuilder();
            if (showTeams)
                sb.AppendLine($"{"#",-3} {"TEAM",-5} {"OPERATOR",-20} {"KILLS",6} {"DEATHS",7} {"K/D",6} {"PING",6}");
            else
                sb.AppendLine($"{"#",-3} {"OPERATOR",-24} {"KILLS",6} {"DEATHS",7} {"K/D",6} {"PING",6}");
            sb.AppendLine(new string('-', 62));

            for (int i = 0; i < list.Count; i++)
            {
                PlayerAvatar av = list[i];
                if (av == null) continue;
                float kd = av.Deaths == 0 ? av.Kills : (float)av.Kills / av.Deaths;
                string pingStr = av.IsBot ? "BOT" : (av.IsLocal && UdpNetworkManager.Instance.Role == NetworkRole.Client
                    ? UdpNetworkManager.Instance.CurrentPingMs + "ms"
                    : av.PingMs + "ms");
                string marker = av.IsLocal ? "*" : " ";
                if (showTeams)
                {
                    string teamStr = av.Team == 1 ? "BLUE" : (av.Team == 2 ? "RED" : "-");
                    sb.AppendLine($"{i + 1,-3} {teamStr,-5} {marker + av.PlayerName,-20} {av.Kills,6} {av.Deaths,7} {kd,6:0.00} {pingStr,6}");
                }
                else
                {
                    sb.AppendLine($"{i + 1,-3} {marker + av.PlayerName,-24} {av.Kills,6} {av.Deaths,7} {kd,6:0.00} {pingStr,6}");
                }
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
            GameObject go = UiStyleFactory.CreateFlatPanel(parent, name, anchorMin, anchorMax, Vector2.zero, Vector2.zero, color);
            Image img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        private static void QuitGame()
        {
            ProceduralAudio.Instance?.PlayUiClick();
            Application.Quit();
        }

        private Slider CreateSliderRow(Transform parent, string label, float min, float max, ref float y, out Text valueText, Action<float> onChanged)
        {
            UiStyleFactory.CreateText(parent, _font, label + "_Lbl", label, 17, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(28f, y - 34f), new Vector2(0f, y), TextAnchor.MiddleLeft);

            var sliderGo = new GameObject(label + "_Slider");
            sliderGo.transform.SetParent(parent, false);
            var rt = sliderGo.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.46f, 1f);
            rt.anchorMax = new Vector2(0.84f, 1f);
            rt.offsetMin = new Vector2(0f, y - 28f);
            rt.offsetMax = new Vector2(0f, y - 6f);

            UiStyleFactory.CreateFlatPanel(sliderGo.transform, "Bg", Vector2.zero, Vector2.one, new Vector2(0f, 6f), new Vector2(0f, -6f), new Color(0.18f, 0.22f, 0.28f), true);
            GameObject fillArea = UiStyleFactory.CreateFlatPanel(sliderGo.transform, "FillArea", Vector2.zero, Vector2.one, new Vector2(0f, 6f), new Vector2(0f, -6f), Color.clear);
            GameObject fill = UiStyleFactory.CreateFlatPanel(fillArea.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, AccentCyan, true);
            GameObject handleArea = UiStyleFactory.CreateFlatPanel(sliderGo.transform, "HandleArea", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            GameObject handle = UiStyleFactory.CreateFlatPanel(handleArea.transform, "Handle", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-10f, -12f), new Vector2(10f, 12f), AccentAmber, true);

            var slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min;
            slider.maxValue = max;

            valueText = UiStyleFactory.CreateText(parent, _font, label + "_Val", "", 17, FontStyle.Bold, AccentCyan,
                new Vector2(0.85f, 1f), new Vector2(0.97f, 1f), new Vector2(4f, y - 34f), new Vector2(-10f, y), TextAnchor.MiddleRight);

            slider.onValueChanged.AddListener(v => onChanged?.Invoke(v));
            y -= 48f;
            return slider;
        }

        private Toggle CreateToggleRow(Transform parent, string label, ref float y)
        {
            UiStyleFactory.CreateText(parent, _font, label + "_Lbl", label, 17, FontStyle.Bold, Color.white,
                new Vector2(0f, 1f), new Vector2(0.45f, 1f), new Vector2(28f, y - 34f), new Vector2(0f, y), TextAnchor.MiddleLeft);

            GameObject box = UiStyleFactory.CreateCard(parent, label + "_Toggle",
                new Vector2(0.46f, 1f), new Vector2(0.46f, 1f), new Vector2(0f, y - 30f), new Vector2(32f, y - 2f),
                new Color(0.16f, 0.20f, 0.28f), BorderSubtle);
            GameObject check = UiStyleFactory.CreateFlatPanel(box.transform, "Check",
                new Vector2(0.20f, 0.20f), new Vector2(0.80f, 0.80f), Vector2.zero, Vector2.zero, AccentGreen, true);

            var toggle = box.AddComponent<Toggle>();
            toggle.targetGraphic = box.GetComponent<Image>();
            toggle.graphic = check.GetComponent<Image>();

            y -= 48f;
            return toggle;
        }
    }
}
