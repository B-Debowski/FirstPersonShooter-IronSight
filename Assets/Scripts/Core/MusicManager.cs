using UnityEngine;

namespace IronSight.Core
{
    /// <summary>
    /// Zarządza muzyką w tle gry (loop).
    ///
    /// JAK ZMIENIĆ MUZYKĘ NA WŁASNĄ:
    /// 1. Wrzuć plik muzyczny (.mp3 / .ogg / .wav) do folderu:
    ///    Assets/Resources/Music/BackgroundMusic.mp3
    ///    (wtedy gra automatycznie załaduje Twój utwór zamiast wbudowanego beatu), LUB
    /// 2. Zmodyfikuj metodę BuildTacticalSynthLoop() poniżej, żeby zmienić tempo, bas lub melodię.
    /// </summary>
    public sealed class MusicManager : MonoBehaviour
    {
        public static MusicManager Instance { get; private set; }

        private const string CustomMusicResourcePath = "Music/BackgroundMusic";
        private const int SampleRate = 44100;

        private AudioSource _musicSource;

        public static MusicManager EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("MusicManager");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<MusicManager>();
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

            _musicSource = gameObject.AddComponent<AudioSource>();
            _musicSource.loop = true;
            _musicSource.playOnAwake = false;
            _musicSource.spatialBlend = 0f;
            _musicSource.priority = 200;

            LoadOrSynthesizeMusic();
            GameSettings.OnSettingsChanged += ApplyVolume;
            ApplyVolume();
        }

        private void OnDestroy()
        {
            GameSettings.OnSettingsChanged -= ApplyVolume;
        }

        private void Update()
        {
            ApplyVolume();
        }

        private void LoadOrSynthesizeMusic()
        {
            AudioClip customClip = Resources.Load<AudioClip>(CustomMusicResourcePath);
            _musicSource.clip = customClip != null ? customClip : BuildTacticalSynthLoop();
            _musicSource.Play();
        }

        private void ApplyVolume()
        {
            if (_musicSource == null) return;
            float phaseScale = (GameManager.Instance != null && GameManager.Instance.Phase == MatchPhase.Playing)
                ? 0.65f
                : 0.85f;
            _musicSource.volume = Mathf.Clamp01(GameSettings.MusicVolume * phaseScale);
        }

        /// <summary>
        /// Wbudowana proceduralna muzyka taktyczna (118 BPM, 8-taktowa pętla D-moll).
        /// Edytuj nuty/tempo tutaj lub wrzuć własny plik do Resources/Music/BackgroundMusic.
        /// </summary>
        private static AudioClip BuildTacticalSynthLoop()
        {
            const float bpm = 118f;
            const float beatSec = 60f / bpm;
            const int totalBeats = 32; // 8 taktów 4/4 (~16.27s idealna pętla)
            float duration = totalBeats * beatSec;
            int totalSamples = Mathf.CeilToInt(duration * SampleRate);
            var data = new float[totalSamples];

            // Progresja akordów D-moll: Dm -> Bb -> C -> Am -> Dm -> Gm -> Bb -> A
            float[] bassRoots = { 73.42f, 58.27f, 65.41f, 55.00f, 73.42f, 98.00f, 58.27f, 55.00f };
            float[] arpOffsets = { 2f, 3f, 2.378f, 3f, 2f, 3f, 4f, 3f };

            float bassPhase = 0f;
            float padPhaseA = 0f;
            float padPhaseB = 0f;
            float arpPhase = 0f;
            uint rng = 0x13572468u;

            for (int i = 0; i < totalSamples; i++)
            {
                float t = (float)i / SampleRate;
                float beatPos = t / beatSec;
                int bar = Mathf.Clamp((int)(beatPos / 4f), 0, bassRoots.Length - 1);
                float beatFrac = beatPos - Mathf.Floor(beatPos);
                int sixteenth = ((int)(beatPos * 4f)) & 7;
                float sixteenthFrac = (beatPos * 4f) - Mathf.Floor(beatPos * 4f);

                float root = bassRoots[bar];

                // 1. Głęboki pulsujący bas (ósemki z sidechain pod stopą)
                float eighthFrac = (beatPos * 2f) - Mathf.Floor(beatPos * 2f);
                float sidechain = Mathf.Clamp01(beatFrac * 3.5f);
                bassPhase += 2f * Mathf.PI * root / SampleRate;
                float bassWave = Mathf.Sin(bassPhase) * 0.65f + Mathf.Sin(bassPhase * 2f) * 0.25f;
                float bassEnv = Mathf.Exp(-eighthFrac * 4.5f) * sidechain;

                // 2. Przestrzenny pad harmoniczny
                padPhaseA += 2f * Mathf.PI * (root * 2f) / SampleRate;
                padPhaseB += 2f * Mathf.PI * (root * 3f) / SampleRate;
                float pad = (Mathf.Sin(padPhaseA) + 0.55f * Mathf.Sin(padPhaseB)) * 0.14f;

                // 3. Delikatny taktyczny arpeggiator (16-tki)
                float arpFreq = root * arpOffsets[sixteenth] * 2f;
                arpPhase += 2f * Mathf.PI * arpFreq / SampleRate;
                float arpEnv = Mathf.Exp(-sixteenthFrac * 9.5f);
                float arp = Mathf.Sin(arpPhase) * arpEnv * 0.14f;

                // 4. Perkusja: Stopa (kick) na 1, 2, 3, 4 + Hi-hat na ósemkach
                float kickPitch = Mathf.Lerp(115f, 44f, Mathf.Clamp01(beatFrac * 9f));
                float kick = Mathf.Sin(2f * Mathf.PI * kickPitch * (beatFrac * beatSec)) * Mathf.Exp(-beatFrac * 11f) * 0.42f;

                rng = rng * 1664525u + 1013904223u;
                float white = ((rng >> 9) & 0x7FFF) / 16384f - 1f;
                bool isOffbeatHat = ((int)(beatPos * 2f) % 2) == 1;
                float hat = isOffbeatHat ? white * Mathf.Exp(-eighthFrac * 24f) * 0.09f : 0f;

                // Delikatny fade-in/out na samym początku i końcu pętli (10 ms) przeciw trzaskom
                float edgeFade = 1f;
                if (i < 441) edgeFade = i / 441f;
                else if (i > totalSamples - 441) edgeFade = (totalSamples - i) / 441f;

                float mix = (bassWave * bassEnv * 0.40f + pad + arp + kick + hat) * edgeFade;
                data[i] = Mathf.Clamp((float)System.Math.Tanh(mix * 1.15f), -0.95f, 0.95f);
            }

            AudioClip clip = AudioClip.Create("IronSight_BG_Music", totalSamples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
