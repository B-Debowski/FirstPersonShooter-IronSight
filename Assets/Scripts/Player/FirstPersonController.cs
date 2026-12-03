using System.Collections.Generic;
using IronSight.Core;
using IronSight.Map;
using IronSight.Networking;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Player
{
    /// <summary>
    /// Full first-person shooter controller: movement (sprint, crouch, jump with coyote/buffer),
    /// mouse look, genuine aligned ADS sights & sniper scope, 2-slot weapon loadout,
    /// reload, muzzle-origin tracers, impact sparks, and shot dispatch (Solo/Host/Client UDP).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public sealed class FirstPersonController : MonoBehaviour
    {
        public sealed class WeaponSlotState
        {
            public WeaponId Id;
            public int Mag;
            public int Reserve;
        }

        private const float BaseWalkSpeed = 6.4f;
        private const float SprintMultiplier = 1.44f;
        private const float CrouchMultiplier = 0.58f;
        private const float ProneMultiplier = 0.36f;
        private const float JumpSpeed = 7.6f;
        private const float Gravity = -21f;
        private const float StandHeight = 1.80f;
        private const float CrouchHeight = 1.24f;
        private const float ProneHeight = 0.70f;
        private const float StandEyeY = 1.58f;
        private const float CrouchEyeY = 1.04f;
        private const float ProneEyeY = 0.42f;

        private CharacterController _cc;
        private Camera _cam;
        private Transform _cameraPivot;
        private Transform _viewmodelRoot;
        private GameObject _viewmodelGun;
        private WeaponId? _builtViewmodelWeapon;
        private Transform _viewmodelMuzzle;
        private Transform _viewmodelSight;
        private Transform _viewmodelMag;
        private Vector3 _viewmodelMagBasePos;
        private GameObject _muzzleFlashSphere;
        private float _muzzleFlashTimer;

        private PlayerAvatar _avatar;
        private float _yaw;
        private float _pitch;
        private float _recoilPitch;
        private float _recoilYaw;
        private float _damageRoll;
        private Vector3 _velocity;
        private float _nextFireTime;
        private float _reloadEndTime;
        private bool _isReloading;
        private bool _isCrouching;
        private bool _isProne;
        private bool _isSprinting;
        private bool _isAds;
        private bool _isThirdPerson;
        private float _lastGroundedTime = -10f;
        private float _jumpBufferedUntil = -10f;
        private float _footstepAccum;
        private float _bobPhase;
        private float _gunKickZ;
        private float _gunKickRot;
        private float _meleeSlashTimer;
        private float _netSendTimer;

        private readonly WeaponSlotState[] _slots = new WeaponSlotState[2];
        private int _activeSlot = 1; // Slot 0 = Primary (picked up), Slot 1 = Sidearm Pistol

        public bool ControlsLocked { get; set; }
        public float CurrentSpreadFactor { get; private set; }
        public bool IsAds => _isAds;
        public bool IsCrouching => _isCrouching;
        public bool IsProne => _isProne;
        public bool IsSprinting => _isSprinting;
        public bool IsThirdPerson => _isThirdPerson;
        public bool IsSniperScoped => _isAds && CurrentSpec.HasSniperScope && !IsReloading;
        public bool IsReloading => _isReloading;
        public float ReloadProgress => _isReloading
            ? 1f - Mathf.Clamp01((_reloadEndTime - Time.time) / Mathf.Max(0.1f, CurrentSpec.ReloadDuration))
            : 0f;
        public WeaponSlotState ActiveSlotState => _slots[_activeSlot];
        public WeaponSlotState PrimarySlotState => _slots[0];
        public WeaponSlotState SecondarySlotState => _slots[1];
        public WeaponSpec CurrentSpec => WeaponDatabase.Get(ActiveSlotState != null ? ActiveSlotState.Id : WeaponId.Pistol);
        public Camera PlayerCamera => _cam;

        public Vector3 ViewmodelMuzzleWorldPos =>
            _viewmodelMuzzle != null
                ? _viewmodelMuzzle.position
                : (_cam != null ? _cam.transform.position + _cam.transform.forward * 0.55f : transform.position);

        public void Initialize(PlayerAvatar avatar, Camera cam)
        {
            _avatar = avatar;
            _cam = cam;
            _cc = GetComponent<CharacterController>();
            _cc.radius = 0.34f;
            _cc.height = StandHeight;
            _cc.center = new Vector3(0f, StandHeight * 0.5f, 0f);
            _cc.stepOffset = 0.45f;
            _cc.slopeLimit = 52f;

            _cameraPivot = new GameObject("CameraPivot").transform;
            _cameraPivot.SetParent(transform, false);
            _cameraPivot.localPosition = new Vector3(0f, StandEyeY, 0f);

            _cam.transform.SetParent(_cameraPivot, false);
            _cam.transform.localPosition = Vector3.zero;
            _cam.transform.localRotation = Quaternion.identity;
            _cam.nearClipPlane = 0.04f;
            _cam.fieldOfView = GameSettings.FieldOfView;

            // Clean up any leftover ViewmodelRoot from previous matches so weapons NEVER stack
            for (int i = _cam.transform.childCount - 1; i >= 0; i--)
            {
                Transform child = _cam.transform.GetChild(i);
                if (child.name == "ViewmodelRoot")
                {
                    child.gameObject.SetActive(false);
                    Destroy(child.gameObject);
                }
            }

            _viewmodelRoot = new GameObject("ViewmodelRoot").transform;
            _viewmodelRoot.SetParent(_cam.transform, false);
            _viewmodelRoot.localPosition = new Vector3(0.24f, -0.22f, 0.44f);

            ResetLoadout();
        }

        private void OnDestroy()
        {
            if (_viewmodelRoot != null)
            {
                _viewmodelRoot.gameObject.SetActive(false);
                Destroy(_viewmodelRoot.gameObject);
            }
        }

        public void ResetLoadout()
        {
            _slots[0] = null;
            WeaponSpec pistol = WeaponDatabase.Get(WeaponId.Pistol);
            _slots[1] = new WeaponSlotState
            {
                Id = WeaponId.Pistol,
                Mag = pistol.MagazineSize,
                Reserve = pistol.StartReserveAmmo
            };
            _activeSlot = 1;
            _isReloading = false;
            _isAds = false;
            _isCrouching = false;
            _isProne = false;
            _isSprinting = false;
            _recoilPitch = 0f;
            _recoilYaw = 0f;
            _damageRoll = 0f;
            _velocity = Vector3.zero;
            RebuildViewmodel();
        }

        public void TeleportTo(Vector3 pos, float yaw)
        {
            if (_cc != null) _cc.enabled = false;
            transform.position = pos;
            _yaw = yaw;
            _pitch = 0f;
            _velocity = Vector3.zero;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            if (_cc != null) _cc.enabled = true;
            if (_avatar != null) _avatar.SetPoseImmediate(pos, yaw, 0f, false, false);
        }

        public void TriggerDamageCameraPunch()
        {
            _recoilPitch = Mathf.Min(_recoilPitch + 1.4f, 10f);
            _damageRoll = (Random.value > 0.5f ? 1f : -1f) * 3.8f;
        }

        public bool GrantPickedUpWeapon(WeaponId weapon)
        {
            WeaponSpec spec = WeaponDatabase.Get(weapon);
            if (weapon == WeaponId.Pistol)
            {
                _slots[1].Mag = spec.MagazineSize;
                _slots[1].Reserve = spec.StartReserveAmmo;
                SwitchToSlot(1, true);
                return true;
            }

            if (_slots[0] != null && _slots[0].Id == weapon)
            {
                _slots[0].Mag = spec.MagazineSize;
                _slots[0].Reserve = spec.StartReserveAmmo;
                _isReloading = false;
                SwitchToSlot(0, true);
                return true;
            }

            _slots[0] = new WeaponSlotState
            {
                Id = weapon,
                Mag = spec.MagazineSize,
                Reserve = spec.StartReserveAmmo
            };
            _isReloading = false;
            SwitchToSlot(0, true);
            return true;
        }

        public bool HasPrimaryWeapon => _slots[0] != null;

        public bool HasWeaponEquippedOrSlotted(WeaponId weapon)
        {
            if (weapon == WeaponId.Pistol) return false;
            return _slots[0] != null && _slots[0].Id == weapon;
        }

        public byte GetReplacedPrimaryWeaponByte(WeaponId incomingWeapon)
        {
            if (incomingWeapon != WeaponId.Pistol && _slots[0] != null && _slots[0].Id != incomingWeapon)
                return (byte)_slots[0].Id;
            return 255;
        }

        public void ForceEquipGunGameWeapon(WeaponId weapon)
        {
            WeaponSpec spec = WeaponDatabase.Get(weapon);
            _slots[0] = new WeaponSlotState
            {
                Id = weapon,
                Mag = spec.MagazineSize,
                Reserve = spec.StartReserveAmmo
            };
            _slots[1] = null;
            _activeSlot = 0;
            _isReloading = false;
            _isAds = false;
            RebuildViewmodel();
            _gunKickZ = -0.05f;
        }

        private void Update()
        {
            if (_cam == null || _avatar == null) return;

            bool alive = !_avatar.IsDead;
            bool canControl = alive && !ControlsLocked;

            if (canControl)
            {
                if (Input.GetKeyDown(KeyCode.F5))
                    _isThirdPerson = !_isThirdPerson;

                HandleLook();
                HandleMovement();
                HandleWeaponActions();
            }
            else
            {
                _isAds = false;
                _isSprinting = false;
                if (_cc.enabled)
                {
                    if (!_cc.isGrounded) _velocity.y += Gravity * Time.deltaTime;
                    else _velocity.y = -2f;
                    _cc.Move(new Vector3(0f, _velocity.y, 0f) * Time.deltaTime);
                }
            }

            UpdateCameraAndViewmodel(canControl);
            SyncLocalAvatarAndNetwork();
        }

        private void HandleLook()
        {
            float sens = GameSettings.MouseSensitivity;
            if (IsSniperScoped) sens *= 0.32f;
            else if (_isAds) sens *= 0.62f;

            float mx = Input.GetAxisRaw("Mouse X") * sens * 2.0f;
            float my = Input.GetAxisRaw("Mouse Y") * sens * 2.0f;
            if (GameSettings.InvertY) my = -my;

            _yaw += mx;
            _pitch = Mathf.Clamp(_pitch - my, -86f, 86f);

            _recoilPitch = Mathf.MoveTowards(_recoilPitch, 0f, 14f * Time.deltaTime);
            _recoilYaw = Mathf.MoveTowards(_recoilYaw, 0f, 10f * Time.deltaTime);
            _damageRoll = Mathf.MoveTowards(_damageRoll, 0f, 18f * Time.deltaTime);

            transform.rotation = Quaternion.Euler(0f, _yaw + _recoilYaw, 0f);
            float effectivePitch = Mathf.Clamp(_pitch - _recoilPitch, -88f, 88f);
            _cameraPivot.localRotation = Quaternion.Euler(effectivePitch, 0f, _damageRoll);
        }

        private void HandleMovement()
        {
            bool grounded = _cc.isGrounded;
            if (grounded)
            {
                _lastGroundedTime = Time.time;
                if (_velocity.y < 0f) _velocity.y = -2.5f;
            }

            if (Input.GetKeyDown(KeyCode.Z))
            {
                _isProne = !_isProne;
                if (_isProne)
                {
                    _isCrouching = false;
                    _isSprinting = false;
                }
            }

            bool crouchHold = Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl);
            if (crouchHold)
            {
                _isCrouching = true;
                _isProne = false;
            }
            else
            {
                _isCrouching = false;
            }

            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            Vector3 wishDir = (transform.right * h + transform.forward * v);
            if (wishDir.sqrMagnitude > 1f) wishDir.Normalize();

            bool hasMoveInput = wishDir.sqrMagnitude > 0.01f;
            bool wantsSprint = Input.GetKey(KeyCode.LeftShift) && !_isCrouching && !_isProne && !_isAds && hasMoveInput && v >= -0.05f;
            _isSprinting = wantsSprint && grounded;

            float speed = BaseWalkSpeed * CurrentSpec.MoveSpeedMultiplier;
            if (_isProne) speed *= ProneMultiplier;
            else if (_isCrouching) speed *= CrouchMultiplier;
            else if (wantsSprint) speed *= SprintMultiplier;
            else if (_isAds) speed *= 0.72f;

            Vector3 horizVel = wishDir * speed;
            _velocity.x = Mathf.Lerp(_velocity.x, horizVel.x, grounded ? 16f * Time.deltaTime : 6f * Time.deltaTime);
            _velocity.z = Mathf.Lerp(_velocity.z, horizVel.z, grounded ? 16f * Time.deltaTime : 6f * Time.deltaTime);

            if (Input.GetKeyDown(KeyCode.Space) || Input.GetButtonDown("Jump"))
            {
                if (_isProne)
                {
                    _isProne = false;
                }
                else
                {
                    _jumpBufferedUntil = Time.time + 0.12f;
                }
            }

            // Coyote time + jump buffer for super-responsive jumping
            if (Time.time <= _jumpBufferedUntil && Time.time - _lastGroundedTime <= 0.12f)
            {
                _velocity.y = JumpSpeed;
                _isCrouching = false;
                _isProne = false;
                _jumpBufferedUntil = -10f;
                _lastGroundedTime = -10f;
            }

            _velocity.y += Gravity * Time.deltaTime;
            _cc.Move(_velocity * Time.deltaTime);

            float targetH = _isProne ? ProneHeight : (_isCrouching ? CrouchHeight : StandHeight);
            _cc.height = Mathf.Lerp(_cc.height, targetH, 14f * Time.deltaTime);
            _cc.center = new Vector3(0f, _cc.height * 0.5f, 0f);
            float targetEye = _isProne ? ProneEyeY : (_isCrouching ? CrouchEyeY : StandEyeY);
            Vector3 pivotPos = _cameraPivot.localPosition;
            pivotPos.y = Mathf.Lerp(pivotPos.y, targetEye, 14f * Time.deltaTime);
            _cameraPivot.localPosition = pivotPos;

            float flatSpeed = new Vector2(_velocity.x, _velocity.z).magnitude;
            CurrentSpreadFactor = Mathf.Clamp01(flatSpeed / 8.5f);
            if (grounded && flatSpeed > 1.4f)
            {
                float stepRate = wantsSprint ? 2.95f : (_isProne ? 1.15f : (_isCrouching ? 1.55f : 2.15f));
                _footstepAccum += Time.deltaTime * stepRate;
                if (_footstepAccum >= 1f)
                {
                    _footstepAccum = 0f;
                    ProceduralAudio.Instance?.PlayFootstep(transform.position, true);
                }
            }
        }

        private void HandleWeaponActions()
        {
            bool isGunGame = GameManager.Instance != null && GameManager.Instance.Mode == MatchMode.GunGame;
            if (!isGunGame)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1) && _slots[0] != null) SwitchToSlot(0);
                if (Input.GetKeyDown(KeyCode.Alpha2)) SwitchToSlot(1);

                float scroll = Input.GetAxisRaw("Mouse ScrollWheel");
                if (Mathf.Abs(scroll) > 0.01f && _slots[0] != null)
                {
                    SwitchToSlot(_activeSlot == 0 ? 1 : 0);
                }
            }

            if (_isReloading && Time.time >= _reloadEndTime)
            {
                CompleteReload();
            }

            if (Input.GetKeyDown(KeyCode.R) && !_isReloading && !CurrentSpec.IsMelee)
            {
                TryStartReload();
            }

            _isAds = Input.GetMouseButton(1) && !_isReloading && !CurrentSpec.IsMelee;

            WeaponSpec spec = CurrentSpec;
            bool trigger = spec.IsAutomatic ? Input.GetMouseButton(0) : Input.GetMouseButtonDown(0);
            if (trigger && Time.time >= _nextFireTime && !_isReloading)
            {
                FireActiveWeapon();
            }
        }

        private void SwitchToSlot(int slotIndex, bool forceRebuild = false)
        {
            if (slotIndex < 0 || slotIndex > 1 || _slots[slotIndex] == null) return;
            WeaponId targetId = _slots[slotIndex].Id;
            if (!forceRebuild && _activeSlot == slotIndex && _viewmodelGun != null && _builtViewmodelWeapon == targetId)
                return;
            _activeSlot = slotIndex;
            _isReloading = false;
            _isAds = false;
            RebuildViewmodel();
        }

        private void TryStartReload()
        {
            WeaponSlotState slot = ActiveSlotState;
            WeaponSpec spec = CurrentSpec;
            if (slot == null || slot.Mag >= spec.MagazineSize || slot.Reserve <= 0) return;

            _isReloading = true;
            _isAds = false;
            _reloadEndTime = Time.time + spec.ReloadDuration;
            ProceduralAudio.Instance?.PlayReload();
        }

        private void CompleteReload()
        {
            _isReloading = false;
            WeaponSlotState slot = ActiveSlotState;
            WeaponSpec spec = CurrentSpec;
            if (slot == null) return;

            int needed = spec.MagazineSize - slot.Mag;
            int transfer = Mathf.Min(needed, slot.Reserve);
            slot.Mag += transfer;
            slot.Reserve -= transfer;
        }

        private void FireActiveWeapon()
        {
            WeaponSlotState slot = ActiveSlotState;
            WeaponSpec spec = CurrentSpec;
            if (slot == null) return;

            if (!spec.IsMelee && slot.Mag <= 0)
            {
                _nextFireTime = Time.time + 0.25f;
                ProceduralAudio.Instance?.PlayEmpty();
                TryStartReload();
                return;
            }

            if (!spec.IsMelee) slot.Mag--;
            _nextFireTime = Time.time + spec.FireInterval;

            ProceduralAudio.Instance?.PlayWeaponFire(spec.Id, transform.position, true);

            if (spec.IsMelee)
            {
                _meleeSlashTimer = 0.28f;
                _gunKickZ = 0.16f;
            }
            else
            {
                _recoilPitch = Mathf.Min(_recoilPitch + spec.RecoilPitch * (_isAds ? 0.8f : 1f), 10f);
                _recoilYaw += Random.Range(-spec.RecoilYaw, spec.RecoilYaw);
                _gunKickZ = -0.068f;
                _gunKickRot = _isAds ? -4.5f : -8f;
                _muzzleFlashTimer = 0.045f;
                if (_muzzleFlashSphere != null) _muzzleFlashSphere.SetActive(true);
            }

            float spread = spec.BaseSpread * (_isAds ? spec.AdsSpreadMultiplier : 1f);
            if (_isProne) spread *= 0.72f;
            spread += CurrentSpreadFactor * (_isAds ? 0.0025f : 0.012f);

            Vector3 origin = (_isThirdPerson && !IsSniperScoped) ? _cameraPivot.position : _cam.transform.position;
            Vector3 forward = _cam.transform.forward;
            Vector3 shotDir = spec.PelletsPerShot == 1 ? ApplySpread(forward, spread) : forward;

            if (UdpNetworkManager.Instance != null && UdpNetworkManager.Instance.Role == NetworkRole.Client)
            {
                UdpNetworkManager.Instance.SendClientFire(spec.Id, origin, shotDir, _isAds);
                if (spec.IsProjectile)
                {
                    Vector3 muzzleStart = _isThirdPerson ? _avatar.MuzzleWorldPos : ViewmodelMuzzleWorldPos;
                    RocketProjectile.Spawn(_avatar.PlayerId, muzzleStart, shotDir, false, null);
                }
                else if (!spec.IsMelee)
                {
                    SpawnPredictiveTracers(spec, origin, shotDir);
                }
            }
            else if (GameManager.Instance != null)
            {
                GameManager.Instance.ServerProcessShot(_avatar.PlayerId, spec.Id, origin, shotDir, _isAds, 0.0);
            }

            if (!spec.IsMelee && slot.Mag == 0 && slot.Reserve > 0)
            {
                TryStartReload();
            }
        }

        private void SpawnPredictiveTracers(WeaponSpec spec, Vector3 origin, Vector3 baseDir)
        {
            Vector3 muzzleStart = _isThirdPerson ? _avatar.MuzzleWorldPos : ViewmodelMuzzleWorldPos;
            int count = spec.PelletsPerShot;
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = count == 1 ? baseDir : ApplySpread(baseDir, spec.BaseSpread * (_isAds ? spec.AdsSpreadMultiplier : 1f));
                Vector3 end = origin + dir * spec.MaxRange;
                RaycastHit[] hits = Physics.RaycastAll(origin, dir, spec.MaxRange, ~0, QueryTriggerInteraction.Ignore);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
                foreach (RaycastHit hit in hits)
                {
                    Hitbox hb = hit.collider.GetComponent<Hitbox>();
                    if (hb != null)
                    {
                        if (hb.OwnerPlayerId == _avatar.PlayerId) continue;
                        end = hit.point;
                        SpawnImpactSparks(hit.point, hit.normal, hb.IsHeadshot, true);
                        break;
                    }
                    if (hit.collider is CharacterController || hit.collider.GetComponentInParent<PlayerAvatar>() != null)
                        continue;

                    DestructibleProp dp = hit.collider.GetComponentInParent<DestructibleProp>();
                    if (dp != null)
                    {
                        dp.Shatter(false);
                        continue;
                    }

                    end = hit.point;
                    SpawnImpactSparks(hit.point, hit.normal, false, false);
                    break;
                }
                SpawnTracer(muzzleStart, end, spec.AccentColor);
            }
        }

        private void UpdateCameraAndViewmodel(bool canControl)
        {
            if (_builtViewmodelWeapon != CurrentSpec.Id)
            {
                RebuildViewmodel();
            }

            WeaponSpec spec = CurrentSpec;
            float baseFov = GameSettings.FieldOfView + (_isSprinting ? 4.5f : 0f);
            float targetFov = _isAds ? spec.AdsFov : baseFov;
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFov, 15f * Time.deltaTime);

            bool activeThirdPerson = _isThirdPerson && !IsSniperScoped && !_avatar.IsDead;
            _avatar.SetThirdPersonSelfView(activeThirdPerson);
            if (_viewmodelRoot != null && _viewmodelRoot.gameObject.activeSelf == activeThirdPerson)
                _viewmodelRoot.gameObject.SetActive(!activeThirdPerson);

            if (activeThirdPerson)
            {
                Vector3 desiredOffset = new Vector3(0.46f, 0.25f, -2.55f);
                Vector3 worldGoal = _cameraPivot.TransformPoint(desiredOffset);
                Vector3 toGoal = worldGoal - _cameraPivot.position;
                float dist = toGoal.magnitude;
                if (dist > 0.05f && Physics.SphereCast(_cameraPivot.position, 0.16f, toGoal / dist, out RaycastHit camHit, dist, 1, QueryTriggerInteraction.Ignore))
                {
                    if (camHit.collider.GetComponentInParent<PlayerAvatar>() == null)
                        worldGoal = _cameraPivot.position + (toGoal / dist) * Mathf.Max(0.4f, camHit.distance - 0.12f);
                }
                _cam.transform.position = Vector3.Lerp(_cam.transform.position, worldGoal, 20f * Time.deltaTime);
                _cam.transform.localRotation = Quaternion.identity;
            }
            else
            {
                _cam.transform.localPosition = Vector3.Lerp(_cam.transform.localPosition, Vector3.zero, 24f * Time.deltaTime);
                _cam.transform.localRotation = Quaternion.identity;
            }

            if (_muzzleFlashTimer > 0f)
            {
                _muzzleFlashTimer -= Time.deltaTime;
                if (_muzzleFlashTimer <= 0f && _muzzleFlashSphere != null)
                    _muzzleFlashSphere.SetActive(false);
            }

            if (_viewmodelRoot != null)
            {
                bool hideForScope = IsSniperScoped;
                if (_viewmodelGun != null && _viewmodelGun.activeSelf == hideForScope)
                    _viewmodelGun.SetActive(!hideForScope);

                float flatSpeed = canControl ? new Vector2(_velocity.x, _velocity.z).magnitude : 0f;
                if (flatSpeed > 0.4f && _cc.isGrounded)
                    _bobPhase += Time.deltaTime * (flatSpeed * (_isSprinting ? 1.7f : 1.35f));

                float bobScale = _isAds ? 0.12f : 1.0f;
                float bobX = Mathf.Cos(_bobPhase) * 0.008f * CurrentSpreadFactor * bobScale;
                float bobY = Mathf.Abs(Mathf.Sin(_bobPhase)) * -0.010f * CurrentSpreadFactor * bobScale;

                Vector3 hipOffset = spec.IsMelee
                    ? new Vector3(0.28f, -0.26f, 0.42f)
                    : new Vector3(0.24f, -0.22f, 0.44f);
                if (_isSprinting) hipOffset += new Vector3(-0.04f, -0.03f, -0.03f);

                float slashPitch = 0f;
                float slashYaw = 0f;
                float slashRoll = 0f;
                if (_meleeSlashTimer > 0f)
                {
                    _meleeSlashTimer = Mathf.Max(0f, _meleeSlashTimer - Time.deltaTime);
                    float s = 1f - (_meleeSlashTimer / 0.28f);
                    float swing = Mathf.Sin(s * Mathf.PI);
                    hipOffset += new Vector3(-0.32f * swing, -0.06f * swing, 0.14f * swing);
                    slashPitch = 42f * swing;
                    slashYaw = -55f * swing;
                    slashRoll = 62f * swing;
                }

                // Calibrate SightPoint to lie directly on the camera center ray (0, 0, eyeDist)
                Vector3 adsOffset = new Vector3(0.0f, -0.155f, 0.36f);
                if (_viewmodelSight != null && !spec.IsMelee)
                {
                    Vector3 s = _viewmodelSight.localPosition;
                    float eyeDist = (spec.Id == WeaponId.Pistol || spec.Id == WeaponId.HeavyPistol) ? 0.40f : 0.24f;
                    adsOffset = new Vector3(-s.x, -s.y, eyeDist - s.z);
                }

                Vector3 targetPos = (_isAds ? adsOffset : hipOffset) + new Vector3(bobX, bobY, _gunKickZ);
                float reloadPitch = 0f;
                float reloadYaw = 0f;
                float reloadRoll = 0f;

                if (_isReloading)
                {
                    float p = ReloadProgress;
                    // Smooth tactical reload animation:
                    // 0..0.25: tilt weapon left & drop magazine
                    // 0.25..0.72: insert fresh magazine upward
                    // 0.72..1.00: rack bolt & snap back to ready pose
                    float tiltBlend = Mathf.Sin(Mathf.Clamp01(p / 0.85f) * Mathf.PI);
                    float boltKick = (p >= 0.74f && p <= 0.90f)
                        ? Mathf.Sin(((p - 0.74f) / 0.16f) * Mathf.PI)
                        : 0f;

                    targetPos += new Vector3(-0.04f * tiltBlend, -0.09f * tiltBlend - 0.02f * boltKick, -0.05f * boltKick);
                    reloadPitch = 16f * tiltBlend - 8f * boltKick;
                    reloadYaw = -22f * tiltBlend;
                    reloadRoll = 28f * tiltBlend;

                    if (_viewmodelMag != null)
                    {
                        float dropAmount = 0f;
                        if (p < 0.30f) dropAmount = Mathf.SmoothStep(0f, 1f, p / 0.30f);
                        else if (p < 0.50f) dropAmount = 1f;
                        else if (p < 0.74f) dropAmount = 1f - Mathf.SmoothStep(0f, 1f, (p - 0.50f) / 0.24f);

                        _viewmodelMag.gameObject.SetActive(p < 0.30f || p > 0.44f);
                        _viewmodelMag.localPosition = _viewmodelMagBasePos + new Vector3(0f, -0.22f * dropAmount, -0.04f * dropAmount);
                    }
                }
                else if (_viewmodelMag != null)
                {
                    if (!_viewmodelMag.gameObject.activeSelf) _viewmodelMag.gameObject.SetActive(true);
                    _viewmodelMag.localPosition = Vector3.Lerp(_viewmodelMag.localPosition, _viewmodelMagBasePos, 24f * Time.deltaTime);
                }

                _viewmodelRoot.localPosition = Vector3.Lerp(_viewmodelRoot.localPosition, targetPos, 20f * Time.deltaTime);

                float sprintYaw = _isSprinting ? -14f : 0f;
                Quaternion targetRot = Quaternion.Euler(
                    _gunKickRot + reloadPitch + slashPitch,
                    sprintYaw + reloadYaw + slashYaw,
                    reloadRoll + slashRoll);
                _viewmodelRoot.localRotation = Quaternion.Slerp(_viewmodelRoot.localRotation, targetRot, 20f * Time.deltaTime);

                _gunKickZ = Mathf.MoveTowards(_gunKickZ, 0f, 0.45f * Time.deltaTime);
                _gunKickRot = Mathf.MoveTowards(_gunKickRot, 0f, 55f * Time.deltaTime);
            }
        }

        private void SyncLocalAvatarAndNetwork()
        {
            byte cSkin = EconomyManager.GetEquippedCharSkinIndex();
            byte cHat = EconomyManager.GetEquippedHatIndex();
            byte cGlass = EconomyManager.GetEquippedGlassesIndex();
            _avatar.SetCosmetics(cSkin, cHat, cGlass);
            _avatar.SetPoseImmediate(transform.position, _yaw, _pitch, _isCrouching, _isProne);
            _avatar.SetEquippedWeapon(CurrentSpec.Id);

            if (UdpNetworkManager.Instance != null && UdpNetworkManager.Instance.Role == NetworkRole.Client)
            {
                _netSendTimer += Time.deltaTime;
                if (_netSendTimer >= 1f / 30f)
                {
                    _netSendTimer = 0f;
                    UdpNetworkManager.Instance.SendClientState(
                        transform.position,
                        _yaw,
                        _pitch,
                        CurrentSpec.Id,
                        _isCrouching,
                        _isProne,
                        cSkin,
                        cHat,
                        cGlass);
                }
            }
        }

        public void RebuildViewmodel()
        {
            if (_viewmodelRoot == null) return;
            for (int i = _viewmodelRoot.childCount - 1; i >= 0; i--)
            {
                GameObject old = _viewmodelRoot.GetChild(i).gameObject;
                old.transform.SetParent(null, false);
                old.SetActive(false);
                Destroy(old);
            }
            _viewmodelGun = null;

            WeaponId id = CurrentSpec.Id;
            _builtViewmodelWeapon = id;
            _viewmodelGun = WeaponModelBuilder.BuildModel(id, false, out _viewmodelMuzzle, out _viewmodelSight, out _viewmodelMag);
            _viewmodelGun.transform.SetParent(_viewmodelRoot, false);
            EconomyManager.ApplyEquippedSkinToModel(_viewmodelGun, id);
            _viewmodelMagBasePos = _viewmodelMag != null ? _viewmodelMag.localPosition : Vector3.zero;

            foreach (Renderer r in _viewmodelGun.GetComponentsInChildren<Renderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            _muzzleFlashSphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _muzzleFlashSphere.name = "MuzzleFlash";
            _muzzleFlashSphere.transform.SetParent(_viewmodelMuzzle, false);
            _muzzleFlashSphere.transform.localScale = Vector3.one * 0.14f;
            _muzzleFlashSphere.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("VFX_MuzzleFlash", new Color(1f, 0.85f, 0.35f));
            Destroy(_muzzleFlashSphere.GetComponent<Collider>());
            _muzzleFlashSphere.SetActive(false);
        }

        public static Vector3 ApplySpread(Vector3 dir, float spread)
        {
            if (spread <= 0.0001f) return dir.normalized;
            Vector2 rnd = Random.insideUnitCircle * spread;
            Quaternion q = Quaternion.LookRotation(dir);
            return (q * new Vector3(rnd.x, rnd.y, 1f)).normalized;
        }

        public void ApplyExplosionShake(float strength)
        {
            float s = Mathf.Clamp01(strength);
            _recoilPitch = Mathf.Min(_recoilPitch + s * 4.5f, 12f);
            _recoilYaw += Random.Range(-1.8f, 1.8f) * s;
            _damageRoll += (Random.value > 0.5f ? 1f : -1f) * s * 6.5f;
        }

        public static void SpawnTracer(Vector3 start, Vector3 end, Color color)
        {
            var go = new GameObject("BulletTracer");
            var lr = go.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.SetPosition(0, start);
            lr.SetPosition(1, end);
            lr.startWidth = 0.022f;
            lr.endWidth = 0.010f;
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = MaterialLibrary.GetUnlit("VFX_Tracer_" + ColorUtility.ToHtmlStringRGB(color), color);
            go.AddComponent<AutoFadeTracer>();
        }

        public static void SpawnImpactSparks(Vector3 pos, Vector3 normal, bool isHeadshot, bool isPlayerHit)
        {
            Color sparkColor = isHeadshot
                ? new Color(1f, 0.82f, 0.15f)
                : (isPlayerHit ? new Color(1f, 0.28f, 0.20f) : new Color(0.95f, 0.78f, 0.45f));

            int count = isHeadshot ? 8 : (isPlayerHit ? 6 : 4);
            Material mat = MaterialLibrary.GetUnlit("VFX_Spark_" + ColorUtility.ToHtmlStringRGB(sparkColor), sparkColor);

            for (int i = 0; i < count; i++)
            {
                GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
                p.name = "ImpactSpark";
                Destroy(p.GetComponent<Collider>());
                p.transform.position = pos + normal * 0.03f;
                p.transform.localScale = Vector3.one * (isHeadshot ? 0.075f : 0.05f);
                p.GetComponent<Renderer>().sharedMaterial = mat;

                var spark = p.AddComponent<AutoSparkParticle>();
                Vector3 rnd = Random.insideUnitSphere;
                spark.Velocity = (normal * 2.2f + rnd * 2.4f) * (isHeadshot ? 1.35f : 1f);
            }
        }

        private sealed class AutoFadeTracer : MonoBehaviour
        {
            private float _life = 0.085f;
            private LineRenderer _lr;

            private void Awake() => _lr = GetComponent<LineRenderer>();

            private void Update()
            {
                _life -= Time.deltaTime;
                if (_life <= 0f)
                {
                    Destroy(gameObject);
                    return;
                }
                if (_lr != null)
                {
                    float w = 0.022f * (_life / 0.085f);
                    _lr.startWidth = w;
                    _lr.endWidth = w * 0.4f;
                }
            }
        }

        private sealed class AutoSparkParticle : MonoBehaviour
        {
            public Vector3 Velocity;
            private float _life = 0.24f;

            private void Update()
            {
                _life -= Time.deltaTime;
                if (_life <= 0f)
                {
                    Destroy(gameObject);
                    return;
                }
                Velocity.y -= 9.8f * Time.deltaTime;
                transform.position += Velocity * Time.deltaTime;
                transform.localScale *= 0.94f;
            }
        }
    }
}
