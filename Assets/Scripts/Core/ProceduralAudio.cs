using System.Collections.Generic;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Core
{
    /// <summary>
    /// Synthesizes multi-layered tactical SFX (gunshots, RPG launch, continuous rocket flight hiss/roar,
    /// deep sub-bass explosion thunder, footsteps, hitmarkers) and routes remote sounds through a custom
    /// 3D spatial pool with natural distance rolloff (loud nearby, silent across opposite sides of map).
    /// </summary>
    public sealed class ProceduralAudio : MonoBehaviour
    {
        public static ProceduralAudio Instance { get; private set; }

        private const int SampleRate = 44100;
        private const int Pool2DSize = 20;
        private const int Pool3DSize = 24;

        public const float StandardShotMaxDistance = 56f;
        public const float FootstepMaxDistance = 26f;
        public const float ExplosionMaxDistance = 90f;

        private readonly List<AudioSource> _pool2D = new List<AudioSource>(Pool2DSize);
        private readonly List<AudioSource> _pool3D = new List<AudioSource>(Pool3DSize);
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
        private AudioClip _rocketFlightClip;
        private AudioClip _explosionClip;
        private AudioClip _glassBreakClip;

        private AnimationCurve _gunRolloffCurve;
        private AnimationCurve _explosionRolloffCurve;
        private AnimationCurve _stepRolloffCurve;

        private int _cursor2D;
        private int _cursor3D;

        public AudioClip RocketFlightClip => _rocketFlightClip;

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

            _gunRolloffCurve = BuildDistanceCurve(0.11f, 0.30f, 0.56f, 0.85f);
            _explosionRolloffCurve = BuildDistanceCurve(0.14f, 0.34f, 0.62f, 0.88f);
            _stepRolloffCurve = BuildDistanceCurve(0.18f, 0.42f, 0.72f, 0.90f);

            for (int i = 0; i < Pool2DSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                _pool2D.Add(src);
            }

            for (int i = 0; i < Pool3DSize; i++)
            {
                var child = new GameObject("Audio3D_" + i);
                child.transform.SetParent(transform, false);
                var src = child.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 1.0f;
                src.rolloffMode = AudioRolloffMode.Custom;
                src.minDistance = 1f;
                src.maxDistance = StandardShotMaxDistance;
                src.dopplerLevel = 0.25f;
                src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, _gunRolloffCurve);
                _pool3D.Add(src);
            }

            BuildAllClips();
        }

        private static AnimationCurve BuildDistanceCurve(float fullAt, float midAt, float farAt, float fadeAt)
        {
            return new AnimationCurve(
                new Keyframe(0.0f, 1.0f),
                new Keyframe(fullAt, 0.96f),
                new Keyframe(midAt, 0.58f),
                new Keyframe(farAt, 0.20f),
                new Keyframe(fadeAt, 0.05f),
                new Keyframe(1.0f, 0.0f));
        }

        public static void ConfigureRocketFlightSource(AudioSource src)
        {
            if (src == null) return;
            EnsureInstance();
            src.clip = Instance._rocketFlightClip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Custom;
            src.minDistance = 1f;
            src.maxDistance = 54f;
            src.dopplerLevel = 0.9f;
            src.volume = Mathf.Clamp01(0.95f * GameSettings.SfxVolume);
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Instance._gunRolloffCurve);
        }

        private void BuildAllClips()
        {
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
            _gunClips[WeaponId.RPG] = BuildRpgLaunch();

            _rocketFlightClip = BuildRocketFlightLoop();
            _explosionClip = BuildBassExplosion();
            _glassBreakClip = BuildGlassShatter();

            _hitBodyClip = BuildToneBurst(0.06f, 1050f, 680f, 0.55f, 42f);
            _hitHeadshotClip = BuildHeadshotDing();
            _damageBodyClip = BuildDamageImpact(false);
            _damageHeadshotClip = BuildDamageImpact(true);
            _reloadClip = BuildReloadClick();
            _emptyClip = BuildToneBurst(0.045f, 1450f, 1050f, 0.38f, 55f);
            _pickupClip = BuildDoubleChime(580f, 880f);
            _killClip = BuildDoubleChime(760f, 1220f);
            _deathClip = BuildToneBurst(0.42f, 220f, 68f, 0.65f, 6.5f);
            _stepClip = BuildLayeredGunshot(0.09f, 145f, 65f, 0.34f, 0.22f, 34f, 0.02f, 606);
            _uiClickClip = BuildToneBurst(0.035f, 1100f, 900f, 0.25f, 65f);
        }

        public void PlayWeaponFire(WeaponId weapon, Vector3 worldPos, bool isLocal)
        {
            if (!_gunClips.TryGetValue(weapon, out AudioClip clip)) return;
            float pitch = Random.Range(0.95f, 1.05f);
            if (isLocal)
            {
                Play2D(clip, weapon == WeaponId.RPG ? 0.92f : 0.76f, pitch);
            }
            else
            {
                float maxDist = weapon == WeaponId.Sniper || weapon == WeaponId.RPG ? 72f : StandardShotMaxDistance;
                float vol = weapon == WeaponId.RPG ? 1.0f : 0.96f;
                Play3D(clip, worldPos, vol, pitch, maxDist, _gunRolloffCurve);
            }
        }

        public void PlayExplosion(Vector3 worldPos)
        {
            if (_explosionClip == null) return;
            float pitch = Random.Range(0.92f, 1.04f);
            // Distance-attenuated 3D deep boom heard strongly nearby and fading realistically across map
            Play3D(_explosionClip, worldPos, 1.0f, pitch, ExplosionMaxDistance, _explosionRolloffCurve);
        }

        public void PlayGlassBreak(Vector3 worldPos)
        {
            if (_glassBreakClip == null) return;
            float pitch = Random.Range(0.92f, 1.12f);
            Play3D(_glassBreakClip, worldPos, 0.98f, pitch, 42f, _gunRolloffCurve);
        }

        public void PlayHitmarker(bool isHeadshot) => Play2D(isHeadshot ? _hitHeadshotClip : _hitBodyClip, isHeadshot ? 0.95f : 0.70f, 1f);
        public void PlayDamageTaken(bool isHeadshot) => Play2D(isHeadshot ? _damageHeadshotClip : _damageBodyClip, isHeadshot ? 0.95f : 0.82f, Random.Range(0.95f, 1.05f));
        public void PlayReload() => Play2D(_reloadClip, 0.58f, 1f);
        public void PlayEmpty() => Play2D(_emptyClip, 0.45f, 1f);
        public void PlayPickup() => Play2D(_pickupClip, 0.68f, 1f);
        public void PlayKill() => Play2D(_killClip, 0.72f, 1f);
        public void PlayDeath() => Play2D(_deathClip, 0.78f, 1f);
        public void PlayUiClick() => Play2D(_uiClickClip, 0.45f, 1f);

        public void PlayFootstep(Vector3 worldPos, bool isLocal)
        {
            float pitch = Random.Range(0.90f, 1.12f);
            if (isLocal) Play2D(_stepClip, 0.28f, pitch);
            else Play3D(_stepClip, worldPos, 0.56f, pitch, FootstepMaxDistance, _stepRolloffCurve);
        }

        private void Play2D(AudioClip clip, float volume, float pitch)
        {
            if (clip == null) return;
            AudioSource src = _pool2D[_cursor2D];
            _cursor2D = (_cursor2D + 1) % _pool2D.Count;
            src.spatialBlend = 0f;
            src.pitch = pitch;
            src.PlayOneShot(clip, Mathf.Clamp01(volume * GameSettings.SfxVolume));
        }

        private void Play3D(AudioClip clip, Vector3 pos, float volume, float pitch, float maxDist, AnimationCurve curve)
        {
            if (clip == null) return;
            AudioSource src = _pool3D[_cursor3D];
            _cursor3D = (_cursor3D + 1) % _pool3D.Count;
            src.transform.position = pos;
            src.maxDistance = maxDist;
            src.SetCustomCurve(AudioSourceCurveType.CustomRolloff, curve);
            src.pitch = pitch;
            src.PlayOneShot(clip, Mathf.Clamp01(volume * GameSettings.SfxVolume));
        }

        private static AudioClip BuildRpgLaunch()
        {
            float duration = 0.68f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(911);
            float phase = 0f;
            float lp = 0f;
            float bp = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                // Tube thump + pressurized backblast whoosh
                float freq = Mathf.Lerp(210f, 44f, Mathf.Clamp01(t * 9f));
                phase += 2f * Mathf.PI * freq / SampleRate;
                float thump = Mathf.Sin(phase) * Mathf.Exp(-t * 9.5f) * 1.15f;

                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = Mathf.Lerp(lp, white, 0.12f);
                bp = Mathf.Lerp(bp, white - lp, 0.28f);
                float whooshEnv = Mathf.Clamp01(t / 0.03f) * Mathf.Exp(-t * 4.5f);
                float whoosh = (lp * 0.95f + bp * 0.85f) * whooshEnv * 1.10f;

                data[i] = Mathf.Clamp((float)System.Math.Tanh((thump + whoosh) * 1.45f), -0.98f, 0.98f);
            }

            AudioClip clip = AudioClip.Create("SFX_RPG_Launch", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private static AudioClip BuildRocketFlightLoop()
        {
            // Seamless 1.0s roaring thruster + whistle loop for flying rocket projectile
            float duration = 1.0f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            var raw = new float[count];
            var rng = new System.Random(1337);
            float lp = 0f;
            float mid = 0f;
            float prev = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp = Mathf.Lerp(lp, white, 0.045f); // Deep rocket rumble
                mid = Mathf.Lerp(mid, white, 0.22f);
                float hiss = white - prev * 0.65f;
                prev = white;

                // Characteristic rocket engine harmonic flutter + aerodynamic whistle
                float flutter = 1f + 0.16f * Mathf.Sin(2f * Mathf.PI * 19f * t);
                float roar = (lp * 1.25f + (mid - lp) * 0.85f + hiss * 0.35f) * flutter;
                float whistle = Mathf.Sin(2f * Mathf.PI * (340f + 18f * Mathf.Sin(2f * Mathf.PI * 6f * t)) * t) * 0.14f;
                raw[i] = Mathf.Clamp((float)System.Math.Tanh((roar + whistle) * 1.2f), -0.95f, 0.95f);
            }

            // Crossfade endpoints over 60ms so loop never clicks
            int fadeSamples = Mathf.Min(count / 8, (int)(SampleRate * 0.06f));
            for (int i = 0; i < fadeSamples; i++)
            {
                float a = (float)i / fadeSamples;
                raw[i] = Mathf.Lerp(raw[count - fadeSamples + i], raw[i], a);
            }

            AudioClip clip = AudioClip.Create("SFX_RocketFlight", count, 1, SampleRate, false);
            clip.SetData(raw, 0);
            return clip;
        }

        private static AudioClip BuildBassExplosion()
        {
            // Heavy, punchy, sub-bass explosion (1.85s): shockwave slam + sub drop + rolling thunder tail
            float duration = 1.85f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            var raw = new float[count];
            var rng = new System.Random(7777);
            float phaseSub = 0f;
            float phaseMid = 0f;
            float lpDeep = 0f;
            float lpMid = 0f;

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;

                // 1. Chest-thumping sub-bass drop (115 Hz -> 26 Hz)
                float fSub = Mathf.Lerp(26f, 118f, Mathf.Exp(-t * 14f));
                phaseSub += 2f * Mathf.PI * fSub / SampleRate;
                float subBoom = Mathf.Sin(phaseSub) * Mathf.Exp(-t * 2.9f) * 1.45f;

                // 2. Low-mid punch (220 Hz -> 42 Hz)
                float fMid = Mathf.Lerp(42f, 240f, Mathf.Exp(-t * 22f));
                phaseMid += 2f * Mathf.PI * fMid / SampleRate;
                float midBoom = Mathf.Sin(phaseMid) * Mathf.Exp(-t * 5.2f) * 0.80f;

                // 3. Initial detonation crack + deep filtered thunder rumble
                float white = (float)rng.NextDouble() * 2f - 1f;
                lpDeep = Mathf.Lerp(lpDeep, white, Mathf.Lerp(0.18f, 0.018f, Mathf.Clamp01(t * 1.4f)));
                lpMid = Mathf.Lerp(lpMid, white, 0.42f);

                float crack = lpMid * Mathf.Exp(-t * 28f) * 1.25f;
                float rumble = lpDeep * Mathf.Exp(-t * 2.15f) * 1.55f;

                raw[i] = subBoom + midBoom + crack + rumble;
            }

            // Canyon reflection echoes for massive scale
            int e1 = Mathf.RoundToInt(0.11f * SampleRate);
            int e2 = Mathf.RoundToInt(0.24f * SampleRate);
            var outBuf = new float[count];
            for (int i = 0; i < count; i++)
            {
                float s = raw[i];
                if (i >= e1) s += raw[i - e1] * 0.34f;
                if (i >= e2) s += raw[i - e2] * 0.18f;
                outBuf[i] = Mathf.Clamp((float)System.Math.Tanh(s * 1.38f), -0.99f, 0.99f);
            }

            AudioClip clip = AudioClip.Create("SFX_RPG_Explosion", count, 1, SampleRate, false);
            clip.SetData(outBuf, 0);
            return clip;
        }

        private static AudioClip BuildGlassShatter()
        {
            // Sharp pane fracture crunch followed by twinkling falling crystal shards (0.68s)
            float duration = 0.68f;
            int count = Mathf.CeilToInt(SampleRate * duration);
            var data = new float[count];
            var rng = new System.Random(4242);

            float prev = 0f;
            const int shardCount = 18;
            float[] shardStarts = new float[shardCount];
            float[] shardFreqA = new float[shardCount];
            float[] shardFreqB = new float[shardCount];
            float[] shardDecay = new float[shardCount];
            for (int k = 0; k < shardCount; k++)
            {
                shardStarts[k] = k < 5 ? (float)rng.NextDouble() * 0.03f : 0.025f + (float)rng.NextDouble() * 0.36f;
                shardFreqA[k] = 2400f + (float)rng.NextDouble() * 5200f;
                shardFreqB[k] = shardFreqA[k] * (1.23f + (float)rng.NextDouble() * 0.4f);
                shardDecay[k] = 22f + (float)rng.NextDouble() * 34f;
            }

            for (int i = 0; i < count; i++)
            {
                float t = (float)i / SampleRate;
                float white = (float)rng.NextDouble() * 2f - 1f;
                float hp = white - prev * 0.85f;
                prev = white;

                float crunch = hp * Mathf.Exp(-t * 52f) * 0.95f;
                float scatterNoise = hp * Mathf.Exp(-Mathf.Max(0f, t - 0.03f) * 9.5f) * 0.25f;

                float tinkles = 0f;
                for (int k = 0; k < shardCount; k++)
                {
                    float st = t - shardStarts[k];
                    if (st <= 0f) continue;
                    float env = Mathf.Exp(-st * shardDecay[k]);
                    tinkles += (Mathf.Sin(2f * Mathf.PI * shardFreqA[k] * st)
                              + Mathf.Sin(2f * Mathf.PI * shardFreqB[k] * st) * 0.65f) * env * 0.22f;
                }

                data[i] = Mathf.Clamp((float)System.Math.Tanh((crunch + scatterNoise + tinkles) * 1.45f), -0.96f, 0.96f);
            }

            AudioClip clip = AudioClip.Create("SFX_GlassShatter", count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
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

                float pitchFactor = Mathf.Exp(-t * 36f);
                float freq = Mathf.Lerp(endFreq, startFreq, pitchFactor);
                phase += 2f * Mathf.PI * freq / SampleRate;
                float punch = Mathf.Sin(phase) * Mathf.Exp(-t * decay * 1.35f) * punchGain;

                float white = (float)rng.NextDouble() * 2f - 1f;
                float hpNoise = white - prevNoise * 0.7f;
                prevNoise = white;
                float crackEnv = Mathf.Exp(-t * 145f);
                float crack = hpNoise * crackEnv * crackGain;

                lowPass = Mathf.Lerp(lowPass, white, Mathf.Lerp(0.45f, 0.08f, Mathf.Clamp01(t * 6f)));
                float blast = lowPass * Mathf.Exp(-t * decay * 0.85f) * 0.92f;

                raw[i] = punch + crack + blast;
            }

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
                float c1 = (t < 0.06f) ? Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-t * 60f) : 0f;
                float c2 = (t > 0.24f && t < 0.34f) ? Mathf.Sin(2f * Mathf.PI * 360f * (t - 0.24f)) * Mathf.Exp(-(t - 0.24f) * 45f) : 0f;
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
