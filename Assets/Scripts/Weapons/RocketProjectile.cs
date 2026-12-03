using System;
using IronSight.Core;
using IronSight.Map;
using IronSight.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronSight.Weapons
{
    /// <summary>
    /// Physical RPG rocket flying slower than bullets (30 m/s), emitting a continuous 3D thruster sound
    /// and rising smoke trail, colliding via wide SphereCast (0.36m), and triggering a high-damage bass explosion.
    /// </summary>
    public sealed class RocketProjectile : MonoBehaviour
    {
        public const float FlightSpeed = 30.0f;
        public const float HitboxRadius = 0.36f;
        public const float MaxLifetime = 7.5f;

        private byte _shooterId;
        private Vector3 _velocity;
        private bool _authoritative;
        private float _age;
        private float _smokeTimer;
        private bool _detonated;
        private Action<byte, Vector3, Vector3> _onAuthoritativeDetonate;
        private AudioSource _flightAudio;

        private static readonly System.Collections.Generic.List<(Vector3 pos, float time)> RecentExplosions =
            new System.Collections.Generic.List<(Vector3 pos, float time)>();

        public static void RegisterExplosionRecord(Vector3 pos)
        {
            float now = Time.time;
            for (int i = RecentExplosions.Count - 1; i >= 0; i--)
            {
                if (now - RecentExplosions[i].time > 0.75f) RecentExplosions.RemoveAt(i);
            }
            RecentExplosions.Add((pos, now));
        }

        public static bool HasRecentExplosionNear(Vector3 pos, float maxDist = 4.5f)
        {
            float now = Time.time;
            for (int i = RecentExplosions.Count - 1; i >= 0; i--)
            {
                if (now - RecentExplosions[i].time > 0.75f)
                {
                    RecentExplosions.RemoveAt(i);
                    continue;
                }
                if (Vector3.Distance(RecentExplosions[i].pos, pos) <= maxDist)
                    return true;
            }
            return false;
        }

        public static RocketProjectile Spawn(
            byte shooterId,
            Vector3 startPos,
            Vector3 direction,
            bool authoritative,
            Action<byte, Vector3, Vector3> onAuthoritativeDetonate)
        {
            var go = new GameObject("RPG_Rocket");
            go.transform.position = startPos;
            Vector3 fwd = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            go.transform.rotation = Quaternion.LookRotation(fwd);

            BuildRocketVisual(go);

            RocketProjectile proj = go.AddComponent<RocketProjectile>();
            proj._shooterId = shooterId;
            proj._velocity = fwd * FlightSpeed;
            proj._authoritative = authoritative;
            proj._onAuthoritativeDetonate = onAuthoritativeDetonate;

            proj._flightAudio = go.AddComponent<AudioSource>();
            ProceduralAudio.ConfigureRocketFlightSource(proj._flightAudio);
            if (proj._flightAudio.clip != null)
            {
                proj._flightAudio.Play();
            }

            return proj;
        }

        private static void BuildRocketVisual(GameObject root)
        {
            Material bodyMat = MaterialLibrary.GetGunMetalPbr("Rocket_Body", new Color(0.24f, 0.28f, 0.20f), 0.55f, 0.50f);
            Material warheadMat = MaterialLibrary.GetPaintedMetalPbr("Rocket_Warhead", new Color(0.95f, 0.34f, 0.08f), 0.45f, 0.55f);
            Material flameMat = MaterialLibrary.GetSolid("Rocket_ThrusterFlame", new Color(1.0f, 0.72f, 0.18f), 0f, 0.9f, new Color(1.0f, 0.55f, 0.12f) * 2.2f);

            CreateVisualPrimitive(root.transform, "Tube", PrimitiveType.Cylinder, new Vector3(0f, 0f, -0.05f), new Vector3(0.11f, 0.24f, 0.11f), new Vector3(90f, 0f, 0f), bodyMat);
            CreateVisualPrimitive(root.transform, "Warhead", PrimitiveType.Sphere, new Vector3(0f, 0f, 0.24f), new Vector3(0.16f, 0.16f, 0.24f), Vector3.zero, warheadMat);
            CreateVisualPrimitive(root.transform, "FinsH", PrimitiveType.Cube, new Vector3(0f, 0f, -0.26f), new Vector3(0.28f, 0.015f, 0.10f), Vector3.zero, bodyMat);
            CreateVisualPrimitive(root.transform, "FinsV", PrimitiveType.Cube, new Vector3(0f, 0f, -0.26f), new Vector3(0.015f, 0.28f, 0.10f), Vector3.zero, bodyMat);
            CreateVisualPrimitive(root.transform, "ThrusterGlow", PrimitiveType.Sphere, new Vector3(0f, 0f, -0.35f), new Vector3(0.14f, 0.14f, 0.26f), Vector3.zero, flameMat);

            var glowLightGo = new GameObject("RocketLight");
            glowLightGo.transform.SetParent(root.transform, false);
            glowLightGo.transform.localPosition = new Vector3(0f, 0f, -0.35f);
            Light l = glowLightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1.0f, 0.58f, 0.18f);
            l.range = 8f;
            l.intensity = 2.4f;
            l.shadows = LightShadows.None;
        }

        private static void CreateVisualPrimitive(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            GameObject p = GameObject.CreatePrimitive(type);
            p.name = name;
            p.transform.SetParent(parent, false);
            p.transform.localPosition = pos;
            p.transform.localRotation = Quaternion.Euler(euler);
            p.transform.localScale = scale;
            Renderer r = p.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Collider c = p.GetComponent<Collider>();
            if (c != null) Destroy(c);
        }

        private void Update()
        {
            if (_detonated) return;

            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            _age += dt;
            if (_age >= MaxLifetime)
            {
                Detonate(transform.position, Vector3.up);
                return;
            }

            // Slight realistic drop after initial burn
            _velocity.y -= 1.4f * dt;
            Vector3 prevPos = transform.position;
            Vector3 step = _velocity * dt;
            float dist = step.magnitude;
            if (dist > 0.0001f)
            {
                Vector3 dir = step / dist;
                transform.rotation = Quaternion.LookRotation(dir);

                RaycastHit[] hits = Physics.SphereCastAll(prevPos, HitboxRadius, dir, dist + 0.04f, ~0, QueryTriggerInteraction.Ignore);
                if (hits != null && hits.Length > 0)
                {
                    Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                    foreach (RaycastHit hit in hits)
                    {
                        if (hit.collider == null) continue;
                        if (hit.collider.GetComponent<WeaponSpawner>() != null) continue;
                        if (hit.collider.GetComponent<DroppedWeaponPickup>() != null) continue;

                        DestructibleProp dp = hit.collider.GetComponentInParent<DestructibleProp>();
                        if (dp != null)
                        {
                            dp.Shatter(_authoritative);
                            continue;
                        }

                        Hitbox hb = hit.collider.GetComponent<Hitbox>();
                        if (hb != null)
                        {
                            if (hb.OwnerPlayerId == _shooterId) continue;
                            Vector3 hitPt = hit.point == Vector3.zero ? prevPos + dir * hit.distance : hit.point;
                            Detonate(hitPt, hit.normal == Vector3.zero ? -dir : hit.normal);
                            return;
                        }

                        PlayerAvatar avatarCol = hit.collider.GetComponentInParent<PlayerAvatar>();
                        if (avatarCol != null)
                        {
                            if (avatarCol.PlayerId == _shooterId) continue;
                            if (hit.collider is CharacterController)
                            {
                                Vector3 hitPt = hit.point == Vector3.zero ? prevPos + dir * hit.distance : hit.point;
                                Detonate(hitPt, -dir);
                                return;
                            }
                            continue;
                        }

                        // Solid wall, floor, ramp, tower, or crate hit (guard tiny 0.25m near-muzzle jitter)
                        if (hit.distance >= 0.02f || _age > 0.03f)
                        {
                            Vector3 impactPt = hit.point == Vector3.zero ? prevPos : hit.point + hit.normal * 0.12f;
                            Detonate(impactPt, hit.normal == Vector3.zero ? Vector3.up : hit.normal);
                            return;
                        }
                    }
                }

                transform.position = prevPos + step;
            }

            _smokeTimer -= dt;
            if (_smokeTimer <= 0f)
            {
                _smokeTimer = 0.022f;
                SpawnSmokePuff(transform.position - transform.forward * 0.34f);
            }
        }

        private void Detonate(Vector3 impactPos, Vector3 normal)
        {
            if (_detonated) return;
            _detonated = true;

            if (_flightAudio != null && _flightAudio.isPlaying)
                _flightAudio.Stop();

            if (_authoritative)
            {
                _onAuthoritativeDetonate?.Invoke(_shooterId, impactPos, normal);
            }

            SpawnExplosionEffect(impactPos, normal);
            Destroy(gameObject);
        }

        private static void SpawnSmokePuff(Vector3 pos)
        {
            var puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            puff.name = "RocketSmoke";
            puff.transform.position = pos + UnityEngine.Random.insideUnitSphere * 0.07f;
            float startSize = UnityEngine.Random.Range(0.22f, 0.34f);
            puff.transform.localScale = Vector3.one * startSize;
            Collider c = puff.GetComponent<Collider>();
            if (c != null) Destroy(c);

            Renderer r = puff.GetComponent<Renderer>();
            r.sharedMaterial = MaterialLibrary.GetSolid("VFX_RocketSmoke", new Color(0.68f, 0.69f, 0.72f), 0f, 0.12f);
            r.shadowCastingMode = ShadowCastingMode.Off;

            SmokeTrailAnimator anim = puff.AddComponent<SmokeTrailAnimator>();
            anim.Initialize(startSize, startSize * 3.1f, UnityEngine.Random.Range(0.55f, 0.85f));
        }

        public static void SpawnExplosionEffect(Vector3 pos, Vector3 normal)
        {
            RegisterExplosionRecord(pos);
            ProceduralAudio.Instance?.PlayExplosion(pos);

            // Screen shake nearby camera
            Camera mainCam = Camera.main;
            if (mainCam != null)
            {
                float d = Vector3.Distance(mainCam.transform.position, pos);
                if (d < 28f && GameManager.Instance?.LocalController != null)
                {
                    float strength = Mathf.Clamp01(1f - d / 28f);
                    GameManager.Instance.LocalController.ApplyExplosionShake(strength);
                }
            }

            var root = new GameObject("RocketExplosionVFX");
            root.transform.position = pos;
            ExplosionAnimator exp = root.AddComponent<ExplosionAnimator>();
            exp.Initialize(normal.sqrMagnitude > 0.001f ? normal.normalized : Vector3.up);
        }

        private sealed class SmokeTrailAnimator : MonoBehaviour
        {
            private float _startScale;
            private float _endScale;
            private float _duration;
            private float _elapsed;
            private Vector3 _drift;

            public void Initialize(float startScale, float endScale, float duration)
            {
                _startScale = startScale;
                _endScale = endScale;
                _duration = duration;
                _drift = new Vector3(UnityEngine.Random.Range(-0.45f, 0.45f), UnityEngine.Random.Range(0.8f, 1.5f), UnityEngine.Random.Range(-0.45f, 0.45f));
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = _elapsed / Mathf.Max(0.05f, _duration);
                if (t >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }

                transform.position += _drift * Time.deltaTime;
                float scale = t < 0.45f
                    ? Mathf.Lerp(_startScale, _endScale, t / 0.45f)
                    : Mathf.Lerp(_endScale, 0.02f, (t - 0.45f) / 0.55f);
                transform.localScale = Vector3.one * scale;
            }
        }

        private sealed class ExplosionAnimator : MonoBehaviour
        {
            private Transform _coreSphere;
            private Transform _outerFireSphere;
            private Transform _shockwaveRing;
            private Light _flashLight;
            private Transform[] _smokePlumes;
            private Vector3[] _smokeVels;
            private Transform[] _debris;
            private Vector3[] _debrisVels;
            private float _elapsed;
            private const float TotalDuration = 1.65f;

            public void Initialize(Vector3 normal)
            {
                Material coreMat = MaterialLibrary.GetSolid("Exp_Core", new Color(1.0f, 0.92f, 0.50f), 0f, 0.9f, new Color(1.0f, 0.85f, 0.35f) * 3.0f);
                Material fireMat = MaterialLibrary.GetSolid("Exp_Fire", new Color(1.0f, 0.36f, 0.06f), 0f, 0.6f, new Color(1.0f, 0.32f, 0.04f) * 2.2f);
                Material ringMat = MaterialLibrary.GetSolid("Exp_Ring", new Color(1.0f, 0.68f, 0.25f), 0f, 0.5f, new Color(1.0f, 0.55f, 0.16f) * 1.4f);
                Material darkSmokeMat = MaterialLibrary.GetSolid("Exp_DarkSmoke", new Color(0.22f, 0.22f, 0.24f), 0f, 0.1f);
                Material debrisMat = MaterialLibrary.GetSolid("Exp_Ember", new Color(1.0f, 0.45f, 0.10f), 0f, 0.8f, new Color(1.0f, 0.40f, 0.08f) * 2.4f);

                _coreSphere = MakePart("CoreFlash", PrimitiveType.Sphere, Vector3.zero, 0.8f, coreMat);
                _outerFireSphere = MakePart("Fireball", PrimitiveType.Sphere, Vector3.zero, 1.0f, fireMat);
                _shockwaveRing = MakePart("Shockwave", PrimitiveType.Cylinder, Vector3.zero, 1.0f, ringMat);
                _shockwaveRing.rotation = Quaternion.FromToRotation(Vector3.up, normal);

                var lightGo = new GameObject("ExplosionLight");
                lightGo.transform.SetParent(transform, false);
                _flashLight = lightGo.AddComponent<Light>();
                _flashLight.type = LightType.Point;
                _flashLight.color = new Color(1.0f, 0.62f, 0.22f);
                _flashLight.range = 24f;
                _flashLight.intensity = 7.5f;
                _flashLight.shadows = LightShadows.None;

                const int smokeCount = 10;
                _smokePlumes = new Transform[smokeCount];
                _smokeVels = new Vector3[smokeCount];
                for (int i = 0; i < smokeCount; i++)
                {
                    Vector3 offset = UnityEngine.Random.insideUnitSphere * 1.1f;
                    offset.y = Mathf.Abs(offset.y) + 0.3f;
                    _smokePlumes[i] = MakePart("ExpSmoke_" + i, PrimitiveType.Sphere, offset, UnityEngine.Random.Range(1.2f, 2.2f), darkSmokeMat);
                    _smokeVels[i] = offset.normalized * UnityEngine.Random.Range(2.5f, 5.5f) + Vector3.up * UnityEngine.Random.Range(3.2f, 6.2f);
                }

                const int debrisCount = 10;
                _debris = new Transform[debrisCount];
                _debrisVels = new Vector3[debrisCount];
                for (int i = 0; i < debrisCount; i++)
                {
                    _debris[i] = MakePart("Debris_" + i, PrimitiveType.Cube, Vector3.up * 0.25f, 0.22f, debrisMat);
                    Vector3 dir = UnityEngine.Random.onUnitSphere;
                    dir.y = Mathf.Abs(dir.y) + 0.35f;
                    _debrisVels[i] = dir.normalized * UnityEngine.Random.Range(9f, 20f);
                }
            }

            private Transform MakePart(string name, PrimitiveType shape, Vector3 localPos, float scale, Material mat)
            {
                GameObject go = GameObject.CreatePrimitive(shape);
                go.name = name;
                go.transform.SetParent(transform, false);
                go.transform.localPosition = localPos;
                go.transform.localScale = Vector3.one * scale;
                Renderer r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                Collider c = go.GetComponent<Collider>();
                if (c != null) Destroy(c);
                return go.transform;
            }

            private void Update()
            {
                float dt = Time.deltaTime;
                _elapsed += dt;
                float t = _elapsed / TotalDuration;
                if (t >= 1f)
                {
                    Destroy(gameObject);
                    return;
                }

                // Bright plasma core (0 -> 0.38s)
                if (_coreSphere != null)
                {
                    float ct = Mathf.Clamp01(_elapsed / 0.36f);
                    float cs = ct < 0.35f ? Mathf.Lerp(0.8f, 5.4f, ct / 0.35f) : Mathf.Lerp(5.4f, 0.01f, (ct - 0.35f) / 0.65f);
                    _coreSphere.localScale = Vector3.one * cs;
                    _coreSphere.gameObject.SetActive(ct < 0.99f);
                }

                // Expanding orange fireball (0 -> 0.65s)
                if (_outerFireSphere != null)
                {
                    float ft = Mathf.Clamp01(_elapsed / 0.65f);
                    float fs = ft < 0.42f ? Mathf.Lerp(1.2f, 7.6f, ft / 0.42f) : Mathf.Lerp(7.6f, 0.01f, (ft - 0.42f) / 0.58f);
                    _outerFireSphere.localScale = Vector3.one * fs;
                    _outerFireSphere.gameObject.SetActive(ft < 0.99f);
                }

                // Shockwave ring across impact surface (0 -> 0.48s)
                if (_shockwaveRing != null)
                {
                    float rt = Mathf.Clamp01(_elapsed / 0.48f);
                    float radius = Mathf.Lerp(1.2f, 15.5f, rt);
                    float thick = Mathf.Lerp(0.32f, 0.01f, rt);
                    _shockwaveRing.localScale = new Vector3(radius, thick, radius);
                    _shockwaveRing.gameObject.SetActive(rt < 0.98f);
                }

                if (_flashLight != null)
                {
                    _flashLight.intensity = Mathf.Lerp(7.5f, 0f, Mathf.Clamp01(_elapsed / 0.45f));
                }

                // Rising billowing smoke cloud
                for (int i = 0; i < _smokePlumes.Length; i++)
                {
                    Transform p = _smokePlumes[i];
                    if (p == null) continue;
                    _smokeVels[i] *= Mathf.Max(0f, 1f - 2.1f * dt);
                    _smokeVels[i].y += 1.2f * dt;
                    p.localPosition += _smokeVels[i] * dt;
                    float s = t < 0.35f ? Mathf.Lerp(1.4f, 3.8f, t / 0.35f) : Mathf.Lerp(3.8f, 0.02f, (t - 0.35f) / 0.65f);
                    p.localScale = Vector3.one * s;
                }

                // Ballistic embers
                for (int i = 0; i < _debris.Length; i++)
                {
                    Transform d = _debris[i];
                    if (d == null) continue;
                    _debrisVels[i].y -= 24f * dt;
                    d.localPosition += _debrisVels[i] * dt;
                    d.Rotate(Vector3.one * (360f * dt));
                    float ds = Mathf.Lerp(0.28f, 0.01f, Mathf.Clamp01(t * 1.4f));
                    d.localScale = Vector3.one * ds;
                }
            }
        }
    }
}
