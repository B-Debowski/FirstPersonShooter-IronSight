using System.Collections.Generic;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Core
{
    /// <summary>
    /// Synthesizes multi-layered tactical SFX (distinct realistic gunshots with transient crack,
    /// low-end punch & acoustic tail, damage-taken impact, headshot ding, reload, footsteps).
    /// </summary>
    public sealed class ProceduralAudio : MonoBehaviour
    {
        public static ProceduralAudio Instance { get; private set; }

        private const int SampleRate = 44100;
        private const int PoolSize = 24;

        private readonly List<AudioSource> _pool = new List<AudioSource>(PoolSize);
        private readonly Dictionary<WeaponId, AudioClip> _gunClips = new Dictionary<WeaponId, AudioClip>();
        private AudioClip _hitBodyClip;
        private AudioClip _hitHeadshotClip;
        private AudioClip _damageBodyClip;
        private AudioClip _damageHeadshotClip;
        private AudioClip _reloadClip;
        private AudioClip _emptyClip;
        private AudioClip _pickupClip;
        private AudioClip _killClip;
        private AudioClip _deathClip;
        private AudioClip _stepClip;
        private AudioClip _uiClickClip;

        private int _poolCursor;

        public static ProceduralAudio EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("ProceduralAudio");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<ProceduralAudio>();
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

            for (int i = 0; i < PoolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _pool.Add(src);
            }

            BuildAllClips();
        }

        private void BuildAllClips()
        {
            // Multi-layered gunshots: (duration, startFreq, endFreq, bodyPunch, crackGain, tailDecay, echoDelaySec)
            _gunClips[WeaponId.Pistol] = BuildLayeredGunshot(0.30f, 540f, 120f, 0.85f, 0.95f, 16f, 0.055f, 101);
            _gunClips[WeaponId.HeavyPistol] = BuildLayeredGunshot(0.42f, 430f, 76f, 1.15f, 1.25f, 10.5f, 0.075f, 151);
            _gunClips[WeaponId.SMG] = BuildLayeredGunshot(0.21f, 740f, 165f, 0.65f, 0.85f, 23f, 0.042f, 202);
            _gunClips[WeaponId.BurstSMG] = BuildLayeredGunshot(0.18f, 620f, 195f, 0.48f, 0.62f, 26f, 0.036f, 252);
            _gunClips[WeaponId.Shotgun] = BuildLayeredGunshot(0.56f, 300f, 52f, 1.28f, 1.18f, 7.2f, 0.088f, 404);
            _gunClips[WeaponId.AutoShotgun] = BuildLayeredGunshot(0.46f, 330f, 58f, 1.12f, 1.05f, 9.2f, 0.076f, 454);
            _gunClips[WeaponId.AssaultRifle] = BuildLayeredGunshot(0.38f, 480f, 92f, 0.96f, 1.05f, 12.5f, 0.068f, 303);
            _gunClips[WeaponId.LMG] = BuildLayeredGunshot(0.36f, 410f, 78f, 1.04f, 1.08f, 11.5f, 0.064f, 353);
            _gunClips[WeaponId.DMR] = BuildLayeredGunshot(0.48f, 560f, 80f, 1.10f, 1.22f, 9.0f, 0.082f, 488);
            _gunClips[WeaponId.Sniper] = BuildLayeredGunshot(0.74f, 660f, 58f, 1.25f, 1.38f, 5.5f, 0.115f, 505);
            _gunClips[WeaponId.Katana] = BuildKatanaSlash();

            _hitBodyClip = BuildToneBurst(0.06f, 1050f, 680f, 0.55f, 42f);
            _hitHeadshotClip = BuildHeadshotDing();
            _damageBodyClip = BuildDamageImpact(false);
            _damageHeadshotClip = BuildDamageImpact(true);
            _reloadClip = BuildReloadClick();
            _emptyClip = BuildToneBurst(0.045f, 1450f, 1050f, 0.38f, 55f);
            _pickupClip = BuildDoubleChime(580f, 880f);
            _killClip = BuildDoubleChime(760f, 1220f);
            _deathClip = BuildToneBurst(0.42f, 220f, 68f, 0.65f, 6.5f);
            _stepClip = BuildLayeredGunshot(0.08f, 130f, 65f, 0.22f, 0.15f, 40f, 0.02f, 606);
            _uiClickClip = BuildToneBurst(0.035f, 1100f, 900f, 0.25f, 65f);
        }

        public void PlayWeaponFire(WeaponId weapon, Vector3 worldPos, bool isLocal)
        {
            if (!_gunClips.TryGetValue(weapon, out AudioClip clip)) return;
            float pitch = Random.Range(0.96f, 1.04f);
            if (isLocal)
            {
                Play2D(clip, 0.78f, pitch);
            }
            else
            {
                Play3D(clip, worldPos, 0.85f, pitch);
            }
        }

        public void PlayHitmarker(bool isHeadshot)
        {
            Play2D(isHeadshot ? _hitHeadshotClip : _hitBodyClip, isHeadshot ? 0.95f : 0.70f, 1f);
        }

        public void PlayDamageTaken(bool isHeadshot)
        {
            Play2D(isHeadshot ? _damageHeadshotClip : _damageBodyClip, isHeadshot ? 0.95f : 0.82f, Random.Range(0.95f, 1.05f));
        }

        public void PlayReload() => Play2D(_reloadClip, 0.58f, 1f);
        public void PlayEmpty() => Play2D(_emptyClip, 0.45f, 1f);
        public void PlayPickup() => Play2D(_pickupClip, 0.68f, 1f);
        public void PlayKill() => Play2D(_killClip, 0.72f, 1f);
        public void PlayDeath() => Play2D(_deathClip, 0.78f, 1f);
        public void PlayUiClick() => Play2D(_uiClickClip, 0.45f, 1f);

        public void PlayFootstep(Vector3 worldPos, bool isLocal)
        {
            float pitch = Random.Range(0.90f, 1.12f);
            if (isLocal) Play2D(_stepClip, 0.26f, pitch);
            else Play3D(_stepClip, worldPos, 0.30f, pitch);
        }

        private void Play2D(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            AudioSource src = NextSource();
            src.spatialBlend = 0f;
            src.pitch = pitch;
            src.PlayOneShot(clip, volume * GameSettings.SfxVolume);
        }

        private void Play3D(AudioClip clip, Vector3 pos, float volume, float pitch)
        {
            if (clip == null) return;
            AudioSource.PlayClipAtPoint(clip, pos, Mathf.Clamp01(volume * GameSettings.SfxVolume * GameSettings.MasterVolume));
        }

        private AudioSource NextSource()
        {
            AudioSource src = _pool[_poolCursor];
            _poolCursor = (_poolCursor + 1) % _pool.Count;
            return src;
        }

        private static AudioClip BuildLayeredGunshot(
            float duration,
            float startFreq,
            float endFreq,
            float punchGain,
            float crackGain,
            float decay,
            float echoDelaySec,
            int seed)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            var raw = new float[count];
            var rng = new System.Random(seed);

            float lowPass = 0f;
            float prevNoise = 0f;
            float phase = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;

                // 1. Sub-bass chamber punch (rapid pitch drop)
                float pitchFactor = Mathf.Exp(-t * 36f);
                float freq = Mathf.Lerp(endFreq, startFreq, pitchFactor);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float punch = Mathf.Sin(phase) * Mathf.Exp(-t * decay * 1.35f) * punchGain;

                // 2. Sharp mechanical + supersonic crack (first ~14ms)
                float white = (float)rng.NextDouble() * 2f - 1f;
                float hpNoise = white - prevNoise * 0.7f;
                prevNoise = white;
                float crackEnv = Mathf.Exp(-t * 145f);
                float crack = hpNoise * crackEnv * crackGain;

                // 3. Low-passed propellant blast + acoustic tail
                lowPass = Mathf.Lerp(lowPass, white, Mathf.Lerp(0.45f, 0.08f, Mathf.Clamp01(t * 6f)));
                float blast = lowPass * Mathf.Exp(-t * decay * 0.85f) * 0.92f;

                raw[i] = punch + crack + blast;
            }

            // 4. Add early reflection / canyon slapback echo for spacious punchy realism
            int echoSamples = Mathf.Clamp(Mathf.RoundToInt(echoDelaySec * SampleRate), 1, count - 1);
            int echoSamples2 = Mathf.Clamp(Mathf.RoundToInt(echoDelaySec * 1.85f * SampleRate), 1, count - 1);
            var outBuf = new float[count];
            for (int i = 0; i < count; i++)
            {
                float s = raw[i];
                if (i >= echoSamples) s += raw[i - echoSamples] * 0.24f;
                if (i >= echoSamples2) s += raw[i - echoSamples2] * 0.12f;
                outBuf[i] = Mathf.Clamp((float)System.Math.Tanh(s * 1.45f), -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create("SFX_Gun", count, 1, SampleRate, false);
            clip.SetData(outBuf, 0);
            return clip;
        }

        private static AudioClip BuildDamageImpact(bool isHeadshot)
        {
            float duration = isHeadshot ? 0.28f : 0.20f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(isHeadshot ? 991 : 772);
            float lp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                // Heavy armor thud + sharp pain/warning sting
                float thudFreq = Mathf.Lerp(175f, 52f, Mathf.Clamp01(t * 14f));
                float thud = Mathf.Sin(2f * Mathf.PI * thudFreq * t) * Mathf.Exp(-t * 18f) * 0.85f;
                float stingFreq = isHeadshot ? 1320f : 420f;
                float sting = Mathf.Sin(2f * Mathf.PI * stingFreq * t) * Mathf.Exp(-t * (isHeadshot ? 12f : 22f)) * (isHeadshot ? 0.55f : 0.30f);

                float noise = (float)rng.NextDouble() * 2f - 1f;
                lp = Mathf.Lerp(lp, noise, 0.25f);
                float crunch = lp * Mathf.Exp(-t * 28f) * 0.55f;

                data[i] = Mathf.Clamp((float)System.Math.Tanh((thud + sting + crunch) * 1.5f), -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create("SFX_DamageTaken", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildToneBurst(float duration, float startFreq, float endFreq, float amp, float decay)
        {
            int count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            float phase = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float freq = Mathf.Lerp(startFreq, endFreq, t / duration);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float env = Mathf.Exp(-t * decay);
                data[i] = Mathf.Sin(phase) * env * amp;
            }

            AudioClip clip = AudioClip.Create("SFX_Tone", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildHeadshotDing()
        {
            float duration = 0.25f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Exp(-t * 13f);
                float s1 = Mathf.Sin(2f * Mathf.PI * 1760f * t);
                float s2 = Mathf.Sin(2f * Mathf.PI * 2637f * t) * 0.58f;
                float crunch = (i < 650) ? Mathf.Sin(2f * Mathf.PI * 460f * t) * 0.55f : 0f;
                data[i] = Mathf.Clamp((s1 + s2 + crunch) * env * 0.58f, -0.98f, 0.98f);
            }
            AudioClip clip = AudioClip.Create("SFX_Headshot", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildReloadClick()
        {
            float duration = 0.56f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                // 1. Mag out click
                float c1 = (t < 0.06f) ? Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 60f) : 0f;
                // 2. Mag in thud
                float c2 = (t > 0.24f && t < 0.34f) ? Mathf.Sin(2f * Mathf.PI * 360f * (t - 0.24f)) * Mathf.Exp(-(t - 0.24f) * 45f) : 0f;
                // 3. Bolt rack crisp snap
                float c3 = (t > 0.42f) ? Mathf.Sin(2f * Mathf.PI * 1080f * (t - 0.42f)) * Mathf.Exp(-(t - 0.42f) * 55f) : 0f;
                data[i] = (c1 + c2 * 1.1f + c3) * 0.58f;
            }
            AudioClip clip = AudioClip.Create("SFX_Reload", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildDoubleChime(float f1, float f2)
        {
            float duration = 0.26f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float s1 = Mathf.Sin(2f * Mathf.PI * f1 * t) * Mathf.Exp(-t * 18f);
                float s2 = (t > 0.07f)
                    ? Mathf.Sin(2f * Mathf.PI * f2 * (t - 0.07f)) * Mathf.Exp(-(t - 0.07f) * 14f)
                    : 0f;
                data[i] = (s1 + s2) * 0.36f;
            }
            AudioClip clip = AudioClip.Create("SFX_Chime", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildKatanaSlash()
        {
            float duration = 0.22f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(808);
            float lp = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float env = Mathf.Sin(Mathf.Clamp01(t / duration) * Mathf.PI);
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = Mathf.Lerp(lp, white, Mathf.Lerp(0.45f, 0.12f, t / duration));
                float ring = Mathf.Sin(2f * Mathf.PI * 1950f * t) * Mathf.Exp(-t * 18f) * 0.22f;
                data[i] = Mathf.Clamp((lp * 0.72f + ring) * env, -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create("SFX_KatanaSlash", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
