using System.Collections.Generic;
using IronSight.Core;
using IronSight.Networking;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Player
{
    /// <summary>
    /// 3D soldier representation for remote players, bots, and the local player's hitbox.
    /// Uses clean, predictable 2-zone hitboxes:
    ///   - BodyHitbox (1x damage): single solid torso+legs box (y = 0..1.38) with no limb gaps
    ///   - HeadHitbox (2x damage): sphere collider (y = 1.39..1.91) never blocked by arms
    /// </summary>
    public sealed class PlayerAvatar : MonoBehaviour
    {
        private struct PoseSample
        {
            public float Time;
            public Vector3 Position;
            public float Yaw;
            public float Pitch;
            public bool Crouching;
        }

        public byte PlayerId { get; private set; }
        public string PlayerName { get; private set; }
        public bool IsLocal { get; private set; }
        public bool IsBot { get; private set; }
        public byte Team { get; private set; } // 0 = FFA, 1 = Blue, 2 = Red
        public WeaponId CurrentWeapon { get; private set; } = WeaponId.Pistol;
        public byte Health { get; private set; } = 100;
        public ushort Kills { get; set; }
        public ushort Deaths { get; set; }
        public ushort PingMs { get; set; }
        public bool IsDead { get; private set; }
        public bool IsCrouching { get; private set; }
        public float RespawnAtTime { get; set; }

        private Transform _bodyRoot;
        private Transform _headPivot;
        private Transform _weaponAnchor;
        private GameObject _heldWeaponGo;
        private Transform _muzzlePoint;
        private TextMesh _nameTag;
        private Transform _hpFillBar;
        private Transform _overheadRoot;
        private Renderer _torsoRenderer;
        private Renderer _headRenderer;
        private readonly List<Renderer> _bodyRenderers = new List<Renderer>();
        private readonly List<Collider> _hitColliders = new List<Collider>();
        private Color _baseSuitColor;

        private Vector3 _targetPos;
        private float _targetYaw;
        private float _targetPitch;
        private bool _hasRemoteSnapshot;

        private readonly List<PoseSample> _poseHistory = new List<PoseSample>(32);
        private Vector3 _savedPos;
        private float _savedYaw;
        private float _savedPitch;
        private bool _savedCrouch;

        public Vector3 MuzzleWorldPos => _muzzlePoint != null ? _muzzlePoint.position : transform.position + Vector3.up * 1.45f;

        public void Initialize(byte playerId, string playerName, bool isLocal, bool isBot, Color suitColor, byte team = 0)
        {
            PlayerId = playerId;
            PlayerName = playerName;
            IsLocal = isLocal;
            IsBot = isBot;
            _baseSuitColor = suitColor;
            Team = team;
            gameObject.name = $"Avatar_{playerId}_{playerName}";

            BuildVisualAndHitboxes(GetEffectiveSuitColor());
            SetEquippedWeapon(WeaponId.Pistol);
            SetLocalVisibility(isLocal);
            SetDead(false);
        }

        private Color GetEffectiveSuitColor()
        {
            if (Team == 1) return new Color(0.18f, 0.52f, 0.96f); // Blue Team
            if (Team == 2) return new Color(0.92f, 0.24f, 0.22f); // Red Team
            return _baseSuitColor;
        }

        public void SetTeam(byte team)
        {
            if (Team == team) return;
            Team = team;
            Color col = GetEffectiveSuitColor();
            if (_torsoRenderer != null)
                _torsoRenderer.sharedMaterial = MaterialLibrary.GetSolid($"Suit_T{Team}_{PlayerId % 6}", col, 0.25f, 0.45f);
            if (_headRenderer != null)
                _headRenderer.sharedMaterial = MaterialLibrary.GetSolid($"Helmet_T{Team}_{PlayerId % 6}", col * 0.82f, 0.35f, 0.5f);
            if (_nameTag != null)
                _nameTag.color = Team == 1 ? new Color(0.55f, 0.82f, 1f) : (Team == 2 ? new Color(1f, 0.58f, 0.55f) : Color.white);
        }

        private void BuildVisualAndHitboxes(Color suitColor)
        {
            Material armorMat = MaterialLibrary.GetSolid($"Suit_T{Team}_{PlayerId % 6}", suitColor, 0.25f, 0.45f);
            Material darkMat = MaterialLibrary.GetSolid("Soldier_Dark", new Color(0.14f, 0.15f, 0.17f), 0.2f, 0.35f);
            Material helmetMat = MaterialLibrary.GetSolid($"Helmet_T{Team}_{PlayerId % 6}", suitColor * 0.82f, 0.35f, 0.5f);
            Material visorMat = MaterialLibrary.GetSolid("Soldier_Visor", new Color(0.1f, 0.85f, 0.95f), 0.7f, 0.9f, new Color(0.05f, 0.45f, 0.55f));

            _bodyRoot = new GameObject("BodyRoot").transform;
            _bodyRoot.SetParent(transform, false);

            // Clean, intuitive single Body Hitbox (y = 0.00 to 1.38) with zero limb gaps
            var bodyHitObj = new GameObject("BodyHitbox");
            bodyHitObj.transform.SetParent(_bodyRoot, false);
            BoxCollider bodyCol = bodyHitObj.AddComponent<BoxCollider>();
            bodyCol.center = new Vector3(0f, 0.69f, 0f);
            bodyCol.size = new Vector3(0.74f, 1.38f, 0.48f);
            Hitbox bodyHb = bodyHitObj.AddComponent<Hitbox>();
            bodyHb.Configure(PlayerId, false);
            _hitColliders.Add(bodyCol);

            // Visual body parts (no separate colliders so arms never block headshots!)
            CreateVisualPart("LegL", PrimitiveType.Cube, new Vector3(-0.15f, 0.42f, 0f), new Vector3(0.20f, 0.84f, 0.22f), darkMat);
            CreateVisualPart("LegR", PrimitiveType.Cube, new Vector3(0.15f, 0.42f, 0f), new Vector3(0.20f, 0.84f, 0.22f), darkMat);
            _torsoRenderer = CreateVisualPart("Torso", PrimitiveType.Cube, new Vector3(0f, 1.10f, 0f), new Vector3(0.52f, 0.56f, 0.30f), armorMat);
            CreateVisualPart("ArmL", PrimitiveType.Cube, new Vector3(-0.34f, 1.12f, 0.10f), new Vector3(0.15f, 0.48f, 0.18f), darkMat);
            CreateVisualPart("ArmR", PrimitiveType.Cube, new Vector3(0.34f, 1.12f, 0.16f), new Vector3(0.15f, 0.48f, 0.22f), darkMat);

            // Head pivot + Head hitbox (2x damage, cleanly above BodyHitbox)
            _headPivot = new GameObject("HeadPivot").transform;
            _headPivot.SetParent(_bodyRoot, false);
            _headPivot.localPosition = new Vector3(0f, 1.65f, 0f);

            GameObject headObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            headObj.name = "HeadHitbox";
            headObj.transform.SetParent(_headPivot, false);
            headObj.transform.localPosition = Vector3.zero;
            headObj.transform.localScale = new Vector3(0.40f, 0.42f, 0.40f);
            _headRenderer = headObj.GetComponent<Renderer>();
            _headRenderer.sharedMaterial = helmetMat;
            SphereCollider headCol = headObj.GetComponent<SphereCollider>();
            headCol.radius = 0.63f; // ~0.25m world radius, covers helmet cleanly from y=1.40..1.90
            Hitbox headHitbox = headObj.AddComponent<Hitbox>();
            headHitbox.Configure(PlayerId, true);
            _hitColliders.Add(headCol);
            _bodyRenderers.Add(_headRenderer);

            // Visor visual (no collider)
            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            visor.transform.SetParent(_headPivot, false);
            visor.transform.localPosition = new Vector3(0f, 0.02f, 0.165f);
            visor.transform.localScale = new Vector3(0.28f, 0.11f, 0.10f);
            visor.GetComponent<Renderer>().sharedMaterial = visorMat;
            Destroy(visor.GetComponent<Collider>());
            _bodyRenderers.Add(visor.GetComponent<Renderer>());

            _weaponAnchor = new GameObject("ThirdPersonWeapon").transform;
            _weaponAnchor.SetParent(_headPivot, false);
            _weaponAnchor.localPosition = new Vector3(0.28f, -0.28f, 0.32f);

            BuildOverheadUi();
        }

        private Renderer CreateVisualPart(string partName, PrimitiveType shape, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = partName;
            part.transform.SetParent(_bodyRoot, false);
            part.transform.localPosition = localPos;
            part.transform.localScale = scale;
            Renderer rend = part.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            Collider col = part.GetComponent<Collider>();
            if (col != null) Destroy(col);
            _bodyRenderers.Add(rend);
            return rend;
        }

        private void BuildOverheadUi()
        {
            _overheadRoot = new GameObject("OverheadUI").transform;
            _overheadRoot.SetParent(transform, false);
            _overheadRoot.localPosition = new Vector3(0f, 2.18f, 0f);

            var textGo = new GameObject("NameText");
            textGo.transform.SetParent(_overheadRoot, false);
            textGo.transform.localPosition = new Vector3(0f, 0.14f, 0f);
            _nameTag = textGo.AddComponent<TextMesh>();
            _nameTag.text = PlayerName;
            _nameTag.fontSize = 36;
            _nameTag.characterSize = 0.045f;
            _nameTag.anchor = TextAnchor.MiddleCenter;
            _nameTag.alignment = TextAlignment.Center;
            _nameTag.color = Team == 1 ? new Color(0.55f, 0.82f, 1f) : (Team == 2 ? new Color(1f, 0.58f, 0.55f) : Color.white);
            _bodyRenderers.Add(textGo.GetComponent<Renderer>());

            GameObject bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
            bg.name = "HpBg";
            bg.transform.SetParent(_overheadRoot, false);
            bg.transform.localScale = new Vector3(0.84f, 0.09f, 1f);
            bg.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("Overhead_Bg", new Color(0.08f, 0.08f, 0.1f, 0.9f));
            Destroy(bg.GetComponent<Collider>());
            _bodyRenderers.Add(bg.GetComponent<Renderer>());

            GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "HpFill";
            fill.transform.SetParent(_overheadRoot, false);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.005f);
            fill.transform.localScale = new Vector3(0.80f, 0.06f, 1f);
            fill.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("Overhead_Fill", new Color(0.2f, 0.92f, 0.35f, 1f));
            Destroy(fill.GetComponent<Collider>());
            _hpFillBar = fill.transform;
            _bodyRenderers.Add(fill.GetComponent<Renderer>());
        }

        public void SetLocalVisibility(bool isLocal)
        {
            IsLocal = isLocal;
            int layer = isLocal ? 2 : 0; // Layer 2 = Ignore Raycast
            foreach (Collider col in _hitColliders)
            {
                if (col != null) col.gameObject.layer = layer;
            }
            foreach (Renderer r in _bodyRenderers)
            {
                if (r != null) r.enabled = !isLocal && !IsDead;
            }
            if (_heldWeaponGo != null)
            {
                foreach (Renderer r in _heldWeaponGo.GetComponentsInChildren<Renderer>())
                    r.enabled = !isLocal && !IsDead;
            }
            if (_overheadRoot != null)
            {
                _overheadRoot.gameObject.SetActive(!isLocal && !IsDead);
            }
        }

        public void SetName(string newName)
        {
            PlayerName = newName;
            if (_nameTag != null) _nameTag.text = newName;
        }

        public void SetEquippedWeapon(WeaponId weapon)
        {
            if (_heldWeaponGo != null && CurrentWeapon == weapon) return;
            CurrentWeapon = weapon;

            if (_weaponAnchor != null)
            {
                for (int i = _weaponAnchor.childCount - 1; i >= 0; i--)
                {
                    GameObject child = _weaponAnchor.GetChild(i).gameObject;
                    child.SetActive(false);
                    Destroy(child);
                }
            }
            _heldWeaponGo = WeaponModelBuilder.BuildModel(weapon, false, out _muzzlePoint);
            _heldWeaponGo.transform.SetParent(_weaponAnchor, false);
            _heldWeaponGo.transform.localScale = Vector3.one * 0.95f;

            bool show = !IsLocal && !IsDead;
            foreach (Renderer r in _heldWeaponGo.GetComponentsInChildren<Renderer>())
                r.enabled = show;
        }

        public void SetHealth(byte hp)
        {
            Health = hp;
            if (_hpFillBar != null)
            {
                float ratio = Mathf.Clamp01(hp / 100f);
                _hpFillBar.localScale = new Vector3(0.80f * ratio, 0.06f, 1f);
                _hpFillBar.localPosition = new Vector3(-0.40f * (1f - ratio), 0f, -0.005f);
            }
        }

        public void SetDead(bool dead)
        {
            IsDead = dead;
            foreach (Collider col in _hitColliders)
            {
                if (col != null) col.enabled = !dead;
            }
            foreach (Renderer r in _bodyRenderers)
            {
                if (r != null) r.enabled = !IsLocal && !dead;
            }
            if (_heldWeaponGo != null)
            {
                foreach (Renderer r in _heldWeaponGo.GetComponentsInChildren<Renderer>())
                    r.enabled = !IsLocal && !dead;
            }
            if (_overheadRoot != null)
            {
                _overheadRoot.gameObject.SetActive(!IsLocal && !dead);
            }
        }

        public void SetPoseImmediate(Vector3 pos, float yaw, float pitch, bool crouching)
        {
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            IsCrouching = crouching;
            ApplyCrouchAndPitch(pitch, crouching);
            _targetPos = pos;
            _targetYaw = yaw;
            _targetPitch = pitch;
            _hasRemoteSnapshot = true;
        }

        public void ApplyRemoteSnapshot(PlayerNetState state)
        {
            if (!string.IsNullOrEmpty(state.Name) && state.Name != PlayerName)
                SetName(state.Name);
            if (state.Team != Team)
                SetTeam(state.Team);

            Kills = state.Kills;
            Deaths = state.Deaths;
            PingMs = state.PingMs;
            SetHealth(state.Health);
            SetEquippedWeapon(state.Weapon);

            if (state.IsDead != IsDead)
                SetDead(state.IsDead);

            IsCrouching = state.IsCrouching;
            if (!_hasRemoteSnapshot)
            {
                SetPoseImmediate(state.Position, state.Yaw, state.Pitch, state.IsCrouching);
            }
            else
            {
                _targetPos = state.Position;
                _targetYaw = state.Yaw;
                _targetPitch = state.Pitch;
            }
        }

        public void RecordPose(float time)
        {
            float pitch = _headPivot != null ? _headPivot.localEulerAngles.x : 0f;
            if (pitch > 180f) pitch -= 360f;
            _poseHistory.Add(new PoseSample
            {
                Time = time,
                Position = transform.position,
                Yaw = transform.eulerAngles.y,
                Pitch = pitch,
                Crouching = IsCrouching
            });
            if (_poseHistory.Count > 32)
                _poseHistory.RemoveAt(0);
        }

        public void RewindToTime(float targetTime)
        {
            _savedPos = transform.position;
            _savedYaw = transform.eulerAngles.y;
            float p = _headPivot != null ? _headPivot.localEulerAngles.x : 0f;
            if (p > 180f) p -= 360f;
            _savedPitch = p;
            _savedCrouch = IsCrouching;

            if (_poseHistory.Count == 0) return;

            PoseSample best = _poseHistory[0];
            for (int i = _poseHistory.Count - 1; i >= 0; i--)
            {
                if (_poseHistory[i].Time <= targetTime)
                {
                    best = _poseHistory[i];
                    break;
                }
            }

            transform.position = best.Position;
            transform.rotation = Quaternion.Euler(0f, best.Yaw, 0f);
            ApplyCrouchAndPitch(best.Pitch, best.Crouching);
        }

        public void RestorePose()
        {
            transform.position = _savedPos;
            transform.rotation = Quaternion.Euler(0f, _savedYaw, 0f);
            ApplyCrouchAndPitch(_savedPitch, _savedCrouch);
        }

        private void Update()
        {
            if (!IsLocal && !IsBot && _hasRemoteSnapshot)
            {
                float t = 1f - Mathf.Exp(-18f * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, _targetPos, t);
                float yaw = Mathf.LerpAngle(transform.eulerAngles.y, _targetYaw, t);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                ApplyCrouchAndPitch(_targetPitch, IsCrouching);
            }

            if (!IsLocal && !IsDead && _overheadRoot != null && Camera.main != null)
            {
                Vector3 toCam = _overheadRoot.position - Camera.main.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.001f)
                    _overheadRoot.rotation = Quaternion.LookRotation(toCam);
            }
        }

        private void ApplyCrouchAndPitch(float pitch, bool crouching)
        {
            if (_bodyRoot != null)
            {
                float yScale = crouching ? 0.72f : 1.0f;
                _bodyRoot.localScale = new Vector3(1f, yScale, 1f);
            }
            if (_headPivot != null)
            {
                _headPivot.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -80f, 80f), 0f, 0f);
            }
        }
    }
}
