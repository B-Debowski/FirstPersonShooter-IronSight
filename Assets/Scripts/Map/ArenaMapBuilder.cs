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
    /// Constructs the 104m x 104m Japanese-themed arena ("Sakura Riverfront"):
    /// central river with animated water, red Taiko main bridge + Torii gates,
    /// central Japanese Pagoda Pavilion spawning the Oni Katana, bamboo groves,
    /// pink sakura blossom trees, stone Toro lanterns, flank bridges, 3 Laptop Capture spots,
    /// 12 spawn points, and all 11 weapons placed across the arena.
    /// </summary>
    public static class ArenaMapBuilder
    {
        public static readonly List<SpawnPointData> SpawnPoints = new List<SpawnPointData>();
        public static readonly List<Vector3> WaypointList = new List<Vector3>();
        public static readonly List<Vector3> LaptopSpawnPoints = new List<Vector3>();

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
            LaptopSpawnPoints.Clear();
            WeaponSpawner.AllSpawners.Clear();

            _mapRoot = new GameObject("IronSightArena");

            Material stoneFloorMat = MaterialLibrary.GetGridFloor();
            Material mossGrassMat = MaterialLibrary.GetSolid("JP_MossGrass", new Color(0.20f, 0.36f, 0.19f), 0.03f, 0.22f);
            Material riverBedMat = MaterialLibrary.GetSolid("JP_RiverBed", new Color(0.23f, 0.22f, 0.20f), 0.05f, 0.22f);
            Material waterMat = MaterialLibrary.GetWaterMaterial();
            Material wallMat = MaterialLibrary.GetConcreteWall();
            Material darkTimber = MaterialLibrary.GetSolid("JP_DarkTimber", new Color(0.18f, 0.12f, 0.09f), 0.08f, 0.28f);
            Material pagodaRoofMat = MaterialLibrary.GetSolid("JP_PagodaRoof", new Color(0.16f, 0.20f, 0.26f), 0.25f, 0.45f);
            Material toriiRedMat = MaterialLibrary.GetSolid("JP_ToriiRed", new Color(0.76f, 0.14f, 0.12f), 0.18f, 0.48f);
            Material bridgeWoodMat = MaterialLibrary.GetSolid("JP_BridgeWood", new Color(0.42f, 0.27f, 0.15f), 0.08f, 0.25f);
            Material stoneGreyMat = MaterialLibrary.GetSolid("JP_StoneGrey", new Color(0.40f, 0.42f, 0.44f), 0.06f, 0.25f);
            Material lanternGlow = MaterialLibrary.GetSolid("JP_LanternGlow", new Color(1.0f, 0.80f, 0.42f), 0.1f, 0.6f, new Color(1.0f, 0.72f, 0.28f) * 1.4f);
            Material platformMat = MaterialLibrary.GetSolid("JP_Platform", new Color(0.28f, 0.30f, 0.34f), 0.2f, 0.35f);
            Material crateOrange = MaterialLibrary.GetCrateMaterial(new Color(0.74f, 0.42f, 0.18f), "Orange");
            Material crateTeal = MaterialLibrary.GetCrateMaterial(new Color(0.20f, 0.46f, 0.54f), "Teal");
            Material crateOlive = MaterialLibrary.GetCrateMaterial(new Color(0.32f, 0.40f, 0.26f), "Olive");
            Material neonAmber = MaterialLibrary.GetSolid("JP_NeonAmber", new Color(1.0f, 0.58f, 0.16f), 0.2f, 0.8f, new Color(1.0f, 0.50f, 0.10f) * 1.2f);
            Material neonCyan = MaterialLibrary.GetSolid("JP_NeonCyan", new Color(0.16f, 0.85f, 0.96f), 0.2f, 0.8f, new Color(0.10f, 0.72f, 0.90f) * 1.2f);

            // 1. Expanded Terrain (104m x 104m) split by Central River Channel (Z = -6..+6)
            CreateBox("Ground_North", new Vector3(0f, -0.5f, 29f), new Vector3(104f, 1f, 46f), stoneFloorMat);
            CreateBox("Ground_South", new Vector3(0f, -0.5f, -29f), new Vector3(104f, 1f, 46f), stoneFloorMat);
            CreateBox("Bank_North", new Vector3(0f, -0.46f, 8.6f), new Vector3(104f, 1f, 5.2f), mossGrassMat);
            CreateBox("Bank_South", new Vector3(0f, -0.46f, -8.6f), new Vector3(104f, 1f, 5.2f), mossGrassMat);
            CreateBox("RiverBed", new Vector3(0f, -1.05f, 0f), new Vector3(104f, 1f, 13f), riverBedMat);
            CreateRamp("RiverSlope_N", new Vector3(0f, -0.30f, 5.2f), new Vector3(104f, 0.35f, 3.0f), new Vector3(-20f, 0f, 0f), riverBedMat);
            CreateRamp("RiverSlope_S", new Vector3(0f, -0.30f, -5.2f), new Vector3(104f, 0.35f, 3.0f), new Vector3(20f, 0f, 0f), riverBedMat);

            GameObject water = CreateBox("RiverWater", new Vector3(0f, -0.18f, 0f), new Vector3(103f, 0.08f, 11.4f), waterMat, false);
            water.AddComponent<RiverFlowAnimator>();

            // 2. Perimeter Temple Fortress Walls
            CreateBox("Wall_North", new Vector3(0f, 5.0f, 52.5f), new Vector3(106f, 10f, 1f), wallMat);
            CreateBox("Wall_South", new Vector3(0f, 5.0f, -52.5f), new Vector3(106f, 10f, 1f), wallMat);
            CreateBox("Wall_East", new Vector3(52.5f, 5.0f, 0f), new Vector3(1f, 10f, 104f), wallMat);
            CreateBox("Wall_West", new Vector3(-52.5f, 5.0f, 0f), new Vector3(1f, 10f, 104f), wallMat);
            CreateBox("Trim_North", new Vector3(0f, 7.6f, 51.9f), new Vector3(100f, 0.22f, 0.15f), toriiRedMat, false);
            CreateBox("Trim_South", new Vector3(0f, 7.6f, -51.9f), new Vector3(100f, 0.22f, 0.15f), toriiRedMat, false);

            // 3. Central Japanese Bridge + Pagoda Gazebo (Katana Spawn in the center!)
            CreateBox("MainBridge_Deck", new Vector3(0f, 1.55f, 0f), new Vector3(13f, 0.45f, 16f), bridgeWoodMat);
            CreateBox("MainBridge_Pillar_NW", new Vector3(-5.6f, 0.8f, 5.5f), new Vector3(1.2f, 3.2f, 1.2f), stoneGreyMat);
            CreateBox("MainBridge_Pillar_NE", new Vector3(5.6f, 0.8f, 5.5f), new Vector3(1.2f, 3.2f, 1.2f), stoneGreyMat);
            CreateBox("MainBridge_Pillar_SW", new Vector3(-5.6f, 0.8f, -5.5f), new Vector3(1.2f, 3.2f, 1.2f), stoneGreyMat);
            CreateBox("MainBridge_Pillar_SE", new Vector3(5.6f, 0.8f, -5.5f), new Vector3(1.2f, 3.2f, 1.2f), stoneGreyMat);
            CreateBox("MainBridge_Rail_W", new Vector3(-6.2f, 2.25f, 0f), new Vector3(0.32f, 0.95f, 15.6f), toriiRedMat);
            CreateBox("MainBridge_Rail_E", new Vector3(6.2f, 2.25f, 0f), new Vector3(0.32f, 0.95f, 15.6f), toriiRedMat);
            CreateRamp("MainBridge_Ramp_N", new Vector3(0f, 0.78f, 10.8f), new Vector3(8.6f, 0.42f, 6.2f), new Vector3(-15f, 0f, 0f), bridgeWoodMat);
            CreateRamp("MainBridge_Ramp_S", new Vector3(0f, 0.78f, -10.8f), new Vector3(8.6f, 0.42f, 6.2f), new Vector3(15f, 0f, 0f), bridgeWoodMat);

            // Japanese Pagoda Pavilion right in the middle of the bridge
            BuildJapanesePavilion(new Vector3(0f, 1.78f, 0f), darkTimber, toriiRedMat, pagodaRoofMat, lanternGlow);

            // Traditional Torii Gates guarding North and South approaches
            BuildToriiGate("Torii_North", new Vector3(0f, 0f, 15.2f), 0f, toriiRedMat, darkTimber);
            BuildToriiGate("Torii_South", new Vector3(0f, 0f, -15.2f), 0f, toriiRedMat, darkTimber);

            // 4. Flank Bridges (West Timber Bamboo Bridge & East Red Bridge)
            CreateBox("WestBridge_Deck", new Vector3(-31f, 0.75f, 0f), new Vector3(5.4f, 0.35f, 12.6f), bridgeWoodMat);
            CreateBox("WestBridge_RailL", new Vector3(-33.5f, 1.30f, 0f), new Vector3(0.24f, 0.75f, 12.2f), toriiRedMat);
            CreateBox("WestBridge_RailR", new Vector3(-28.5f, 1.30f, 0f), new Vector3(0.24f, 0.75f, 12.2f), toriiRedMat);
            CreateRamp("WestBridge_RampN", new Vector3(-31f, 0.36f, 8.2f), new Vector3(5.0f, 0.3f, 4.2f), new Vector3(-11f, 0f, 0f), bridgeWoodMat);
            CreateRamp("WestBridge_RampS", new Vector3(-31f, 0.36f, -8.2f), new Vector3(5.0f, 0.3f, 4.2f), new Vector3(11f, 0f, 0f), bridgeWoodMat);

            CreateBox("EastBridge_Deck", new Vector3(31f, 0.95f, 0f), new Vector3(5.6f, 0.38f, 13.0f), darkTimber);
            CreateBox("EastBridge_Trim", new Vector3(33.7f, 1.25f, 0f), new Vector3(0.22f, 0.65f, 12.6f), toriiRedMat);
            CreateRamp("EastBridge_RampN", new Vector3(31f, 0.45f, 8.5f), new Vector3(5.2f, 0.34f, 4.6f), new Vector3(-12f, 0f, 0f), bridgeWoodMat);
            CreateRamp("EastBridge_RampS", new Vector3(31f, 0.45f, -8.5f), new Vector3(5.2f, 0.34f, 4.6f), new Vector3(12f, 0f, 0f), bridgeWoodMat);

            // 5. North Sniper Pagoda Overlook Tower (y = 4.2m, Z = +39)
            CreateBox("SniperDeck", new Vector3(0f, 4.0f, 39f), new Vector3(18f, 0.6f, 8.5f), platformMat);
            CreateBox("SniperSupport_L", new Vector3(-8.2f, 2.0f, 39f), new Vector3(1.4f, 4.0f, 7.6f), darkTimber);
            CreateBox("SniperSupport_R", new Vector3(8.2f, 2.0f, 39f), new Vector3(1.4f, 4.0f, 7.6f), darkTimber);
            CreateBox("SniperParapet_Front", new Vector3(0f, 4.85f, 35.0f), new Vector3(15f, 1.1f, 0.45f), wallMat);
            CreateBox("SniperShield_L", new Vector3(-4.2f, 5.45f, 35.0f), new Vector3(2.6f, 1.6f, 0.45f), toriiRedMat);
            CreateBox("SniperShield_R", new Vector3(4.2f, 5.45f, 35.0f), new Vector3(2.6f, 1.6f, 0.45f), toriiRedMat);
            CreateRamp("SniperRamp_West", new Vector3(-15f, 2.0f, 39f), new Vector3(13f, 0.45f, 3.8f), new Vector3(0f, 0f, 19f), bridgeWoodMat);
            CreateRamp("SniperRamp_East", new Vector3(15f, 2.0f, 39f), new Vector3(13f, 0.45f, 3.8f), new Vector3(0f, 0f, -19f), bridgeWoodMat);

            // 6. South Dojo Crate Warehouse (Z = -34)
            CreateBox("WarehouseWall_W", new Vector3(-13.5f, 2.7f, -34f), new Vector3(1f, 5.4f, 18f), wallMat);
            CreateBox("WarehouseWall_E", new Vector3(13.5f, 2.7f, -34f), new Vector3(1f, 5.4f, 18f), wallMat);
            CreateBox("WarehouseRoof", new Vector3(0f, 5.6f, -34f), new Vector3(28f, 0.5f, 18f), pagodaRoofMat);
            CreateBox("WarehouseTrim", new Vector3(0f, 5.3f, -25.05f), new Vector3(24f, 0.18f, 0.18f), neonAmber, false);
            CreateBox("Crate_WH_1", new Vector3(-5.2f, 1.1f, -30f), new Vector3(2.4f, 2.2f, 2.4f), crateOrange);
            CreateBox("Crate_WH_2", new Vector3(-5.2f, 3.0f, -30f), new Vector3(1.6f, 1.6f, 1.6f), crateOlive);
            CreateBox("Crate_WH_3", new Vector3(5.2f, 1.1f, -36f), new Vector3(2.4f, 2.2f, 4.4f), crateTeal);
            CreateBox("Crate_WH_4", new Vector3(0f, 0.9f, -33f), new Vector3(2.2f, 1.8f, 2.2f), crateOrange);

            // 7. West Bamboo Shrine & Catwalk
            CreateBox("WestWall", new Vector3(-22f, 2.2f, 22f), new Vector3(1.2f, 4.4f, 20f), wallMat);
            CreateBox("WestCatwalk", new Vector3(-39f, 2.4f, -24f), new Vector3(5.5f, 0.45f, 20f), bridgeWoodMat);
            CreateRamp("WestCatwalkRamp_S", new Vector3(-39f, 1.2f, -37.5f), new Vector3(4.5f, 0.4f, 7.5f), new Vector3(-19f, 0f, 0f), bridgeWoodMat);
            CreateRamp("WestCatwalkRamp_N", new Vector3(-39f, 1.2f, -10.5f), new Vector3(4.5f, 0.4f, 7.5f), new Vector3(19f, 0f, 0f), bridgeWoodMat);
            CreateBox("WestCover_1", new Vector3(-16f, 1.0f, 18f), new Vector3(2.6f, 2.0f, 2.2f), crateTeal);
            CreateBox("WestCover_2", new Vector3(-16f, 1.0f, -18f), new Vector3(2.6f, 2.0f, 2.2f), crateOrange);

            // 8. East Courtyard & Generator Yard
            CreateBox("EastWall", new Vector3(22f, 2.2f, -22f), new Vector3(1.2f, 4.4f, 20f), wallMat);
            CreateBox("EastGen_1", new Vector3(38f, 1.5f, 24f), new Vector3(4.4f, 3.0f, 6.2f), darkTimber);
            CreateBox("EastGen_2", new Vector3(38f, 1.5f, 14f), new Vector3(4.4f, 3.0f, 5.2f), darkTimber);
            CreateBox("EastGenStrip_1", new Vector3(35.75f, 2.2f, 24f), new Vector3(0.14f, 0.25f, 5.4f), neonCyan, false);
            CreateBox("EastCover_1", new Vector3(16f, 1.0f, 18f), new Vector3(2.6f, 2.0f, 2.2f), crateOlive);
            CreateBox("EastCover_2", new Vector3(16f, 1.0f, -18f), new Vector3(2.6f, 2.0f, 2.2f), crateTeal);

            // 9. Midfield Zen Stones & Cover Crates
            CreateBox("MidCover_NW", new Vector3(-10f, 1.0f, 22f), new Vector3(3.4f, 2.0f, 1.8f), crateOrange);
            CreateBox("MidCover_NE", new Vector3(10f, 1.0f, 22f), new Vector3(3.4f, 2.0f, 1.8f), crateOrange);
            CreateBox("MidCover_SW", new Vector3(-10f, 1.0f, -20f), new Vector3(3.4f, 2.0f, 1.8f), crateTeal);
            CreateBox("MidCover_SE", new Vector3(10f, 1.0f, -20f), new Vector3(3.4f, 2.0f, 1.8f), crateTeal);

            // 10. Japanese Vegetation: Sakura Trees, Pine Trees, Bamboo Groves, River Stones & Toro Lanterns
            BuildJapaneseVegetation(stoneGreyMat, lanternGlow);

            // 11. Weapon Spawners — Oni Katana right inside the central Japanese Pavilion + all 10 guns!
            CreateWeaponSpawner(0, WeaponId.Katana, new Vector3(0f, 1.80f, 0f));              // Central Japanese Pavilion!
            CreateWeaponSpawner(1, WeaponId.Sniper, new Vector3(0f, 4.30f, 39f));             // North Sniper Tower
            CreateWeaponSpawner(2, WeaponId.Shotgun, new Vector3(0f, 0f, -38f));              // South Dojo Warehouse
            CreateWeaponSpawner(3, WeaponId.SMG, new Vector3(-39f, 2.62f, -24f));             // West Catwalk
            CreateWeaponSpawner(4, WeaponId.SMG, new Vector3(38f, 0f, 19f));                  // East Yard
            CreateWeaponSpawner(5, WeaponId.LMG, new Vector3(0f, 0f, 23f));                   // North Mid Courtyard
            CreateWeaponSpawner(6, WeaponId.HeavyPistol, new Vector3(-31f, 0.92f, 0f));       // West Wood Bridge
            CreateWeaponSpawner(7, WeaponId.DMR, new Vector3(31f, 1.14f, 0f));                // East Red Bridge
            CreateWeaponSpawner(8, WeaponId.BurstSMG, new Vector3(-22f, 0f, 14f));            // NW Bamboo Flank
            CreateWeaponSpawner(9, WeaponId.AutoShotgun, new Vector3(22f, 0f, -14f));         // SE Flank
            CreateWeaponSpawner(10, WeaponId.Pistol, new Vector3(-16f, 0f, -26f));            // SW Courtyard
            CreateWeaponSpawner(11, WeaponId.AssaultRifle, new Vector3(16f, 0f, 26f));        // NE Courtyard
            CreateWeaponSpawner(12, WeaponId.AssaultRifle, new Vector3(-16f, 0f, 26f));       // NW Courtyard

            // 12. 3 Designated Laptop Capture Locations (for Matrix Laptop mode!)
            LaptopSpawnPoints.Add(new Vector3(0f, 1.80f, 3.2f));   // Spot 0: Bridge Pavilion Edge
            LaptopSpawnPoints.Add(new Vector3(0f, 4.30f, 36.8f));  // Spot 1: North Sniper Pagoda
            LaptopSpawnPoints.Add(new Vector3(0f, 0.0f, -30.5f));  // Spot 2: South Dojo Warehouse

            // 13. Lighting & Warm Japanese Atmosphere
            BuildLights();

            // 14. Spawn Points (12 spread across North & South banks — Team Blue favors North, Red favors South)
            AddSpawn(new Vector3(-42f, 0.2f, 42f), 135f);
            AddSpawn(new Vector3(42f, 0.2f, 42f), -135f);
            AddSpawn(new Vector3(-22f, 0.2f, 44f), 165f);
            AddSpawn(new Vector3(22f, 0.2f, 44f), -165f);
            AddSpawn(new Vector3(-46f, 0.2f, 15f), 110f);
            AddSpawn(new Vector3(46f, 0.2f, 15f), -110f);
            AddSpawn(new Vector3(-42f, 0.2f, -42f), 45f);
            AddSpawn(new Vector3(42f, 0.2f, -42f), -45f);
            AddSpawn(new Vector3(0f, 0.2f, -46f), 0f);
            AddSpawn(new Vector3(24f, 0.2f, -42f), -25f);
            AddSpawn(new Vector3(-46f, 0.2f, -15f), 70f);
            AddSpawn(new Vector3(46f, 0.2f, -15f), -70f);

            // 15. AI Navigation Waypoints
            WaypointList.Add(new Vector3(0f, 1.85f, 0f));
            WaypointList.Add(new Vector3(0f, 0.2f, 15f));
            WaypointList.Add(new Vector3(0f, 0.2f, -15f));
            WaypointList.Add(new Vector3(-31f, 1.0f, 0f));
            WaypointList.Add(new Vector3(31f, 1.2f, 0f));
            WaypointList.Add(new Vector3(0f, 0.2f, 23f));
            WaypointList.Add(new Vector3(0f, 0.2f, -22f));
            WaypointList.Add(new Vector3(-39f, 2.7f, -24f));
            WaypointList.Add(new Vector3(38f, 0.2f, 19f));
            WaypointList.Add(new Vector3(0f, 4.4f, 39f));
            WaypointList.Add(new Vector3(0f, 0.2f, -36f));
            WaypointList.Add(new Vector3(-20f, 0.2f, 12f));
            WaypointList.Add(new Vector3(20f, 0.2f, 12f));
            WaypointList.Add(new Vector3(-20f, 0.2f, -12f));
            WaypointList.Add(new Vector3(20f, 0.2f, -12f));
            WaypointList.Add(new Vector3(-42f, 0.2f, 28f));
            WaypointList.Add(new Vector3(42f, 0.2f, -28f));
        }

        private static void BuildJapanesePavilion(Vector3 pos, Material darkTimber, Material redLacquer, Material roofMat, Material lanternMat)
        {
            var pav = new GameObject("JapanesePavilion");
            pav.transform.SetParent(_mapRoot.transform, false);
            pav.transform.position = pos;

            // 4 red corner pillars around the central Katana altar
            float c = 3.2f;
            Vector3[] pillars =
            {
                new Vector3(-c, 1.9f, -c),
                new Vector3(c, 1.9f, -c),
                new Vector3(-c, 1.9f, c),
                new Vector3(c, 1.9f, c)
            };
            foreach (Vector3 p in pillars)
            {
                CreateSubCyl(pav.transform, "Pillar", p, new Vector3(0.42f, 1.9f, 0.42f), redLacquer, true);
            }

            // Tiered Japanese Pagoda Roof
            CreateSubBox(pav.transform, "RoofTier1", new Vector3(0f, 3.85f, 0f), new Vector3(8.6f, 0.35f, 8.6f), roofMat, true);
            CreateSubBox(pav.transform, "RoofTrim1", new Vector3(0f, 3.65f, 0f), new Vector3(8.9f, 0.14f, 8.9f), darkTimber, false);
            CreateSubBox(pav.transform, "RoofTier2", new Vector3(0f, 4.55f, 0f), new Vector3(5.4f, 0.42f, 5.4f), roofMat, false);
            CreateSubBox(pav.transform, "RoofSpire", new Vector3(0f, 5.25f, 0f), new Vector3(0.45f, 1.1f, 0.45f), redLacquer, false);

            // Hanging paper Andon lanterns on corners
            foreach (Vector3 p in pillars)
            {
                CreateSubBox(pav.transform, "Lantern", new Vector3(p.x * 0.85f, 3.15f, p.z * 0.85f), new Vector3(0.35f, 0.48f, 0.35f), lanternMat, false);
            }
        }

        private static void BuildToriiGate(string name, Vector3 pos, float yaw, Material redMat, Material darkTimber)
        {
            var torii = new GameObject(name);
            torii.transform.SetParent(_mapRoot.transform, false);
            torii.transform.position = pos;
            torii.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            CreateSubCyl(torii.transform, "PostL", new Vector3(-3.8f, 2.7f, 0f), new Vector3(0.50f, 2.7f, 0.50f), redMat, true);
            CreateSubCyl(torii.transform, "PostR", new Vector3(3.8f, 2.7f, 0f), new Vector3(0.50f, 2.7f, 0.50f), redMat, true);
            CreateSubBox(torii.transform, "LowerBeam", new Vector3(0f, 4.3f, 0f), new Vector3(9.4f, 0.38f, 0.44f), redMat, false);
            CreateSubBox(torii.transform, "UpperKasagi", new Vector3(0f, 5.3f, 0f), new Vector3(11.0f, 0.52f, 0.72f), darkTimber, false);
            CreateSubBox(torii.transform, "CenterTablet", new Vector3(0f, 4.8f, 0f), new Vector3(0.85f, 0.75f, 0.36f), darkTimber, false);
        }

        private static void BuildJapaneseVegetation(Material stoneGreyMat, Material lanternGlow)
        {
            Material barkMat = MaterialLibrary.GetSolid("JP_Bark", new Color(0.28f, 0.18f, 0.13f), 0.04f, 0.18f);
            Material sakuraPink = MaterialLibrary.GetSolid("JP_SakuraPink", new Color(0.96f, 0.58f, 0.74f), 0.02f, 0.28f, new Color(0.20f, 0.06f, 0.10f));
            Material sakuraSoft = MaterialLibrary.GetSolid("JP_SakuraSoft", new Color(0.99f, 0.74f, 0.84f), 0.02f, 0.30f);
            Material pineDark = MaterialLibrary.GetSolid("JP_PineDark", new Color(0.13f, 0.34f, 0.16f), 0.02f, 0.22f);
            Material pineMid = MaterialLibrary.GetSolid("JP_PineMid", new Color(0.18f, 0.44f, 0.19f), 0.02f, 0.24f);
            Material bambooGreen = MaterialLibrary.GetSolid("JP_BambooGreen", new Color(0.28f, 0.62f, 0.22f), 0.06f, 0.42f);
            Material bambooNode = MaterialLibrary.GetSolid("JP_BambooNode", new Color(0.18f, 0.42f, 0.15f), 0.05f, 0.30f);

            // Sakura & Pine trees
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
                float scale = 0.88f + (i % 3) * 0.20f;
                bool isSakura = (i % 2 == 0);
                CreateTree(
                    $"Tree_{i}",
                    treePositions[i],
                    scale,
                    barkMat,
                    isSakura ? sakuraPink : pineDark,
                    isSakura ? sakuraSoft : pineMid);
            }

            // Dense Bamboo Groves along the riverbanks and flanks (no collider on leaves, thin stalks)
            Vector3[] bambooGroves =
            {
                new Vector3(-12f, 0f, 8.8f),
                new Vector3(12f, 0f, 8.8f),
                new Vector3(-12f, 0f, -8.8f),
                new Vector3(12f, 0f, -8.8f),
                new Vector3(-25f, 0f, 9.0f),
                new Vector3(25f, 0f, 9.0f),
                new Vector3(-37f, 0f, -9.0f),
                new Vector3(37f, 0f, -9.0f),
                new Vector3(-44f, 0f, 24f),
                new Vector3(44f, 0f, -24f),
                new Vector3(-24f, 0f, 32f),
                new Vector3(24f, 0f, -32f),
                new Vector3(-8f, 0f, 30f),
                new Vector3(8f, 0f, 30f)
            };

            for (int i = 0; i < bambooGroves.Length; i++)
            {
                CreateBambooCluster($"BambooGrove_{i}", bambooGroves[i], bambooGreen, bambooNode, i);
            }

            // Stone Toro lanterns & river Zen boulders
            Vector3[] lanternSpots =
            {
                new Vector3(-6.2f, 0f, 14f),
                new Vector3(6.2f, 0f, 14f),
                new Vector3(-6.2f, 0f, -14f),
                new Vector3(6.2f, 0f, -14f),
                new Vector3(-26f, 0f, 6.5f),
                new Vector3(26f, 0f, -6.5f)
            };
            for (int i = 0; i < lanternSpots.Length; i++)
            {
                CreateStoneLantern($"ToroLantern_{i}", lanternSpots[i], stoneGreyMat, lanternGlow);
            }

            Vector3[] boulders =
            {
                new Vector3(-16f, -0.3f, 2.0f),
                new Vector3(16f, -0.3f, -2.0f),
                new Vector3(-40f, -0.3f, 1.5f),
                new Vector3(40f, -0.3f, -1.5f)
            };
            for (int i = 0; i < boulders.Length; i++)
            {
                GameObject rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                rock.name = $"RiverRock_{i}";
                rock.transform.SetParent(_mapRoot.transform, false);
                rock.transform.position = boulders[i];
                rock.transform.localScale = new Vector3(2.8f, 1.5f, 2.2f);
                rock.GetComponent<Renderer>().sharedMaterial = stoneGreyMat;
                rock.isStatic = true;
            }
        }

        private static void CreateBambooCluster(string name, Vector3 pos, Material greenMat, Material nodeMat, int seed)
        {
            var cluster = new GameObject(name);
            cluster.transform.SetParent(_mapRoot.transform, false);
            cluster.transform.position = pos;

            for (int j = 0; j < 6; j++)
            {
                float ang = (j / 6f) * Mathf.PI * 2f + seed;
                float rad = 0.45f + (j % 2) * 0.48f;
                float h = 3.2f + ((j + seed) % 3) * 0.9f;
                Vector3 localPos = new Vector3(Mathf.Cos(ang) * rad, h * 0.5f, Mathf.Sin(ang) * rad);

                GameObject stalk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stalk.name = $"Bamboo_{j}";
                stalk.transform.SetParent(cluster.transform, false);
                stalk.transform.localPosition = localPos;
                stalk.transform.localRotation = Quaternion.Euler((j - 2.5f) * 2.5f, 0f, ((j % 2 == 0) ? 2f : -2f));
                stalk.transform.localScale = new Vector3(0.16f, h * 0.5f, 0.16f);
                stalk.GetComponent<Renderer>().sharedMaterial = greenMat;
                RemoveColliderSafe(stalk);

                // Node ring & leaf puff
                CreateNoColSphere(cluster.transform, $"Leaf_{j}", localPos + new Vector3(0f, h * 0.46f, 0f), new Vector3(1.1f, 0.65f, 1.1f), nodeMat);
            }
        }

        private static void CreateStoneLantern(string name, Vector3 pos, Material stoneMat, Material glowMat)
        {
            var toro = new GameObject(name);
            toro.transform.SetParent(_mapRoot.transform, false);
            toro.transform.position = pos;

            CreateSubCyl(toro.transform, "Pedestal", new Vector3(0f, 0.7f, 0f), new Vector3(0.45f, 0.7f, 0.45f), stoneMat, true);
            CreateSubBox(toro.transform, "FireBox", new Vector3(0f, 1.65f, 0f), new Vector3(0.55f, 0.55f, 0.55f), glowMat, false);
            CreateSubBox(toro.transform, "Cap", new Vector3(0f, 2.08f, 0f), new Vector3(0.95f, 0.25f, 0.95f), stoneMat, false);
        }

        private static void CreateTree(string name, Vector3 pos, float scale, Material barkMat, Material crownA, Material crownB)
        {
            var tree = new GameObject(name);
            tree.transform.SetParent(_mapRoot.transform, false);
            tree.transform.position = pos;

            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 2.0f * scale, 0f);
            trunk.transform.localScale = new Vector3(0.65f * scale, 2.0f * scale, 0.65f * scale);
            trunk.GetComponent<Renderer>().sharedMaterial = barkMat;
            trunk.isStatic = true;

            CreateNoColSphere(tree.transform, "CanopyMain", new Vector3(0f, 4.3f * scale, 0f), new Vector3(3.6f, 2.6f, 3.6f) * scale, crownA);
            CreateNoColSphere(tree.transform, "CanopyTop", new Vector3(0.3f * scale, 5.6f * scale, -0.2f * scale), new Vector3(2.6f, 2.0f, 2.6f) * scale, crownB);
            CreateNoColSphere(tree.transform, "CanopySide", new Vector3(-0.9f * scale, 4.0f * scale, 0.7f * scale), new Vector3(2.2f, 1.8f, 2.2f) * scale, crownA);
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

        private static void CreateSubBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCol)
        {
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            b.transform.SetParent(parent, false);
            b.transform.localPosition = localPos;
            b.transform.localScale = scale;
            b.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCol) RemoveColliderSafe(b);
            else b.isStatic = true;
        }

        private static void CreateSubCyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCol)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.name = name;
            c.transform.SetParent(parent, false);
            c.transform.localPosition = localPos;
            c.transform.localScale = scale;
            c.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCol) RemoveColliderSafe(c);
            else c.isStatic = true;
        }

        private static void BuildLights()
        {
            if (Object.FindAnyObjectByType<Light>() == null)
            {
                var sunGo = new GameObject("ArenaSun");
                sunGo.transform.SetParent(_mapRoot.transform, false);
                sunGo.transform.rotation = Quaternion.Euler(42f, -34f, 0f);
                Light sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1.0f, 0.92f, 0.86f);
                sun.intensity = 1.55f;
                sun.shadows = LightShadows.Soft;
            }

            CreatePointLight("PavilionWarmLight", new Vector3(0f, 4.6f, 0f), new Color(1.0f, 0.72f, 0.36f), 26f, 2.4f);
            CreatePointLight("WarehouseLight", new Vector3(0f, 4.5f, -34f), new Color(1.0f, 0.70f, 0.36f), 22f, 2.5f);
            CreatePointLight("EastYardLight", new Vector3(38f, 4.5f, 19f), new Color(0.35f, 0.85f, 1.0f), 20f, 2.0f);
            CreatePointLight("WestCatwalkLight", new Vector3(-39f, 5.0f, -24f), new Color(0.95f, 0.60f, 0.72f), 20f, 2.0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.32f, 0.33f, 0.38f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.18f, 0.19f, 0.24f);
            RenderSettings.fogDensity = 0.0040f;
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
