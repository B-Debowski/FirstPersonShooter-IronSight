using System.Collections.Generic;
using IronSight.Core;
using IronSight.Networking;
using IronSight.Player;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Map
{
    /// <summary>
    /// Represents a weapon dropped by an eliminated player/bot.
    /// Remains on the battlefield for 5 seconds so nearby players can pick it up.
    /// </summary>
    public sealed class DroppedWeaponPickup : MonoBehaviour
    {
        public static readonly List<DroppedWeaponPickup> AllDrops = new List<DroppedWeaponPickup>();

        public const float DefaultLifetime = 5.0f;
        private const float PickupRadius = 1.95f;

        public uint DropId { get; private set; }
        public WeaponId Weapon { get; private set; }
        public float TimeRemaining { get; private set; }

        private Transform _spinRoot;
        private TextMesh _label;
        private float _requestCooldown;
        private float _spawnGrace;

        public static DroppedWeaponPickup Spawn(uint dropId, WeaponId weapon, Vector3 worldPos, float lifetime = DefaultLifetime)
        {
            var go = new GameObject($"DroppedWeapon_{dropId}_{weapon}");
            go.transform.position = new Vector3(worldPos.x, Mathf.Max(-0.15f, worldPos.y), worldPos.z);
            var drop = go.AddComponent<DroppedWeaponPickup>();
            drop.Initialize(dropId, weapon, lifetime);
            return drop;
        }

        private void Initialize(uint dropId, WeaponId weapon, float lifetime)
        {
            DropId = dropId;
            Weapon = weapon;
            TimeRemaining = lifetime;
            _spawnGrace = 0.45f;

            if (!AllDrops.Contains(this))
                AllDrops.Add(this);

            WeaponSpec spec = WeaponDatabase.Get(weapon);

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "DropRing";
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.04f, 0f);
            ring.transform.localScale = new Vector3(1.1f, 0.02f, 1.1f);
            ring.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetSolid($"DropRing_{weapon}", spec.AccentColor, 0.3f, 0.6f, spec.AccentColor * 0.9f);
            Destroy(ring.GetComponent<Collider>());

            _spinRoot = new GameObject("SpinRoot").transform;
            _spinRoot.SetParent(transform, false);
            _spinRoot.localPosition = new Vector3(0f, 0.55f, 0f);

            GameObject model = WeaponModelBuilder.BuildModel(weapon, false, out _);
            model.transform.SetParent(_spinRoot, false);
            model.transform.localScale = Vector3.one * 1.35f;

            var lblGo = new GameObject("DropLabel");
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 1.18f, 0f);
            _label = lblGo.AddComponent<TextMesh>();
            _label.fontSize = 30;
            _label.characterSize = 0.042f;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.color = spec.AccentColor;
            _label.text = $"{spec.ShortTag} ({TimeRemaining:0.0}s)";
        }

        private void OnDestroy()
        {
            AllDrops.Remove(this);
        }

        private void Update()
        {
            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            if (_spinRoot != null)
            {
                _spinRoot.Rotate(Vector3.up, 95f * Time.deltaTime, Space.World);
                _spinRoot.localPosition = new Vector3(0f, 0.52f + Mathf.Sin(Time.time * 4f) * 0.06f, 0f);
            }

            WeaponSpec spec = WeaponDatabase.Get(Weapon);
            if (_label != null)
            {
                _label.text = $"{spec.DisplayName.ToUpperInvariant()} ({TimeRemaining:0.0}s)";
                if (Camera.main != null)
                {
                    Vector3 toCam = _label.transform.position - Camera.main.transform.position;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude > 0.001f)
                        _label.transform.rotation = Quaternion.LookRotation(toCam);
                }
            }

            if (_requestCooldown > 0f) _requestCooldown -= Time.deltaTime;
            if (_spawnGrace > 0f) _spawnGrace -= Time.deltaTime;

            if (_spawnGrace > 0f) return;
            if (GameManager.Instance == null || GameManager.Instance.IsMatchOver) return;
            if (GameManager.Instance.Mode == MatchMode.GunGame) return;

            bool isAuthority = UdpNetworkManager.Instance == null || UdpNetworkManager.Instance.Role != NetworkRole.Client;
            FirstPersonController local = GameManager.Instance.LocalController;
            PlayerAvatar localAvatar = GameManager.Instance.LocalAvatar;

            if (local != null && localAvatar != null && !localAvatar.IsDead && !local.ControlsLocked)
            {
                float d = Vector3.Distance(localAvatar.transform.position, transform.position);
                if (d <= PickupRadius)
                {
                    bool hasPrimary = local.HasPrimaryWeapon;
                    bool pressedE = Input.GetKeyDown(KeyCode.E);
                    bool wantsPickup = pressedE || (!hasPrimary && Weapon != WeaponId.Pistol);
                    if (wantsPickup && _requestCooldown <= 0f)
                    {
                        _requestCooldown = 0.5f;
                        byte replacedWeapon = local.GetReplacedPrimaryWeaponByte(Weapon);
                        if (isAuthority)
                        {
                            GameManager.Instance.ServerGrantDroppedWeaponPickup(localAvatar.PlayerId, DropId, replacedWeapon);
                        }
                        else
                        {
                            UdpNetworkManager.Instance.SendClientDropPickupRequest(DropId, replacedWeapon);
                        }
                        return;
                    }
                }
            }
        }
    }
}
