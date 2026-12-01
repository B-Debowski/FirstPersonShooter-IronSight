using System.Collections.Generic;
using IronSight.Core;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.Map
{
    public struct SpawnPointData
    {
        public Vector3 Position;
        public float Yaw;
    }

    /// <summary>
    /// Constructs the expanded 104m x 104m tactical arena ("IronSight Riverfront"):
    /// central river channel with animated flowing water, main central bridge + 2 flank bridges,
    /// trees, bushes & riverside reeds, north sniper tower, south CQB crate warehouse,
    /// east generator yard, west bunker catwalk, 12 spawn points, and 8 distinct WeaponSpawners.
    /// </summary>
    public static class ArenaMapBuilder
    {
        public static readonly List<SpawnPointData> SpawnPoints = new List<SpawnPointData>();
        public static readonly List<Vector3> WaypointList = new List<Vector3>();

        private static GameObject _mapRoot;

        public static void BuildArena()
        {
            if (_mapRoot != null)
            {
                if (Application.isPlaying) Object.Destroy(_mapRoot);
                else Object.DestroyImmediate(_mapRoot);
            }
            SpawnPoints.Clear();
            WaypointList.Clear();
            WeaponSpawner.AllSpawners.Clear();

            _mapRoot = new GameObject("IronSightArena");

            Material floorMat = MaterialLibrary.GetGridFloor();
            Material grassBankMat = MaterialLibrary.GetSolid("Arena_GrassBank", new Color(0.22f, 0.34f, 0.20f), 0.04f, 0.20f);
            Material riverBedMat = MaterialLibrary.GetSolid("Arena_RiverBed", new Color(0.24f, 0.23f, 0.20f), 0.05f, 0.22f);
            Material waterMat = MaterialLibrary.GetWaterMaterial();
            Material wallMat = MaterialLibrary.GetConcreteWall();
            Material darkStructMat = MaterialLibrary.GetSolid("Arena_DarkSteel", new Color(0.18f, 0.20f, 0.24f), 0.45f, 0.45f);
            Material platformMat = MaterialLibrary.GetSolid("Arena_Platform", new Color(0.28f, 0.30f, 0.34f), 0.2f, 0.35f);
            Material bridgeWoodMat = MaterialLibrary.GetSolid("Arena_BridgeWood", new Color(0.42f, 0.29f, 0.17f), 0.08f, 0.25f);
            Material crateOrange = MaterialLibrary.GetCrateMaterial(new Color(0.76f, 0.46f, 0.18f), "Orange");
            Material crateTeal = MaterialLibrary.GetCrateMaterial(new Color(0.20f, 0.46f, 0.54f), "Teal");
            Material crateOlive = MaterialLibrary.GetCrateMaterial(new Color(0.32f, 0.40f, 0.26f), "Olive");
            Material hazardMat = MaterialLibrary.GetHazardMaterial();
            Material neonCyan = MaterialLibrary.GetSolid("Arena_NeonCyan", new Color(0.1f, 0.8f, 1.0f), 0.2f, 0.8f, new Color(0.1f, 0.7f, 1.0f) * 1.4f);
            Material neonAmber = MaterialLibrary.GetSolid("Arena_NeonAmber", new Color(1.0f, 0.6f, 0.1f), 0.2f, 0.8f, new Color(1.0f, 0.55f, 0.1f) * 1.4f);

            // 1. Expanded Terrain (104m x 104m) split by Central River Channel (Z = -6..+6)
            CreateBox("Ground_North", new Vector3(0f, -0.5f, 29f), new Vector3(104f, 1f, 46f), floorMat);
            CreateBox("Ground_South", new Vector3(0f, -0.5f, -29f), new Vector3(104f, 1f, 46f), floorMat);
            // Green grassy riverbanks along north and south edges of river
            CreateBox("Bank_North", new Vector3(0f, -0.46f, 8.2f), new Vector3(104f, 1f, 4.5f), grassBankMat);
            CreateBox("Bank_South", new Vector3(0f, -0.46f, -8.2f), new Vector3(104f, 1f, 4.5f), grassBankMat);
            // Riverbed & sloped bank ramps so players can wade across or climb back easily
            CreateBox("RiverBed", new Vector3(0f, -1.05f, 0f), new Vector3(104f, 1f, 13f), riverBedMat);
            CreateRamp("RiverSlope_N", new Vector3(0f, -0.30f, 5.2f), new Vector3(104f, 0.35f, 3.0f), new Vector3(-20f, 0f, 0f), riverBedMat);
            CreateRamp("RiverSlope_S", new Vector3(0f, -0.30f, -5.2f), new Vector3(104f, 0.35f, 3.0f), new Vector3(20f, 0f, 0f), riverBedMat);

            // Animated River Water Surface
            GameObject water = CreateBox("RiverWater", new Vector3(0f, -0.18f, 0f), new Vector3(103f, 0.08f, 11.4f), waterMat, false);
            water.AddComponent<RiverFlowAnimator>();

            // 2. Perimeter Fortress Walls (104m x 104m)
            CreateBox("Wall_North", new Vector3(0f, 5.0f, 52.5f), new Vector3(106f, 10f, 1f), wallMat);
            CreateBox("Wall_South", new Vector3(0f, 5.0f, -52.5f), new Vector3(106f, 10f, 1f), wallMat);
            CreateBox("Wall_East", new Vector3(52.5f, 5.0f, 0f), new Vector3(1f, 10f, 104f), wallMat);
            CreateBox("Wall_West", new Vector3(-52.5f, 5.0f, 0f), new Vector3(1f, 10f, 104f), wallMat);
            CreateBox("Trim_North", new Vector3(0f, 7.6f, 51.9f), new Vector3(100f, 0.22f, 0.15f), neonCyan, false);
            CreateBox("Trim_South", new Vector3(0f, 7.6f, -51.9f), new Vector3(100f, 0.22f, 0.15f), neonAmber, false);

            // 3. Main Central Bridge across the River (X: -6..+6, Z: -9..+9)
            CreateBox("MainBridge_Deck", new Vector3(0f, 1.55f, 0f), new Vector3(11f, 0.45f, 14f), platformMat);
            CreateBox("MainBridge_Pillar_NW", new Vector3(-4.8f, 0.8f, 4.5f), new Vector3(1.2f, 3.2f, 1.2f), darkStructMat);
            CreateBox("MainBridge_Pillar_NE", new Vector3(4.8f, 0.8f, 4.5f), new Vector3(1.2f, 3.2f, 1.2f), darkStructMat);
            CreateBox("MainBridge_Pillar_SW", new Vector3(-4.8f, 0.8f, -4.5f), new Vector3(1.2f, 3.2f, 1.2f), darkStructMat);
            CreateBox("MainBridge_Pillar_SE", new Vector3(4.8f, 0.8f, -4.5f), new Vector3(1.2f, 3.2f, 1.2f), darkStructMat);
            // Arch side rails + tactical cover barriers on Main Bridge
            CreateBox("MainBridge_Rail_W", new Vector3(-5.25f, 2.3f, 0f), new Vector3(0.35f, 1.05f, 13.6f), hazardMat);
            CreateBox("MainBridge_Rail_E", new Vector3(5.25f, 2.3f, 0f), new Vector3(0.35f, 1.05f, 13.6f), hazardMat);
            CreateBox("MainBridge_Cover_W", new Vector3(-2.6f, 2.35f, 0f), new Vector3(0.55f, 1.15f, 3.2f), darkStructMat);
            CreateBox("MainBridge_Cover_E", new Vector3(2.6f, 2.35f, 0f), new Vector3(0.55f, 1.15f, 3.2f), darkStructMat);
            CreateRamp("MainBridge_Ramp_N", new Vector3(0f, 0.78f, 9.8f), new Vector3(8.5f, 0.42f, 6.2f), new Vector3(-15f, 0f, 0f), platformMat);
            CreateRamp("MainBridge_Ramp_S", new Vector3(0f, 0.78f, -9.8f), new Vector3(8.5f, 0.42f, 6.2f), new Vector3(15f, 0f, 0f), platformMat);

            // 4. Flank Bridges (West Timber Footbridge & East Steel Walkway)
            CreateBox("WestBridge_Deck", new Vector3(-31f, 0.75f, 0f), new Vector3(5.2f, 0.35f, 12.6f), bridgeWoodMat);
            CreateBox("WestBridge_Post1", new Vector3(-33.4f, 1.35f, -5.5f), new Vector3(0.3f, 1.4f, 0.3f), bridgeWoodMat);
            CreateBox("WestBridge_Post2", new Vector3(-28.6f, 1.35f, -5.5f), new Vector3(0.3f, 1.4f, 0.3f), bridgeWoodMat);
            CreateBox("WestBridge_Post3", new Vector3(-33.4f, 1.35f, 5.5f), new Vector3(0.3f, 1.4f, 0.3f), bridgeWoodMat);
            CreateBox("WestBridge_Post4", new Vector3(-28.6f, 1.35f, 5.5f), new Vector3(0.3f, 1.4f, 0.3f), bridgeWoodMat);
            CreateRamp("WestBridge_RampN", new Vector3(-31f, 0.36f, 8.2f), new Vector3(5.0f, 0.3f, 4.2f), new Vector3(-11f, 0f, 0f), bridgeWoodMat);
            CreateRamp("WestBridge_RampS", new Vector3(-31f, 0.36f, -8.2f), new Vector3(5.0f, 0.3f, 4.2f), new Vector3(11f, 0f, 0f), bridgeWoodMat);

            CreateBox("EastBridge_Deck", new Vector3(31f, 0.95f, 0f), new Vector3(5.6f, 0.38f, 13.0f), darkStructMat);
            CreateBox("EastBridge_Trim", new Vector3(33.7f, 1.15f, 0f), new Vector3(0.18f, 0.16f, 12.6f), neonCyan, false);
            CreateRamp("EastBridge_RampN", new Vector3(31f, 0.45f, 8.5f), new Vector3(5.2f, 0.34f, 4.6f), new Vector3(-12f, 0f, 0f), platformMat);
            CreateRamp("EastBridge_RampS", new Vector3(31f, 0.45f, -8.5f), new Vector3(5.2f, 0.34f, 4.6f), new Vector3(12f, 0f, 0f), platformMat);

            // 5. North Sniper Overlook Tower (y = 4.2m, Z = +39)
            CreateBox("SniperDeck", new Vector3(0f, 4.0f, 39f), new Vector3(18f, 0.6f, 8.5f), platformMat);
            CreateBox("SniperSupport_L", new Vector3(-8.2f, 2.0f, 39f), new Vector3(1.4f, 4.0f, 7.6f), darkStructMat);
            CreateBox("SniperSupport_R", new Vector3(8.2f, 2.0f, 39f), new Vector3(1.4f, 4.0f, 7.6f), darkStructMat);
            CreateBox("SniperParapet_Front", new Vector3(0f, 4.85f, 35.0f), new Vector3(15f, 1.1f, 0.45f), wallMat);
            CreateBox("SniperShield_L", new Vector3(-4.2f, 5.45f, 35.0f), new Vector3(2.6f, 1.6f, 0.45f), darkStructMat);
            CreateBox("SniperShield_R", new Vector3(4.2f, 5.45f, 35.0f), new Vector3(2.6f, 1.6f, 0.45f), darkStructMat);
            CreateRamp("SniperRamp_West", new Vector3(-15f, 2.0f, 39f), new Vector3(13f, 0.45f, 3.8f), new Vector3(0f, 0f, 19f), platformMat);
            CreateRamp("SniperRamp_East", new Vector3(15f, 2.0f, 39f), new Vector3(13f, 0.45f, 3.8f), new Vector3(0f, 0f, -19f), platformMat);

            // 6. South CQB Crate Warehouse (Z = -34)
            CreateBox("WarehouseWall_W", new Vector3(-13.5f, 2.7f, -34f), new Vector3(1f, 5.4f, 18f), wallMat);
            CreateBox("WarehouseWall_E", new Vector3(13.5f, 2.7f, -34f), new Vector3(1f, 5.4f, 18f), wallMat);
            CreateBox("WarehouseRoof", new Vector3(0f, 5.6f, -34f), new Vector3(28f, 0.5f, 18f), darkStructMat);
            CreateBox("WarehouseTrim", new Vector3(0f, 5.3f, -25.05f), new Vector3(24f, 0.16f, 0.16f), neonAmber, false);
            CreateBox("Crate_WH_1", new Vector3(-5.2f, 1.1f, -30f), new Vector3(2.4f, 2.2f, 2.4f), crateOrange);
            CreateBox("Crate_WH_2", new Vector3(-5.2f, 3.0f, -30f), new Vector3(1.6f, 1.6f, 1.6f), crateOlive);
            CreateBox("Crate_WH_3", new Vector3(5.2f, 1.1f, -36f), new Vector3(2.4f, 2.2f, 4.4f), crateTeal);
            CreateBox("Crate_WH_4", new Vector3(0f, 0.9f, -33f), new Vector3(2.2f, 1.8f, 2.2f), crateOrange);

            // 7. West Forest Bunker & Elevated Catwalk
            CreateBox("WestWall", new Vector3(-22f, 2.2f, 22f), new Vector3(1.2f, 4.4f, 20f), wallMat);
            CreateBox("WestCatwalk", new Vector3(-39f, 2.4f, -24f), new Vector3(5.5f, 0.45f, 20f), platformMat);
            CreateRamp("WestCatwalkRamp_S", new Vector3(-39f, 1.2f, -37.5f), new Vector3(4.5f, 0.4f, 7.5f), new Vector3(-19f, 0f, 0f), platformMat);
            CreateRamp("WestCatwalkRamp_N", new Vector3(-39f, 1.2f, -10.5f), new Vector3(4.5f, 0.4f, 7.5f), new Vector3(19f, 0f, 0f), platformMat);
            CreateBox("WestCover_1", new Vector3(-16f, 1.0f, 18f), new Vector3(2.6f, 2.0f, 2.2f), crateTeal);
            CreateBox("WestCover_2", new Vector3(-16f, 1.0f, -18f), new Vector3(2.6f, 2.0f, 2.2f), crateOrange);

            // 8. East Generator Yard
            CreateBox("EastWall", new Vector3(22f, 2.2f, -22f), new Vector3(1.2f, 4.4f, 20f), wallMat);
            CreateBox("EastGen_1", new Vector3(38f, 1.5f, 24f), new Vector3(4.4f, 3.0f, 6.2f), darkStructMat);
            CreateBox("EastGen_2", new Vector3(38f, 1.5f, 14f), new Vector3(4.4f, 3.0f, 5.2f), darkStructMat);
            CreateBox("EastGenStrip_1", new Vector3(35.75f, 2.2f, 24f), new Vector3(0.14f, 0.25f, 5.4f), neonCyan, false);
            CreateBox("EastCover_1", new Vector3(16f, 1.0f, 18f), new Vector3(2.6f, 2.0f, 2.2f), crateOlive);
            CreateBox("EastCover_2", new Vector3(16f, 1.0f, -18f), new Vector3(2.6f, 2.0f, 2.2f), crateTeal);

            // 9. Midfield Tactical Cover Crates
            CreateBox("MidCover_NW", new Vector3(-10f, 1.0f, 22f), new Vector3(3.4f, 2.0f, 1.8f), crateOrange);
            CreateBox("MidCover_NE", new Vector3(10f, 1.0f, 22f), new Vector3(3.4f, 2.0f, 1.8f), crateOrange);
            CreateBox("MidCover_SW", new Vector3(-10f, 1.0f, -20f), new Vector3(3.4f, 2.0f, 1.8f), crateTeal);
            CreateBox("MidCover_SE", new Vector3(10f, 1.0f, -20f), new Vector3(3.4f, 2.0f, 1.8f), crateTeal);

            // 10. Vegetation: Trees, Bushes, and Riverside Reeds
            BuildVegetation();

            // 11. Weapon Spawners — all 10 distinct weapons placed across the arena
            CreateWeaponSpawner(0, WeaponId.AssaultRifle, new Vector3(0f, 1.78f, 0f));        // Center Main Bridge
            CreateWeaponSpawner(1, WeaponId.Sniper, new Vector3(0f, 4.30f, 39f));             // North Sniper Tower
            CreateWeaponSpawner(2, WeaponId.Shotgun, new Vector3(0f, 0f, -38f));              // South Warehouse
            CreateWeaponSpawner(3, WeaponId.SMG, new Vector3(-39f, 2.62f, -24f));             // West Catwalk
            CreateWeaponSpawner(4, WeaponId.SMG, new Vector3(38f, 0f, 19f));                  // East Generator Yard
            CreateWeaponSpawner(5, WeaponId.LMG, new Vector3(0f, 0f, 22f));                   // North Mid Courtyard
            CreateWeaponSpawner(6, WeaponId.HeavyPistol, new Vector3(-31f, 0.92f, 0f));       // West Wood Bridge
            CreateWeaponSpawner(7, WeaponId.DMR, new Vector3(31f, 1.14f, 0f));                // East Steel Bridge
            CreateWeaponSpawner(8, WeaponId.BurstSMG, new Vector3(-22f, 0f, 14f));            // NW Forest Flank
            CreateWeaponSpawner(9, WeaponId.AutoShotgun, new Vector3(22f, 0f, -14f));         // SE Bunker Flank
            CreateWeaponSpawner(10, WeaponId.Pistol, new Vector3(-16f, 0f, -26f));            // SW Courtyard
            CreateWeaponSpawner(11, WeaponId.AssaultRifle, new Vector3(16f, 0f, 26f));        // NE Courtyard

            // 12. Lighting & Atmosphere
            BuildLights();

            // 13. Spawn Points (12 spread safely across North & South banks)
            AddSpawn(new Vector3(-42f, 0.2f, -42f), 45f);
            AddSpawn(new Vector3(42f, 0.2f, -42f), -45f);
            AddSpawn(new Vector3(-42f, 0.2f, 42f), 135f);
            AddSpawn(new Vector3(42f, 0.2f, 42f), -135f);
            AddSpawn(new Vector3(0f, 0.2f, -46f), 0f);
            AddSpawn(new Vector3(-46f, 0.2f, -15f), 70f);
            AddSpawn(new Vector3(46f, 0.2f, -15f), -70f);
            AddSpawn(new Vector3(-46f, 0.2f, 15f), 110f);
            AddSpawn(new Vector3(46f, 0.2f, 15f), -110f);
            AddSpawn(new Vector3(-22f, 0.2f, 44f), 165f);
            AddSpawn(new Vector3(22f, 0.2f, 44f), -165f);
            AddSpawn(new Vector3(24f, 0.2f, -42f), -25f);

            // 14. AI Navigation Waypoints (including bridges & river crossings)
            WaypointList.Add(new Vector3(0f, 1.85f, 0f));
            WaypointList.Add(new Vector3(0f, 0.2f, 15f));
            WaypointList.Add(new Vector3(0f, 0.2f, -15f));
            WaypointList.Add(new Vector3(-31f, 1.0f, 0f));
            WaypointList.Add(new Vector3(31f, 1.2f, 0f));
            WaypointList.Add(new Vector3(0f, 0.2f, 22f));
            WaypointList.Add(new Vector3(0f, 0.2f, -22f));
            WaypointList.Add(new Vector3(-39f, 2.7f, -24f));
            WaypointList.Add(new Vector3(38f, 0.2f, 19f));
            WaypointList.Add(new Vector3(0f, 4.4f, 39f));
            WaypointList.Add(new Vector3(0f, 0.2f, -38f));
            WaypointList.Add(new Vector3(-20f, 0.2f, 12f));
            WaypointList.Add(new Vector3(20f, 0.2f, 12f));
            WaypointList.Add(new Vector3(-20f, 0.2f, -12f));
            WaypointList.Add(new Vector3(20f, 0.2f, -12f));
            WaypointList.Add(new Vector3(-42f, 0.2f, 28f));
            WaypointList.Add(new Vector3(42f, 0.2f, -28f));
        }

        private static void BuildVegetation()
        {
            Material barkMat = MaterialLibrary.GetSolid("Veg_Bark", new Color(0.32f, 0.21f, 0.13f), 0.05f, 0.18f);
            Material leafDark = MaterialLibrary.GetSolid("Veg_LeafDark", new Color(0.14f, 0.36f, 0.16f), 0.02f, 0.22f);
            Material leafMid = MaterialLibrary.GetSolid("Veg_LeafMid", new Color(0.20f, 0.46f, 0.20f), 0.02f, 0.25f);
            Material leafBright = MaterialLibrary.GetSolid("Veg_LeafBright", new Color(0.28f, 0.55f, 0.22f), 0.02f, 0.28f);
            Material reedMat = MaterialLibrary.GetSolid("Veg_Reed", new Color(0.34f, 0.50f, 0.18f), 0.02f, 0.2f);

            Vector3[] treePositions =
            {
                new Vector3(-18f, 0f, 10.5f),
                new Vector3(18f, 0f, 10.5f),
                new Vector3(-22f, 0f, -10.5f),
                new Vector3(22f, 0f, -10.5f),
                new Vector3(-44f, 0f, 10f),
                new Vector3(44f, 0f, 10f),
                new Vector3(-45f, 0f, -12f),
                new Vector3(45f, 0f, -12f),
                new Vector3(-34f, 0f, 34f),
                new Vector3(34f, 0f, 34f),
                new Vector3(-28f, 0f, -42f),
                new Vector3(28f, 0f, -42f),
                new Vector3(-46f, 0f, 38f),
                new Vector3(46f, 0f, -38f)
            };

            for (int i = 0; i < treePositions.Length; i++)
            {
                float scale = 0.85f + (i % 3) * 0.22f;
                CreateTree($"Tree_{i}", treePositions[i], scale, barkMat, (i % 2 == 0) ? leafDark : leafMid, leafBright);
            }

            Vector3[] bushPositions =
            {
                new Vector3(-12f, 0f, 8.8f),
                new Vector3(12f, 0f, 8.8f),
                new Vector3(-12f, 0f, -8.8f),
                new Vector3(12f, 0f, -8.8f),
                new Vector3(-26f, 0f, 9.2f),
                new Vector3(26f, 0f, 9.2f),
                new Vector3(-36f, 0f, -9.2f),
                new Vector3(36f, 0f, -9.2f),
                new Vector3(-8f, 0f, 30f),
                new Vector3(8f, 0f, 30f),
                new Vector3(-18f, 0f, -26f),
                new Vector3(18f, 0f, -26f),
                new Vector3(-40f, 0f, 22f),
                new Vector3(40f, 0f, -24f)
            };

            for (int i = 0; i < bushPositions.Length; i++)
            {
                CreateBush($"Bush_{i}", bushPositions[i], (i % 2 == 0) ? leafMid : leafDark, leafBright);
            }

            // Riverside reeds along the water's edge
            float[] reedX = { -47f, -41f, -36f, -25f, -19f, -11f, 11f, 19f, 25f, 36f, 41f, 47f };
            for (int i = 0; i < reedX.Length; i++)
            {
                CreateReeds($"ReedN_{i}", new Vector3(reedX[i], -0.2f, 5.4f), reedMat);
                CreateReeds($"ReedS_{i}", new Vector3(reedX[i] + 1.5f, -0.2f, -5.4f), reedMat);
            }
        }

        private static void CreateTree(string name, Vector3 pos, float scale, Material barkMat, Material crownA, Material crownB)
        {
            var tree = new GameObject(name);
            tree.transform.SetParent(_mapRoot.transform, false);
            tree.transform.position = pos;

            // Solid trunk (provides cover)
            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 2.0f * scale, 0f);
            trunk.transform.localScale = new Vector3(0.65f * scale, 2.0f * scale, 0.65f * scale);
            trunk.GetComponent<Renderer>().sharedMaterial = barkMat;
            trunk.isStatic = true;

            // Layered foliage canopy (no colliders so bullets pass through leaves cleanly)
            CreateNoColSphere(tree.transform, "CanopyMain", new Vector3(0f, 4.3f * scale, 0f), new Vector3(3.4f, 2.6f, 3.4f) * scale, crownA);
            CreateNoColSphere(tree.transform, "CanopyTop", new Vector3(0.3f * scale, 5.6f * scale, -0.2f * scale), new Vector3(2.4f, 2.0f, 2.4f) * scale, crownB);
            CreateNoColSphere(tree.transform, "CanopySide", new Vector3(-0.9f * scale, 4.0f * scale, 0.7f * scale), new Vector3(2.1f, 1.8f, 2.1f) * scale, crownA);
        }

        private static void CreateBush(string name, Vector3 pos, Material matA, Material matB)
        {
            var bush = new GameObject(name);
            bush.transform.SetParent(_mapRoot.transform, false);
            bush.transform.position = pos;

            CreateNoColSphere(bush.transform, "B1", new Vector3(0f, 0.55f, 0f), new Vector3(1.9f, 1.25f, 1.9f), matA);
            CreateNoColSphere(bush.transform, "B2", new Vector3(0.65f, 0.42f, 0.35f), new Vector3(1.3f, 0.95f, 1.3f), matB);
            CreateNoColSphere(bush.transform, "B3", new Vector3(-0.55f, 0.45f, -0.35f), new Vector3(1.4f, 1.0f, 1.4f), matA);
        }

        private static void CreateReeds(string name, Vector3 pos, Material mat)
        {
            var cluster = new GameObject(name);
            cluster.transform.SetParent(_mapRoot.transform, false);
            cluster.transform.position = pos;

            for (int j = 0; j < 4; j++)
            {
                GameObject blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                blade.name = "Reed_" + j;
                blade.transform.SetParent(cluster.transform, false);
                blade.transform.localPosition = new Vector3((j - 1.5f) * 0.22f, 0.55f, (j % 2) * 0.18f);
                blade.transform.localRotation = Quaternion.Euler((j - 1.5f) * 6f, j * 35f, (j % 2 == 0 ? 5f : -6f));
                blade.transform.localScale = new Vector3(0.07f, 1.25f, 0.07f);
                blade.GetComponent<Renderer>().sharedMaterial = mat;
                RemoveColliderSafe(blade);
            }
        }

        private static void CreateNoColSphere(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = name;
            s.transform.SetParent(parent, false);
            s.transform.localPosition = localPos;
            s.transform.localScale = scale;
            s.GetComponent<Renderer>().sharedMaterial = mat;
            RemoveColliderSafe(s);
        }

        private static void BuildLights()
        {
            if (Object.FindAnyObjectByType<Light>() == null)
            {
                var sunGo = new GameObject("ArenaSun");
                sunGo.transform.SetParent(_mapRoot.transform, false);
                sunGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
                Light sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1.0f, 0.96f, 0.90f);
                sun.intensity = 1.55f;
                sun.shadows = LightShadows.Soft;
            }

            CreatePointLight("WarehouseLight", new Vector3(0f, 4.5f, -34f), new Color(1.0f, 0.72f, 0.38f), 22f, 2.5f);
            CreatePointLight("EastYardLight", new Vector3(38f, 4.5f, 19f), new Color(0.35f, 0.85f, 1.0f), 20f, 2.0f);
            CreatePointLight("WestCatwalkLight", new Vector3(-39f, 5.0f, -24f), new Color(0.45f, 0.90f, 1.0f), 20f, 2.0f);
            CreatePointLight("CenterBridgeLight", new Vector3(0f, 5.8f, 0f), new Color(0.85f, 0.96f, 1.0f), 26f, 1.8f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.30f, 0.34f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.14f, 0.19f, 0.24f);
            RenderSettings.fogDensity = 0.0042f;
        }

        private static void CreatePointLight(string name, Vector3 pos, Color color, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_mapRoot.transform, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
        }

        private static void CreateWeaponSpawner(byte id, WeaponId weapon, Vector3 pos)
        {
            var go = new GameObject($"WeaponSpawner_{id}_{weapon}");
            go.transform.SetParent(_mapRoot.transform, false);
            go.transform.position = pos;
            WeaponSpawner spawner = go.AddComponent<WeaponSpawner>();
            spawner.Initialize(id, weapon);
        }

        private static void AddSpawn(Vector3 pos, float yaw)
        {
            SpawnPoints.Add(new SpawnPointData { Position = pos, Yaw = yaw });
        }

        private static GameObject CreateBox(string name, Vector3 pos, Vector3 scale, Material mat, bool withCollider = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(_mapRoot.transform, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
            if (!withCollider) RemoveColliderSafe(go);
            return go;
        }

        private static void CreateRamp(string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(_mapRoot.transform, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
        }

        private static void RemoveColliderSafe(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }

        private sealed class RiverFlowAnimator : MonoBehaviour
        {
            private Material _mat;

            private void Awake()
            {
                Renderer r = GetComponent<Renderer>();
                if (r != null) _mat = r.sharedMaterial;
            }

            private void Update()
            {
                if (_mat == null) return;
                Vector2 offset = new Vector2(Time.time * 0.22f, Mathf.Sin(Time.time * 0.6f) * 0.04f);
                if (_mat.HasProperty("_BaseMap")) _mat.SetTextureOffset("_BaseMap", offset);
                if (_mat.HasProperty("_MainTex")) _mat.SetTextureOffset("_MainTex", offset);
            }
        }
    }
}
