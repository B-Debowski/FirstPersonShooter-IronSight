using IronSight.Core;
using UnityEngine;

namespace IronSight.Weapons
{
    /// <summary>
    /// Procedurally constructs distinct, multi-part 3D gun models for all 10 weapons,
    /// exposing MuzzlePoint, SightPoint (aligned ADS sight), and MagazinePart (for reload animation).
    /// </summary>
    public static class WeaponModelBuilder
    {
        public static GameObject BuildModel(WeaponId id, bool withColliders, out Transform muzzlePoint)
        {
            return BuildModel(id, withColliders, out muzzlePoint, out _, out _);
        }

        public static GameObject BuildModel(WeaponId id, bool withColliders, out Transform muzzlePoint, out Transform sightPoint)
        {
            return BuildModel(id, withColliders, out muzzlePoint, out sightPoint, out _);
        }

        public static GameObject BuildModel(WeaponId id, bool withColliders, out Transform muzzlePoint, out Transform sightPoint, out Transform magazinePart)
        {
            var root = new GameObject($"GunModel_{id}");
            Material darkMetal = MaterialLibrary.GetGunMetalPbr("Gun_DarkMetal", new Color(0.16f, 0.17f, 0.19f), 0.76f, 0.54f, 0.5f);
            Material gunmetal = MaterialLibrary.GetGunMetalPbr("Gun_Steel", new Color(0.32f, 0.35f, 0.40f), 0.84f, 0.64f, 0.42f);
            Material chrome = MaterialLibrary.GetPaintedMetalPbr("Gun_Chrome", new Color(0.78f, 0.82f, 0.87f), 0.92f, 0.78f);
            Material polymer = MaterialLibrary.GetPbrNormalTint("Gun_Polymer", new Color(0.10f, 0.105f, 0.12f), "fabric_leather_02", new Vector2(3f, 3f), 0.08f, 0.26f, 0.95f);
            Material woodOrTan = MaterialLibrary.GetWeaponWoodPbr("Gun_Tan", new Color(0.92f, 0.80f, 0.65f));
            Material accent = MaterialLibrary.GetPaintedMetalPbr(
                "Gun_Accent_" + id,
                WeaponDatabase.Get(id).AccentColor,
                0.48f,
                0.68f,
                WeaponDatabase.Get(id).AccentColor * 0.55f);
            Material lens = MaterialLibrary.GetSolid("Gun_Lens", new Color(0.15f, 0.45f, 0.75f), 0.9f, 0.95f, new Color(0.08f, 0.28f, 0.45f));
            Material redDotGlow = MaterialLibrary.GetUnlit("Gun_RedDotGlow", new Color(1.0f, 0.16f, 0.14f));
            Material greenTritium = MaterialLibrary.GetUnlit("Gun_GreenTritium", new Color(0.22f, 1.0f, 0.38f));
            Material holoGlow = MaterialLibrary.GetUnlit("Gun_HoloGlow", new Color(0.18f, 0.95f, 1.0f));
            Material goldGlow = MaterialLibrary.GetUnlit("Gun_GoldGlow", new Color(1.0f, 0.82f, 0.15f));

            muzzlePoint = null;
            sightPoint = null;
            magazinePart = null;

            switch (id)
            {
                case WeaponId.Pistol:
                    AddBox(root, "Frame", new Vector3(0f, 0f, 0.02f), new Vector3(0.036f, 0.032f, 0.20f), polymer, withColliders);
                    AddBox(root, "Slide", new Vector3(0f, 0.024f, 0.025f), new Vector3(0.038f, 0.030f, 0.21f), gunmetal, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.055f, -0.055f), new Vector3(0.032f, 0.095f, 0.044f), polymer, withColliders, new Vector3(14f, 0f, 0f));
                    magazinePart = AddBox(root, "Magazine", new Vector3(0f, -0.098f, -0.065f), new Vector3(0.026f, 0.035f, 0.036f), darkMetal, withColliders, new Vector3(14f, 0f, 0f)).transform;
                    AddBox(root, "Barrel", new Vector3(0f, 0.024f, 0.145f), new Vector3(0.018f, 0.018f, 0.04f), darkMetal, withColliders);
                    AddBox(root, "RearSightL", new Vector3(-0.009f, 0.043f, -0.068f), new Vector3(0.008f, 0.010f, 0.012f), darkMetal, withColliders);
                    AddBox(root, "RearSightR", new Vector3(0.009f, 0.043f, -0.068f), new Vector3(0.008f, 0.010f, 0.012f), darkMetal, withColliders);
                    AddBox(root, "RearDotL", new Vector3(-0.009f, 0.044f, -0.074f), new Vector3(0.003f, 0.003f, 0.002f), greenTritium, withColliders);
                    AddBox(root, "RearDotR", new Vector3(0.009f, 0.044f, -0.074f), new Vector3(0.003f, 0.003f, 0.002f), greenTritium, withColliders);
                    AddBox(root, "FrontPost", new Vector3(0f, 0.043f, 0.115f), new Vector3(0.004f, 0.011f, 0.012f), darkMetal, withColliders);
                    AddBox(root, "FrontFiber", new Vector3(0f, 0.0465f, 0.112f), new Vector3(0.0032f, 0.0032f, 0.006f), greenTritium, withColliders);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.0475f, 0.02f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.024f, 0.175f));
                    break;

                case WeaponId.HeavyPistol:
                    // Deagle .50: chunky chrome slide, long vented barrel, gold sights
                    AddBox(root, "Frame", new Vector3(0f, -0.002f, 0.04f), new Vector3(0.042f, 0.036f, 0.25f), darkMetal, withColliders);
                    AddBox(root, "HeavySlide", new Vector3(0f, 0.028f, 0.055f), new Vector3(0.044f, 0.038f, 0.28f), chrome, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.060f, -0.060f), new Vector3(0.036f, 0.105f, 0.048f), polymer, withColliders, new Vector3(16f, 0f, 0f));
                    magazinePart = AddBox(root, "Magazine", new Vector3(0f, -0.110f, -0.072f), new Vector3(0.030f, 0.040f, 0.042f), gunmetal, withColliders, new Vector3(16f, 0f, 0f)).transform;
                    AddBox(root, "RibAccent", new Vector3(0f, 0.049f, 0.09f), new Vector3(0.020f, 0.006f, 0.14f), accent, withColliders);
                    AddBox(root, "RearSightL", new Vector3(-0.010f, 0.053f, -0.072f), new Vector3(0.009f, 0.011f, 0.012f), darkMetal, withColliders);
                    AddBox(root, "RearSightR", new Vector3(0.010f, 0.053f, -0.072f), new Vector3(0.009f, 0.011f, 0.012f), darkMetal, withColliders);
                    AddBox(root, "FrontBlade", new Vector3(0f, 0.055f, 0.175f), new Vector3(0.0045f, 0.012f, 0.012f), goldGlow, withColliders);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.056f, 0.03f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.028f, 0.21f));
                    break;

                case WeaponId.SMG:
                    AddBox(root, "Receiver", new Vector3(0f, 0.015f, 0.02f), new Vector3(0.046f, 0.055f, 0.27f), darkMetal, withColliders);
                    AddBox(root, "Shroud", new Vector3(0f, 0.018f, 0.19f), new Vector3(0.038f, 0.042f, 0.12f), gunmetal, withColliders);
                    AddCyl(root, "Barrel", new Vector3(0f, 0.018f, 0.28f), new Vector3(0.020f, 0.07f, 0.020f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "Grip", new Vector3(0f, -0.052f, -0.04f), new Vector3(0.034f, 0.095f, 0.042f), polymer, withColliders, new Vector3(15f, 0f, 0f));
                    magazinePart = AddBox(root, "Magazine", new Vector3(0f, -0.085f, 0.095f), new Vector3(0.026f, 0.14f, 0.034f), gunmetal, withColliders, new Vector3(-10f, 0f, 0f)).transform;
                    AddBox(root, "FoldStock", new Vector3(0f, 0.018f, -0.17f), new Vector3(0.026f, 0.022f, 0.13f), polymer, withColliders);
                    AddBox(root, "AccentStrip", new Vector3(0f, 0.035f, 0.15f), new Vector3(0.048f, 0.008f, 0.07f), accent, withColliders);
                    AddHoloSight(root, new Vector3(0f, 0.068f, 0.022f), darkMetal, gunmetal, holoGlow, withColliders, out sightPoint);
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.018f, 0.36f));
                    break;

                case WeaponId.BurstSMG:
                    // Vector-9 PDW: integrated suppressor + angled magwell + holo sight
                    AddBox(root, "UpperBody", new Vector3(0f, 0.020f, 0.03f), new Vector3(0.048f, 0.058f, 0.26f), polymer, withColliders);
                    AddBox(root, "LowerWell", new Vector3(0f, -0.028f, 0.09f), new Vector3(0.042f, 0.060f, 0.09f), darkMetal, withColliders);
                    AddCyl(root, "Suppressor", new Vector3(0f, 0.016f, 0.26f), new Vector3(0.038f, 0.12f, 0.038f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "Grip", new Vector3(0f, -0.052f, -0.045f), new Vector3(0.034f, 0.095f, 0.042f), polymer, withColliders, new Vector3(14f, 0f, 0f));
                    magazinePart = AddBox(root, "Magazine", new Vector3(0f, -0.095f, 0.095f), new Vector3(0.026f, 0.135f, 0.036f), gunmetal, withColliders, new Vector3(18f, 0f, 0f)).transform;
                    AddBox(root, "Stock", new Vector3(0f, 0.018f, -0.175f), new Vector3(0.032f, 0.050f, 0.16f), polymer, withColliders);
                    AddBox(root, "AccentStrip", new Vector3(0f, 0.028f, 0.18f), new Vector3(0.042f, 0.008f, 0.09f), accent, withColliders);
                    AddHoloSight(root, new Vector3(0f, 0.072f, 0.03f), darkMetal, gunmetal, holoGlow, withColliders, out sightPoint);
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.016f, 0.39f));
                    break;

                case WeaponId.Shotgun:
                    AddBox(root, "Receiver", new Vector3(0f, 0.015f, 0.03f), new Vector3(0.056f, 0.068f, 0.28f), gunmetal, withColliders);
                    AddCyl(root, "MainBarrel", new Vector3(0f, 0.032f, 0.34f), new Vector3(0.026f, 0.20f, 0.026f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddCyl(root, "UnderTube", new Vector3(0f, 0.000f, 0.30f), new Vector3(0.022f, 0.16f, 0.022f), gunmetal, withColliders, new Vector3(90f, 0f, 0f));
                    magazinePart = AddBox(root, "PumpForend", new Vector3(0f, -0.004f, 0.27f), new Vector3(0.052f, 0.048f, 0.15f), accent, withColliders).transform;
                    AddBox(root, "Stock", new Vector3(0f, -0.005f, -0.21f), new Vector3(0.044f, 0.082f, 0.22f), polymer, withColliders, new Vector3(5f, 0f, 0f));
                    AddBox(root, "Grip", new Vector3(0f, -0.048f, -0.05f), new Vector3(0.038f, 0.085f, 0.046f), polymer, withColliders, new Vector3(20f, 0f, 0f));
                    AddBox(root, "GhostWingL", new Vector3(-0.013f, 0.058f, -0.04f), new Vector3(0.004f, 0.018f, 0.018f), darkMetal, withColliders);
                    AddBox(root, "GhostWingR", new Vector3(0.013f, 0.058f, -0.04f), new Vector3(0.004f, 0.018f, 0.018f), darkMetal, withColliders);
                    AddBox(root, "FrontBeadBase", new Vector3(0f, 0.048f, 0.50f), new Vector3(0.006f, 0.010f, 0.014f), darkMetal, withColliders);
                    AddBox(root, "FrontBeadGlow", new Vector3(0f, 0.056f, 0.50f), new Vector3(0.0045f, 0.0045f, 0.008f), accent, withColliders);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.059f, 0.04f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.032f, 0.55f));
                    break;

                case WeaponId.AutoShotgun:
                    // Sweeper-12: drum magazine + heavy shroud + reflex sight
                    AddBox(root, "Receiver", new Vector3(0f, 0.018f, 0.04f), new Vector3(0.062f, 0.072f, 0.34f), darkMetal, withColliders);
                    AddBox(root, "Shroud", new Vector3(0f, 0.020f, 0.30f), new Vector3(0.054f, 0.056f, 0.18f), gunmetal, withColliders);
                    AddCyl(root, "Barrel", new Vector3(0f, 0.024f, 0.44f), new Vector3(0.030f, 0.08f, 0.030f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "Stock", new Vector3(0f, 0.008f, -0.22f), new Vector3(0.046f, 0.082f, 0.20f), polymer, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.052f, -0.05f), new Vector3(0.038f, 0.090f, 0.046f), polymer, withColliders, new Vector3(16f, 0f, 0f));
                    magazinePart = AddCyl(root, "DrumMag", new Vector3(0f, -0.072f, 0.12f), new Vector3(0.115f, 0.038f, 0.115f), accent, withColliders, new Vector3(90f, 0f, 0f)).transform;
                    AddRedDotSight(root, new Vector3(0f, 0.078f, 0.05f), darkMetal, gunmetal, redDotGlow, withColliders, out sightPoint);
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.024f, 0.53f));
                    break;

                case WeaponId.AssaultRifle:
                    AddBox(root, "UpperReceiver", new Vector3(0f, 0.02f, 0.04f), new Vector3(0.050f, 0.062f, 0.34f), darkMetal, withColliders);
                    AddBox(root, "Handguard", new Vector3(0f, 0.022f, 0.29f), new Vector3(0.046f, 0.054f, 0.22f), woodOrTan, withColliders);
                    AddCyl(root, "Barrel", new Vector3(0f, 0.022f, 0.48f), new Vector3(0.018f, 0.10f, 0.018f), gunmetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "Stock", new Vector3(0f, 0.010f, -0.22f), new Vector3(0.038f, 0.075f, 0.20f), polymer, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.052f, -0.045f), new Vector3(0.034f, 0.095f, 0.042f), polymer, withColliders, new Vector3(16f, 0f, 0f));
                    magazinePart = AddBox(root, "Magazine", new Vector3(0f, -0.075f, 0.10f), new Vector3(0.030f, 0.135f, 0.052f), gunmetal, withColliders, new Vector3(14f, 0f, 0f)).transform;
                    AddBox(root, "SideAccent", new Vector3(0f, 0.032f, 0.28f), new Vector3(0.050f, 0.010f, 0.12f), accent, withColliders);
                    AddRedDotSight(root, new Vector3(0f, 0.078f, 0.045f), darkMetal, gunmetal, redDotGlow, withColliders, out sightPoint);
                    AddBox(root, "FrontRingPost", new Vector3(0f, 0.058f, 0.37f), new Vector3(0.003f, 0.016f, 0.008f), darkMetal, withColliders);
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.022f, 0.59f));
                    break;

                case WeaponId.LMG:
                    // Titan LMG: wide vented shroud, bipod legs, big ammo box magazine, green holo optic
                    AddBox(root, "Receiver", new Vector3(0f, 0.022f, 0.05f), new Vector3(0.068f, 0.074f, 0.38f), darkMetal, withColliders);
                    AddBox(root, "HeatShroud", new Vector3(0f, 0.024f, 0.34f), new Vector3(0.058f, 0.058f, 0.24f), gunmetal, withColliders);
                    AddCyl(root, "HeavyBarrel", new Vector3(0f, 0.026f, 0.56f), new Vector3(0.024f, 0.12f, 0.024f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "CarryHandle", new Vector3(0.032f, 0.058f, 0.18f), new Vector3(0.012f, 0.012f, 0.14f), gunmetal, withColliders);
                    AddBox(root, "HeavyStock", new Vector3(0f, 0.008f, -0.24f), new Vector3(0.048f, 0.088f, 0.22f), polymer, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.054f, -0.06f), new Vector3(0.036f, 0.095f, 0.044f), polymer, withColliders, new Vector3(15f, 0f, 0f));
                    magazinePart = AddBox(root, "AmmoBox", new Vector3(0f, -0.076f, 0.11f), new Vector3(0.092f, 0.105f, 0.115f), accent, withColliders).transform;
                    AddHoloSight(root, new Vector3(0f, 0.084f, 0.03f), darkMetal, gunmetal, greenTritium, withColliders, out sightPoint);
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.026f, 0.69f));
                    break;

                case WeaponId.DMR:
                    // Valkyrie DMR: sleek marksman rifle with tan chassis + mid-range illuminated prism optic
                    AddBox(root, "Receiver", new Vector3(0f, 0.020f, 0.05f), new Vector3(0.048f, 0.060f, 0.38f), gunmetal, withColliders);
                    AddBox(root, "Handguard", new Vector3(0f, 0.024f, 0.34f), new Vector3(0.044f, 0.048f, 0.24f), darkMetal, withColliders);
                    AddCyl(root, "PrecisionBarrel", new Vector3(0f, 0.026f, 0.58f), new Vector3(0.019f, 0.15f, 0.019f), chrome, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "DmrStock", new Vector3(0f, 0.008f, -0.24f), new Vector3(0.040f, 0.080f, 0.22f), woodOrTan, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.052f, -0.06f), new Vector3(0.034f, 0.094f, 0.042f), polymer, withColliders, new Vector3(15f, 0f, 0f));
                    magazinePart = AddBox(root, "Magazine", new Vector3(0f, -0.064f, 0.09f), new Vector3(0.028f, 0.095f, 0.060f), darkMetal, withColliders, new Vector3(8f, 0f, 0f)).transform;
                    AddBox(root, "SideAccent", new Vector3(0f, 0.030f, 0.32f), new Vector3(0.046f, 0.008f, 0.16f), accent, withColliders);
                    AddRedDotSight(root, new Vector3(0f, 0.078f, 0.04f), darkMetal, gunmetal, holoGlow, withColliders, out sightPoint);
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.026f, 0.74f));
                    break;

                case WeaponId.Sniper:
                    AddBox(root, "Chassis", new Vector3(0f, 0.012f, 0.06f), new Vector3(0.052f, 0.062f, 0.42f), darkMetal, withColliders);
                    AddCyl(root, "LongBarrel", new Vector3(0f, 0.028f, 0.52f), new Vector3(0.020f, 0.28f, 0.020f), gunmetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "MuzzleBrake", new Vector3(0f, 0.028f, 0.81f), new Vector3(0.034f, 0.030f, 0.055f), darkMetal, withColliders);
                    AddBox(root, "PrecisionStock", new Vector3(0f, 0.005f, -0.26f), new Vector3(0.042f, 0.085f, 0.24f), polymer, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.050f, -0.07f), new Vector3(0.034f, 0.092f, 0.042f), polymer, withColliders, new Vector3(14f, 0f, 0f));
                    magazinePart = AddBox(root, "Magazine", new Vector3(0f, -0.045f, 0.08f), new Vector3(0.030f, 0.068f, 0.070f), gunmetal, withColliders).transform;
                    AddCyl(root, "ScopeTube", new Vector3(0f, 0.078f, 0.06f), new Vector3(0.038f, 0.14f, 0.038f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddCyl(root, "ScopeBell", new Vector3(0f, 0.078f, 0.21f), new Vector3(0.050f, 0.035f, 0.050f), gunmetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddCyl(root, "ScopeLens", new Vector3(0f, 0.078f, 0.245f), new Vector3(0.042f, 0.005f, 0.042f), lens, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "RailAccent", new Vector3(0f, 0.046f, 0.22f), new Vector3(0.054f, 0.008f, 0.18f), accent, withColliders);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.078f, 0.04f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.028f, 0.85f));
                    break;

                case WeaponId.Katana:
                    // Oni Katana: wrapped handle (tsuka), gold guard (tsuba), long curved steel blade + crimson edge accent
                    AddCyl(root, "GripTsuka", new Vector3(0f, -0.05f, -0.06f), new Vector3(0.032f, 0.14f, 0.038f), polymer, withColliders, new Vector3(68f, 0f, 0f));
                    AddCyl(root, "TsubaGuard", new Vector3(0f, 0.01f, 0.06f), new Vector3(0.088f, 0.008f, 0.088f), goldGlow, withColliders, new Vector3(68f, 0f, 0f));
                    AddBox(root, "BladeBase", new Vector3(0f, 0.13f, 0.34f), new Vector3(0.010f, 0.036f, 0.56f), chrome, withColliders, new Vector3(-22f, 0f, 0f));
                    AddBox(root, "BladeTip", new Vector3(0f, 0.26f, 0.67f), new Vector3(0.008f, 0.030f, 0.20f), chrome, withColliders, new Vector3(-26f, 0f, 0f));
                    AddBox(root, "BladeAccent", new Vector3(0f, 0.12f, 0.34f), new Vector3(0.012f, 0.008f, 0.54f), accent, withColliders, new Vector3(-22f, 0f, 0f));
                    magazinePart = AddAnchor(root, "Magazine", Vector3.zero);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.06f, 0.05f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.28f, 0.74f));
                    break;

                case WeaponId.RPG:
                    // RPG-7V Shoulder-Fired Rocket Launcher with wooden heatshield, front/rear grips & PG-7 warhead
                    Material rpgTube = MaterialLibrary.GetPbrNormalTint("Gun_RpgOlive", new Color(0.22f, 0.27f, 0.18f), "blue_metal_plate", new Vector2(2f, 2f), 0.45f, 0.44f);
                    AddCyl(root, "LaunchTube", new Vector3(0f, 0.04f, -0.02f), new Vector3(0.072f, 0.42f, 0.072f), rpgTube, withColliders, new Vector3(90f, 0f, 0f));
                    AddCyl(root, "HeatShield", new Vector3(0f, 0.04f, -0.08f), new Vector3(0.084f, 0.18f, 0.084f), woodOrTan, withColliders, new Vector3(90f, 0f, 0f));
                    AddCyl(root, "ExhaustBell", new Vector3(0f, 0.04f, -0.44f), new Vector3(0.096f, 0.06f, 0.096f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddCyl(root, "MuzzleCollar", new Vector3(0f, 0.04f, 0.38f), new Vector3(0.084f, 0.03f, 0.084f), gunmetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "TriggerGrip", new Vector3(0f, -0.05f, 0.10f), new Vector3(0.036f, 0.10f, 0.044f), woodOrTan, withColliders, new Vector3(14f, 0f, 0f));
                    AddBox(root, "FrontGrip", new Vector3(0f, -0.045f, -0.04f), new Vector3(0.034f, 0.085f, 0.040f), polymer, withColliders, new Vector3(-8f, 0f, 0f));
                    AddBox(root, "RpgSightMount", new Vector3(-0.046f, 0.065f, 0.16f), new Vector3(0.014f, 0.045f, 0.06f), darkMetal, withColliders);
                    AddBox(root, "RpgSightPost", new Vector3(-0.046f, 0.098f, 0.34f), new Vector3(0.006f, 0.038f, 0.008f), darkMetal, withColliders);
                    AddBox(root, "RpgSightDot", new Vector3(-0.046f, 0.112f, 0.16f), new Vector3(0.004f, 0.004f, 0.003f), accent, withColliders);
                    // Warhead seated at front muzzle (slides forward/replaces on reload)
                    Transform warheadRoot = AddAnchor(root, "Magazine", new Vector3(0f, 0.04f, 0.45f));
                    AddCyl(warheadRoot.gameObject, "WarheadBody", new Vector3(0f, 0f, 0.05f), new Vector3(0.105f, 0.09f, 0.105f), rpgTube, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(warheadRoot.gameObject, "WarheadTipAccent", new Vector3(0f, 0f, 0.13f), new Vector3(0.045f, 0.045f, 0.07f), accent, withColliders);
                    magazinePart = warheadRoot;
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(-0.046f, 0.112f, 0.10f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.04f, 0.62f));
                    break;
            }

            return root;
        }

        private static void AddHoloSight(GameObject root, Vector3 center, Material darkMetal, Material gunmetal, Material glow, bool withColliders, out Transform sightPoint)
        {
            AddBox(root, "HoloBase", new Vector3(center.x, center.y - 0.022f, center.z), new Vector3(0.038f, 0.008f, 0.058f), darkMetal, withColliders);
            AddBox(root, "HoloPostL", new Vector3(center.x - 0.017f, center.y, center.z), new Vector3(0.004f, 0.038f, 0.052f), gunmetal, withColliders);
            AddBox(root, "HoloPostR", new Vector3(center.x + 0.017f, center.y, center.z), new Vector3(0.004f, 0.038f, 0.052f), gunmetal, withColliders);
            AddBox(root, "HoloTop", new Vector3(center.x, center.y + 0.020f, center.z), new Vector3(0.038f, 0.004f, 0.052f), gunmetal, withColliders);
            AddBox(root, "HoloDot", center, new Vector3(0.0024f, 0.0024f, 0.002f), glow, withColliders);
            AddBox(root, "HoloTickL", new Vector3(center.x - 0.006f, center.y, center.z), new Vector3(0.004f, 0.0012f, 0.002f), glow, withColliders);
            AddBox(root, "HoloTickR", new Vector3(center.x + 0.006f, center.y, center.z), new Vector3(0.004f, 0.0012f, 0.002f), glow, withColliders);
            sightPoint = AddAnchor(root, "SightPoint", center);
        }

        private static void AddRedDotSight(GameObject root, Vector3 center, Material darkMetal, Material gunmetal, Material glow, bool withColliders, out Transform sightPoint)
        {
            AddBox(root, "OpticRiser", new Vector3(center.x, center.y - 0.022f, center.z), new Vector3(0.036f, 0.012f, 0.085f), darkMetal, withColliders);
            AddBox(root, "OpticSideL", new Vector3(center.x - 0.018f, center.y, center.z), new Vector3(0.0045f, 0.036f, 0.075f), gunmetal, withColliders);
            AddBox(root, "OpticSideR", new Vector3(center.x + 0.018f, center.y, center.z), new Vector3(0.0045f, 0.036f, 0.075f), gunmetal, withColliders);
            AddBox(root, "OpticTop", new Vector3(center.x, center.y + 0.019f, center.z), new Vector3(0.040f, 0.0045f, 0.075f), darkMetal, withColliders);
            AddBox(root, "RedDot", center, new Vector3(0.0024f, 0.0024f, 0.002f), glow, withColliders);
            AddBox(root, "RedTickB", new Vector3(center.x, center.y - 0.008f, center.z), new Vector3(0.0012f, 0.006f, 0.002f), glow, withColliders);
            sightPoint = AddAnchor(root, "SightPoint", center);
        }

        private static Transform AddAnchor(GameObject root, string name, Vector3 localPos)
        {
            var anchor = new GameObject(name);
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = localPos;
            return anchor.transform;
        }

        private static GameObject AddBox(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, bool keepCollider, Vector3 euler = default)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = pos;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = scale;
            Renderer r = part.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            if (!keepCollider && scale.sqrMagnitude < 0.008f)
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!keepCollider) RemoveColliderSafe(part);
            return part;
        }

        private static GameObject AddCyl(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, bool keepCollider, Vector3 euler = default)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            part.name = name;
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = pos;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = scale;
            Renderer r = part.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            if (!keepCollider && scale.sqrMagnitude < 0.008f)
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!keepCollider) RemoveColliderSafe(part);
            return part;
        }

        private static void RemoveColliderSafe(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }
    }
}
