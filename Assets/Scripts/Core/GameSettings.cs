using System;
using UnityEngine;

namespace IronSight.Core
{
    public enum ArenaMapId : byte
    {
        SakuraRiverfront = 0,
        CargoWarehouse = 1
    }

    public enum MatchTimeOfDay : byte
    {
        Day = 0,
        Sunset = 1,
        Night = 2
    }

    /// <summary>
    /// Stores and persists player preferences (controls, camera, audio, graphics, identity)
    /// and notifies listeners immediately when any setting changes.
    /// </summary>
    public static class GameSettings
    {
        private const string KeyPlayerName = "IS_PlayerName";
        private const string KeySensitivity = "IS_MouseSens";
        private const string KeyInvertY = "IS_InvertY";
        private const string KeyFov = "IS_FOV";
        private const string KeyMasterVol = "IS_MasterVol";
        private const string KeySfxVol = "IS_SfxVol";
        private const string KeyMusicVol = "IS_MusicVol";
        private const string KeyQuality = "IS_Quality";
        private const string KeyFullscreen = "IS_Fullscreen";
        private const string KeyCrosshairColor = "IS_CrosshairColor";
        private const string KeyBotDifficulty = "IS_BotDifficulty";
        private const string KeyTargetFps = "IS_TargetFps";
        private const string KeyLastHostIp = "IS_LastHostIp";
        private const string KeyLastPort = "IS_LastPort";
        private const string KeyLastRelayServer = "IS_LastRelayServer";
        private const string KeyLastRoomCode = "IS_LastRoomCode";
        private const string KeyPreferredTransport = "IS_PreferredTransport";
        private const string KeyLastMap = "IS_LastMap";
        private const string KeyLastTimeOfDay = "IS_LastTimeOfDay";

        public static readonly string[] MapDisplayNames =
        {
            "Sakura Japan", "Cargo Warehouse"
        };

        public static readonly string[] TimeOfDayDisplayNames =
        {
            "Day", "Sunset", "Night"
        };

        public static readonly string[] BotDifficultyNames =
        {
            "Easy", "Normal", "Hard", "Insane"
        };

        public static readonly string[] TargetFpsNames =
        {
            "60 FPS (Cool)", "90 FPS (Balanced)", "120 FPS (Fast)", "VSync"
        };

        public static readonly Color[] CrosshairPalette =
        {
            new Color(0.15f, 0.95f, 0.95f, 0.95f), // Cyan
            new Color(0.20f, 1.00f, 0.35f, 0.95f), // Neon Green
            new Color(1.00f, 0.85f, 0.15f, 0.95f), // Amber/Yellow
            new Color(1.00f, 0.25f, 0.25f, 0.95f), // Red
            new Color(1.00f, 1.00f, 1.00f, 0.95f), // White
        };

        public static readonly string[] CrosshairColorNames =
        {
            "Cyan", "Green", "Amber", "Red", "White"
        };

        public static string PlayerName { get; set; } = "Operator";
        public static float MouseSensitivity { get; set; } = 1.6f;
        public static bool InvertY { get; set; }
        public static float FieldOfView { get; set; } = 78f;
        public static float MasterVolume { get; set; } = 0.85f;
        public static float SfxVolume { get; set; } = 0.9f;
        public static float MusicVolume { get; set; } = 0.40f;
        public static int QualityLevel { get; set; } = 2;
        public static bool Fullscreen { get; set; }
        public static int CrosshairColorIndex { get; set; }
        public static int BotDifficultyIndex { get; set; } = 1; // 0=Easy, 1=Normal, 2=Hard, 3=Insane
        public static int TargetFpsIndex { get; set; } = 1; // 0=60, 1=90, 2=120, 3=VSync
        public static string LastHostIp { get; set; } = "127.0.0.1";
        public static int LastPort { get; set; } = 7777;
        public static string LastRelayServer { get; set; } = "";
        public static string LastRoomCode { get; set; } = "";
        public static int PreferredTransport { get; set; } = 0; // 0=AutoUDP, 1=DirectTCP, 2=RelayRoom
        public static int LastMapIndex { get; set; } = 0; // 0=SakuraRiverfront, 1=CargoWarehouse
        public static int LastTimeOfDayIndex { get; set; } = 1; // 0=Day, 1=Sunset, 2=Night

        public static event Action OnSettingsChanged;

        private static bool _loaded;

        public static Color CurrentCrosshairColor =>
            CrosshairPalette[Mathf.Clamp(CrosshairColorIndex, 0, CrosshairPalette.Length - 1)];

        public static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            string defaultName = "Player" + UnityEngine.Random.Range(100, 999);
            PlayerName = SanitizeName(PlayerPrefs.GetString(KeyPlayerName, defaultName));
            MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(KeySensitivity, 1.6f), 0.2f, 5.0f);
            InvertY = PlayerPrefs.GetInt(KeyInvertY, 0) == 1;
            FieldOfView = Mathf.Clamp(PlayerPrefs.GetFloat(KeyFov, 78f), 60f, 110f);
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMasterVol, 0.85f));
            SfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfxVol, 0.9f));
            MusicVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusicVol, 0.40f));

            int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
            QualityLevel = Mathf.Clamp(PlayerPrefs.GetInt(KeyQuality, Mathf.Min(2, maxQuality)), 0, maxQuality);
            Fullscreen = PlayerPrefs.GetInt(KeyFullscreen, 0) == 1;
            CrosshairColorIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyCrosshairColor, 0), 0, CrosshairPalette.Length - 1);
            BotDifficultyIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyBotDifficulty, 1), 0, BotDifficultyNames.Length - 1);
            TargetFpsIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyTargetFps, 1), 0, TargetFpsNames.Length - 1);
            LastHostIp = PlayerPrefs.GetString(KeyLastHostIp, "127.0.0.1");
            LastPort = Mathf.Clamp(PlayerPrefs.GetInt(KeyLastPort, 7777), 1024, 65535);
            LastRelayServer = PlayerPrefs.GetString(KeyLastRelayServer, "");
            LastRoomCode = PlayerPrefs.GetString(KeyLastRoomCode, "");
            PreferredTransport = Mathf.Clamp(PlayerPrefs.GetInt(KeyPreferredTransport, 0), 0, 2);
            LastMapIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyLastMap, 0), 0, 1);
            LastTimeOfDayIndex = Mathf.Clamp(PlayerPrefs.GetInt(KeyLastTimeOfDay, 1), 0, 2);

            ApplyRuntime();
        }

        public static void SaveAndApply()
        {
            PlayerName = SanitizeName(PlayerName);
            MouseSensitivity = Mathf.Clamp(MouseSensitivity, 0.2f, 5.0f);
            FieldOfView = Mathf.Clamp(FieldOfView, 60f, 110f);
            MasterVolume = Mathf.Clamp01(MasterVolume);
            SfxVolume = Mathf.Clamp01(SfxVolume);
            MusicVolume = Mathf.Clamp01(MusicVolume);
            CrosshairColorIndex = Mathf.Clamp(CrosshairColorIndex, 0, CrosshairPalette.Length - 1);
            BotDifficultyIndex = Mathf.Clamp(BotDifficultyIndex, 0, BotDifficultyNames.Length - 1);
            TargetFpsIndex = Mathf.Clamp(TargetFpsIndex, 0, TargetFpsNames.Length - 1);

            PlayerPrefs.SetString(KeyPlayerName, PlayerName);
            PlayerPrefs.SetFloat(KeySensitivity, MouseSensitivity);
            PlayerPrefs.SetInt(KeyInvertY, InvertY ? 1 : 0);
            PlayerPrefs.SetFloat(KeyFov, FieldOfView);
            PlayerPrefs.SetFloat(KeyMasterVol, MasterVolume);
            PlayerPrefs.SetFloat(KeySfxVol, SfxVolume);
            PlayerPrefs.SetFloat(KeyMusicVol, MusicVolume);
            PlayerPrefs.SetInt(KeyQuality, QualityLevel);
            PlayerPrefs.SetInt(KeyFullscreen, Fullscreen ? 1 : 0);
            PlayerPrefs.SetInt(KeyCrosshairColor, CrosshairColorIndex);
            PlayerPrefs.SetInt(KeyBotDifficulty, BotDifficultyIndex);
            PlayerPrefs.SetInt(KeyTargetFps, TargetFpsIndex);
            PlayerPrefs.SetString(KeyLastHostIp, LastHostIp);
            PlayerPrefs.SetInt(KeyLastPort, LastPort);
            PlayerPrefs.SetString(KeyLastRelayServer, LastRelayServer ?? "");
            PlayerPrefs.SetString(KeyLastRoomCode, LastRoomCode ?? "");
            PlayerPrefs.SetInt(KeyPreferredTransport, PreferredTransport);
            PlayerPrefs.SetInt(KeyLastMap, Mathf.Clamp(LastMapIndex, 0, 1));
            PlayerPrefs.SetInt(KeyLastTimeOfDay, Mathf.Clamp(LastTimeOfDayIndex, 0, 2));
            PlayerPrefs.Save();

            ApplyRuntime();
            OnSettingsChanged?.Invoke();
        }

        public static void ResetToDefaults()
        {
            MouseSensitivity = 1.6f;
            InvertY = false;
            FieldOfView = 78f;
            MasterVolume = 0.85f;
            SfxVolume = 0.9f;
            MusicVolume = 0.40f;
            QualityLevel = Mathf.Clamp(2, 0, Mathf.Max(0, QualitySettings.names.Length - 1));
            Fullscreen = false;
            CrosshairColorIndex = 0;
            BotDifficultyIndex = 1;
            TargetFpsIndex = 1;
            SaveAndApply();
        }

        private static bool _menuPowerSaveActive;

        public static void SetMenuPowerSaveMode(bool isMenuOrPaused)
        {
            if (_menuPowerSaveActive == isMenuOrPaused) return;
            _menuPowerSaveActive = isMenuOrPaused;
            ApplyFrameRateLimit();
        }

        public static void ApplyFrameRateLimit()
        {
            if (!Application.isPlaying) return;
            if (TargetFpsIndex == 3 && !_menuPowerSaveActive)
            {
                QualitySettings.vSyncCount = 1;
                Application.targetFrameRate = -1;
            }
            else
            {
                QualitySettings.vSyncCount = 0;
                int cap = TargetFpsIndex == 0 ? 60 : (TargetFpsIndex == 1 ? 90 : 120);
                Application.targetFrameRate = _menuPowerSaveActive ? Mathf.Min(45, cap) : cap;
            }
        }

        public static void ApplyRuntime()
        {
            AudioListener.volume = MasterVolume;

            int maxQuality = Mathf.Max(0, QualitySettings.names.Length - 1);
            int clampedQuality = Mathf.Clamp(QualityLevel, 0, maxQuality);
            if (QualitySettings.GetQualityLevel() != clampedQuality)
            {
                QualitySettings.SetQualityLevel(clampedQuality, true);
            }

            ApplyFrameRateLimit();

            if (Application.isPlaying && !Application.isBatchMode)
            {
                FullScreenMode targetMode = Fullscreen
                    ? FullScreenMode.FullScreenWindow
                    : FullScreenMode.Windowed;
                if (Screen.fullScreenMode != targetMode)
                {
                    if (Fullscreen)
                    {
                        Resolution r = Screen.currentResolution;
                        Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
                    }
                    else
                    {
                        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
                    }
                }
            }
        }

        public static string SanitizeName(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "Operator";
            string trimmed = raw.Trim();
            if (trimmed.Length > 16) trimmed = trimmed.Substring(0, 16);
            return trimmed;
        }
    }
}
