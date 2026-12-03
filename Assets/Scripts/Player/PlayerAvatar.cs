using System.Collections.Generic;
using IronSight.Core;
using IronSight.Networking;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Player
{
    /// <summary>
    /// 3D soldier representation for remote players, bots, shop previews, and the local player's hitbox.
    /// Supports Stand / Crouch / Prone stances, lag-compensated pose history, >=10s health regeneration,
    /// clean 2-zone hitboxes (Body 1x, Head 2x), character skins (including Cow Costume), hats, and glasses.
    /// </summary>
    public sealed class PlayerAvatar : MonoBehaviour
    {
        public const float RegenDelaySeconds = 10.0f;
        public const float RegenRatePerSecond = 8.0f;

        private struct PoseSample
        {
            public float Time;
            public Vector3 Position;
            public float Yaw;
            public float Pitch;
            public bool Crouching;
            public bool Prone;
        }

        public byte PlayerId { get; private set; }
        public string PlayerName { get; private set; }
        public bool IsLocal { get; private set; }
        public bool IsBot { get; private set; }
        public bool IsPreview { get; private set; }
        public byte Team { get; private set; } // 0 = FFA, 1 = Blue, 2 = Red
        public WeaponId CurrentWeapon { get; private set; } = WeaponId.Pistol;
        public byte Health { get; private set; } = 100;
        public ushort Kills { get; set; }
        public ushort Deaths { get; set; }
        public ushort PingMs { get; set; }
        public bool IsDead { get; private set; }
        public bool IsCrouching { get; private set; }
        public bool IsProne { get; private set; }
        public bool IsRegenerating { get; private set; }
        public float CurrentPitch => _targetPitch;
        public float LastDamageTime { get; private set; } = -100f;
        public float RespawnAtTime { get; set; }

        public byte CharSkinIndex { get; private set; }
        public byte HatIndex { get; private set; }
        public byte GlassesIndex { get; private set; }

        private Transform _bodyRoot;
        private Transform _headPivot;
        private Transform _hatAnchor;
        private Transform _glassesAnchor;
        private Transform _cowExtrasAnchor;
        private Transform _teamBandAnchor;
        private Transform _weaponAnchor;
        private GameObject _heldWeaponGo;
        private Transform _muzzlePoint;
        private TextMesh _nameTag;
        private Transform _hpFillBar;
        private Transform _overheadRoot;

        private Renderer _torsoRenderer;
        private Renderer _headRenderer;
        private Renderer _legLRenderer;
        private Renderer _legRRenderer;
        private Renderer _armLRenderer;
        private Renderer _armRRenderer;
        private Renderer _visorRenderer;

        private readonly List<Renderer> _bodyRenderers = new List<Renderer>();
        private readonly List<Renderer> _cosmeticRenderers = new List<Renderer>();
        private readonly List<Collider> _hitColliders = new List<Collider>();
        private Color _baseSuitColor;

        private Vector3 _targetPos;
        private float _targetYaw;
        private float _targetPitch;
        private bool _hasRemoteSnapshot;
        private bool _thirdPersonSelf;
        private float _regenAccum;

        private readonly List<PoseSample> _poseHistory = new List<PoseSample>(32);
        private Vector3 _savedPos;
        private float _savedYaw;
        private float _savedPitch;
        private bool _savedCrouch;
        private bool _savedProne;

        public Vector3 MuzzleWorldPos => _muzzlePoint != null ? _muzzlePoint.position : transform.position + Vector3.up * 1.45f;

        public void Initialize(
            byte playerId,
            string playerName,
            bool isLocal,
            bool isBot,
            Color suitColor,
            byte team = 0,
            byte charSkinIndex = 0,
            byte hatIndex = 0,
            byte glassesIndex = 0,
            bool isPreview = false)
        {
            PlayerId = playerId;
            PlayerName = playerName;
            IsLocal = isLocal;
            IsBot = isBot;
            IsPreview = isPreview;
            _baseSuitColor = suitColor;
            Team = team;
            CharSkinIndex = charSkinIndex;
            HatIndex = hatIndex;
            GlassesIndex = glassesIndex;
            LastDamageTime = -100f;
            _regenAccum = 0f;
            gameObject.name = $"Avatar_{playerId}_{playerName}";

            BuildVisualAndHitboxes();
            ApplyCosmeticMaterialsAndMeshes();
            SetEquippedWeapon(WeaponId.Pistol);
            SetLocalVisibility(isLocal);
            SetDead(false);
        }

        public void SetTeam(byte team)
        {
            if (Team == team) return;
            Team = team;
            ApplyCosmeticMaterialsAndMeshes();
            if (_nameTag != null)
                _nameTag.color = Team == 1 ? new Color(0.55f, 0.82f, 1f) : (Team == 2 ? new Color(1f, 0.58f, 0.55f) : Color.white);
        }

        public void SetCosmetics(byte charSkinIndex, byte hatIndex, byte glassesIndex, bool forceRebuild = false)
        {
            if (!forceRebuild && CharSkinIndex == charSkinIndex && HatIndex == hatIndex && GlassesIndex == glassesIndex)
                return;

            CharSkinIndex = charSkinIndex;
            HatIndex = hatIndex;
            GlassesIndex = glassesIndex;
            ApplyCosmeticMaterialsAndMeshes();
        }

        public void SetThirdPersonSelfView(bool enabled)
        {
            if (_thirdPersonSelf == enabled) return;
            _thirdPersonSelf = enabled;
            RefreshRendererVisibility();
        }

        private void BuildVisualAndHitboxes()
        {
            Material defaultMat = MaterialLibrary.GetArmorWeavePbr("Soldier_Default", _baseSuitColor, 0.16f, 0.38f);
            Material darkMat = MaterialLibrary.GetArmorWeavePbr("Soldier_Dark", new Color(0.14f, 0.15f, 0.17f), 0.14f, 0.34f);
            Material visorMat = MaterialLibrary.GetSolid("Soldier_Visor", new Color(0.1f, 0.85f, 0.95f), 0.7f, 0.9f, new Color(0.05f, 0.45f, 0.55f));

            _bodyRoot = new GameObject("BodyRoot").transform;
            _bodyRoot.SetParent(transform, false);

            // Clean, intuitive single Body Hitbox (y = 0.00 to 1.38) with zero limb gaps
            var bodyHitObj = new GameObject("BodyHitbox");
            bodyHitObj.transform.SetParent(_bodyRoot, false);
            BoxCollider bodyCol = bodyHitObj.AddComponent<BoxCollider>();
            bodyCol.center = new Vector3(0f, 0.69f, 0f);
            bodyCol.size = new Vector3(0.76f, 1.38f, 0.52f);
            Hitbox bodyHb = bodyHitObj.AddComponent<Hitbox>();
            bodyHb.Configure(PlayerId, false);
            _hitColliders.Add(bodyCol);

            _legLRenderer = CreateVisualPart("LegL", PrimitiveType.Cube, new Vector3(-0.15f, 0.42f, 0f), new Vector3(0.20f, 0.84f, 0.22f), darkMat);
            _legRRenderer = CreateVisualPart("LegR", PrimitiveType.Cube, new Vector3(0.15f, 0.42f, 0f), new Vector3(0.20f, 0.84f, 0.22f), darkMat);
            _torsoRenderer = CreateVisualPart("Torso", PrimitiveType.Cube, new Vector3(0f, 1.10f, 0f), new Vector3(0.52f, 0.56f, 0.30f), defaultMat);
            _armLRenderer = CreateVisualPart("ArmL", PrimitiveType.Cube, new Vector3(-0.34f, 1.12f, 0.10f), new Vector3(0.15f, 0.48f, 0.18f), darkMat);
            _armRRenderer = CreateVisualPart("ArmR", PrimitiveType.Cube, new Vector3(0.34f, 1.12f, 0.16f), new Vector3(0.15f, 0.48f, 0.22f), darkMat);

            _cowExtrasAnchor = new GameObject("CowExtras").transform;
            _cowExtrasAnchor.SetParent(_bodyRoot, false);

            _teamBandAnchor = new GameObject("TeamBandAnchor").transform;
            _teamBandAnchor.SetParent(_bodyRoot, false);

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
            _headRenderer.sharedMaterial = defaultMat;
            SphereCollider headCol = headObj.GetComponent<SphereCollider>();
            headCol.radius = 0.65f;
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
            _visorRenderer = visor.GetComponent<Renderer>();
            _visorRenderer.sharedMaterial = visorMat;
            RemoveColliderSafe(visor);
            _bodyRenderers.Add(_visorRenderer);

            _hatAnchor = new GameObject("HatAnchor").transform;
            _hatAnchor.SetParent(_headPivot, false);
            _hatAnchor.localPosition = new Vector3(0f, 0.19f, 0f);

            _glassesAnchor = new GameObject("GlassesAnchor").transform;
            _glassesAnchor.SetParent(_headPivot, false);
            _glassesAnchor.localPosition = new Vector3(0f, 0.025f, 0.21f);

            _weaponAnchor = new GameObject("ThirdPersonWeapon").transform;
            _weaponAnchor.SetParent(_headPivot, false);
            _weaponAnchor.localPosition = new Vector3(0.28f, -0.28f, 0.32f);

            if (!IsPreview)
            {
                BuildOverheadUi();
            }
        }

        private void ApplyCosmeticMaterialsAndMeshes()
        {
            CharacterSkinSpec charSpec = EconomyManager.GetCharacterSkinByIndex(CharSkinIndex);
            bool hasTeamColor = Team == 1 || Team == 2;
            Color teamColor = Team == 1 ? new Color(0.18f, 0.52f, 0.96f) : new Color(0.92f, 0.24f, 0.22f);

            Material torsoMat;
            Material limbMat;
            Material headMat;
            Material visorMat;

            if (charSpec.IsCowCostume)
            {
                Material cowMat = MaterialLibrary.GetCowSpotMaterial();
                torsoMat = cowMat;
                limbMat = cowMat;
                headMat = cowMat;
                visorMat = MaterialLibrary.GetSolid("Cow_EyeDark", new Color(0.08f, 0.07f, 0.08f), 0.1f, 0.6f);
            }
            else if (charSpec.IsCircuitSuit)
            {
                Color trace = hasTeamColor ? teamColor : charSpec.AccentColor;
                torsoMat = MaterialLibrary.GetCircuitMaterial(charSpec.TorsoColor, trace, $"T{Team}_{CharSkinIndex}");
                limbMat = MaterialLibrary.GetArmorWeavePbr($"CharLimb_{CharSkinIndex}", charSpec.LimbColor, 0.28f, 0.44f);
                headMat = MaterialLibrary.GetCircuitMaterial(charSpec.HelmetColor, trace, $"HT{Team}_{CharSkinIndex}");
                visorMat = MaterialLibrary.GetSolid($"Visor_Circ_{Team}", trace, 0.5f, 0.9f, trace * 0.8f);
            }
            else if (charSpec.Id == "default")
            {
                Color suit = hasTeamColor ? teamColor : _baseSuitColor;
                torsoMat = MaterialLibrary.GetArmorWeavePbr($"Suit_T{Team}_{PlayerId % 6}", suit, 0.16f, 0.40f);
                limbMat = MaterialLibrary.GetArmorWeavePbr("Soldier_Dark", new Color(0.14f, 0.15f, 0.17f), 0.14f, 0.34f);
                headMat = MaterialLibrary.GetPaintedMetalPbr($"Helmet_T{Team}_{PlayerId % 6}", suit * 0.82f, 0.42f, 0.52f);
                visorMat = MaterialLibrary.GetSolid("Soldier_Visor", new Color(0.1f, 0.85f, 0.95f), 0.7f, 0.9f, new Color(0.05f, 0.45f, 0.55f));
            }
            else
            {
                Color torsoTint = hasTeamColor ? Color.Lerp(charSpec.TorsoColor, teamColor, 0.42f) : charSpec.TorsoColor;
                Color helmTint = hasTeamColor ? Color.Lerp(charSpec.HelmetColor, teamColor, 0.35f) : charSpec.HelmetColor;
                torsoMat = MaterialLibrary.GetPaintedMetalPbr($"CharTorso_{charSpec.Id}_T{Team}", torsoTint, charSpec.Metallic, 0.56f);
                limbMat = MaterialLibrary.GetArmorWeavePbr($"CharLimb_{charSpec.Id}", charSpec.LimbColor, charSpec.Metallic * 0.45f, 0.40f);
                headMat = MaterialLibrary.GetPaintedMetalPbr($"CharHead_{charSpec.Id}_T{Team}", helmTint, charSpec.Metallic, 0.60f);
                visorMat = MaterialLibrary.GetSolid($"CharVisor_{charSpec.Id}", charSpec.AccentColor, 0.6f, 0.9f, charSpec.AccentColor * 0.65f);
            }

            if (_torsoRenderer != null) _torsoRenderer.sharedMaterial = torsoMat;
            if (_legLRenderer != null) _legLRenderer.sharedMaterial = limbMat;
            if (_legRRenderer != null) _legRRenderer.sharedMaterial = limbMat;
            if (_armLRenderer != null) _armLRenderer.sharedMaterial = limbMat;
            if (_armRRenderer != null) _armRRenderer.sharedMaterial = limbMat;
            if (_headRenderer != null) _headRenderer.sharedMaterial = headMat;
            if (_visorRenderer != null) _visorRenderer.sharedMaterial = visorMat;

            // Rebuild cosmetic sub-meshes cleanly
            _cosmeticRenderers.Clear();
            ClearChildren(_cowExtrasAnchor);
            ClearChildren(_teamBandAnchor);
            ClearChildren(_hatAnchor);
            ClearChildren(_glassesAnchor);

            // Team stripe / belt on custom skins in team modes so team identity is always clear
            if (hasTeamColor && (charSpec.Id != "default"))
            {
                Material teamGlow = MaterialLibrary.GetSolid($"TeamBand_{Team}", teamColor, 0.3f, 0.6f, teamColor * 0.4f);
                AddCosmeticPart(_teamBandAnchor, "TeamChestBand", PrimitiveType.Cube, new Vector3(0f, 1.24f, 0f), new Vector3(0.55f, 0.10f, 0.33f), teamGlow);
                AddCosmeticPart(_teamBandAnchor, "TeamShoulderL", PrimitiveType.Cube, new Vector3(-0.34f, 1.32f, 0.08f), new Vector3(0.18f, 0.11f, 0.20f), teamGlow);
                AddCosmeticPart(_teamBandAnchor, "TeamShoulderR", PrimitiveType.Cube, new Vector3(0.34f, 1.32f, 0.12f), new Vector3(0.18f, 0.11f, 0.22f), teamGlow);
            }

            if (charSpec.IsCowCostume)
            {
                BuildCowSuitDetails();
            }

            BuildHatVisual(EconomyManager.GetHatByIndex(HatIndex));
            BuildGlassesVisual(EconomyManager.GetGlassesByIndex(GlassesIndex));
            RefreshRendererVisibility();
        }

        private void BuildCowSuitDetails()
        {
            Material pinkMat = MaterialLibrary.GetSolid("Cow_Pink", new Color(0.98f, 0.66f, 0.74f), 0.04f, 0.35f);
            Material hornMat = MaterialLibrary.GetSolid("Cow_Horn", new Color(0.92f, 0.86f, 0.66f), 0.15f, 0.4f);
            Material bellMat = MaterialLibrary.GetSolid("Cow_BellGold", new Color(0.98f, 0.78f, 0.22f), 0.90f, 0.80f);
            Material blackMat = MaterialLibrary.GetSolid("Cow_Black", new Color(0.08f, 0.08f, 0.09f), 0.10f, 0.30f);

            // Pink belly / udder + swishing tail + golden cowbell around neck
            AddCosmeticPart(_cowExtrasAnchor, "CowBelly", PrimitiveType.Sphere, new Vector3(0f, 0.94f, 0.13f), new Vector3(0.30f, 0.22f, 0.14f), pinkMat);
            AddCosmeticPart(_cowExtrasAnchor, "CowTail", PrimitiveType.Cylinder, new Vector3(0f, 0.86f, -0.22f), new Vector3(0.05f, 0.18f, 0.05f), blackMat, new Vector3(-28f, 0f, 0f));
            AddCosmeticPart(_cowExtrasAnchor, "CowTailTip", PrimitiveType.Sphere, new Vector3(0f, 0.72f, -0.32f), new Vector3(0.09f, 0.09f, 0.09f), blackMat);
            AddCosmeticPart(_cowExtrasAnchor, "CowBellCollar", PrimitiveType.Cube, new Vector3(0f, 1.38f, 0f), new Vector3(0.28f, 0.05f, 0.26f), pinkMat);
            AddCosmeticPart(_cowExtrasAnchor, "CowBell", PrimitiveType.Cube, new Vector3(0f, 1.32f, 0.18f), new Vector3(0.10f, 0.11f, 0.08f), bellMat);

            // Attached to head pivot via cow snout & ears anchored on _hatAnchor parent (_headPivot)
            Transform snoutAnchor = new GameObject("CowHeadFeatures").transform;
            snoutAnchor.SetParent(_cowExtrasAnchor, false);
            // Actually attach snout to _hatAnchor so it follows HeadPivot rotation!
            AddCosmeticPart(_hatAnchor, "CowSnout", PrimitiveType.Cube, new Vector3(0f, -0.22f, 0.21f), new Vector3(0.24f, 0.12f, 0.11f), pinkMat);
            AddCosmeticPart(_hatAnchor, "NostrilL", PrimitiveType.Sphere, new Vector3(-0.06f, -0.21f, 0.265f), new Vector3(0.03f, 0.03f, 0.02f), blackMat);
            AddCosmeticPart(_hatAnchor, "NostrilR", PrimitiveType.Sphere, new Vector3(0.06f, -0.21f, 0.265f), new Vector3(0.03f, 0.03f, 0.02f), blackMat);
            AddCosmeticPart(_hatAnchor, "CowHornL", PrimitiveType.Cylinder, new Vector3(-0.14f, 0.02f, 0.02f), new Vector3(0.05f, 0.08f, 0.05f), hornMat, new Vector3(0f, 0f, 24f));
            AddCosmeticPart(_hatAnchor, "CowHornR", PrimitiveType.Cylinder, new Vector3(0.14f, 0.02f, 0.02f), new Vector3(0.05f, 0.08f, 0.05f), hornMat, new Vector3(0f, 0f, -24f));
            AddCosmeticPart(_hatAnchor, "CowEarL", PrimitiveType.Cube, new Vector3(-0.24f, -0.05f, 0f), new Vector3(0.13f, 0.06f, 0.08f), pinkMat, new Vector3(0f, 0f, 20f));
            AddCosmeticPart(_hatAnchor, "CowEarR", PrimitiveType.Cube, new Vector3(0.24f, -0.05f, 0f), new Vector3(0.13f, 0.06f, 0.08f), pinkMat, new Vector3(0f, 0f, -20f));
        }

        private void BuildHatVisual(CosmeticSpec hat)
        {
            if (hat == null || hat.Id == "none") return;

            Material mainMat;
            if (hat.Id == "kasa_straw")
                mainMat = MaterialLibrary.GetPbrSet($"HatPrim_{hat.Id}", "bamboo_wall", new Vector2(2f, 2f), new Color(1.05f, 0.96f, 0.74f), 0.02f, 0.25f, 1.0f);
            else if (hat.Id == "cowboy_hat")
                mainMat = MaterialLibrary.GetPbrSet($"HatPrim_{hat.Id}", "fabric_leather_02", new Vector2(2f, 2f), new Color(0.85f, 0.56f, 0.36f), 0.04f, 0.30f, 1.0f);
            else if (hat.Id == "shogun_kabuto" || hat.Id == "crown")
                mainMat = MaterialLibrary.GetPaintedMetalPbr($"HatPrim_{hat.Id}", hat.PrimaryColor, hat.Emissive ? 0.85f : 0.62f, 0.65f);
            else
                mainMat = MaterialLibrary.GetArmorWeavePbr($"HatPrim_{hat.Id}", hat.PrimaryColor, 0.10f, 0.35f);

            Material accMat = MaterialLibrary.GetPaintedMetalPbr(
                $"HatAcc_{hat.Id}",
                hat.AccentColor,
                hat.Emissive ? 0.8f : 0.45f,
                0.7f,
                hat.Emissive ? hat.AccentColor * 0.65f : (Color?)null);

            switch (hat.Id)
            {
                case "baseball_cap":
                    AddCosmeticPart(_hatAnchor, "CapDome", PrimitiveType.Sphere, new Vector3(0f, 0.01f, 0f), new Vector3(0.41f, 0.16f, 0.41f), mainMat);
                    AddCosmeticPart(_hatAnchor, "CapBrim", PrimitiveType.Cube, new Vector3(0f, -0.01f, 0.22f), new Vector3(0.32f, 0.025f, 0.22f), accMat, new Vector3(8f, 0f, 0f));
                    break;

                case "cow_ears":
                    Material hornMat = MaterialLibrary.GetSolid("HatCowHorn", new Color(0.95f, 0.88f, 0.66f), 0.2f, 0.4f);
                    Material darkSpots = MaterialLibrary.GetSolid("HatCowBlack", new Color(0.10f, 0.10f, 0.11f), 0.1f, 0.3f);
                    AddCosmeticPart(_hatAnchor, "HeadSpot", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, 0f), new Vector3(0.42f, 0.03f, 0.42f), mainMat);
                    AddCosmeticPart(_hatAnchor, "EarL", PrimitiveType.Cube, new Vector3(-0.24f, -0.02f, 0f), new Vector3(0.15f, 0.06f, 0.09f), accMat, new Vector3(0f, 0f, 22f));
                    AddCosmeticPart(_hatAnchor, "EarR", PrimitiveType.Cube, new Vector3(0.24f, -0.02f, 0f), new Vector3(0.15f, 0.06f, 0.09f), darkSpots, new Vector3(0f, 0f, -22f));
                    AddCosmeticPart(_hatAnchor, "HornL", PrimitiveType.Cylinder, new Vector3(-0.14f, 0.09f, 0.02f), new Vector3(0.055f, 0.09f, 0.055f), hornMat, new Vector3(0f, 0f, 20f));
                    AddCosmeticPart(_hatAnchor, "HornR", PrimitiveType.Cylinder, new Vector3(0.14f, 0.09f, 0.02f), new Vector3(0.055f, 0.09f, 0.055f), hornMat, new Vector3(0f, 0f, -20f));
                    break;

                case "kasa_straw":
                    AddCosmeticPart(_hatAnchor, "KasaBrim", PrimitiveType.Cylinder, new Vector3(0f, 0.03f, 0f), new Vector3(0.84f, 0.035f, 0.84f), mainMat);
                    AddCosmeticPart(_hatAnchor, "KasaMid", PrimitiveType.Cylinder, new Vector3(0f, 0.08f, 0f), new Vector3(0.52f, 0.045f, 0.52f), mainMat);
                    AddCosmeticPart(_hatAnchor, "KasaTop", PrimitiveType.Cylinder, new Vector3(0f, 0.14f, 0f), new Vector3(0.24f, 0.04f, 0.24f), accMat);
                    break;

                case "cowboy_hat":
                    AddCosmeticPart(_hatAnchor, "CowboyBrim", PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(0.68f, 0.02f, 0.72f), mainMat);
                    AddCosmeticPart(_hatAnchor, "CowboyCrown", PrimitiveType.Cube, new Vector3(0f, 0.11f, 0f), new Vector3(0.32f, 0.18f, 0.36f), mainMat);
                    AddCosmeticPart(_hatAnchor, "CowboyBand", PrimitiveType.Cube, new Vector3(0f, 0.05f, 0f), new Vector3(0.34f, 0.035f, 0.38f), accMat);
                    break;

                case "top_hat":
                    AddCosmeticPart(_hatAnchor, "TopBrim", PrimitiveType.Cylinder, new Vector3(0f, 0.01f, 0f), new Vector3(0.52f, 0.015f, 0.52f), mainMat);
                    AddCosmeticPart(_hatAnchor, "TopBand", PrimitiveType.Cylinder, new Vector3(0f, 0.06f, 0f), new Vector3(0.34f, 0.03f, 0.34f), accMat);
                    AddCosmeticPart(_hatAnchor, "TopBody", PrimitiveType.Cylinder, new Vector3(0f, 0.19f, 0f), new Vector3(0.32f, 0.14f, 0.32f), mainMat);
                    break;

                case "shogun_kabuto":
                    AddCosmeticPart(_hatAnchor, "KabutoBowl", PrimitiveType.Cylinder, new Vector3(0f, 0.02f, -0.02f), new Vector3(0.52f, 0.06f, 0.52f), mainMat);
                    AddCosmeticPart(_hatAnchor, "KabutoNeck", PrimitiveType.Cube, new Vector3(0f, -0.05f, -0.18f), new Vector3(0.46f, 0.12f, 0.10f), mainMat);
                    AddCosmeticPart(_hatAnchor, "CrestL", PrimitiveType.Cube, new Vector3(-0.14f, 0.15f, 0.18f), new Vector3(0.04f, 0.22f, 0.04f), accMat, new Vector3(0f, 0f, 28f));
                    AddCosmeticPart(_hatAnchor, "CrestR", PrimitiveType.Cube, new Vector3(0.14f, 0.15f, 0.18f), new Vector3(0.04f, 0.22f, 0.04f), accMat, new Vector3(0f, 0f, -28f));
                    AddCosmeticPart(_hatAnchor, "CrestGem", PrimitiveType.Sphere, new Vector3(0f, 0.09f, 0.19f), new Vector3(0.07f, 0.07f, 0.07f), accMat);
                    break;

                case "crown":
                    AddCosmeticPart(_hatAnchor, "CrownBase", PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(0.34f, 0.045f, 0.34f), mainMat);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI * 0.5f;
                        AddCosmeticPart(_hatAnchor, "Spike_" + i, PrimitiveType.Cube,
                            new Vector3(Mathf.Cos(a) * 0.14f, 0.11f, Mathf.Sin(a) * 0.14f),
                            new Vector3(0.05f, 0.10f, 0.05f), mainMat);
                    }
                    AddCosmeticPart(_hatAnchor, "CrownJewel", PrimitiveType.Sphere, new Vector3(0f, 0.06f, 0.17f), new Vector3(0.06f, 0.06f, 0.04f), accMat);
                    break;
            }
        }

        private void BuildGlassesVisual(CosmeticSpec gl)
        {
            if (gl == null || gl.Id == "none") return;

            Material frameMat = MaterialLibrary.GetSolid($"GlassFrm_{gl.Id}", gl.PrimaryColor, 0.7f, 0.75f);
            Material lensMat = MaterialLibrary.GetSolid(
                $"GlassLens_{gl.Id}",
                gl.AccentColor,
                0.5f, 0.9f,
                gl.Emissive ? gl.AccentColor * 0.85f : (Color?)null);

            if (gl.Id == "gold_monocle")
            {
                AddCosmeticPart(_glassesAnchor, "MonocleRing", PrimitiveType.Cylinder, new Vector3(0.08f, 0.01f, 0.01f), new Vector3(0.11f, 0.012f, 0.11f), frameMat, new Vector3(90f, 0f, 0f));
                AddCosmeticPart(_glassesAnchor, "MonocleLens", PrimitiveType.Cylinder, new Vector3(0.08f, 0.01f, 0.015f), new Vector3(0.085f, 0.01f, 0.085f), lensMat, new Vector3(90f, 0f, 0f));
                AddCosmeticPart(_glassesAnchor, "MonocleChain", PrimitiveType.Cube, new Vector3(0.15f, -0.07f, 0f), new Vector3(0.012f, 0.14f, 0.012f), frameMat);
            }
            else if (gl.Id == "cyber_visor")
            {
                AddCosmeticPart(_glassesAnchor, "VisorFrame", PrimitiveType.Cube, new Vector3(0f, 0.01f, 0f), new Vector3(0.38f, 0.09f, 0.05f), frameMat);
                AddCosmeticPart(_glassesAnchor, "VisorGlow", PrimitiveType.Cube, new Vector3(0f, 0.01f, 0.012f), new Vector3(0.35f, 0.055f, 0.04f), lensMat);
            }
            else
            {
                // Dual-lens shades / aviators / matrix glasses
                AddCosmeticPart(_glassesAnchor, "LensL", PrimitiveType.Cube, new Vector3(-0.085f, 0f, 0f), new Vector3(0.13f, 0.075f, 0.03f), frameMat);
                AddCosmeticPart(_glassesAnchor, "LensR", PrimitiveType.Cube, new Vector3(0.085f, 0f, 0f), new Vector3(0.13f, 0.075f, 0.03f), frameMat);
                AddCosmeticPart(_glassesAnchor, "LensTintL", PrimitiveType.Cube, new Vector3(-0.085f, 0f, 0.012f), new Vector3(0.105f, 0.055f, 0.015f), lensMat);
                AddCosmeticPart(_glassesAnchor, "LensTintR", PrimitiveType.Cube, new Vector3(0.085f, 0f, 0.012f), new Vector3(0.105f, 0.055f, 0.015f), lensMat);
                AddCosmeticPart(_glassesAnchor, "Bridge", PrimitiveType.Cube, new Vector3(0f, 0.015f, 0f), new Vector3(0.06f, 0.02f, 0.02f), frameMat);
                AddCosmeticPart(_glassesAnchor, "TempleL", PrimitiveType.Cube, new Vector3(-0.18f, 0.01f, -0.09f), new Vector3(0.02f, 0.02f, 0.18f), frameMat);
                AddCosmeticPart(_glassesAnchor, "TempleR", PrimitiveType.Cube, new Vector3(0.18f, 0.01f, -0.09f), new Vector3(0.02f, 0.02f, 0.18f), frameMat);
            }
        }

        private void AddCosmeticPart(Transform parent, string partName, PrimitiveType shape, Vector3 localPos, Vector3 scale, Material mat, Vector3 euler = default)
        {
            if (parent == null) return;
            GameObject part = GameObject.CreatePrimitive(shape);
            part.name = partName;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = scale;
            Renderer rend = part.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            if (scale.sqrMagnitude < 0.08f)
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            RemoveColliderSafe(part);
            _cosmeticRenderers.Add(rend);
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                GameObject child = parent.GetChild(i).gameObject;
                child.transform.SetParent(null, false);
                child.SetActive(false);
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
        }

        private static void RemoveColliderSafe(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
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
            if (scale.sqrMagnitude < 0.08f)
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            RemoveColliderSafe(part);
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
            RemoveColliderSafe(bg);
            _bodyRenderers.Add(bg.GetComponent<Renderer>());

            GameObject fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
            fill.name = "HpFill";
            fill.transform.SetParent(_overheadRoot, false);
            fill.transform.localPosition = new Vector3(0f, 0f, -0.005f);
            fill.transform.localScale = new Vector3(0.80f, 0.06f, 1f);
            fill.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetUnlit("Overhead_Fill", new Color(0.2f, 0.92f, 0.35f, 1f));
            RemoveColliderSafe(fill);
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
            RefreshRendererVisibility();
        }

        private bool ShouldShowOverheadUi()
        {
            if (IsLocal || IsDead || IsPreview) return false;
            GameManager gm = GameManager.Instance;
            PlayerAvatar local = gm != null ? gm.LocalAvatar : null;
            if (gm == null || local == null) return false;
            return gm.IsTeamMode && local.Team != 0 && local.Team == Team;
        }

        private void RefreshRendererVisibility()
        {
            bool showBody = (!IsLocal || _thirdPersonSelf) && !IsDead;
            foreach (Renderer r in _bodyRenderers)
            {
                if (r != null) r.enabled = showBody;
            }
            foreach (Renderer r in _cosmeticRenderers)
            {
                if (r != null) r.enabled = showBody;
            }
            if (_heldWeaponGo != null)
            {
                foreach (Renderer r in _heldWeaponGo.GetComponentsInChildren<Renderer>(true))
                    r.enabled = showBody;
            }
            if (_overheadRoot != null)
            {
                _overheadRoot.gameObject.SetActive(ShouldShowOverheadUi());
            }
        }

        public void SetName(string newName)
        {
            PlayerName = newName;
            if (_nameTag != null) _nameTag.text = newName;
        }

        public void SetEquippedWeapon(WeaponId weapon, bool applyLocalSkin = false, bool forceRebuild = false)
        {
            if (!forceRebuild && _heldWeaponGo != null && CurrentWeapon == weapon) return;
            CurrentWeapon = weapon;

            ClearChildren(_weaponAnchor);
            _heldWeaponGo = WeaponModelBuilder.BuildModel(weapon, false, out _muzzlePoint);
            _heldWeaponGo.transform.SetParent(_weaponAnchor, false);
            _heldWeaponGo.transform.localScale = Vector3.one * 0.95f;
            if (applyLocalSkin)
            {
                EconomyManager.ApplyEquippedSkinToModel(_heldWeaponGo, weapon);
            }

            bool show = (!IsLocal || _thirdPersonSelf) && !IsDead;
            foreach (Renderer r in _heldWeaponGo.GetComponentsInChildren<Renderer>(true))
                r.enabled = show;
        }

        public void SetHealth(byte hp)
        {
            if (hp < Health)
            {
                LastDamageTime = Time.time;
                _regenAccum = 0f;
                IsRegenerating = false;
            }
            else if (hp > Health && hp < 100)
            {
                IsRegenerating = true;
            }
            else if (hp >= 100)
            {
                IsRegenerating = false;
            }

            Health = hp;
            if (_hpFillBar != null)
            {
                float ratio = Mathf.Clamp01(hp / 100f);
                _hpFillBar.localScale = new Vector3(0.80f * ratio, 0.06f, 1f);
                _hpFillBar.localPosition = new Vector3(-0.40f * (1f - ratio), 0f, -0.005f);
            }
        }

        public void ResetHealthForRespawn()
        {
            LastDamageTime = -100f;
            _regenAccum = 0f;
            IsRegenerating = false;
            SetHealth(100);
        }

        public void TickHealthRegeneration(float deltaTime)
        {
            if (IsDead || Health == 0 || Health >= 100)
            {
                IsRegenerating = false;
                _regenAccum = 0f;
                return;
            }

            if (Time.time - LastDamageTime < RegenDelaySeconds)
            {
                IsRegenerating = false;
                return;
            }

            IsRegenerating = true;
            _regenAccum += RegenRatePerSecond * deltaTime;
            if (_regenAccum >= 1f)
            {
                int gain = Mathf.FloorToInt(_regenAccum);
                _regenAccum -= gain;
                SetHealth((byte)Mathf.Min(100, Health + gain));
            }
        }

        public void SetDead(bool dead)
        {
            IsDead = dead;
            if (dead)
            {
                IsRegenerating = false;
                _regenAccum = 0f;
            }
            foreach (Collider col in _hitColliders)
            {
                if (col != null) col.enabled = !dead;
            }
            RefreshRendererVisibility();
        }

        public void SetPoseImmediate(Vector3 pos, float yaw, float pitch, bool crouching, bool prone = false)
        {
            transform.position = pos;
            transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            IsCrouching = crouching && !prone;
            IsProne = prone;
            ApplyStanceAndPitch(pitch, IsCrouching, IsProne);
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
            SetCosmetics(state.CharSkinIndex, state.HatIndex, state.GlassesIndex);

            Kills = state.Kills;
            Deaths = state.Deaths;
            PingMs = state.PingMs;
            SetHealth(state.Health);
            SetEquippedWeapon(state.Weapon);

            if (state.IsDead != IsDead)
                SetDead(state.IsDead);

            IsProne = state.IsProne;
            IsCrouching = state.IsCrouching && !state.IsProne;
            if (!_hasRemoteSnapshot)
            {
                SetPoseImmediate(state.Position, state.Yaw, state.Pitch, IsCrouching, IsProne);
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
            _poseHistory.Add(new PoseSample
            {
                Time = time,
                Position = transform.position,
                Yaw = transform.eulerAngles.y,
                Pitch = _targetPitch,
                Crouching = IsCrouching,
                Prone = IsProne
            });
            if (_poseHistory.Count > 32)
                _poseHistory.RemoveAt(0);
        }

        public void RewindToTime(float targetTime)
        {
            _savedPos = transform.position;
            _savedYaw = transform.eulerAngles.y;
            _savedPitch = _targetPitch;
            _savedCrouch = IsCrouching;
            _savedProne = IsProne;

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
            ApplyStanceAndPitch(best.Pitch, best.Crouching, best.Prone);
        }

        public void RestorePose()
        {
            transform.position = _savedPos;
            transform.rotation = Quaternion.Euler(0f, _savedYaw, 0f);
            ApplyStanceAndPitch(_savedPitch, _savedCrouch, _savedProne);
        }

        private void Update()
        {
            if (IsPreview)
            {
                transform.Rotate(Vector3.up, 32f * Time.deltaTime, Space.World);
                return;
            }

            if (!IsLocal && !IsBot && _hasRemoteSnapshot)
            {
                float t = 1f - Mathf.Exp(-18f * Time.deltaTime);
                transform.position = Vector3.Lerp(transform.position, _targetPos, t);
                float yaw = Mathf.LerpAngle(transform.eulerAngles.y, _targetYaw, t);
                transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                ApplyStanceAndPitch(_targetPitch, IsCrouching, IsProne);
            }

            if (_overheadRoot != null)
            {
                bool showOverhead = ShouldShowOverheadUi();
                if (_overheadRoot.gameObject.activeSelf != showOverhead)
                    _overheadRoot.gameObject.SetActive(showOverhead);

                if (showOverhead && Camera.main != null)
                {
                    Vector3 toCam = _overheadRoot.position - Camera.main.transform.position;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude > 0.001f)
                        _overheadRoot.rotation = Quaternion.LookRotation(toCam);
                }
            }
        }

        private void ApplyStanceAndPitch(float pitch, bool crouching, bool prone)
        {
            if (_bodyRoot != null)
            {
                if (prone)
                {
                    _bodyRoot.localScale = Vector3.one;
                    _bodyRoot.localPosition = new Vector3(0f, 0.24f, -0.58f);
                    _bodyRoot.localRotation = Quaternion.Euler(84f, 0f, 0f);
                }
                else
                {
                    float yScale = crouching ? 0.72f : 1.0f;
                    _bodyRoot.localScale = new Vector3(1f, yScale, 1f);
                    _bodyRoot.localPosition = Vector3.zero;
                    _bodyRoot.localRotation = Quaternion.identity;
                }
            }

            if (_headPivot != null)
            {
                float basePitch = Mathf.Clamp(pitch, -80f, 80f);
                _headPivot.localRotation = prone
                    ? Quaternion.Euler(basePitch - 84f, 0f, 0f)
                    : Quaternion.Euler(basePitch, 0f, 0f);
            }

            if (_overheadRoot != null)
            {
                _overheadRoot.localPosition = new Vector3(0f, prone ? 1.05f : (crouching ? 1.72f : 2.18f), 0f);
            }
        }
    }
}
