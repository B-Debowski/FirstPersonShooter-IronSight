using System.Collections.Generic;
using IronSight.Core;
using IronSight.Networking;
using IronSight.Player;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Map
{
    /// <summary>
    /// Map weapon spawn pad. Spawns a floating, rotating 3D gun model at a distinct
    /// arena location, handles pickup (walk-over or [E]), and respawns on a cooldown.
    /// </summary>
    public sealed class WeaponSpawner : MonoBehaviour
    {
        public static readonly List<WeaponSpawner> AllSpawners = new List<WeaponSpawner>();

        public byte SpawnerId { get; private set; }
        public WeaponId Weapon { get; private set; }
        public bool IsAvailable { get; private set; } = true;
        public float RespawnRemaining { get; private set; }

        private const float RespawnDuration = 11f;
        private const float PickupRadius = 1.9f;

        private Transform _spinRoot;
        private GameObject _gunModel;
        private Renderer _padRingRenderer;
        private TextMesh _labelText;
        private Material _availMat;
        private Material _cooldownMat;
        private float _requestCooldown;

        public void Initialize(byte spawnerId, WeaponId weapon)
        {
            SpawnerId = spawnerId;
            Weapon = weapon;
            IsAvailable = true;
            RespawnRemaining = 0f;

            if (!AllSpawners.Contains(this))
                AllSpawners.Add(this);

            BuildPadVisual();
        }

        private void OnDestroy()
        {
            AllSpawners.Remove(this);
        }

        private void BuildPadVisual()
        {
            WeaponSpec spec = WeaponDatabase.Get(Weapon);

            _availMat = MaterialLibrary.GetSolid($"PadAvail_{Weapon}", spec.AccentColor, 0.3f, 0.6f, spec.AccentColor * 0.9f);
            _cooldownMat = MaterialLibrary.GetSolid("PadCooldown", new Color(0.22f, 0.24f, 0.27f), 0.2f, 0.3f);

            GameObject basePlate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            basePlate.name = "PadBase";
            basePlate.transform.SetParent(transform, false);
            basePlate.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            basePlate.transform.localScale = new Vector3(1.45f, 0.05f, 1.45f);
            basePlate.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetSolid("PadBaseDark", new Color(0.12f, 0.13f, 0.16f), 0.5f, 0.4f);
            RemoveColliderSafe(basePlate);

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "PadGlowRing";
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            ring.transform.localScale = new Vector3(1.22f, 0.03f, 1.22f);
            _padRingRenderer = ring.GetComponent<Renderer>();
            _padRingRenderer.sharedMaterial = _availMat;
            RemoveColliderSafe(ring);

            _spinRoot = new GameObject("SpinRoot").transform;
            _spinRoot.SetParent(transform, false);
            _spinRoot.localPosition = new Vector3(0f, 0.92f, 0f);

            _gunModel = WeaponModelBuilder.BuildModel(Weapon, false, out _);
            _gunModel.transform.SetParent(_spinRoot, false);
            _gunModel.transform.localScale = Vector3.one * 1.45f;

            var labelGo = new GameObject("WeaponLabel");
            labelGo.transform.SetParent(transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            _labelText = labelGo.AddComponent<TextMesh>();
            _labelText.text = spec.DisplayName.ToUpperInvariant();
            _labelText.fontSize = 32;
            _labelText.characterSize = 0.045f;
            _labelText.anchor = TextAnchor.MiddleCenter;
            _labelText.alignment = TextAlignment.Center;
            _labelText.color = spec.AccentColor;
        }

        private static void RemoveColliderSafe(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        private void Update()
        {
            bool hiddenForGunGame = GameManager.Instance != null && GameManager.Instance.Mode == MatchMode.GunGame;
            if (_spinRoot != null && _spinRoot.gameObject.activeSelf == hiddenForGunGame)
                _spinRoot.gameObject.SetActive(!hiddenForGunGame);
            if (_labelText != null && _labelText.gameObject.activeSelf == hiddenForGunGame)
                _labelText.gameObject.SetActive(!hiddenForGunGame);
            if (hiddenForGunGame) return;

            if (_spinRoot != null)
            {
                _spinRoot.Rotate(Vector3.up, 72f * Time.deltaTime, Space.World);
                float bob = Mathf.Sin(Time.time * 2.6f + SpawnerId) * 0.08f;
                _spinRoot.localPosition = new Vector3(0f, 0.92f + bob, 0f);
            }

            if (_labelText != null && Camera.main != null)
            {
                Vector3 toCam = _labelText.transform.position - Camera.main.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.001f)
                    _labelText.transform.rotation = Quaternion.LookRotation(toCam);
            }

            // Host/Solo drives cooldown timer
            bool isAuthority = UdpNetworkManager.Instance == null || UdpNetworkManager.Instance.Role != NetworkRole.Client;
            if (isAuthority && !IsAvailable)
            {
                RespawnRemaining -= Time.deltaTime;
                if (RespawnRemaining <= 0f)
                {
                    SetAvailability(true, 0f);
                }
            }

            if (_requestCooldown > 0f) _requestCooldown -= Time.deltaTime;

            if (IsAvailable && GameManager.Instance != null && !GameManager.Instance.IsMatchOver)
            {
                CheckPickupProximity(isAuthority);
            }
        }

        private void CheckPickupProximity(bool isAuthority)
        {
            FirstPersonController local = GameManager.Instance.LocalController;
            PlayerAvatar localAvatar = GameManager.Instance.LocalAvatar;
            if (local != null && localAvatar != null && !localAvatar.IsDead && !local.ControlsLocked)
            {
                float d = Vector3.Distance(localAvatar.transform.position, transform.position);
                if (d <= PickupRadius)
                {
                    bool hasPrimary = local.HasPrimaryWeapon;
                    bool pressedE = Input.GetKeyDown(KeyCode.E);
                    // Walk-over auto-pickup ONLY when Slot 1 is empty (and not Pistol); otherwise require [E]
                    bool wantsPickup = pressedE || (!hasPrimary && Weapon != WeaponId.Pistol);
                    if (wantsPickup && _requestCooldown <= 0f)
                    {
                        _requestCooldown = 0.5f;
                        byte replacedWeapon = local.GetReplacedPrimaryWeaponByte(Weapon);
                        if (isAuthority)
                        {
                            GameManager.Instance.ServerGrantSpawnerPickup(localAvatar.PlayerId, SpawnerId, replacedWeapon);
                        }
                        else
                        {
                            UdpNetworkManager.Instance.SendClientPickupRequest(SpawnerId, replacedWeapon);
                        }
                        return;
                    }
                }
            }

            // Bots can also pick up weapons when running over pads on the server/solo
            if (isAuthority)
            {
                foreach (PlayerAvatar av in GameManager.Instance.AllAvatars)
                {
                    if (av == null || !av.IsBot || av.IsDead) continue;
                    if (av.CurrentWeapon == Weapon) continue;
                    if (Vector3.Distance(av.transform.position, transform.position) <= PickupRadius)
                    {
                        GameManager.Instance.ServerGrantSpawnerPickup(av.PlayerId, SpawnerId);
                        break;
                    }
                }
            }
        }

        public void Consume()
        {
            SetAvailability(false, RespawnDuration);
        }

        public void ApplyNetworkState(bool available, float remaining)
        {
            SetAvailability(available, remaining);
        }

        private void SetAvailability(bool available, float remaining)
        {
            IsAvailable = available;
            RespawnRemaining = Mathf.Max(0f, remaining);
            if (_gunModel != null) _gunModel.SetActive(available);
            if (_padRingRenderer != null) _padRingRenderer.sharedMaterial = available ? _availMat : _cooldownMat;
            if (_labelText != null)
            {
                WeaponSpec spec = WeaponDatabase.Get(Weapon);
                _labelText.text = available
                    ? spec.DisplayName.ToUpperInvariant()
                    : $"{spec.ShortTag} ({Mathf.CeilToInt(RespawnRemaining)}s)";
            }
        }
    }
}
