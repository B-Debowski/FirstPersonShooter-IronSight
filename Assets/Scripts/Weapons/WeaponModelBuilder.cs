using IronSight.Core;
using UnityEngine;

namespace IronSight.Weapons
{
    /// <summary>
    /// Procedurally constructs distinct, multi-part 3D gun models for all 5 weapons,
    /// including functional open iron/holographic/red-dot sights aligned with SightPoint
    /// so aiming down sights (RMB) genuinely frames the target.
    /// </summary>
    public static class WeaponModelBuilder
    {
        public static GameObject BuildModel(WeaponId id, bool withColliders, out Transform muzzlePoint)
        {
            return BuildModel(id, withColliders, out muzzlePoint, out _);
        }

        public static GameObject BuildModel(WeaponId id, bool withColliders, out Transform muzzlePoint, out Transform sightPoint)
        {
            var root = new GameObject($"GunModel_{id}");
            Material darkMetal = MaterialLibrary.GetSolid("Gun_DarkMetal", new Color(0.14f, 0.15f, 0.17f), 0.72f, 0.55f);
            Material gunmetal = MaterialLibrary.GetSolid("Gun_Steel", new Color(0.28f, 0.30f, 0.34f), 0.80f, 0.62f);
            Material polymer = MaterialLibrary.GetSolid("Gun_Polymer", new Color(0.08f, 0.08f, 0.09f), 0.1f, 0.25f);
            Material woodOrTan = MaterialLibrary.GetSolid("Gun_Tan", new Color(0.46f, 0.36f, 0.24f), 0.12f, 0.30f);
            Material accent = MaterialLibrary.GetSolid(
                "Gun_Accent_" + id,
                WeaponDatabase.Get(id).AccentColor,
                0.35f,
                0.65f,
                WeaponDatabase.Get(id).AccentColor * 0.65f);
            Material lens = MaterialLibrary.GetSolid("Gun_Lens", new Color(0.15f, 0.45f, 0.75f), 0.9f, 0.95f, new Color(0.08f, 0.28f, 0.45f));
            Material redDotGlow = MaterialLibrary.GetUnlit("Gun_RedDotGlow", new Color(1.0f, 0.16f, 0.14f));
            Material greenTritium = MaterialLibrary.GetUnlit("Gun_GreenTritium", new Color(0.22f, 1.0f, 0.38f));
            Material holoGlow = MaterialLibrary.GetUnlit("Gun_HoloGlow", new Color(0.18f, 0.95f, 1.0f));

            muzzlePoint = null;
            sightPoint = null;

            switch (id)
            {
                case WeaponId.Pistol:
                    // Slide & frame
                    AddBox(root, "Frame", new Vector3(0f, 0f, 0.02f), new Vector3(0.036f, 0.032f, 0.20f), polymer, withColliders);
                    AddBox(root, "Slide", new Vector3(0f, 0.024f, 0.025f), new Vector3(0.038f, 0.030f, 0.21f), gunmetal, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.055f, -0.055f), new Vector3(0.032f, 0.095f, 0.044f), polymer, withColliders, new Vector3(14f, 0f, 0f));
                    AddBox(root, "Barrel", new Vector3(0f, 0.024f, 0.145f), new Vector3(0.018f, 0.018f, 0.04f), darkMetal, withColliders);
                    // Open tritium iron sights (rear notch + glowing front blade)
                    AddBox(root, "RearSightL", new Vector3(-0.009f, 0.043f, -0.068f), new Vector3(0.008f, 0.010f, 0.012f), darkMetal, withColliders);
                    AddBox(root, "RearSightR", new Vector3(0.009f, 0.043f, -0.068f), new Vector3(0.008f, 0.010f, 0.012f), darkMetal, withColliders);
                    AddBox(root, "RearDotL", new Vector3(-0.009f, 0.044f, -0.074f), new Vector3(0.003f, 0.003f, 0.002f), greenTritium, withColliders);
                    AddBox(root, "RearDotR", new Vector3(0.009f, 0.044f, -0.074f), new Vector3(0.003f, 0.003f, 0.002f), greenTritium, withColliders);
                    AddBox(root, "FrontPost", new Vector3(0f, 0.043f, 0.115f), new Vector3(0.004f, 0.011f, 0.012f), darkMetal, withColliders);
                    AddBox(root, "FrontFiber", new Vector3(0f, 0.0465f, 0.112f), new Vector3(0.0032f, 0.0032f, 0.006f), greenTritium, withColliders);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.0475f, 0.02f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.024f, 0.175f));
                    break;

                case WeaponId.SMG:
                    // Compact high-RPM tactical SMG with open Holographic Reflex Sight
                    AddBox(root, "Receiver", new Vector3(0f, 0.015f, 0.02f), new Vector3(0.046f, 0.055f, 0.27f), darkMetal, withColliders);
                    AddBox(root, "Shroud", new Vector3(0f, 0.018f, 0.19f), new Vector3(0.038f, 0.042f, 0.12f), gunmetal, withColliders);
                    AddCyl(root, "Barrel", new Vector3(0f, 0.018f, 0.28f), new Vector3(0.020f, 0.07f, 0.020f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "Grip", new Vector3(0f, -0.052f, -0.04f), new Vector3(0.034f, 0.095f, 0.042f), polymer, withColliders, new Vector3(15f, 0f, 0f));
                    AddBox(root, "ExtMag", new Vector3(0f, -0.085f, 0.095f), new Vector3(0.026f, 0.14f, 0.034f), gunmetal, withColliders, new Vector3(-10f, 0f, 0f));
                    AddBox(root, "FoldStock", new Vector3(0f, 0.018f, -0.17f), new Vector3(0.026f, 0.022f, 0.13f), polymer, withColliders);
                    AddBox(root, "AccentStrip", new Vector3(0f, 0.035f, 0.15f), new Vector3(0.048f, 0.008f, 0.07f), accent, withColliders);
                    // Open Holo Sight Window (no solid center block!)
                    AddBox(root, "HoloBase", new Vector3(0f, 0.046f, 0.02f), new Vector3(0.038f, 0.008f, 0.058f), darkMetal, withColliders);
                    AddBox(root, "HoloPostL", new Vector3(-0.017f, 0.068f, 0.02f), new Vector3(0.004f, 0.038f, 0.052f), gunmetal, withColliders);
                    AddBox(root, "HoloPostR", new Vector3(0.017f, 0.068f, 0.02f), new Vector3(0.004f, 0.038f, 0.052f), gunmetal, withColliders);
                    AddBox(root, "HoloTop", new Vector3(0f, 0.088f, 0.02f), new Vector3(0.038f, 0.004f, 0.052f), gunmetal, withColliders);
                    AddBox(root, "HoloDot", new Vector3(0f, 0.068f, 0.022f), new Vector3(0.0024f, 0.0024f, 0.002f), holoGlow, withColliders);
                    AddBox(root, "HoloTickL", new Vector3(-0.006f, 0.068f, 0.022f), new Vector3(0.004f, 0.0012f, 0.002f), holoGlow, withColliders);
                    AddBox(root, "HoloTickR", new Vector3(0.006f, 0.068f, 0.022f), new Vector3(0.004f, 0.0012f, 0.002f), holoGlow, withColliders);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.068f, 0.022f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.018f, 0.36f));
                    break;

                case WeaponId.AssaultRifle:
                    // VX-47 Carbine with open-aperture Red-Dot Optic
                    AddBox(root, "UpperReceiver", new Vector3(0f, 0.02f, 0.04f), new Vector3(0.050f, 0.062f, 0.34f), darkMetal, withColliders);
                    AddBox(root, "Handguard", new Vector3(0f, 0.022f, 0.29f), new Vector3(0.046f, 0.054f, 0.22f), woodOrTan, withColliders);
                    AddCyl(root, "Barrel", new Vector3(0f, 0.022f, 0.48f), new Vector3(0.018f, 0.10f, 0.018f), gunmetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "Stock", new Vector3(0f, 0.010f, -0.22f), new Vector3(0.038f, 0.075f, 0.20f), polymer, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.052f, -0.045f), new Vector3(0.034f, 0.095f, 0.042f), polymer, withColliders, new Vector3(16f, 0f, 0f));
                    AddBox(root, "Magazine", new Vector3(0f, -0.075f, 0.10f), new Vector3(0.030f, 0.135f, 0.052f), gunmetal, withColliders, new Vector3(14f, 0f, 0f));
                    AddBox(root, "SideAccent", new Vector3(0f, 0.032f, 0.28f), new Vector3(0.050f, 0.010f, 0.12f), accent, withColliders);
                    // Open Red-Dot Sight Housing (clear window with floating red reticle)
                    AddBox(root, "OpticRiser", new Vector3(0f, 0.056f, 0.04f), new Vector3(0.036f, 0.012f, 0.085f), darkMetal, withColliders);
                    AddBox(root, "OpticSideL", new Vector3(-0.018f, 0.078f, 0.04f), new Vector3(0.0045f, 0.036f, 0.075f), gunmetal, withColliders);
                    AddBox(root, "OpticSideR", new Vector3(0.018f, 0.078f, 0.04f), new Vector3(0.0045f, 0.036f, 0.075f), gunmetal, withColliders);
                    AddBox(root, "OpticTop", new Vector3(0f, 0.097f, 0.04f), new Vector3(0.040f, 0.0045f, 0.075f), darkMetal, withColliders);
                    AddBox(root, "RedDot", new Vector3(0f, 0.078f, 0.045f), new Vector3(0.0024f, 0.0024f, 0.002f), redDotGlow, withColliders);
                    AddBox(root, "RedTickB", new Vector3(0f, 0.070f, 0.045f), new Vector3(0.0012f, 0.006f, 0.002f), redDotGlow, withColliders);
                    AddBox(root, "FrontRingPost", new Vector3(0f, 0.058f, 0.37f), new Vector3(0.003f, 0.016f, 0.008f), darkMetal, withColliders);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.078f, 0.045f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.022f, 0.59f));
                    break;

                case WeaponId.Shotgun:
                    // Breacher-12 with Ghost-Ring open sight & glowing orange front bead
                    AddBox(root, "Receiver", new Vector3(0f, 0.015f, 0.03f), new Vector3(0.056f, 0.068f, 0.28f), gunmetal, withColliders);
                    AddCyl(root, "MainBarrel", new Vector3(0f, 0.032f, 0.34f), new Vector3(0.026f, 0.20f, 0.026f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddCyl(root, "UnderTube", new Vector3(0f, 0.000f, 0.30f), new Vector3(0.022f, 0.16f, 0.022f), gunmetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "PumpForend", new Vector3(0f, -0.004f, 0.27f), new Vector3(0.052f, 0.048f, 0.15f), accent, withColliders);
                    AddBox(root, "Stock", new Vector3(0f, -0.005f, -0.21f), new Vector3(0.044f, 0.082f, 0.22f), polymer, withColliders, new Vector3(5f, 0f, 0f));
                    AddBox(root, "Grip", new Vector3(0f, -0.048f, -0.05f), new Vector3(0.038f, 0.085f, 0.046f), polymer, withColliders, new Vector3(20f, 0f, 0f));
                    // Ghost-ring rear ears + front glowing bead
                    AddBox(root, "GhostWingL", new Vector3(-0.013f, 0.058f, -0.04f), new Vector3(0.004f, 0.018f, 0.018f), darkMetal, withColliders);
                    AddBox(root, "GhostWingR", new Vector3(0.013f, 0.058f, -0.04f), new Vector3(0.004f, 0.018f, 0.018f), darkMetal, withColliders);
                    AddBox(root, "FrontBeadBase", new Vector3(0f, 0.048f, 0.50f), new Vector3(0.006f, 0.010f, 0.014f), darkMetal, withColliders);
                    AddBox(root, "FrontBeadGlow", new Vector3(0f, 0.056f, 0.50f), new Vector3(0.0045f, 0.0045f, 0.008f), accent, withColliders);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.059f, 0.04f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.032f, 0.55f));
                    break;

                case WeaponId.Sniper:
                    // Longshot Mk.II precision chassis + fluted barrel + telescopic scope
                    AddBox(root, "Chassis", new Vector3(0f, 0.012f, 0.06f), new Vector3(0.052f, 0.062f, 0.42f), darkMetal, withColliders);
                    AddCyl(root, "LongBarrel", new Vector3(0f, 0.028f, 0.52f), new Vector3(0.020f, 0.28f, 0.020f), gunmetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "MuzzleBrake", new Vector3(0f, 0.028f, 0.81f), new Vector3(0.034f, 0.030f, 0.055f), darkMetal, withColliders);
                    AddBox(root, "PrecisionStock", new Vector3(0f, 0.005f, -0.26f), new Vector3(0.042f, 0.085f, 0.24f), polymer, withColliders);
                    AddBox(root, "Grip", new Vector3(0f, -0.050f, -0.07f), new Vector3(0.034f, 0.092f, 0.042f), polymer, withColliders, new Vector3(14f, 0f, 0f));
                    AddBox(root, "Mag", new Vector3(0f, -0.045f, 0.08f), new Vector3(0.030f, 0.068f, 0.070f), gunmetal, withColliders);
                    AddCyl(root, "ScopeTube", new Vector3(0f, 0.078f, 0.06f), new Vector3(0.038f, 0.14f, 0.038f), darkMetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddCyl(root, "ScopeBell", new Vector3(0f, 0.078f, 0.21f), new Vector3(0.050f, 0.035f, 0.050f), gunmetal, withColliders, new Vector3(90f, 0f, 0f));
                    AddCyl(root, "ScopeLens", new Vector3(0f, 0.078f, 0.245f), new Vector3(0.042f, 0.005f, 0.042f), lens, withColliders, new Vector3(90f, 0f, 0f));
                    AddBox(root, "RailAccent", new Vector3(0f, 0.046f, 0.22f), new Vector3(0.054f, 0.008f, 0.18f), accent, withColliders);
                    sightPoint = AddAnchor(root, "SightPoint", new Vector3(0f, 0.078f, 0.04f));
                    muzzlePoint = AddAnchor(root, "MuzzlePoint", new Vector3(0f, 0.028f, 0.85f));
                    break;
            }

            return root;
        }

        private static Transform AddAnchor(GameObject root, string name, Vector3 localPos)
        {
            var anchor = new GameObject(name);
            anchor.transform.SetParent(root.transform, false);
            anchor.transform.localPosition = localPos;
            return anchor.transform;
        }

        private static void AddBox(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, bool keepCollider, Vector3 euler = default)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = pos;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) RemoveColliderSafe(part);
        }

        private static void AddCyl(GameObject parent, string name, Vector3 pos, Vector3 scale, Material mat, bool keepCollider, Vector3 euler = default)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            part.name = name;
            part.transform.SetParent(parent.transform, false);
            part.transform.localPosition = pos;
            part.transform.localRotation = Quaternion.Euler(euler);
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) RemoveColliderSafe(part);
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
