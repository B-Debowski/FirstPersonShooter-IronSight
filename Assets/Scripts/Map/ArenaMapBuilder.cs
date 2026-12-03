using System.Collections.Generic;
using IronSight.Core;
using IronSight.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronSight.Map
{
    public struct SpawnPointData
    {
        public Vector3 Position;
        public float Yaw;
    }

    /// <summary>
    /// Constructs the 104m x 104m Japanese-themed arena ("Sakura Riverfront") with CC0 1K PBR materials,
    /// static batching, golden-hour lighting, corrected bridge ramps, pagoda/dojo architecture,
    /// bamboo Takegaki fences, sake barrels, Zen gardens, sakura trees, and river flow.
    /// </summary>
    public static class ArenaMapBuilder
    {
        public static readonly List<SpawnPointData> SpawnPoints = new List<SpawnPointData>();
        public static readonly List<Vector3> WaypointList = new List<Vector3>();
        public static readonly List<Vector3> LaptopSpawnPoints = new List<Vector3>();

        private struct MapLightEntry
        {
            public Light LightComp;
            public float BaseIntensity;
            public bool AlwaysOn;
        }

        private static readonly List<MapLightEntry> MapLights = new List<MapLightEntry>();
        private static GameObject _mapRoot;
        private static Transform _staticRoot;
        private static Transform _dynamicRoot;

        public static void BuildArena(ArenaMapId mapId = ArenaMapId.SakuraRiverfront, MatchTimeOfDay timeOfDay = MatchTimeOfDay.Sunset)
        {
            if (_mapRoot != null)
            {
                if (Application.isPlaying) Object.Destroy(_mapRoot);
                else Object.DestroyImmediate(_mapRoot);
            }
            SpawnPoints.Clear();
            WaypointList.Clear();
            LaptopSpawnPoints.Clear();
            MapLights.Clear();
            WeaponSpawner.AllSpawners.Clear();
            DestructibleProp.AllById.Clear();

            _mapRoot = new GameObject("IronSightArena");
            _staticRoot = new GameObject("StaticEnvironment").transform;
            _staticRoot.SetParent(_mapRoot.transform, false);
            _dynamicRoot = new GameObject("DynamicProps").transform;
            _dynamicRoot.SetParent(_mapRoot.transform, false);

            if (mapId == ArenaMapId.CargoWarehouse)
            {
                WarehouseMapBuilder.Build(_mapRoot.transform, _staticRoot, _dynamicRoot, timeOfDay);
            }
            else
            {
                BuildSakuraRiverfront(timeOfDay);
            }

            ApplyTimeOfDayAtmosphereAndMoon(timeOfDay);

            // Static Batching (dramatically cuts draw calls & CPU heat in gameplay)
            if (Application.isPlaying && _staticRoot != null)
            {
                StaticBatchingUtility.Combine(_staticRoot.gameObject);
            }
        }

        private static void BuildSakuraRiverfront(MatchTimeOfDay timeOfDay)
        {
            bool lampsOn = timeOfDay != MatchTimeOfDay.Day;

            // 1K PBR Material Palette
            Material stoneFloorMat = MaterialLibrary.GetGridFloor();
            Material mossGrassMat = MaterialLibrary.GetPbrSet("JP_MossGrass", "leafy_grass", new Vector2(24f, 3.2f), new Color(0.88f, 0.94f, 0.86f), 0.02f, 0.24f, 1.05f);
            Material riverBedMat = MaterialLibrary.GetPbrSet("JP_RiverBed", "dry_riverbed_rock", new Vector2(20f, 3.5f), new Color(0.86f, 0.84f, 0.82f), 0.04f, 0.26f, 1.2f);
            Material waterMat = MaterialLibrary.GetWaterMaterial();
            Material wallMat = MaterialLibrary.GetConcreteWall();
            Material bridgeWoodMat = MaterialLibrary.GetPbrSet("JP_BridgeWood", "japanese_cedar_planks", new Vector2(2.2f, 4.6f), Color.white, 0.04f, 0.32f, 1.05f);
            Material darkTimber = MaterialLibrary.GetPbrSet("JP_DarkTimber", "dark_wooden_planks", new Vector2(2.0f, 2.0f), new Color(0.90f, 0.84f, 0.78f), 0.05f, 0.28f, 1.0f);
            Material pagodaRoofMat = MaterialLibrary.GetPbrSet("JP_PagodaRoof", "clay_roof_tiles_02", new Vector2(4.0f, 4.0f), new Color(0.76f, 0.84f, 0.94f), 0.10f, 0.42f, 1.2f);
            Material toriiRedMat = MaterialLibrary.GetPbrNormalTint("JP_ToriiRed", new Color(0.76f, 0.13f, 0.11f), "japanese_cedar_planks", new Vector2(1.8f, 3.2f), 0.16f, 0.50f, 0.75f);
            Material stoneGreyMat = MaterialLibrary.GetPbrSet("JP_StoneGrey", "cobblestone_floor_08", new Vector2(2.2f, 2.2f), new Color(0.92f, 0.94f, 0.96f), 0.04f, 0.28f, 1.1f);
            Material platformMat = MaterialLibrary.GetPbrSet("JP_Platform", "cobblestone_floor_08", new Vector2(4.5f, 2.5f), new Color(0.84f, 0.86f, 0.90f), 0.06f, 0.32f, 1.05f);
            Material bambooWallMat = MaterialLibrary.GetPbrSet("JP_BambooWall", "bamboo_wall", new Vector2(3.6f, 1.4f), Color.white, 0.03f, 0.28f, 1.05f);
            Material goldBronzeMat = MaterialLibrary.GetPaintedMetalPbr("JP_BronzeGold", new Color(0.88f, 0.68f, 0.24f), 0.86f, 0.72f);
            Material ironBandMat = MaterialLibrary.GetGunMetalPbr("JP_IronBand", new Color(0.20f, 0.22f, 0.25f), 0.78f, 0.52f);
            Material shojiMat = MaterialLibrary.GetSolid("JP_ShojiPaper", new Color(0.98f, 0.90f, 0.72f), 0.02f, 0.22f, new Color(0.42f, 0.32f, 0.16f));
            string lanternKey = lampsOn
                ? (timeOfDay == MatchTimeOfDay.Night ? "JP_LanternGlow_Night" : "JP_LanternGlow_Sunset")
                : "JP_LanternGlow_Day";
            Material lanternGlow = lampsOn
                ? MaterialLibrary.GetSolid(lanternKey, new Color(1.0f, 0.82f, 0.44f), 0.1f, 0.6f,
                    new Color(1.0f, 0.70f, 0.26f) * (timeOfDay == MatchTimeOfDay.Night ? 2.15f : 1.35f))
                : MaterialLibrary.GetSolid(lanternKey, new Color(0.92f, 0.87f, 0.76f), 0.05f, 0.35f, null);
            Material crateOrange = MaterialLibrary.GetCrateMaterial(new Color(0.76f, 0.45f, 0.22f), "Orange");
            Material crateTeal = MaterialLibrary.GetCrateMaterial(new Color(0.24f, 0.50f, 0.58f), "Teal");
            Material crateOlive = MaterialLibrary.GetCrateMaterial(new Color(0.36f, 0.44f, 0.28f), "Olive");
            Material neonAmber = MaterialLibrary.GetSolid("JP_NeonAmber", new Color(1.0f, 0.58f, 0.16f), 0.2f, 0.8f, new Color(1.0f, 0.50f, 0.10f) * 1.15f);
            Material neonCyan = MaterialLibrary.GetSolid("JP_NeonCyan", new Color(0.16f, 0.85f, 0.96f), 0.2f, 0.8f, new Color(0.10f, 0.72f, 0.90f) * 1.15f);

            // 1. Expanded Terrain (104m x 104m) split by Central River Channel (Z = -6..+6)
            CreateBox("Ground_North", new Vector3(0f, -0.5f, 29f), new Vector3(104f, 1f, 46f), stoneFloorMat);
            CreateBox("Ground_South", new Vector3(0f, -0.5f, -29f), new Vector3(104f, 1f, 46f), stoneFloorMat);
            CreateBox("Bank_North", new Vector3(0f, -0.46f, 8.6f), new Vector3(104f, 1f, 5.2f), mossGrassMat);
            CreateBox("Bank_South", new Vector3(0f, -0.46f, -8.6f), new Vector3(104f, 1f, 5.2f), mossGrassMat);
            CreateBox("RiverBed", new Vector3(0f, -1.05f, 0f), new Vector3(104f, 1f, 13f), riverBedMat);
            CreateRamp("RiverSlope_N", new Vector3(0f, -0.30f, 5.2f), new Vector3(104f, 0.35f, 3.0f), new Vector3(-20f, 0f, 0f), riverBedMat);
            CreateRamp("RiverSlope_S", new Vector3(0f, -0.30f, -5.2f), new Vector3(104f, 0.35f, 3.0f), new Vector3(20f, 0f, 0f), riverBedMat);

            // Dynamic animated river surface (excluded from static batching)
            GameObject water = GameObject.CreatePrimitive(PrimitiveType.Cube);
            water.name = "RiverWater";
            water.transform.SetParent(_dynamicRoot, false);
            water.transform.position = new Vector3(0f, -0.18f, 0f);
            water.transform.localScale = new Vector3(103f, 0.08f, 11.4f);
            Renderer waterRend = water.GetComponent<Renderer>();
            waterRend.sharedMaterial = waterMat;
            waterRend.shadowCastingMode = ShadowCastingMode.Off;
            RemoveColliderSafe(water);
            water.AddComponent<RiverFlowAnimator>();

            // 2. Perimeter Temple Fortress Walls + Architectural Roof Eaves & Watchtowers
            CreateBox("Wall_North", new Vector3(0f, 5.0f, 52.5f), new Vector3(106f, 10f, 1f), wallMat);
            CreateBox("Wall_South", new Vector3(0f, 5.0f, -52.5f), new Vector3(106f, 10f, 1f), wallMat);
            CreateBox("Wall_East", new Vector3(52.5f, 5.0f, 0f), new Vector3(1f, 10f, 104f), wallMat);
            CreateBox("Wall_West", new Vector3(-52.5f, 5.0f, 0f), new Vector3(1f, 10f, 104f), wallMat);
            CreateBox("Trim_North", new Vector3(0f, 7.6f, 51.9f), new Vector3(100f, 0.22f, 0.15f), toriiRedMat, false, false);
            CreateBox("Trim_South", new Vector3(0f, 7.6f, -51.9f), new Vector3(100f, 0.22f, 0.15f), toriiRedMat, false, false);
            BuildFortressRoofEaves(pagodaRoofMat, darkTimber, toriiRedMat);

            // 3. Central Japanese Bridge + Pagoda Gazebo (with FIXED ramp slopes leading UP to deck!)
            CreateBox("MainBridge_Deck", new Vector3(0f, 1.55f, 0f), new Vector3(13f, 0.45f, 16f), bridgeWoodMat);
            CreateBox("MainBridge_Pillar_NW", new Vector3(-5.6f, 0.8f, 5.5f), new Vector3(1.2f, 3.2f, 1.2f), stoneGreyMat);
            CreateBox("MainBridge_Pillar_NE", new Vector3(5.6f, 0.8f, 5.5f), new Vector3(1.2f, 3.2f, 1.2f), stoneGreyMat);
            CreateBox("MainBridge_Pillar_SW", new Vector3(-5.6f, 0.8f, -5.5f), new Vector3(1.2f, 3.2f, 1.2f), stoneGreyMat);
            CreateBox("MainBridge_Pillar_SE", new Vector3(5.6f, 0.8f, -5.5f), new Vector3(1.2f, 3.2f, 1.2f), stoneGreyMat);
            CreateBox("MainBridge_Rail_W", new Vector3(-6.2f, 2.25f, 0f), new Vector3(0.32f, 0.95f, 15.6f), toriiRedMat);
            CreateBox("MainBridge_Rail_E", new Vector3(6.2f, 2.25f, 0f), new Vector3(0.32f, 0.95f, 15.6f), toriiRedMat);
            // +16.2 deg on North (z=+10.9) lifts -Z edge toward MainBridge_Deck; -16.2 deg on South (z=-10.9) lifts +Z edge!
            CreateRamp("MainBridge_Ramp_N", new Vector3(0f, 0.69f, 10.9f), new Vector3(8.8f, 0.42f, 6.4f), new Vector3(16.2f, 0f, 0f), bridgeWoodMat);
            CreateRamp("MainBridge_Ramp_S", new Vector3(0f, 0.69f, -10.9f), new Vector3(8.8f, 0.42f, 6.4f), new Vector3(-16.2f, 0f, 0f), bridgeWoodMat);
            BuildBridgeGiboshiPosts("MainBridge", 0f, 1.775f, 6.2f, 7.6f, toriiRedMat, goldBronzeMat);

            // Japanese Pagoda Pavilion right in the middle of the bridge
            BuildJapanesePavilion(new Vector3(0f, 1.78f, 0f), darkTimber, toriiRedMat, pagodaRoofMat, lanternGlow, goldBronzeMat);

            // Traditional Torii Gates guarding North and South approaches + stone approach paths
            BuildToriiGate("Torii_North", new Vector3(0f, 0f, 15.4f), 0f, toriiRedMat, darkTimber, stoneGreyMat);
            BuildToriiGate("Torii_South", new Vector3(0f, 0f, -15.4f), 0f, toriiRedMat, darkTimber, stoneGreyMat);
            CreateBox("ApproachPath_N", new Vector3(0f, 0.015f, 22.0f), new Vector3(7.6f, 0.04f, 16.5f), stoneGreyMat, false, false);
            CreateBox("ApproachPath_S", new Vector3(0f, 0.015f, -21.0f), new Vector3(7.6f, 0.04f, 14.5f), stoneGreyMat, false, false);

            // 4. Flank Bridges (West Timber Bridge & East Red Bridge — with FIXED ramp slopes!)
            CreateBox("WestBridge_Deck", new Vector3(-31f, 0.75f, 0f), new Vector3(5.4f, 0.35f, 12.6f), bridgeWoodMat);
            CreateBox("WestBridge_RailL", new Vector3(-33.5f, 1.30f, 0f), new Vector3(0.24f, 0.75f, 12.2f), toriiRedMat);
            CreateBox("WestBridge_RailR", new Vector3(-28.5f, 1.30f, 0f), new Vector3(0.24f, 0.75f, 12.2f), toriiRedMat);
            CreateRamp("WestBridge_RampN", new Vector3(-31f, 0.34f, 8.3f), new Vector3(5.0f, 0.30f, 4.6f), new Vector3(11.8f, 0f, 0f), bridgeWoodMat);
            CreateRamp("WestBridge_RampS", new Vector3(-31f, 0.34f, -8.3f), new Vector3(5.0f, 0.30f, 4.6f), new Vector3(-11.8f, 0f, 0f), bridgeWoodMat);
            BuildBridgeGiboshiPosts("WestBridge", -31f, 0.925f, 2.5f, 6.0f, darkTimber, goldBronzeMat);

            CreateBox("EastBridge_Deck", new Vector3(31f, 0.95f, 0f), new Vector3(5.6f, 0.38f, 13.0f), darkTimber);
            CreateBox("EastBridge_RailL", new Vector3(28.3f, 1.46f, 0f), new Vector3(0.22f, 0.72f, 12.6f), toriiRedMat);
            CreateBox("EastBridge_RailR", new Vector3(33.7f, 1.46f, 0f), new Vector3(0.22f, 0.72f, 12.6f), toriiRedMat);
            CreateRamp("EastBridge_RampN", new Vector3(31f, 0.42f, 8.6f), new Vector3(5.2f, 0.34f, 4.8f), new Vector3(13.5f, 0f, 0f), bridgeWoodMat);
            CreateRamp("EastBridge_RampS", new Vector3(31f, 0.42f, -8.6f), new Vector3(5.2f, 0.34f, 4.8f), new Vector3(-13.5f, 0f, 0f), bridgeWoodMat);
            BuildBridgeGiboshiPosts("EastBridge", 31f, 1.14f, 2.7f, 6.2f, toriiRedMat, goldBronzeMat);

            // 5. North Sniper Pagoda Overlook Tower (y = 4.2m, Z = +39)
            CreateBox("SniperDeck", new Vector3(0f, 4.0f, 39f), new Vector3(18f, 0.6f, 8.5f), platformMat);
            CreateBox("SniperSupport_L", new Vector3(-8.2f, 2.0f, 39f), new Vector3(1.4f, 4.0f, 7.6f), darkTimber);
            CreateBox("SniperSupport_R", new Vector3(8.2f, 2.0f, 39f), new Vector3(1.4f, 4.0f, 7.6f), darkTimber);
            CreateBox("SniperParapet_Front", new Vector3(0f, 4.85f, 35.0f), new Vector3(15f, 1.1f, 0.45f), wallMat);
            CreateBox("SniperShield_L", new Vector3(-4.2f, 5.45f, 35.0f), new Vector3(2.6f, 1.6f, 0.45f), toriiRedMat);
            CreateBox("SniperShield_R", new Vector3(4.2f, 5.45f, 35.0f), new Vector3(2.6f, 1.6f, 0.45f), toriiRedMat);
            CreateRamp("SniperRamp_West", new Vector3(-15f, 2.0f, 39f), new Vector3(13f, 0.45f, 3.8f), new Vector3(0f, 0f, 19f), bridgeWoodMat);
            CreateRamp("SniperRamp_East", new Vector3(15f, 2.0f, 39f), new Vector3(13f, 0.45f, 3.8f), new Vector3(0f, 0f, -19f), bridgeWoodMat);
            // Overhang Pagoda Canopy over Sniper Tower
            CreateBox("SniperCanopy_Roof", new Vector3(0f, 7.95f, 39.2f), new Vector3(16.8f, 0.42f, 9.2f), pagodaRoofMat, false);
            CreateBox("SniperCanopy_BeamL", new Vector3(-7.6f, 6.0f, 42.6f), new Vector3(0.45f, 3.8f, 0.45f), toriiRedMat);
            CreateBox("SniperCanopy_BeamR", new Vector3(7.6f, 6.0f, 42.6f), new Vector3(0.45f, 3.8f, 0.45f), toriiRedMat);

            // 6. South Dojo Crate Warehouse (Z = -34) with Shoji Panels, Barrels & Weapon Rack
            CreateBox("WarehouseWall_W", new Vector3(-13.5f, 2.7f, -34f), new Vector3(1f, 5.4f, 18f), wallMat);
            CreateBox("WarehouseWall_E", new Vector3(13.5f, 2.7f, -34f), new Vector3(1f, 5.4f, 18f), wallMat);
            CreateBox("WarehouseShoji_W", new Vector3(-12.92f, 2.6f, -34f), new Vector3(0.08f, 2.8f, 11.5f), shojiMat, false, false);
            CreateBox("WarehouseShoji_E", new Vector3(12.92f, 2.6f, -34f), new Vector3(0.08f, 2.8f, 11.5f), shojiMat, false, false);
            CreateBox("WarehouseRoof", new Vector3(0f, 5.6f, -34f), new Vector3(28f, 0.5f, 18f), pagodaRoofMat);
            CreateBox("WarehouseRoofUpper", new Vector3(0f, 6.3f, -34f), new Vector3(22f, 0.65f, 12f), pagodaRoofMat, false);
            CreateBox("WarehouseTrim", new Vector3(0f, 5.3f, -25.05f), new Vector3(24f, 0.18f, 0.18f), neonAmber, false, false);
            CreateBox("Crate_WH_1", new Vector3(-5.2f, 1.1f, -30f), new Vector3(2.4f, 2.2f, 2.4f), crateOrange);
            CreateBox("Crate_WH_2", new Vector3(-5.2f, 3.0f, -30f), new Vector3(1.6f, 1.6f, 1.6f), crateOlive);
            CreateBox("Crate_WH_3", new Vector3(5.2f, 1.1f, -36f), new Vector3(2.4f, 2.2f, 4.4f), crateTeal);
            CreateBox("Crate_WH_4", new Vector3(0f, 0.9f, -33f), new Vector3(2.2f, 1.8f, 2.2f), crateOrange);
            BuildDojoProps(darkTimber, ironBandMat, bridgeWoodMat, toriiRedMat, shojiMat);

            // 7. West Bamboo Shrine & Catwalk
            CreateBox("WestWall", new Vector3(-22f, 2.2f, 22f), new Vector3(1.2f, 4.4f, 20f), bambooWallMat);
            CreateBox("WestWallCap", new Vector3(-22f, 4.55f, 22f), new Vector3(1.65f, 0.35f, 20.6f), pagodaRoofMat, false);
            CreateBox("WestCatwalk", new Vector3(-39f, 2.4f, -24f), new Vector3(5.5f, 0.45f, 20f), bridgeWoodMat);
            CreateRamp("WestCatwalkRamp_S", new Vector3(-39f, 1.2f, -37.5f), new Vector3(4.5f, 0.4f, 7.5f), new Vector3(-19f, 0f, 0f), bridgeWoodMat);
            CreateRamp("WestCatwalkRamp_N", new Vector3(-39f, 1.2f, -10.5f), new Vector3(4.5f, 0.4f, 7.5f), new Vector3(19f, 0f, 0f), bridgeWoodMat);
            CreateBox("WestCover_1", new Vector3(-16f, 1.0f, 18f), new Vector3(2.6f, 2.0f, 2.2f), crateTeal);
            CreateBox("WestCover_2", new Vector3(-16f, 1.0f, -18f), new Vector3(2.6f, 2.0f, 2.2f), crateOrange);

            // 8. East Courtyard & Tea House Generator Yard
            CreateBox("EastWall", new Vector3(22f, 2.2f, -22f), new Vector3(1.2f, 4.4f, 20f), bambooWallMat);
            CreateBox("EastWallCap", new Vector3(22f, 4.55f, -22f), new Vector3(1.65f, 0.35f, 20.6f), pagodaRoofMat, false);
            CreateBox("EastGen_1", new Vector3(38f, 1.5f, 24f), new Vector3(4.4f, 3.0f, 6.2f), darkTimber);
            CreateBox("EastGen_Roof1", new Vector3(38f, 3.25f, 24f), new Vector3(5.4f, 0.4f, 7.2f), pagodaRoofMat, false);
            CreateBox("EastGen_2", new Vector3(38f, 1.5f, 14f), new Vector3(4.4f, 3.0f, 5.2f), darkTimber);
            CreateBox("EastGen_Roof2", new Vector3(38f, 3.25f, 14f), new Vector3(5.4f, 0.4f, 6.2f), pagodaRoofMat, false);
            CreateBox("EastGenStrip_1", new Vector3(35.75f, 2.2f, 24f), new Vector3(0.14f, 0.25f, 5.4f), neonCyan, false, false);
            CreateBox("EastCover_1", new Vector3(16f, 1.0f, 18f), new Vector3(2.6f, 2.0f, 2.2f), crateOlive);
            CreateBox("EastCover_2", new Vector3(16f, 1.0f, -18f), new Vector3(2.6f, 2.0f, 2.2f), crateTeal);

            // 9. Midfield Zen Stones, Bamboo Takegaki Fences & Cover Crates
            CreateBox("MidCover_NW", new Vector3(-10f, 1.0f, 22f), new Vector3(3.4f, 2.0f, 1.8f), crateOrange);
            CreateBox("MidCover_NE", new Vector3(10f, 1.0f, 22f), new Vector3(3.4f, 2.0f, 1.8f), crateOrange);
            CreateBox("MidCover_SW", new Vector3(-10f, 1.0f, -20f), new Vector3(3.4f, 2.0f, 1.8f), crateTeal);
            CreateBox("MidCover_SE", new Vector3(10f, 1.0f, -20f), new Vector3(3.4f, 2.0f, 1.8f), crateTeal);
            BuildTakegakiFences(bambooWallMat, darkTimber);
            BuildZenCourtyardGardens(stoneGreyMat, darkTimber, waterMat);

            // 9b. Enterable Japanese House (Minka Tea House in SE Yard) + High NE Corner Watchtower with Stairs!
            BuildJapaneseHouse(new Vector3(34.5f, 0f, -35.5f), bridgeWoodMat, darkTimber, bambooWallMat, pagodaRoofMat, toriiRedMat, shojiMat, lanternGlow);
            BuildCornerWatchtowerWithStairs(bridgeWoodMat, darkTimber, pagodaRoofMat, toriiRedMat, stoneGreyMat, lanternGlow, goldBronzeMat);

            // 10. Japanese Vegetation: Sakura Trees, Pine Trees, Bamboo Groves, River Stones & Toro Lanterns
            BuildJapaneseVegetation(stoneGreyMat, lanternGlow);

            // 11. Weapon Spawners (all verified clear of walls + RPG-7V on top of NE High Watchtower!)
            CreateWeaponSpawner(0, WeaponId.Katana, new Vector3(0f, 1.80f, 0f));
            CreateWeaponSpawner(1, WeaponId.Sniper, new Vector3(0f, 4.30f, 39f));
            CreateWeaponSpawner(2, WeaponId.Shotgun, new Vector3(0f, 0f, -38f));
            CreateWeaponSpawner(3, WeaponId.SMG, new Vector3(-39f, 2.62f, -24f));
            CreateWeaponSpawner(4, WeaponId.SMG, new Vector3(38f, 0f, 19f));
            CreateWeaponSpawner(5, WeaponId.LMG, new Vector3(0f, 0f, 23f));
            CreateWeaponSpawner(6, WeaponId.HeavyPistol, new Vector3(-31f, 0.92f, 0f));
            CreateWeaponSpawner(7, WeaponId.DMR, new Vector3(31f, 1.14f, 0f));
            CreateWeaponSpawner(8, WeaponId.BurstSMG, new Vector3(-18.5f, 0f, 14f));
            CreateWeaponSpawner(9, WeaponId.AutoShotgun, new Vector3(18.5f, 0f, -14f));
            CreateWeaponSpawner(10, WeaponId.Pistol, new Vector3(-16f, 0f, -26f));
            CreateWeaponSpawner(11, WeaponId.AssaultRifle, new Vector3(16f, 0f, 26f));
            CreateWeaponSpawner(12, WeaponId.AssaultRifle, new Vector3(-16f, 0f, 26f));
            CreateWeaponSpawner(13, WeaponId.RPG, new Vector3(44.8f, 8.42f, 44.8f));

            // 12. 3 Designated Laptop Capture Locations (for Matrix Laptop mode!)
            LaptopSpawnPoints.Add(new Vector3(0f, 1.80f, 3.2f));
            LaptopSpawnPoints.Add(new Vector3(0f, 4.30f, 36.8f));
            LaptopSpawnPoints.Add(new Vector3(0f, 0.0f, -30.5f));

            // 13. Sakura Lantern & Bridge Point Lights (scaled by selected Time of Day)
            CreatePointLight("PavilionWarmLight", new Vector3(0f, 4.6f, 0f), new Color(1.0f, 0.74f, 0.38f), 26f, 2.3f, alwaysOn: false);
            CreatePointLight("WarehouseLight", new Vector3(0f, 4.5f, -34f), new Color(1.0f, 0.70f, 0.36f), 22f, 2.4f, alwaysOn: true);
            CreatePointLight("EastYardLight", new Vector3(38f, 4.5f, 19f), new Color(0.35f, 0.85f, 1.0f), 20f, 1.9f, alwaysOn: false);
            CreatePointLight("WestCatwalkLight", new Vector3(-39f, 5.0f, -24f), new Color(0.95f, 0.60f, 0.72f), 20f, 1.9f, alwaysOn: false);
            CreatePointLight("ToriiNorthLanternLight", new Vector3(0f, 3.2f, 15.4f), new Color(1.0f, 0.72f, 0.34f), 18f, 1.8f, alwaysOn: false);
            CreatePointLight("ToriiSouthLanternLight", new Vector3(0f, 3.2f, -15.4f), new Color(1.0f, 0.72f, 0.34f), 18f, 1.8f, alwaysOn: false);
            CreatePointLight("SniperTowerNightLight", new Vector3(0f, 6.4f, 39f), new Color(1.0f, 0.76f, 0.42f), 20f, 1.8f, alwaysOn: false);
            CreatePointLight("TowerTopLanternLight", new Vector3(44.8f, 10.6f, 44.8f), new Color(1.0f, 0.78f, 0.44f), 18f, 1.8f, alwaysOn: false);

            // 14. Spawn Points (12 spread across North & South banks)
            AddSpawn(new Vector3(-42f, 0.2f, 42f), 135f);
            AddSpawn(new Vector3(29f, 0.2f, 44f), -135f);
            AddSpawn(new Vector3(-22f, 0.2f, 44f), 165f);
            AddSpawn(new Vector3(19f, 0.2f, 44f), -165f);
            AddSpawn(new Vector3(-46f, 0.2f, 15f), 110f);
            AddSpawn(new Vector3(46f, 0.2f, 15f), -110f);
            AddSpawn(new Vector3(-42f, 0.2f, -42f), 45f);
            AddSpawn(new Vector3(42f, 0.2f, -44f), -45f);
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
            WaypointList.Add(new Vector3(-19f, 0.2f, 12f));
            WaypointList.Add(new Vector3(19f, 0.2f, 12f));
            WaypointList.Add(new Vector3(-19f, 0.2f, -12f));
            WaypointList.Add(new Vector3(19f, 0.2f, -12f));
            WaypointList.Add(new Vector3(-42f, 0.2f, 28f));
            WaypointList.Add(new Vector3(34.5f, 0.4f, -35.5f));
            WaypointList.Add(new Vector3(27f, 0.2f, 38f));
            WaypointList.Add(new Vector3(44.8f, 8.6f, 44.8f));
        }

        private static void BuildBridgeGiboshiPosts(string prefix, float centerX, float deckTopY, float halfWidth, float halfLen, Material postMat, Material bronzeMat)
        {
            float[] sx = { -halfWidth, halfWidth };
            float[] sz = { -halfLen, halfLen };
            for (int ix = 0; ix < sx.Length; ix++)
            {
                for (int iz = 0; iz < sz.Length; iz++)
                {
                    float px = centerX + sx[ix];
                    float pz = sz[iz];
                    CreateSubCyl(_staticRoot, $"{prefix}_Post_{ix}_{iz}", new Vector3(px, deckTopY + 0.55f, pz), new Vector3(0.32f, 0.55f, 0.32f), postMat, false, false);
                    CreateNoColSphere(_staticRoot, $"{prefix}_Giboshi_{ix}_{iz}", new Vector3(px, deckTopY + 1.18f, pz), new Vector3(0.38f, 0.36f, 0.38f), bronzeMat, false);
                }
            }
        }

        private static void BuildFortressRoofEaves(Material roofMat, Material darkTimber, Material redMat)
        {
            CreateBox("FortressEave_N", new Vector3(0f, 10.15f, 51.4f), new Vector3(106f, 0.45f, 2.2f), roofMat, false, false);
            CreateBox("FortressEave_S", new Vector3(0f, 10.15f, -51.4f), new Vector3(106f, 0.45f, 2.2f), roofMat, false, false);
            CreateBox("FortressEave_E", new Vector3(51.4f, 10.15f, 0f), new Vector3(2.2f, 0.45f, 104f), roofMat, false, false);
            CreateBox("FortressEave_W", new Vector3(-51.4f, 10.15f, 0f), new Vector3(2.2f, 0.45f, 104f), roofMat, false, false);

            // Corner Watchtower Pagoda Silhouettes on NW, SW, SE (NE corner has the enterable high Watchtower!)
            Vector3[] corners =
            {
                new Vector3(-50f, 0f, 50f),
                new Vector3(-50f, 0f, -50f),
                new Vector3(50f, 0f, -50f)
            };
            for (int i = 0; i < corners.Length; i++)
            {
                Vector3 c = corners[i];
                CreateSubBox(_staticRoot, $"CornerTower_{i}_Base", c + new Vector3(0f, 5.5f, 0f), new Vector3(5.8f, 11f, 5.8f), darkTimber, false, true);
                CreateSubBox(_staticRoot, $"CornerTower_{i}_Roof", c + new Vector3(0f, 11.4f, 0f), new Vector3(7.6f, 0.55f, 7.6f), roofMat, false, false);
                CreateSubBox(_staticRoot, $"CornerTower_{i}_Spire", c + new Vector3(0f, 12.2f, 0f), new Vector3(0.45f, 1.3f, 0.45f), redMat, false, false);
            }
        }

        private static void BuildJapaneseHouse(
            Vector3 center,
            Material woodFloorMat,
            Material darkTimber,
            Material bambooWallMat,
            Material roofMat,
            Material redMat,
            Material shojiMat,
            Material lanternMat)
        {
            var house = new GameObject("JapaneseMinkaHouse");
            house.transform.SetParent(_staticRoot, false);
            house.transform.position = center;

            // Raised Engawa veranda floor (top y = 0.24m) & 2 entry steps (North & West)
            CreateSubBox(house.transform, "HouseFloor", new Vector3(0f, 0.12f, 0f), new Vector3(9.0f, 0.24f, 8.0f), woodFloorMat, true, true);
            CreateSubBox(house.transform, "HouseStepN", new Vector3(0f, 0.06f, 4.42f), new Vector3(3.2f, 0.12f, 0.85f), woodFloorMat, true, false);
            CreateSubBox(house.transform, "HouseStepW", new Vector3(-4.92f, 0.06f, 0f), new Vector3(0.85f, 0.12f, 3.2f), woodFloorMat, true, false);

            // Corner & doorway timber pillars
            float[] px = { -4.2f, 4.2f };
            float[] pz = { -3.7f, 3.7f };
            for (int ix = 0; ix < 2; ix++)
            {
                for (int iz = 0; iz < 2; iz++)
                {
                    CreateSubBox(house.transform, $"CornerPost_{ix}_{iz}", new Vector3(px[ix], 1.95f, pz[iz]), new Vector3(0.38f, 3.5f, 0.38f), darkTimber, true, true);
                }
            }

            // Walls with wide open doorways on North (z=+3.7) & West (x=-4.2) + glowing Shoji panels
            CreateSubBox(house.transform, "WallNorthL", new Vector3(-2.75f, 1.95f, 3.7f), new Vector3(2.8f, 3.4f, 0.30f), bambooWallMat, true, true);
            CreateSubBox(house.transform, "WallNorthR", new Vector3(2.75f, 1.95f, 3.7f), new Vector3(2.8f, 3.4f, 0.30f), bambooWallMat, true, true);
            CreateSubBox(house.transform, "LintelN", new Vector3(0f, 3.25f, 3.7f), new Vector3(3.1f, 0.8f, 0.34f), darkTimber, true, false);

            CreateSubBox(house.transform, "WallWestN", new Vector3(-4.2f, 1.95f, 2.55f), new Vector3(0.30f, 3.4f, 2.3f), bambooWallMat, true, true);
            CreateSubBox(house.transform, "WallWestS", new Vector3(-4.2f, 1.95f, -2.55f), new Vector3(0.30f, 3.4f, 2.3f), bambooWallMat, true, true);
            CreateSubBox(house.transform, "LintelW", new Vector3(-4.2f, 3.25f, 0f), new Vector3(0.34f, 0.8f, 3.1f), darkTimber, true, false);

            CreateSubBox(house.transform, "WallSouth", new Vector3(0f, 1.95f, -3.7f), new Vector3(8.4f, 3.4f, 0.32f), darkTimber, true, true);
            CreateSubBox(house.transform, "ShojiSouth", new Vector3(0f, 2.0f, -3.50f), new Vector3(6.2f, 2.2f, 0.08f), shojiMat, false, false);
            CreateSubBox(house.transform, "WallEast", new Vector3(4.2f, 1.95f, 0f), new Vector3(0.32f, 3.4f, 7.4f), darkTimber, true, true);
            CreateSubBox(house.transform, "ShojiEast", new Vector3(4.0f, 2.0f, 0f), new Vector3(0.08f, 2.2f, 5.2f), shojiMat, false, false);

            // Traditional two-tier clay-tiled roof & red ridge beam
            CreateSubBox(house.transform, "RoofLower", new Vector3(0f, 3.85f, 0f), new Vector3(10.8f, 0.38f, 9.8f), roofMat, true, true);
            CreateSubBox(house.transform, "RoofUpper", new Vector3(0f, 4.45f, 0f), new Vector3(7.4f, 0.56f, 6.4f), roofMat, false, true);
            CreateSubBox(house.transform, "RoofRidge", new Vector3(0f, 4.86f, 0f), new Vector3(7.8f, 0.24f, 0.32f), redMat, false, false);

            // Interior Chabudai table, glowing ceiling lantern & light
            CreateSubBox(house.transform, "ChabudaiTable", new Vector3(0.6f, 0.58f, -0.4f), new Vector3(1.8f, 0.16f, 1.3f), darkTimber, true, false);
            CreateSubBox(house.transform, "ChabudaiBase", new Vector3(0.6f, 0.38f, -0.4f), new Vector3(1.2f, 0.28f, 0.9f), woodFloorMat, true, false);
            CreateSubBox(house.transform, "HouseLantern", new Vector3(0f, 3.15f, 0f), new Vector3(0.45f, 0.55f, 0.45f), lanternMat, false, false);
            CreatePointLight("JapaneseHouseLight", center + new Vector3(0f, 2.9f, 0f), new Color(1.0f, 0.76f, 0.42f), 14f, 2.0f);
        }

        private static void BuildCornerWatchtowerWithStairs(
            Material woodFloorMat,
            Material darkTimber,
            Material roofMat,
            Material redMat,
            Material stoneGreyMat,
            Material lanternMat,
            Material bronzeMat)
        {
            var tower = new GameObject("HighCornerWatchtower");
            tower.transform.SetParent(_staticRoot, false);

            // High Watchtower Top Deck at (44.8, y=8.40, 44.8), size 9.2 x 9.2 (X=40.2..49.4, Z=40.2..49.4)
            const float deckTopY = 8.40f;
            CreateSubBox(tower.transform, "TowerMainDeck", new Vector3(44.8f, deckTopY - 0.20f, 44.8f), new Vector3(9.2f, 0.40f, 9.2f), woodFloorMat, true, true);
            // Upper stair landing connecting Flight 2 into the West side of TowerMainDeck
            CreateSubBox(tower.transform, "TowerUpperLanding", new Vector3(38.0f, deckTopY - 0.20f, 47.9f), new Vector3(4.6f, 0.40f, 3.2f), woodFloorMat, true, true);
            // Mid Landing at y = 4.20m (X=35.9..40.1, Z=35.9..40.1)
            const float midTopY = 4.20f;
            CreateSubBox(tower.transform, "TowerMidLanding", new Vector3(38.0f, midTopY - 0.20f, 38.0f), new Vector3(4.2f, 0.40f, 4.2f), woodFloorMat, true, true);

            // Structural Support Pillars anchored cleanly to ground
            Vector3[] supportBases =
            {
                new Vector3(40.7f, 0f, 40.7f),
                new Vector3(48.9f, 0f, 40.7f),
                new Vector3(40.7f, 0f, 48.9f),
                new Vector3(48.9f, 0f, 48.9f)
            };
            for (int i = 0; i < supportBases.Length; i++)
            {
                Vector3 b = supportBases[i];
                CreateSubBox(tower.transform, $"TowerPlinth_{i}", b + new Vector3(0f, 0.4f, 0f), new Vector3(1.1f, 0.8f, 1.1f), stoneGreyMat, true, false);
                CreateSubBox(tower.transform, $"TowerPillar_{i}", b + new Vector3(0f, 6.2f, 0f), new Vector3(0.62f, 12.4f, 0.62f), redMat, true, true);
            }
            // Mid-landing & upper-landing support columns
            CreateSubBox(tower.transform, "MidCol_A", new Vector3(36.3f, 2.0f, 36.3f), new Vector3(0.48f, 4.0f, 0.48f), darkTimber, true, false);
            CreateSubBox(tower.transform, "MidCol_B", new Vector3(39.7f, 2.0f, 36.3f), new Vector3(0.48f, 4.0f, 0.48f), darkTimber, true, false);
            CreateSubBox(tower.transform, "UpperLandingCol", new Vector3(36.3f, 4.1f, 48.9f), new Vector3(0.48f, 8.2f, 0.48f), darkTimber, true, false);

            // Flight 1 Steps (18 wide steps climbing East along Z=38.0 from X=27.3 -> X=35.9, y=0 -> 4.20m)
            const int f1Steps = 18;
            for (int s = 0; s < f1Steps; s++)
            {
                float topY = (s + 1) * (midTopY / f1Steps);
                float xPos = Mathf.Lerp(27.54f, 35.66f, s / (float)(f1Steps - 1));
                CreateSubBox(tower.transform, $"StairF1_{s}", new Vector3(xPos, topY - 0.22f, 38.0f), new Vector3(0.62f, 0.44f, 3.2f), woodFloorMat, true, false);
            }
            // Flight 1 side stringers/railings angled parallel to stairs
            CreateSubRamp(tower.transform, "StairF1_RailN", new Vector3(31.6f, 2.65f, 39.75f), new Vector3(9.6f, 0.20f, 0.18f), new Vector3(0f, 0f, 26f), redMat, false);
            CreateSubRamp(tower.transform, "StairF1_RailS", new Vector3(31.6f, 2.65f, 36.25f), new Vector3(9.6f, 0.20f, 0.18f), new Vector3(0f, 0f, 26f), redMat, false);

            // Flight 2 Steps (17 wide steps climbing North along X=38.0 from Z=40.1 -> Z=46.3, y=4.20 -> 8.40m)
            const int f2Steps = 17;
            for (int s = 0; s < f2Steps; s++)
            {
                float topY = midTopY + (s + 1) * ((deckTopY - midTopY) / f2Steps);
                float zPos = Mathf.Lerp(40.28f, 46.12f, s / (float)(f2Steps - 1));
                CreateSubBox(tower.transform, $"StairF2_{s}", new Vector3(38.0f, topY - 0.23f, zPos), new Vector3(3.2f, 0.46f, 0.50f), woodFloorMat, true, false);
            }
            CreateSubRamp(tower.transform, "StairF2_RailW", new Vector3(36.25f, 6.85f, 43.2f), new Vector3(0.18f, 0.20f, 7.6f), new Vector3(-34f, 0f, 0f), redMat, false);
            CreateSubRamp(tower.transform, "StairF2_RailE", new Vector3(39.75f, 6.85f, 43.2f), new Vector3(0.18f, 0.20f, 7.6f), new Vector3(-34f, 0f, 0f), redMat, false);

            // Top Deck Protective Railings (opening left clear on West side Z=46.2..49.4 for stair arrival)
            CreateSubBox(tower.transform, "DeckRail_S", new Vector3(44.8f, deckTopY + 0.50f, 40.35f), new Vector3(9.0f, 1.0f, 0.26f), darkTimber, true, false);
            CreateSubBox(tower.transform, "DeckRail_N", new Vector3(44.8f, deckTopY + 0.50f, 49.25f), new Vector3(9.0f, 1.0f, 0.26f), darkTimber, true, false);
            CreateSubBox(tower.transform, "DeckRail_E", new Vector3(49.25f, deckTopY + 0.50f, 44.8f), new Vector3(0.26f, 1.0f, 9.0f), darkTimber, true, false);
            CreateSubBox(tower.transform, "DeckRail_W", new Vector3(40.35f, deckTopY + 0.50f, 43.2f), new Vector3(0.26f, 1.0f, 5.8f), darkTimber, true, false);
            CreateSubBox(tower.transform, "LandingRail_N", new Vector3(38.0f, deckTopY + 0.50f, 49.35f), new Vector3(4.4f, 1.0f, 0.24f), darkTimber, true, false);
            CreateSubBox(tower.transform, "LandingRail_W", new Vector3(35.85f, deckTopY + 0.50f, 47.9f), new Vector3(0.24f, 1.0f, 3.0f), darkTimber, true, false);

            // Grand Pagoda Watchtower Roof crowning the NE corner skyway + warm lanterns
            CreateSubBox(tower.transform, "TowerRoof1", new Vector3(44.8f, 12.60f, 44.8f), new Vector3(11.0f, 0.42f, 11.0f), roofMat, false, true);
            CreateSubBox(tower.transform, "TowerRoof2", new Vector3(44.8f, 13.40f, 44.8f), new Vector3(7.0f, 0.52f, 7.0f), roofMat, false, true);
            CreateSubBox(tower.transform, "TowerSpire", new Vector3(44.8f, 14.35f, 44.8f), new Vector3(0.55f, 1.5f, 0.55f), bronzeMat, false, false);
            CreateSubBox(tower.transform, "TowerLantern", new Vector3(44.8f, 11.9f, 44.8f), new Vector3(0.55f, 0.65f, 0.55f), lanternMat, false, false);
            CreatePointLight("CornerTowerLight", new Vector3(44.8f, 11.3f, 44.8f), new Color(1.0f, 0.68f, 0.30f), 18f, 2.2f);
        }

        private static void CreateSubRamp(Transform parent, string name, Vector3 localPos, Vector3 scale, Vector3 euler, Material mat, bool keepCol)
        {
            GameObject r = GameObject.CreatePrimitive(PrimitiveType.Cube);
            r.name = name;
            r.transform.SetParent(parent, false);
            r.transform.localPosition = localPos;
            r.transform.localRotation = Quaternion.Euler(euler);
            r.transform.localScale = scale;
            Renderer rend = r.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            r.isStatic = true;
            if (!keepCol) RemoveColliderSafe(r);
        }

        private static void BuildDojoProps(Material darkTimber, Material ironBandMat, Material woodMat, Material redMat, Material shojiMat)
        {
            // Sake / Supply Barrels near Warehouse and East Yard
            Vector3[] barrels =
            {
                new Vector3(-9.5f, 0.55f, -26.5f),
                new Vector3(-10.8f, 0.55f, -27.2f),
                new Vector3(9.8f, 0.55f, -27.0f),
                new Vector3(34.5f, 0.55f, 20.5f),
                new Vector3(34.5f, 0.55f, 17.5f),
                new Vector3(-20.2f, 0.55f, 12.2f)
            };
            for (int i = 0; i < barrels.Length; i++)
            {
                Vector3 b = barrels[i];
                CreateSubCyl(_staticRoot, $"SakeBarrel_{i}", b, new Vector3(0.90f, 0.55f, 0.90f), woodMat, true, true);
                CreateSubCyl(_staticRoot, $"BarrelBandTop_{i}", b + new Vector3(0f, 0.30f, 0f), new Vector3(0.94f, 0.06f, 0.94f), ironBandMat, false, false);
                CreateSubCyl(_staticRoot, $"BarrelBandBot_{i}", b - new Vector3(0f, 0.30f, 0f), new Vector3(0.94f, 0.06f, 0.94f), ironBandMat, false, false);
            }

            // Dojo Banner / Nobori Flags flanking South Warehouse
            CreateSubCyl(_staticRoot, "BannerPole_L", new Vector3(-11.8f, 2.2f, -24.8f), new Vector3(0.14f, 2.2f, 0.14f), darkTimber, false, false);
            CreateSubBox(_staticRoot, "BannerCloth_L", new Vector3(-11.3f, 2.8f, -24.8f), new Vector3(0.85f, 2.2f, 0.06f), redMat, false, false);
            CreateSubCyl(_staticRoot, "BannerPole_R", new Vector3(11.8f, 2.2f, -24.8f), new Vector3(0.14f, 2.2f, 0.14f), darkTimber, false, false);
            CreateSubBox(_staticRoot, "BannerCloth_R", new Vector3(11.3f, 2.8f, -24.8f), new Vector3(0.85f, 2.2f, 0.06f), redMat, false, false);

            // Tea House Shoji Screen Backdrop behind Warehouse
            CreateSubBox(_staticRoot, "DojoBackShoji", new Vector3(0f, 2.1f, -43.5f), new Vector3(14f, 3.6f, 0.25f), shojiMat, true, true);
            CreateSubBox(_staticRoot, "DojoBackFrame", new Vector3(0f, 4.05f, -43.5f), new Vector3(14.8f, 0.35f, 0.45f), darkTimber, true, true);
        }

        private static void BuildTakegakiFences(Material bambooMat, Material darkTimber)
        {
            Vector3[] fenceCenters =
            {
                new Vector3(-16f, 0.7f, 30.5f),
                new Vector3(16f, 0.7f, 30.5f),
                new Vector3(-36f, 0.7f, 11.2f),
                new Vector3(36f, 0.7f, 11.2f),
                new Vector3(-28f, 0.7f, -13.0f),
                new Vector3(28f, 0.7f, -13.0f)
            };
            for (int i = 0; i < fenceCenters.Length; i++)
            {
                Vector3 fc = fenceCenters[i];
                CreateSubBox(_staticRoot, $"BambooFence_{i}", fc, new Vector3(5.6f, 1.35f, 0.24f), bambooMat, true, true);
                CreateSubCyl(_staticRoot, $"FencePostL_{i}", fc + new Vector3(-2.7f, 0.1f, 0f), new Vector3(0.18f, 0.85f, 0.18f), darkTimber, false, false);
                CreateSubCyl(_staticRoot, $"FencePostR_{i}", fc + new Vector3(2.7f, 0.1f, 0f), new Vector3(0.18f, 0.85f, 0.18f), darkTimber, false, false);
            }
        }

        private static void BuildZenCourtyardGardens(Material stoneGreyMat, Material darkTimber, Material waterMat)
        {
            Vector3[] zenPads =
            {
                new Vector3(-34f, 0.04f, 22f),
                new Vector3(34f, 0.04f, -24f)
            };
            for (int i = 0; i < zenPads.Length; i++)
            {
                Vector3 zp = zenPads[i];
                CreateSubBox(_staticRoot, $"ZenCourtyard_{i}", zp, new Vector3(7.2f, 0.10f, 7.2f), stoneGreyMat, false, false);
                CreateSubBox(_staticRoot, $"ZenBorderN_{i}", zp + new Vector3(0f, 0.16f, 3.6f), new Vector3(7.5f, 0.24f, 0.28f), darkTimber, false, false);
                CreateSubBox(_staticRoot, $"ZenBorderS_{i}", zp + new Vector3(0f, 0.16f, -3.6f), new Vector3(7.5f, 0.24f, 0.28f), darkTimber, false, false);
                // Chozuya stone basin
                CreateSubCyl(_staticRoot, $"ZenBasin_{i}", zp + new Vector3(0f, 0.45f, 0f), new Vector3(1.5f, 0.42f, 1.5f), stoneGreyMat, true, true);
                CreateSubCyl(_staticRoot, $"ZenWater_{i}", zp + new Vector3(0f, 0.82f, 0f), new Vector3(1.1f, 0.08f, 1.1f), waterMat, false, false);
                // Zen rocks
                CreateNoColSphere(_staticRoot, $"ZenRockA_{i}", zp + new Vector3(2.0f, 0.35f, 1.6f), new Vector3(1.2f, 0.7f, 1.0f), stoneGreyMat, true);
                CreateNoColSphere(_staticRoot, $"ZenRockB_{i}", zp + new Vector3(-1.8f, 0.28f, -1.5f), new Vector3(0.95f, 0.55f, 0.85f), stoneGreyMat, false);
            }
        }

        private static void BuildJapanesePavilion(Vector3 pos, Material darkTimber, Material redLacquer, Material roofMat, Material lanternMat, Material bronzeMat)
        {
            var pav = new GameObject("JapanesePavilion");
            pav.transform.SetParent(_staticRoot, false);
            pav.transform.position = pos;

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
                CreateSubCyl(pav.transform, "Pillar", p, new Vector3(0.42f, 1.9f, 0.42f), redLacquer, true, true);
                CreateSubBox(pav.transform, "PillarBase", new Vector3(p.x, 0.18f, p.z), new Vector3(0.62f, 0.36f, 0.62f), darkTimber, false, false);
            }

            CreateSubBox(pav.transform, "RoofTier1", new Vector3(0f, 3.85f, 0f), new Vector3(8.8f, 0.36f, 8.8f), roofMat, true, true);
            CreateSubBox(pav.transform, "RoofTrim1", new Vector3(0f, 3.65f, 0f), new Vector3(9.1f, 0.14f, 9.1f), darkTimber, false, false);
            CreateSubBox(pav.transform, "RoofTier2", new Vector3(0f, 4.55f, 0f), new Vector3(5.6f, 0.44f, 5.6f), roofMat, false, true);
            CreateSubBox(pav.transform, "RoofSpire", new Vector3(0f, 5.25f, 0f), new Vector3(0.42f, 1.15f, 0.42f), bronzeMat, false, false);

            foreach (Vector3 p in pillars)
            {
                CreateSubBox(pav.transform, "Lantern", new Vector3(p.x * 0.85f, 3.15f, p.z * 0.85f), new Vector3(0.35f, 0.48f, 0.35f), lanternMat, false, false);
            }
        }

        private static void BuildToriiGate(string name, Vector3 pos, float yaw, Material redMat, Material darkTimber, Material stoneMat)
        {
            var torii = new GameObject(name);
            torii.transform.SetParent(_staticRoot, false);
            torii.transform.position = pos;
            torii.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            CreateSubBox(torii.transform, "PlinthL", new Vector3(-3.8f, 0.32f, 0f), new Vector3(0.86f, 0.64f, 0.86f), stoneMat, true, true);
            CreateSubBox(torii.transform, "PlinthR", new Vector3(3.8f, 0.32f, 0f), new Vector3(0.86f, 0.64f, 0.86f), stoneMat, true, true);
            CreateSubCyl(torii.transform, "PostL", new Vector3(-3.8f, 2.7f, 0f), new Vector3(0.50f, 2.7f, 0.50f), redMat, true, true);
            CreateSubCyl(torii.transform, "PostR", new Vector3(3.8f, 2.7f, 0f), new Vector3(0.50f, 2.7f, 0.50f), redMat, true, true);
            CreateSubBox(torii.transform, "LowerBeam", new Vector3(0f, 4.3f, 0f), new Vector3(9.4f, 0.38f, 0.44f), redMat, false, true);
            CreateSubBox(torii.transform, "UpperKasagi", new Vector3(0f, 5.3f, 0f), new Vector3(11.0f, 0.52f, 0.72f), darkTimber, false, true);
            CreateSubBox(torii.transform, "CenterTablet", new Vector3(0f, 4.8f, 0f), new Vector3(0.85f, 0.75f, 0.36f), darkTimber, false, false);
        }

        private static void BuildJapaneseVegetation(Material stoneGreyMat, Material lanternGlow)
        {
            Material barkMat = MaterialLibrary.GetPbrSet("JP_Bark", "japanese_cedar_bark", new Vector2(1.6f, 3.2f), Color.white, 0.02f, 0.18f, 1.15f);
            Material sakuraPink = MaterialLibrary.GetPbrNormalTint("JP_SakuraPink", new Color(0.96f, 0.58f, 0.74f), "leafy_grass", new Vector2(2.4f, 2.4f), 0.02f, 0.30f, 0.75f, new Color(0.16f, 0.05f, 0.08f));
            Material sakuraSoft = MaterialLibrary.GetPbrNormalTint("JP_SakuraSoft", new Color(0.99f, 0.76f, 0.85f), "leafy_grass", new Vector2(2.4f, 2.4f), 0.02f, 0.32f, 0.70f);
            Material pineDark = MaterialLibrary.GetPbrNormalTint("JP_PineDark", new Color(0.14f, 0.33f, 0.16f), "leafy_grass", new Vector2(2.6f, 2.6f), 0.02f, 0.24f, 0.85f);
            Material pineMid = MaterialLibrary.GetPbrNormalTint("JP_PineMid", new Color(0.20f, 0.44f, 0.20f), "leafy_grass", new Vector2(2.6f, 2.6f), 0.02f, 0.25f, 0.85f);
            Material bambooGreen = MaterialLibrary.GetPbrNormalTint("JP_BambooGreen", new Color(0.30f, 0.62f, 0.22f), "bamboo_wall", new Vector2(1f, 2.5f), 0.06f, 0.42f, 0.65f);
            Material bambooNode = MaterialLibrary.GetPbrNormalTint("JP_BambooNode", new Color(0.19f, 0.44f, 0.16f), "leafy_grass", new Vector2(2f, 2f), 0.04f, 0.30f, 0.70f);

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
                new Vector3(25.5f, 0f, 33f),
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
                    isSakura ? sakuraSoft : pineMid,
                    isSakura);
            }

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

            Vector3[] lanternSpots =
            {
                new Vector3(-6.2f, 0f, 14.4f),
                new Vector3(6.2f, 0f, 14.4f),
                new Vector3(-6.2f, 0f, -14.4f),
                new Vector3(6.2f, 0f, -14.4f),
                new Vector3(-26f, 0f, 6.8f),
                new Vector3(26f, 0f, -6.8f)
            };
            for (int i = 0; i < lanternSpots.Length; i++)
            {
                CreateStoneLantern($"ToroLantern_{i}", lanternSpots[i], stoneGreyMat, lanternGlow);
                CreatePointLight($"ToroLight_{i}", lanternSpots[i] + new Vector3(0f, 2.0f, 0f), new Color(1.0f, 0.72f, 0.34f), 15f, 1.55f, alwaysOn: false);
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
                rock.transform.SetParent(_staticRoot, false);
                rock.transform.position = boulders[i];
                rock.transform.localScale = new Vector3(2.8f, 1.5f, 2.2f);
                rock.GetComponent<Renderer>().sharedMaterial = stoneGreyMat;
                rock.isStatic = true;
            }
        }

        private static void CreateBambooCluster(string name, Vector3 pos, Material greenMat, Material nodeMat, int seed)
        {
            var cluster = new GameObject(name);
            cluster.transform.SetParent(_staticRoot, false);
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
                stalk.transform.localRotation = Quaternion.Euler((j - 2.5f) * 2.5f, 0f, (j % 2 == 0) ? 2f : -2f);
                stalk.transform.localScale = new Vector3(0.16f, h * 0.5f, 0.16f);
                Renderer sr = stalk.GetComponent<Renderer>();
                sr.sharedMaterial = greenMat;
                sr.shadowCastingMode = ShadowCastingMode.Off;
                stalk.isStatic = true;
                RemoveColliderSafe(stalk);

                CreateNoColSphere(cluster.transform, $"Leaf_{j}", localPos + new Vector3(0f, h * 0.46f, 0f), new Vector3(1.1f, 0.65f, 1.1f), nodeMat, false);
            }
        }

        private static void CreateStoneLantern(string name, Vector3 pos, Material stoneMat, Material glowMat)
        {
            var toro = new GameObject(name);
            toro.transform.SetParent(_staticRoot, false);
            toro.transform.position = pos;

            CreateSubCyl(toro.transform, "Pedestal", new Vector3(0f, 0.7f, 0f), new Vector3(0.45f, 0.7f, 0.45f), stoneMat, true, true);
            CreateSubBox(toro.transform, "FireBox", new Vector3(0f, 1.65f, 0f), new Vector3(0.55f, 0.55f, 0.55f), glowMat, false, false);
            CreateSubBox(toro.transform, "Cap", new Vector3(0f, 2.08f, 0f), new Vector3(0.95f, 0.25f, 0.95f), stoneMat, false, true);
        }

        private static void CreateTree(string name, Vector3 pos, float scale, Material barkMat, Material crownA, Material crownB, bool isSakura)
        {
            var tree = new GameObject(name);
            tree.transform.SetParent(_staticRoot, false);
            tree.transform.position = pos;

            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(tree.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 2.0f * scale, 0f);
            trunk.transform.localScale = new Vector3(0.65f * scale, 2.0f * scale, 0.65f * scale);
            trunk.GetComponent<Renderer>().sharedMaterial = barkMat;
            trunk.isStatic = true;

            CreateNoColSphere(tree.transform, "CanopyMain", new Vector3(0f, 4.3f * scale, 0f), new Vector3(3.6f, 2.6f, 3.6f) * scale, crownA, false);
            CreateNoColSphere(tree.transform, "CanopyTop", new Vector3(0.3f * scale, 5.6f * scale, -0.2f * scale), new Vector3(2.6f, 2.0f, 2.6f) * scale, crownB, false);
            CreateNoColSphere(tree.transform, "CanopySide", new Vector3(-0.9f * scale, 4.0f * scale, 0.7f * scale), new Vector3(2.2f, 1.8f, 2.2f) * scale, crownA, false);

            // Fallen cherry blossom petals around base of sakura trees
            if (isSakura)
            {
                CreateNoColSphere(tree.transform, "PetalCarpetA", new Vector3(0.9f * scale, 0.03f, 0.6f * scale), new Vector3(1.8f, 0.03f, 1.5f) * scale, crownB, false);
                CreateNoColSphere(tree.transform, "PetalCarpetB", new Vector3(-0.8f * scale, 0.03f, -0.9f * scale), new Vector3(1.5f, 0.03f, 1.4f) * scale, crownA, false);
            }
        }

        internal static void CreateNoColSphere(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool castShadows = true)
        {
            GameObject s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            s.name = name;
            s.transform.SetParent(parent, false);
            s.transform.localPosition = localPos;
            s.transform.localScale = scale;
            Renderer r = s.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            s.isStatic = true;
            RemoveColliderSafe(s);
        }

        internal static void CreateSubBox(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCol, bool castShadows = true)
        {
            GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
            b.name = name;
            b.transform.SetParent(parent, false);
            b.transform.localPosition = localPos;
            b.transform.localScale = scale;
            Renderer r = b.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            b.isStatic = true;
            if (!keepCol) RemoveColliderSafe(b);
        }

        internal static void CreateSubCyl(Transform parent, string name, Vector3 localPos, Vector3 scale, Material mat, bool keepCol, bool castShadows = true)
        {
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            c.name = name;
            c.transform.SetParent(parent, false);
            c.transform.localPosition = localPos;
            c.transform.localScale = scale;
            Renderer r = c.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            c.isStatic = true;
            if (!keepCol) RemoveColliderSafe(c);
        }

        private static void ApplyTimeOfDayAtmosphereAndMoon(MatchTimeOfDay timeOfDay)
        {
            Light sun = Object.FindAnyObjectByType<Light>();
            if (sun == null || sun.type != LightType.Directional)
            {
                var sunGo = new GameObject("ArenaSun");
                sunGo.transform.SetParent(_mapRoot.transform, false);
                sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
            }
            sun.shadows = LightShadows.Soft;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;

            if (timeOfDay == MatchTimeOfDay.Day)
            {
                sun.transform.rotation = Quaternion.Euler(54f, -32f, 0f);
                sun.color = new Color(1.0f, 0.98f, 0.92f);
                sun.intensity = 1.95f;
                RenderSettings.ambientSkyColor = new Color(0.58f, 0.68f, 0.86f);
                RenderSettings.ambientEquatorColor = new Color(0.56f, 0.56f, 0.58f);
                RenderSettings.ambientGroundColor = new Color(0.28f, 0.27f, 0.25f);
                RenderSettings.fogColor = new Color(0.62f, 0.72f, 0.84f);
                RenderSettings.fogDensity = 0.0022f;
                ApplySkyCameraBackdrop(CameraClearFlags.Skybox, new Color(0.48f, 0.68f, 0.92f));
            }
            else if (timeOfDay == MatchTimeOfDay.Night)
            {
                sun.transform.rotation = Quaternion.Euler(46f, 140f, 0f);
                sun.color = new Color(0.54f, 0.68f, 0.98f);
                sun.intensity = 0.64f;
                RenderSettings.ambientSkyColor = new Color(0.15f, 0.20f, 0.34f);
                RenderSettings.ambientEquatorColor = new Color(0.10f, 0.14f, 0.24f);
                RenderSettings.ambientGroundColor = new Color(0.06f, 0.08f, 0.12f);
                RenderSettings.fogColor = new Color(0.035f, 0.052f, 0.115f);
                RenderSettings.fogDensity = 0.0048f;
                ApplySkyCameraBackdrop(CameraClearFlags.SolidColor, new Color(0.030f, 0.045f, 0.105f));
                BuildNightMoonAndStars();
            }
            else
            {
                sun.transform.rotation = Quaternion.Euler(30f, -38f, 0f);
                sun.color = new Color(1.0f, 0.87f, 0.72f);
                sun.intensity = 1.60f;
                RenderSettings.ambientSkyColor = new Color(0.42f, 0.48f, 0.62f);
                RenderSettings.ambientEquatorColor = new Color(0.54f, 0.47f, 0.44f);
                RenderSettings.ambientGroundColor = new Color(0.20f, 0.19f, 0.18f);
                RenderSettings.fogColor = new Color(0.24f, 0.23f, 0.29f);
                RenderSettings.fogDensity = 0.0040f;
                ApplySkyCameraBackdrop(CameraClearFlags.Skybox, new Color(0.32f, 0.26f, 0.36f));
            }

            foreach (MapLightEntry entry in MapLights)
            {
                if (entry.LightComp == null) continue;
                if (timeOfDay == MatchTimeOfDay.Day)
                {
                    entry.LightComp.enabled = entry.AlwaysOn;
                    if (entry.AlwaysOn) entry.LightComp.intensity = entry.BaseIntensity * 0.72f;
                }
                else if (timeOfDay == MatchTimeOfDay.Night)
                {
                    entry.LightComp.enabled = true;
                    entry.LightComp.intensity = entry.BaseIntensity * 1.48f;
                }
                else
                {
                    entry.LightComp.enabled = true;
                    entry.LightComp.intensity = entry.AlwaysOn ? entry.BaseIntensity : entry.BaseIntensity * 0.88f;
                }
            }
        }

        private static void ApplySkyCameraBackdrop(CameraClearFlags flags, Color bgColor)
        {
            Camera[] cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (Camera c in cams)
            {
                if (c == null || c.targetTexture != null) continue;
                c.clearFlags = flags;
                c.backgroundColor = bgColor;
            }
        }

        private static void BuildNightMoonAndStars()
        {
            var sky = new GameObject("NightSkyBodies");
            sky.transform.SetParent(_dynamicRoot, false);

            Material moonMat = MaterialLibrary.GetUnlit("Sky_FullMoon", new Color(1.0f, 0.97f, 0.86f));
            Material haloMat = MaterialLibrary.GetGlassMaterial("Sky_MoonHalo", new Color(0.75f, 0.86f, 1.0f, 0.22f));
            Material starMat = MaterialLibrary.GetUnlit("Sky_Star", new Color(0.92f, 0.96f, 1.0f));

            Vector3 moonPos = new Vector3(-68f, 60f, 72f);
            GameObject moon = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            moon.name = "NightMoon";
            moon.transform.SetParent(sky.transform, false);
            moon.transform.position = moonPos;
            moon.transform.localScale = Vector3.one * 11.5f;
            moon.GetComponent<Renderer>().sharedMaterial = moonMat;
            moon.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            RemoveColliderSafe(moon);

            GameObject halo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            halo.name = "NightMoonHalo";
            halo.transform.SetParent(sky.transform, false);
            halo.transform.position = moonPos;
            halo.transform.localScale = Vector3.one * 15.8f;
            halo.GetComponent<Renderer>().sharedMaterial = haloMat;
            halo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            RemoveColliderSafe(halo);

            for (int i = 0; i < 48; i++)
            {
                float theta = (i * 2.399963f);
                float elev = 0.28f + 0.65f * ((i * 37 % 100) / 100f);
                float r = 112f;
                Vector3 starPos = new Vector3(
                    Mathf.Cos(theta) * Mathf.Cos(elev) * r,
                    Mathf.Sin(elev) * r + 14f,
                    Mathf.Sin(theta) * Mathf.Cos(elev) * r);
                if (Vector3.Distance(starPos, moonPos) < 16f) continue;

                GameObject star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                star.name = $"NightStar_{i}";
                star.transform.SetParent(sky.transform, false);
                star.transform.position = starPos;
                float size = (i % 4 == 0) ? 0.55f : 0.34f;
                star.transform.localScale = Vector3.one * size;
                star.GetComponent<Renderer>().sharedMaterial = starMat;
                star.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                RemoveColliderSafe(star);
            }
        }

        internal static void CreatePointLight(string name, Vector3 pos, Color color, float range, float intensity, bool alwaysOn = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_mapRoot.transform, false);
            go.transform.position = pos;
            Light l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = LightShadows.None;
            MapLights.Add(new MapLightEntry
            {
                LightComp = l,
                BaseIntensity = intensity,
                AlwaysOn = alwaysOn
            });
        }

        internal static void CreateWeaponSpawner(byte id, WeaponId weapon, Vector3 pos)
        {
            var go = new GameObject($"WeaponSpawner_{id}_{weapon}");
            go.transform.SetParent(_dynamicRoot, false);
            go.transform.position = pos;
            WeaponSpawner spawner = go.AddComponent<WeaponSpawner>();
            spawner.Initialize(id, weapon);
        }

        internal static void AddSpawn(Vector3 pos, float yaw)
        {
            SpawnPoints.Add(new SpawnPointData { Position = pos, Yaw = yaw });
        }

        internal static GameObject CreateBox(string name, Vector3 pos, Vector3 scale, Material mat, bool withCollider = true, bool castShadows = true)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(_staticRoot, false);
            go.transform.position = pos;
            go.transform.localScale = scale;
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            if (!castShadows) r.shadowCastingMode = ShadowCastingMode.Off;
            go.isStatic = true;
            if (!withCollider) RemoveColliderSafe(go);
            return go;
        }

        internal static void CreateRamp(string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(_staticRoot, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            go.isStatic = true;
        }

        internal static void RemoveColliderSafe(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Object.Destroy(col);
            else Object.DestroyImmediate(col);
        }

        private sealed class RiverFlowAnimator : MonoBehaviour
        {
            private Material _mat;
            private Vector2 _offset;

            private void Awake()
            {
                Renderer r = GetComponent<Renderer>();
                if (r != null) _mat = r.sharedMaterial;
            }

            private void Update()
            {
                if (_mat == null) return;
                _offset.x = Mathf.Repeat(Time.time * 0.22f, 100f);
                _offset.y = Mathf.Sin(Time.time * 0.6f) * 0.04f;
                if (_mat.HasProperty("_BaseMap")) _mat.SetTextureOffset("_BaseMap", _offset);
                if (_mat.HasProperty("_MainTex")) _mat.SetTextureOffset("_MainTex", _offset);
                if (_mat.HasProperty("_BumpMap")) _mat.SetTextureOffset("_BumpMap", _offset);
            }
        }
    }
}
