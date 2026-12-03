using IronSight.Core;
using IronSight.Weapons;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronSight.Map
{
    /// <summary>
    /// Constructs the High-Quality "Cargo Warehouse & Mini-Mart" compound (104m x 104m)
    /// featuring a packed industrial warehouse hall (pallets, steel high-bay racks, cardboard cargo,
    /// barrels, cable spools, industrial clutter, forklifts, elevated catwalks, central crane with RPG),
    /// an adjacent brick Mini-Mart Shop with destructible glass windows and breakable shelf bottles,
    /// plus time-of-day responsive streetlights and indoor lighting.
    /// </summary>
    public static class WarehouseMapBuilder
    {
        private static ushort _nextPropId;

        public static void Build(Transform mapRoot, Transform staticRoot, Transform dynamicRoot, MatchTimeOfDay timeOfDay)
        {
            _nextPropId = 1;
            bool lampsOn = timeOfDay != MatchTimeOfDay.Day;
            float lampEmissionMul = timeOfDay == MatchTimeOfDay.Night ? 2.2f : 1.35f;

            // High-Quality 1K PBR Industrial & Commercial Material Palette
            Material asphaltMat = MaterialLibrary.GetPbrSet("WH_Asphalt", "wh_asphalt", new Vector2(22f, 22f), new Color(0.92f, 0.93f, 0.95f), 0.04f, 0.30f, 1.1f);
            Material concreteSlabMat = MaterialLibrary.GetPbrSet("WH_ConcreteSlab", "wh_concrete_floor", new Vector2(14f, 16f), new Color(0.95f, 0.96f, 0.97f), 0.05f, 0.42f, 1.0f);
            Material shopTileMat = MaterialLibrary.GetPbrSet("WH_ShopTile", "wh_concrete_floor", new Vector2(8f, 9f), new Color(1.0f, 0.97f, 0.92f), 0.08f, 0.54f, 0.55f);
            Material corrugatedMat = MaterialLibrary.GetPbrSet("WH_Corrugated", "wh_corrugated_iron", new Vector2(4.0f, 2.0f), new Color(0.86f, 0.90f, 0.94f), 0.52f, 0.48f, 1.15f);
            Material corrugatedBlueMat = MaterialLibrary.GetPbrSet("WH_CorrugatedBlue", "wh_corrugated_iron", new Vector2(3.5f, 1.6f), new Color(0.28f, 0.52f, 0.74f), 0.45f, 0.44f, 1.1f);
            Material corrugatedOrangeMat = MaterialLibrary.GetPbrSet("WH_CorrugatedOrange", "wh_corrugated_iron", new Vector2(3.5f, 1.6f), new Color(0.84f, 0.42f, 0.16f), 0.40f, 0.42f, 1.1f);
            Material corrugatedTealMat = MaterialLibrary.GetPbrSet("WH_CorrugatedTeal", "wh_corrugated_iron", new Vector2(3.5f, 1.6f), new Color(0.20f, 0.58f, 0.56f), 0.42f, 0.44f, 1.1f);
            Material brickWallMat = MaterialLibrary.GetPbrSet("WH_RedBrick", "wh_red_brick", new Vector2(3.2f, 1.8f), new Color(0.98f, 0.94f, 0.92f), 0.04f, 0.28f, 1.25f);
            Material plywoodMat = MaterialLibrary.GetPbrSet("WH_Plywood", "wh_plywood", new Vector2(2.2f, 2.2f), new Color(0.96f, 0.92f, 0.84f), 0.03f, 0.30f, 1.0f);
            Material cardboardMat = MaterialLibrary.GetPbrSet("WH_Cardboard", "wh_plywood", new Vector2(1.4f, 1.4f), new Color(0.76f, 0.62f, 0.44f), 0.02f, 0.22f, 0.75f);
            Material cardboardDarkMat = MaterialLibrary.GetPbrSet("WH_CardboardDark", "wh_plywood", new Vector2(1.6f, 1.6f), new Color(0.60f, 0.49f, 0.36f), 0.02f, 0.24f, 0.85f);
            Material rustySteelMat = MaterialLibrary.GetPbrSet("WH_RustySteel", "wh_rusty_metal", new Vector2(2.5f, 2.5f), new Color(0.88f, 0.88f, 0.88f), 0.64f, 0.42f, 1.15f);
            Material beamDarkSteelMat = MaterialLibrary.GetGunMetalPbr("WH_DarkSteel", new Color(0.18f, 0.20f, 0.24f), 0.78f, 0.54f);
            Material forkliftYellowMat = MaterialLibrary.GetPaintedMetalPbr("WH_ForkliftYellow", new Color(0.96f, 0.70f, 0.08f), 0.48f, 0.62f);
            Material rackOrangeMat = MaterialLibrary.GetPaintedMetalPbr("WH_RackOrange", new Color(0.92f, 0.34f, 0.08f), 0.50f, 0.55f);
            Material hazardStripeMat = MaterialLibrary.GetHazardMaterial();
            Material tireRubberMat = MaterialLibrary.GetSolid("WH_RubberTire", new Color(0.10f, 0.10f, 0.11f), 0.05f, 0.22f);

            Material wrapBlueMat = MaterialLibrary.GetPaintedMetalPbr("WH_WrapBlue", new Color(0.16f, 0.46f, 0.78f), 0.25f, 0.58f);
            Material toteGreenMat = MaterialLibrary.GetPaintedMetalPbr("WH_ToteGreen", new Color(0.22f, 0.62f, 0.36f), 0.18f, 0.55f);
            Material drumRedMat = MaterialLibrary.GetPaintedMetalPbr("WH_DrumRed", new Color(0.78f, 0.16f, 0.14f), 0.55f, 0.50f);
            Material drumBlueMat = MaterialLibrary.GetPaintedMetalPbr("WH_DrumBlue", new Color(0.16f, 0.42f, 0.76f), 0.55f, 0.50f);

            Material windowGlassMat = MaterialLibrary.GetGlassMaterial("WH_GlassWindow", new Color(0.68f, 0.88f, 0.96f, 0.36f));
            Material bottleGreenMat = MaterialLibrary.GetGlassMaterial("WH_BottleGreen", new Color(0.18f, 0.80f, 0.32f, 0.82f));
            Material bottleAmberMat = MaterialLibrary.GetGlassMaterial("WH_BottleAmber", new Color(0.88f, 0.48f, 0.12f, 0.84f));
            Material bottleCyanMat = MaterialLibrary.GetGlassMaterial("WH_BottleCyan", new Color(0.22f, 0.84f, 0.96f, 0.82f));
            Material bottleRubyMat = MaterialLibrary.GetGlassMaterial("WH_BottleRuby", new Color(0.86f, 0.18f, 0.28f, 0.84f));

            Material streetBulbMat = lampsOn
                ? MaterialLibrary.GetSolid("WH_StreetBulb_On", new Color(1.0f, 0.86f, 0.58f), 0.1f, 0.8f, new Color(1.0f, 0.82f, 0.46f) * lampEmissionMul)
                : MaterialLibrary.GetSolid("WH_StreetBulb_Off", new Color(0.76f, 0.80f, 0.84f), 0.1f, 0.65f);
            Material highBayBulbMat = MaterialLibrary.GetSolid("WH_HighBay_On", new Color(0.95f, 0.97f, 1.0f), 0.1f, 0.85f,
                new Color(0.88f, 0.94f, 1.0f) * (timeOfDay == MatchTimeOfDay.Night ? 2.0f : 1.25f));
            Material shopNeonMat = MaterialLibrary.GetSolid("WH_ShopNeon", new Color(0.20f, 0.95f, 0.68f), 0.2f, 0.9f,
                new Color(0.18f, 0.92f, 0.62f) * (lampsOn ? 1.95f : 0.9f));

            // 1. Compound Floor & Concrete Pads (104m x 104m)
            ArenaMapBuilder.CreateBox("YardAsphalt", new Vector3(0f, -0.50f, 0f), new Vector3(104f, 1f, 104f), asphaltMat);
            ArenaMapBuilder.CreateBox("WarehouseFloor", new Vector3(-7f, -0.47f, 0f), new Vector3(50f, 1f, 56f), concreteSlabMat);
            ArenaMapBuilder.CreateBox("ShopFloor", new Vector3(34f, -0.47f, -1f), new Vector3(18f, 1f, 22f), shopTileMat);

            // Safety floor stripes along main warehouse center lanes
            ArenaMapBuilder.CreateBox("LaneMark_N", new Vector3(-7f, 0.038f, 21f), new Vector3(44f, 0.015f, 0.45f), hazardStripeMat, false, false);
            ArenaMapBuilder.CreateBox("LaneMark_S", new Vector3(-7f, 0.038f, -21f), new Vector3(44f, 0.015f, 0.45f), hazardStripeMat, false, false);

            // Perimeter industrial concrete/corrugated security boundary walls
            ArenaMapBuilder.CreateBox("BoundWall_N", new Vector3(0f, 4.75f, 52.5f), new Vector3(106f, 9.5f, 1f), corrugatedMat);
            ArenaMapBuilder.CreateBox("BoundWall_S", new Vector3(0f, 4.75f, -52.5f), new Vector3(106f, 9.5f, 1f), corrugatedMat);
            ArenaMapBuilder.CreateBox("BoundWall_E", new Vector3(52.5f, 4.75f, 0f), new Vector3(1f, 9.5f, 104f), corrugatedMat);
            ArenaMapBuilder.CreateBox("BoundWall_W", new Vector3(-52.5f, 4.75f, 0f), new Vector3(1f, 9.5f, 104f), corrugatedMat);

            // 2. Massive Main Warehouse Shell (X: -32..+18, Z: -28..+28, Height: 10.6m)
            BuildMainWarehouseShell(corrugatedMat, beamDarkSteelMat, rustySteelMat, hazardStripeMat, highBayBulbMat);

            // 3. Warehouse Steel High-Bay Racking + Heavy Packed Inventory (pallets, boxes, totes, drums, cable spools, clutter)
            BuildWarehouseRacksAndCargo(staticRoot, plywoodMat, cardboardMat, cardboardDarkMat, rackOrangeMat, beamDarkSteelMat,
                rustySteelMat, wrapBlueMat, toteGreenMat, drumRedMat, drumBlueMat, tireRubberMat, hazardStripeMat);

            // 4. Two Shipping Containers Inside & Outside + Two Industrial Forklifts
            BuildShippingContainer(staticRoot, "WH_Container_Teal", new Vector3(-1f, 0.03f, -19f), false, corrugatedTealMat, rustySteelMat);
            BuildShippingContainer(staticRoot, "WH_Container_Orange", new Vector3(11.5f, 0.03f, 2f), false, corrugatedOrangeMat, rustySteelMat);
            BuildShippingContainer(staticRoot, "Yard_Container_Blue", new Vector3(-42f, 0f, 26f), true, corrugatedBlueMat, rustySteelMat);

            BuildForklift(staticRoot, "Forklift_Inside", new Vector3(-18.2f, 0.03f, -2.2f), 28f, forkliftYellowMat, beamDarkSteelMat, tireRubberMat, plywoodMat, cardboardMat);
            BuildForklift(staticRoot, "Forklift_Yard", new Vector3(-40.5f, 0f, 10f), 96f, forkliftYellowMat, beamDarkSteelMat, tireRubberMat, plywoodMat, cardboardDarkMat);

            // 5. Manager Glass Office (SW inside Warehouse, destructible glass windows)
            BuildManagerOffice(staticRoot, dynamicRoot, concreteSlabMat, corrugatedMat, beamDarkSteelMat, plywoodMat, windowGlassMat);

            // 6. Elevated Steel Catwalks + Stairs + Central Crane Gantry (RPG spawn)
            BuildCatwalksAndCrane(staticRoot, rustySteelMat, beamDarkSteelMat, forkliftYellowMat, hazardStripeMat);

            // 7. Adjacent Brick Mini-Mart Shop (X: 25..43, Z: -12..+10) with Destructible Glass Storefront & Bottles!
            BuildMiniMartShop(staticRoot, dynamicRoot, brickWallMat, shopTileMat, beamDarkSteelMat, plywoodMat, cardboardMat,
                shopNeonMat, highBayBulbMat, windowGlassMat, bottleGreenMat, bottleAmberMat, bottleCyanMat, bottleRubyMat);

            // 8. NE Yard Container Sniper Overlook + Steel Access Ramp
            BuildSniperContainerOverlook(staticRoot, corrugatedBlueMat, corrugatedOrangeMat, beamDarkSteelMat, rustySteelMat, hazardStripeMat);

            // 9. Exterior Streetlamps + Alley & Yard Props
            BuildYardStreetlampsAndProps(staticRoot, beamDarkSteelMat, streetBulbMat, drumRedMat, drumBlueMat, plywoodMat, cardboardDarkMat, tireRubberMat);

            // 10. Weapon Spawners (all 12 distinct weapons + duplicate AssaultRifle/SMG)
            ArenaMapBuilder.CreateWeaponSpawner(0, WeaponId.Katana, new Vector3(21.5f, 0.02f, -1.0f));
            ArenaMapBuilder.CreateWeaponSpawner(1, WeaponId.RPG, new Vector3(-7.0f, 4.65f, 3.0f));
            ArenaMapBuilder.CreateWeaponSpawner(2, WeaponId.Sniper, new Vector3(38.0f, 4.65f, 34.0f));
            ArenaMapBuilder.CreateWeaponSpawner(3, WeaponId.Shotgun, new Vector3(30.5f, 0.06f, 3.0f));
            ArenaMapBuilder.CreateWeaponSpawner(4, WeaponId.SMG, new Vector3(-17.5f, 0.06f, -18.5f));
            ArenaMapBuilder.CreateWeaponSpawner(5, WeaponId.LMG, new Vector3(-1.5f, 0.06f, 0.0f));
            ArenaMapBuilder.CreateWeaponSpawner(6, WeaponId.HeavyPistol, new Vector3(34.0f, 0.02f, -18.5f));
            ArenaMapBuilder.CreateWeaponSpawner(7, WeaponId.DMR, new Vector3(-14.0f, 4.65f, 22.5f));
            ArenaMapBuilder.CreateWeaponSpawner(8, WeaponId.BurstSMG, new Vector3(12.0f, 0.06f, -10.5f));
            ArenaMapBuilder.CreateWeaponSpawner(9, WeaponId.AutoShotgun, new Vector3(-41.0f, 0.02f, -5.0f));
            ArenaMapBuilder.CreateWeaponSpawner(10, WeaponId.Pistol, new Vector3(4.0f, 0.06f, 20.5f));
            ArenaMapBuilder.CreateWeaponSpawner(11, WeaponId.AssaultRifle, new Vector3(-10.0f, 0.02f, 38.5f));
            ArenaMapBuilder.CreateWeaponSpawner(12, WeaponId.AssaultRifle, new Vector3(-10.0f, 0.02f, -38.5f));

            // 11. 3 Laptop Capture Spots
            ArenaMapBuilder.LaptopSpawnPoints.Add(new Vector3(-4.0f, 0.05f, 0.0f));
            ArenaMapBuilder.LaptopSpawnPoints.Add(new Vector3(34.0f, 0.05f, -1.0f));
            ArenaMapBuilder.LaptopSpawnPoints.Add(new Vector3(-7.0f, 4.65f, 22.5f));

            // 12. Spawn Points (12 spread cleanly across North/South yard & flanks)
            ArenaMapBuilder.AddSpawn(new Vector3(-26f, 0.2f, 42f), 155f);
            ArenaMapBuilder.AddSpawn(new Vector3(-4f, 0.2f, 42f), 180f);
            ArenaMapBuilder.AddSpawn(new Vector3(18f, 0.2f, 42f), -155f);
            ArenaMapBuilder.AddSpawn(new Vector3(44f, 0.2f, 22f), -135f);
            ArenaMapBuilder.AddSpawn(new Vector3(-44f, 0.2f, 16f), 110f);
            ArenaMapBuilder.AddSpawn(new Vector3(46f, 0.2f, 2f), -90f);

            ArenaMapBuilder.AddSpawn(new Vector3(-26f, 0.2f, -42f), 25f);
            ArenaMapBuilder.AddSpawn(new Vector3(-4f, 0.2f, -42f), 0f);
            ArenaMapBuilder.AddSpawn(new Vector3(18f, 0.2f, -42f), -25f);
            ArenaMapBuilder.AddSpawn(new Vector3(44f, 0.2f, -24f), -45f);
            ArenaMapBuilder.AddSpawn(new Vector3(-44f, 0.2f, -16f), 70f);
            ArenaMapBuilder.AddSpawn(new Vector3(46f, 0.2f, -12f), -65f);

            // 13. AI Navigation Waypoints
            ArenaMapBuilder.WaypointList.Add(new Vector3(-18f, 0.2f, 26f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(4f, 0.2f, 26f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(-18f, 0.2f, -26f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(4f, 0.2f, -26f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(-18f, 0.2f, 0f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(-3f, 0.2f, 0f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(12f, 0.2f, 0f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(21.5f, 0.2f, -1f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(31f, 0.2f, -1f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(38.5f, 0.2f, 6f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(38.5f, 0.2f, -7f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(-37f, 0.2f, 4f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(-7f, 4.8f, 22.5f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(-7f, 4.8f, 3f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(38f, 4.8f, 34f));
            ArenaMapBuilder.WaypointList.Add(new Vector3(-26f, 0.2f, -16f));
        }

        private static void BuildMainWarehouseShell(
            Material wallMat,
            Material steelBeamMat,
            Material roofTrussMat,
            Material hazardMat,
            Material bulbMat)
        {
            // North Wall Z = +28 (Doors at X = -22..-14 and X = 0..+8)
            ArenaMapBuilder.CreateBox("WH_WallN_W", new Vector3(-27f, 5.25f, 28f), new Vector3(10f, 10.5f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_WallN_C", new Vector3(-7f, 5.25f, 28f), new Vector3(14f, 10.5f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_WallN_E", new Vector3(13f, 5.25f, 28f), new Vector3(10f, 10.5f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorHdrN1", new Vector3(-18f, 7.55f, 28f), new Vector3(8.2f, 5.9f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorHdrN2", new Vector3(4f, 7.55f, 28f), new Vector3(8.2f, 5.9f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorTrimN1", new Vector3(-18f, 4.65f, 28.4f), new Vector3(8.4f, 0.28f, 0.16f), hazardMat, false, false);
            ArenaMapBuilder.CreateBox("WH_DoorTrimN2", new Vector3(4f, 4.65f, 28.4f), new Vector3(8.4f, 0.28f, 0.16f), hazardMat, false, false);

            // South Wall Z = -28 (Doors at X = -22..-14 and X = 0..+8)
            ArenaMapBuilder.CreateBox("WH_WallS_W", new Vector3(-27f, 5.25f, -28f), new Vector3(10f, 10.5f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_WallS_C", new Vector3(-7f, 5.25f, -28f), new Vector3(14f, 10.5f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_WallS_E", new Vector3(13f, 5.25f, -28f), new Vector3(10f, 10.5f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorHdrS1", new Vector3(-18f, 7.55f, -28f), new Vector3(8.2f, 5.9f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorHdrS2", new Vector3(4f, 7.55f, -28f), new Vector3(8.2f, 5.9f, 0.7f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorTrimS1", new Vector3(-18f, 4.65f, -28.4f), new Vector3(8.4f, 0.28f, 0.16f), hazardMat, false, false);
            ArenaMapBuilder.CreateBox("WH_DoorTrimS2", new Vector3(4f, 4.65f, -28.4f), new Vector3(8.4f, 0.28f, 0.16f), hazardMat, false, false);

            // West Wall X = -32 (Truck Bay opening at Z = -1..+9)
            ArenaMapBuilder.CreateBox("WH_WallW_S", new Vector3(-32f, 5.25f, -14.5f), new Vector3(0.7f, 10.5f, 27f), wallMat);
            ArenaMapBuilder.CreateBox("WH_WallW_N", new Vector3(-32f, 5.25f, 18.5f), new Vector3(0.7f, 10.5f, 19f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorHdrW", new Vector3(-32f, 7.55f, 4f), new Vector3(0.7f, 5.9f, 10.2f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorTrimW", new Vector3(-32.4f, 4.65f, 4f), new Vector3(0.16f, 0.28f, 10.4f), hazardMat, false, false);

            // East Wall X = +18 (Doors to Mini-Mart Alley at Z = -5..+5 and Z = -20..-14)
            ArenaMapBuilder.CreateBox("WH_WallE_S", new Vector3(18f, 5.25f, -24f), new Vector3(0.7f, 10.5f, 8f), wallMat);
            ArenaMapBuilder.CreateBox("WH_WallE_M", new Vector3(18f, 5.25f, -9.5f), new Vector3(0.7f, 10.5f, 9f), wallMat);
            ArenaMapBuilder.CreateBox("WH_WallE_N", new Vector3(18f, 5.25f, 16.5f), new Vector3(0.7f, 10.5f, 23f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorHdrE1", new Vector3(18f, 7.55f, 0f), new Vector3(0.7f, 5.9f, 10.2f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorHdrE2", new Vector3(18f, 7.55f, -17f), new Vector3(0.7f, 5.9f, 6.2f), wallMat);
            ArenaMapBuilder.CreateBox("WH_DoorTrimE1", new Vector3(18.4f, 4.65f, 0f), new Vector3(0.16f, 0.28f, 10.4f), hazardMat, false, false);

            // Corrugated Roof + Structural Trusses + 6 High-Bay Overhead Lights
            ArenaMapBuilder.CreateBox("WH_Roof", new Vector3(-7f, 10.65f, 0f), new Vector3(52f, 0.5f, 58f), roofTrussMat, true, true);
            for (int iz = -20; iz <= 20; iz += 10)
            {
                ArenaMapBuilder.CreateBox($"WH_RoofTruss_{iz}", new Vector3(-7f, 10.15f, iz), new Vector3(49f, 0.48f, 0.42f), steelBeamMat, false, false);
                ArenaMapBuilder.CreateBox($"WH_PillarW_{iz}", new Vector3(-31.4f, 5.2f, iz), new Vector3(0.55f, 10.2f, 0.55f), steelBeamMat, true, false);
                ArenaMapBuilder.CreateBox($"WH_PillarE_{iz}", new Vector3(17.4f, 5.2f, iz), new Vector3(0.55f, 10.2f, 0.55f), steelBeamMat, true, false);
            }

            float[] lampXs = { -19f, 4f };
            float[] lampZs = { -15f, 0f, 15f };
            int lIdx = 0;
            foreach (float lx in lampXs)
            {
                foreach (float lz in lampZs)
                {
                    ArenaMapBuilder.CreateBox($"WH_HighBayHood_{lIdx}", new Vector3(lx, 9.75f, lz), new Vector3(2.2f, 0.22f, 1.0f), steelBeamMat, false, false);
                    ArenaMapBuilder.CreateBox($"WH_HighBayBulb_{lIdx}", new Vector3(lx, 9.58f, lz), new Vector3(1.8f, 0.14f, 0.72f), bulbMat, false, false);
                    ArenaMapBuilder.CreatePointLight($"WH_HighBayLight_{lIdx}", new Vector3(lx, 8.8f, lz), new Color(0.90f, 0.95f, 1.0f), 26f, 2.35f, alwaysOn: true);
                    lIdx++;
                }
            }
        }

        private static void BuildWarehouseRacksAndCargo(
            Transform staticRoot,
            Material plywoodMat,
            Material cardboardMat,
            Material cardboardDarkMat,
            Material rackOrangeMat,
            Material darkSteelMat,
            Material rustySteelMat,
            Material wrapBlueMat,
            Material toteGreenMat,
            Material drumRedMat,
            Material drumBlueMat,
            Material rubberMat,
            Material hazardMat)
        {
            // Heavy-duty Steel Pallet Racks arranged cleanly along aisles
            BuildPalletRackRow(staticRoot, "Rack_W1_N", new Vector3(-22.0f, 0.03f, 11.5f), 8.2f, rackOrangeMat, plywoodMat, cardboardMat, cardboardDarkMat, wrapBlueMat, toteGreenMat);
            BuildPalletRackRow(staticRoot, "Rack_W1_S", new Vector3(-22.0f, 0.03f, -9.5f), 8.2f, rackOrangeMat, plywoodMat, cardboardDarkMat, cardboardMat, toteGreenMat, wrapBlueMat);
            BuildPalletRackRow(staticRoot, "Rack_C1_N", new Vector3(-12.5f, 0.03f, 11.2f), 8.6f, rackOrangeMat, plywoodMat, cardboardMat, wrapBlueMat, cardboardDarkMat, toteGreenMat);
            BuildPalletRackRow(staticRoot, "Rack_C1_S", new Vector3(-12.5f, 0.03f, -10.5f), 9.0f, rackOrangeMat, plywoodMat, wrapBlueMat, cardboardMat, toteGreenMat, cardboardDarkMat);
            BuildPalletRackRow(staticRoot, "Rack_E1_N", new Vector3(3.5f, 0.03f, 11.2f), 8.6f, rackOrangeMat, plywoodMat, cardboardDarkMat, toteGreenMat, cardboardMat, wrapBlueMat);
            BuildPalletRackRow(staticRoot, "Rack_E1_S", new Vector3(3.5f, 0.03f, -10.5f), 9.0f, rackOrangeMat, plywoodMat, cardboardMat, cardboardDarkMat, wrapBlueMat, toteGreenMat);
            BuildPalletRackRow(staticRoot, "Rack_E2_N", new Vector3(12.2f, 0.03f, 13.5f), 7.6f, rackOrangeMat, plywoodMat, toteGreenMat, cardboardMat, wrapBlueMat, cardboardDarkMat);

            // Floor Euro Pallet Stacks, Shrink-Wrapped Cargo & Slanted Cardboard Heaps
            BuildPalletCluster(staticRoot, "CargoFloor_NW", new Vector3(-26.8f, 0.03f, 2.0f), plywoodMat, cardboardMat, cardboardDarkMat, wrapBlueMat, 12f);
            BuildPalletCluster(staticRoot, "CargoFloor_C1", new Vector3(-4.2f, 0.03f, -6.5f), plywoodMat, cardboardDarkMat, cardboardMat, toteGreenMat, -8f);
            BuildPalletCluster(staticRoot, "CargoFloor_C2", new Vector3(-3.2f, 0.03f, 8.2f), plywoodMat, cardboardMat, wrapBlueMat, cardboardDarkMat, 18f);
            BuildPalletCluster(staticRoot, "CargoFloor_NE", new Vector3(11.0f, 0.03f, -19.5f), plywoodMat, cardboardMat, cardboardDarkMat, toteGreenMat, -15f);
            BuildPalletCluster(staticRoot, "CargoFloor_SE", new Vector3(-9.5f, 0.03f, -21.5f), plywoodMat, wrapBlueMat, cardboardMat, cardboardDarkMat, 6f);

            // Oil Drums, Wooden Cable Spools & Industrial Clutter/Scrap Corners
            Vector3[] redDrums =
            {
                new Vector3(-15.5f, 0.56f, 20.5f),
                new Vector3(-16.6f, 0.56f, 21.1f),
                new Vector3(7.5f, 0.56f, 6.2f),
                new Vector3(14.5f, 0.56f, -23.5f),
                new Vector3(-29.8f, 0.56f, -12.0f)
            };
            Vector3[] blueDrums =
            {
                new Vector3(-15.9f, 0.56f, 21.8f),
                new Vector3(8.5f, 0.56f, 6.8f),
                new Vector3(15.4f, 0.56f, -22.6f),
                new Vector3(-29.8f, 0.56f, -13.1f)
            };
            for (int i = 0; i < redDrums.Length; i++)
                BuildIndustrialDrum(staticRoot, $"WH_DrumRed_{i}", redDrums[i], drumRedMat, darkSteelMat);
            for (int i = 0; i < blueDrums.Length; i++)
                BuildIndustrialDrum(staticRoot, $"WH_DrumBlue_{i}", blueDrums[i], drumBlueMat, darkSteelMat);

            BuildCableSpool(staticRoot, "CableSpool_1", new Vector3(13.8f, 0.03f, 24.5f), plywoodMat, rustySteelMat);
            BuildCableSpool(staticRoot, "CableSpool_2", new Vector3(-13.8f, 0.03f, -24.5f), plywoodMat, rustySteelMat);
            BuildIndustrialJunkCorner(staticRoot, "JunkCorner_SW", new Vector3(-19.5f, 0.03f, -24.5f), plywoodMat, cardboardMat, rustySteelMat, rubberMat, hazardMat);
            BuildIndustrialJunkCorner(staticRoot, "JunkCorner_NE", new Vector3(14.8f, 0.03f, 21.0f), plywoodMat, cardboardDarkMat, rustySteelMat, rubberMat, hazardMat);
        }

        private static void BuildPalletRackRow(
            Transform parent,
            string name,
            Vector3 baseCenter,
            float lengthZ,
            Material rackMat,
            Material palletMat,
            Material boxMatA,
            Material boxMatB,
            Material wrapMat,
            Material toteMat)
        {
            var rack = new GameObject(name);
            rack.transform.SetParent(parent, false);
            rack.transform.position = baseCenter;

            float halfLen = lengthZ * 0.5f;
            float w = 2.1f;
            float h = 5.4f;
            float[] beamYs = { 0.14f, 1.95f, 3.85f };

            // Upright steel columns + crossbeams
            for (int iz = 0; iz <= 2; iz++)
            {
                float zOff = Mathf.Lerp(-halfLen + 0.12f, halfLen - 0.12f, iz / 2f);
                ArenaMapBuilder.CreateSubBox(rack.transform, $"UprightL_{iz}", new Vector3(-w * 0.48f, h * 0.5f, zOff), new Vector3(0.16f, h, 0.16f), rackMat, true, true);
                ArenaMapBuilder.CreateSubBox(rack.transform, $"UprightR_{iz}", new Vector3(w * 0.48f, h * 0.5f, zOff), new Vector3(0.16f, h, 0.16f), rackMat, true, true);
            }

            for (int tier = 0; tier < beamYs.Length; tier++)
            {
                float y = beamYs[tier];
                ArenaMapBuilder.CreateSubBox(rack.transform, $"ShelfBeamL_{tier}", new Vector3(-w * 0.48f, y, 0f), new Vector3(0.14f, 0.16f, lengthZ), rackMat, true, false);
                ArenaMapBuilder.CreateSubBox(rack.transform, $"ShelfBeamR_{tier}", new Vector3(w * 0.48f, y, 0f), new Vector3(0.14f, 0.16f, lengthZ), rackMat, true, false);
                ArenaMapBuilder.CreateSubBox(rack.transform, $"ShelfDeck_{tier}", new Vector3(0f, y + 0.04f, 0f), new Vector3(w - 0.1f, 0.08f, lengthZ - 0.1f), palletMat, true, false);

                // Stocked pallets & mixed boxes per bay on each tier
                int bays = 3;
                for (int b = 0; b < bays; b++)
                {
                    float zBay = Mathf.Lerp(-halfLen + 1.4f, halfLen - 1.4f, b / (float)(bays - 1));
                    ArenaMapBuilder.CreateSubBox(rack.transform, $"Pallet_{tier}_{b}", new Vector3(0f, y + 0.15f, zBay), new Vector3(1.65f, 0.14f, 1.95f), palletMat, true, false);

                    int style = (tier * 3 + b + name.Length) % 4;
                    Material cargoMat = style == 0 ? boxMatA : (style == 1 ? wrapMat : (style == 2 ? boxMatB : toteMat));
                    float boxH = style == 1 ? 1.38f : 1.12f;
                    float boxW = style == 3 ? 1.45f : 1.56f;
                    ArenaMapBuilder.CreateSubBox(rack.transform, $"Cargo_{tier}_{b}", new Vector3(0f, y + 0.22f + boxH * 0.5f, zBay), new Vector3(boxW, boxH, 1.72f), cargoMat, true, true);
                    if (style == 0)
                    {
                        ArenaMapBuilder.CreateSubBox(rack.transform, $"TopBox_{tier}_{b}", new Vector3(0.16f, y + 0.22f + boxH + 0.22f, zBay - 0.18f), new Vector3(0.92f, 0.44f, 0.96f), boxMatB, false, false);
                    }
                }
            }
        }

        private static void BuildPalletCluster(
            Transform parent,
            string name,
            Vector3 pos,
            Material palletMat,
            Material boxA,
            Material boxB,
            Material boxC,
            float yawDeg)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            ArenaMapBuilder.CreateSubBox(g.transform, "PalletBase1", new Vector3(0f, 0.08f, 0f), new Vector3(1.8f, 0.16f, 2.0f), palletMat, true, false);
            ArenaMapBuilder.CreateSubBox(g.transform, "CrateA", new Vector3(0f, 0.86f, 0f), new Vector3(1.68f, 1.40f, 1.80f), boxA, true, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "CrateB", new Vector3(-0.22f, 1.96f, 0.15f), new Vector3(1.05f, 0.80f, 1.10f), boxB, true, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "SidePallet", new Vector3(1.85f, 0.08f, -0.35f), new Vector3(1.5f, 0.16f, 1.5f), palletMat, true, false);
            ArenaMapBuilder.CreateSubBox(g.transform, "CrateC", new Vector3(1.85f, 0.66f, -0.35f), new Vector3(1.3f, 1.0f, 1.3f), boxC, true, true);
        }

        private static void BuildIndustrialDrum(Transform parent, string name, Vector3 pos, Material bodyMat, Material bandMat)
        {
            ArenaMapBuilder.CreateSubCyl(parent, name, pos, new Vector3(0.86f, 0.56f, 0.86f), bodyMat, true, true);
            ArenaMapBuilder.CreateSubCyl(parent, name + "_RingTop", pos + new Vector3(0f, 0.28f, 0f), new Vector3(0.89f, 0.04f, 0.89f), bandMat, false, false);
            ArenaMapBuilder.CreateSubCyl(parent, name + "_RingBot", pos - new Vector3(0f, 0.28f, 0f), new Vector3(0.89f, 0.04f, 0.89f), bandMat, false, false);
        }

        private static void BuildCableSpool(Transform parent, string name, Vector3 pos, Material woodMat, Material coreMat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;

            ArenaMapBuilder.CreateSubCyl(g.transform, "BaseFlange", new Vector3(0f, 0.10f, 0f), new Vector3(2.2f, 0.10f, 2.2f), woodMat, true, true);
            ArenaMapBuilder.CreateSubCyl(g.transform, "CableCore", new Vector3(0f, 0.70f, 0f), new Vector3(1.55f, 0.55f, 1.55f), coreMat, true, true);
            ArenaMapBuilder.CreateSubCyl(g.transform, "TopFlange", new Vector3(0f, 1.30f, 0f), new Vector3(2.2f, 0.10f, 2.2f), woodMat, true, true);
        }

        private static void BuildIndustrialJunkCorner(
            Transform parent,
            string name,
            Vector3 pos,
            Material palletMat,
            Material cardboardMat,
            Material rustyMat,
            Material rubberMat,
            Material hazardMat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;

            ArenaMapBuilder.CreateSubBox(g.transform, "ScrapBin", new Vector3(0f, 0.55f, 0f), new Vector3(2.4f, 1.1f, 1.6f), rustyMat, true, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "BarrierScrap", new Vector3(1.8f, 0.45f, 0.8f), new Vector3(1.4f, 0.9f, 0.45f), hazardMat, true, false);
            ArenaMapBuilder.CreateSubBox(g.transform, "CrushedCardboard", new Vector3(-1.4f, 0.22f, 0.9f), new Vector3(1.2f, 0.44f, 1.1f), cardboardMat, false, false);
            ArenaMapBuilder.CreateSubCyl(g.transform, "ScrapTire1", new Vector3(-1.6f, 0.22f, -0.7f), new Vector3(1.05f, 0.22f, 1.05f), rubberMat, true, false);
            ArenaMapBuilder.CreateSubCyl(g.transform, "ScrapTire2", new Vector3(-1.55f, 0.64f, -0.65f), new Vector3(1.05f, 0.22f, 1.05f), rubberMat, true, false);
            ArenaMapBuilder.CreateSubBox(g.transform, "LoosePallet", new Vector3(0.4f, 0.08f, 1.7f), new Vector3(1.6f, 0.14f, 1.3f), palletMat, true, false);
        }

        private static void BuildShippingContainer(Transform parent, string name, Vector3 pos, bool closedContainer, Material bodyMat, Material frameMat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;

            // Walkable inside if !closedContainer (open North & South ends)
            ArenaMapBuilder.CreateSubBox(g.transform, "Floor", new Vector3(0f, 0.10f, 0f), new Vector3(3.4f, 0.20f, 8.0f), frameMat, true, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "Roof", new Vector3(0f, 3.05f, 0f), new Vector3(3.6f, 0.26f, 8.2f), bodyMat, true, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "SideW", new Vector3(-1.72f, 1.55f, 0f), new Vector3(0.24f, 2.9f, 8.0f), bodyMat, true, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "SideE", new Vector3(1.72f, 1.55f, 0f), new Vector3(0.24f, 2.9f, 8.0f), bodyMat, true, true);
            if (closedContainer)
            {
                ArenaMapBuilder.CreateSubBox(g.transform, "EndN", new Vector3(0f, 1.55f, 3.92f), new Vector3(3.4f, 2.9f, 0.24f), frameMat, true, true);
                ArenaMapBuilder.CreateSubBox(g.transform, "EndS", new Vector3(0f, 1.55f, -3.92f), new Vector3(3.4f, 2.9f, 0.24f), frameMat, true, true);
            }
        }

        private static void BuildForklift(
            Transform parent,
            string name,
            Vector3 pos,
            float yaw,
            Material yellowMat,
            Material steelMat,
            Material rubberMat,
            Material palletMat,
            Material cargoMat)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.position = pos;
            g.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

            // Body + Counterweight
            ArenaMapBuilder.CreateSubBox(g.transform, "Chassis", new Vector3(0f, 0.62f, -0.35f), new Vector3(1.55f, 0.78f, 2.35f), yellowMat, true, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "EngineHood", new Vector3(0f, 1.08f, -0.95f), new Vector3(1.38f, 0.45f, 1.1f), steelMat, false, false);
            // Roll cage
            ArenaMapBuilder.CreateSubBox(g.transform, "CageRoof", new Vector3(0f, 2.38f, -0.25f), new Vector3(1.35f, 0.12f, 1.45f), steelMat, false, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "CagePostL", new Vector3(-0.62f, 1.72f, 0.35f), new Vector3(0.10f, 1.35f, 0.10f), steelMat, false, false);
            ArenaMapBuilder.CreateSubBox(g.transform, "CagePostR", new Vector3(0.62f, 1.72f, 0.35f), new Vector3(0.10f, 1.35f, 0.10f), steelMat, false, false);
            // Mast & Forks
            ArenaMapBuilder.CreateSubBox(g.transform, "MastL", new Vector3(-0.46f, 1.55f, 0.92f), new Vector3(0.16f, 2.85f, 0.18f), steelMat, true, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "MastR", new Vector3(0.46f, 1.55f, 0.92f), new Vector3(0.16f, 2.85f, 0.18f), steelMat, true, true);
            ArenaMapBuilder.CreateSubBox(g.transform, "ForkL", new Vector3(-0.34f, 0.24f, 1.55f), new Vector3(0.14f, 0.08f, 1.25f), steelMat, false, false);
            ArenaMapBuilder.CreateSubBox(g.transform, "ForkR", new Vector3(0.34f, 0.24f, 1.55f), new Vector3(0.14f, 0.08f, 1.25f), steelMat, false, false);
            // Loaded Pallet on Forks
            ArenaMapBuilder.CreateSubBox(g.transform, "LoadPallet", new Vector3(0f, 0.35f, 1.62f), new Vector3(1.45f, 0.14f, 1.30f), palletMat, true, false);
            ArenaMapBuilder.CreateSubBox(g.transform, "LoadBox", new Vector3(0f, 0.94f, 1.62f), new Vector3(1.25f, 1.04f, 1.15f), cargoMat, true, true);
            // Wheels
            Vector3[] wheels =
            {
                new Vector3(-0.82f, 0.34f, 0.55f),
                new Vector3(0.82f, 0.34f, 0.55f),
                new Vector3(-0.78f, 0.28f, -1.15f),
                new Vector3(0.78f, 0.28f, -1.15f)
            };
            for (int i = 0; i < wheels.Length; i++)
            {
                var w = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                w.name = $"Wheel_{i}";
                w.transform.SetParent(g.transform, false);
                w.transform.localPosition = wheels[i];
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                w.transform.localScale = new Vector3(0.68f, 0.18f, 0.68f);
                w.GetComponent<Renderer>().sharedMaterial = rubberMat;
                w.isStatic = true;
                ArenaMapBuilder.RemoveColliderSafe(w);
            }
        }

        private static void BuildManagerOffice(
            Transform staticRoot,
            Transform dynamicRoot,
            Material concreteMat,
            Material wallMat,
            Material frameMat,
            Material woodMat,
            Material glassMat)
        {
            var office = new GameObject("WH_ManagerOffice");
            office.transform.SetParent(staticRoot, false);
            // Bounds: X in [-31.5, -22.5], Z in [-27.5, -18.5]
            ArenaMapBuilder.CreateSubBox(office.transform, "Roof", new Vector3(-27f, 3.85f, -23f), new Vector3(9.4f, 0.32f, 9.4f), concreteMat, true, true);

            // North Wall (Z = -18.5): door at X in [-27.0, -24.2], window at X in [-31.2, -27.2]
            ArenaMapBuilder.CreateSubBox(office.transform, "WallN_Sill", new Vector3(-29.2f, 0.55f, -18.5f), new Vector3(4.2f, 1.1f, 0.35f), wallMat, true, true);
            ArenaMapBuilder.CreateSubBox(office.transform, "WallN_Hdr", new Vector3(-27f, 3.45f, -18.5f), new Vector3(9.0f, 0.75f, 0.35f), wallMat, true, true);
            ArenaMapBuilder.CreateSubBox(office.transform, "WallN_EastPost", new Vector3(-23.2f, 1.9f, -18.5f), new Vector3(1.8f, 3.8f, 0.35f), wallMat, true, true);
            CreateBreakableGlassPane(dynamicRoot, "OfficeGlass_N", new Vector3(-29.2f, 2.08f, -18.5f), new Vector3(3.8f, 1.95f, 0.08f), glassMat);

            // East Wall (X = -22.5): two wide glass observation windows overlooking warehouse floor
            ArenaMapBuilder.CreateSubBox(office.transform, "WallE_Sill", new Vector3(-22.5f, 0.55f, -23f), new Vector3(0.35f, 1.1f, 9.0f), wallMat, true, true);
            ArenaMapBuilder.CreateSubBox(office.transform, "WallE_MidPost", new Vector3(-22.5f, 2.08f, -23f), new Vector3(0.35f, 2.0f, 0.8f), frameMat, true, true);
            ArenaMapBuilder.CreateSubBox(office.transform, "WallE_Hdr", new Vector3(-22.5f, 3.45f, -23f), new Vector3(0.35f, 0.75f, 9.0f), wallMat, true, true);
            CreateBreakableGlassPane(dynamicRoot, "OfficeGlass_E1", new Vector3(-22.5f, 2.08f, -20.5f), new Vector3(0.08f, 1.95f, 3.6f), glassMat);
            CreateBreakableGlassPane(dynamicRoot, "OfficeGlass_E2", new Vector3(-22.5f, 2.08f, -25.4f), new Vector3(0.08f, 1.95f, 3.6f), glassMat);

            // Office Desk & Cabinet inside
            ArenaMapBuilder.CreateSubBox(office.transform, "OfficeDesk", new Vector3(-28.8f, 0.78f, -24.5f), new Vector3(2.4f, 0.14f, 1.1f), woodMat, true, false);
            ArenaMapBuilder.CreateSubBox(office.transform, "OfficeCabinet", new Vector3(-24.2f, 1.0f, -26.4f), new Vector3(1.1f, 2.0f, 0.7f), frameMat, true, false);
            ArenaMapBuilder.CreatePointLight("WH_OfficeLight", new Vector3(-27f, 3.2f, -23f), new Color(1.0f, 0.82f, 0.55f), 14f, 1.75f, alwaysOn: true);
        }

        private static void BuildCatwalksAndCrane(Transform staticRoot, Material grateMat, Material beamMat, Material craneYellowMat, Material hazardMat)
        {
            var cat = new GameObject("WH_CatwalkSystem");
            cat.transform.SetParent(staticRoot, false);

            // North Interior Catwalk at Z = +22.5, Y = 4.60m top
            ArenaMapBuilder.CreateSubBox(cat.transform, "NorthCatwalkDeck", new Vector3(-7f, 4.44f, 22.5f), new Vector3(43f, 0.32f, 4.2f), grateMat, true, true);
            ArenaMapBuilder.CreateSubBox(cat.transform, "NorthCatwalkRailF", new Vector3(-7f, 5.08f, 20.5f), new Vector3(43f, 0.96f, 0.14f), craneYellowMat, true, false);
            ArenaMapBuilder.CreateSubBox(cat.transform, "NorthCatwalkRailGapFiller", new Vector3(-7f, 4.62f, 20.5f), new Vector3(5.0f, 0.14f, 0.25f), hazardMat, false, false);

            // Two Wide Access Ramps (West X=-27.5 & East X=+13.5 climbing South->North from Z=+9.0 -> Z=+20.5)
            ArenaMapBuilder.CreateRamp("CatwalkRamp_W", new Vector3(-27.5f, 2.24f, 14.8f), new Vector3(3.4f, 0.32f, 12.6f), new Vector3(-20.8f, 0f, 0f), grateMat);
            ArenaMapBuilder.CreateRamp("CatwalkRamp_E", new Vector3(13.5f, 2.24f, 14.8f), new Vector3(3.4f, 0.32f, 12.6f), new Vector3(-20.8f, 0f, 0f), grateMat);

            // Central Crane Gantry Bridge extending South from NorthCatwalk (X = -7.0, Z = -10..+20.5, top Y = 4.60m)
            ArenaMapBuilder.CreateSubBox(cat.transform, "CraneBridgeDeck", new Vector3(-7f, 4.44f, 5.2f), new Vector3(4.6f, 0.32f, 30.8f), grateMat, true, true);
            ArenaMapBuilder.CreateSubBox(cat.transform, "CraneGirderL", new Vector3(-9.2f, 5.05f, 5.2f), new Vector3(0.24f, 0.92f, 30.8f), craneYellowMat, true, true);
            ArenaMapBuilder.CreateSubBox(cat.transform, "CraneGirderR", new Vector3(-4.8f, 5.05f, 5.2f), new Vector3(0.24f, 0.92f, 30.8f), craneYellowMat, true, true);
            ArenaMapBuilder.CreateSubBox(cat.transform, "CraneSupportColS", new Vector3(-7f, 2.2f, -9.8f), new Vector3(0.65f, 4.4f, 0.65f), beamMat, true, true);
            // Overhead Crane Hoist Carriage (high up Y = 8.4m)
            ArenaMapBuilder.CreateSubBox(cat.transform, "CraneHoistBeam", new Vector3(-7f, 8.75f, 3.0f), new Vector3(46f, 0.55f, 0.72f), craneYellowMat, false, false);
            ArenaMapBuilder.CreateSubBox(cat.transform, "CraneHoistTrolley", new Vector3(-7f, 8.20f, 3.0f), new Vector3(2.2f, 0.85f, 1.5f), beamMat, false, false);
        }

        private static void BuildMiniMartShop(
            Transform staticRoot,
            Transform dynamicRoot,
            Material brickMat,
            Material tileMat,
            Material steelMat,
            Material woodMat,
            Material cardboardMat,
            Material neonMat,
            Material bulbMat,
            Material windowGlassMat,
            Material bottleGreenMat,
            Material bottleAmberMat,
            Material bottleCyanMat,
            Material bottleRubyMat)
        {
            var shop = new GameObject("MiniMartShop");
            shop.transform.SetParent(staticRoot, false);

            // Shop Footprint: X in [25, 43], Z in [-12, +10], Roof Y = 5.0m
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopRoof", new Vector3(34f, 5.05f, -1f), new Vector3(19.0f, 0.45f, 23.0f), steelMat, true, true);
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopTrimW", new Vector3(24.75f, 4.65f, -1f), new Vector3(0.32f, 0.48f, 22.6f), neonMat, false, false);
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopNeonSign", new Vector3(24.55f, 3.95f, -0.9f), new Vector3(0.24f, 0.85f, 5.6f), neonMat, false, false);

            // East Solid Back Brick Wall (X = 43, Z = -12..+10)
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopWall_East", new Vector3(43f, 2.5f, -1f), new Vector3(0.6f, 5.0f, 22.6f), brickMat, true, true);

            // West Storefront (X = 25) with wide entrance Z in [-2.6, +0.8] and 4 Breakable Display Windows
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopWallW_CornerS", new Vector3(25f, 2.5f, -10.8f), new Vector3(0.55f, 5.0f, 2.6f), brickMat, true, true);
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopWallW_DoorHdr", new Vector3(25f, 4.1f, -0.9f), new Vector3(0.55f, 1.8f, 3.6f), brickMat, true, true);
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopWallW_CornerN", new Vector3(25f, 2.5f, 9.2f), new Vector3(0.55f, 5.0f, 1.8f), brickMat, true, true);

            // South Storefront Windows on West Wall: Z in [-9.4..-6.2] & [-5.8..-2.8]
            BuildShopWindowBay(shop.transform, dynamicRoot, "WinW_S1", new Vector3(25f, 0f, -7.8f), 3.0f, false, brickMat, steelMat, windowGlassMat);
            ArenaMapBuilder.CreateSubBox(shop.transform, "MullionW_S", new Vector3(25f, 2.1f, -6.0f), new Vector3(0.55f, 2.4f, 0.4f), brickMat, true, true);
            BuildShopWindowBay(shop.transform, dynamicRoot, "WinW_S2", new Vector3(25f, 0f, -4.3f), 2.8f, false, brickMat, steelMat, windowGlassMat);
            ArenaMapBuilder.CreateSubBox(shop.transform, "DoorPostW_S", new Vector3(25f, 2.5f, -2.75f), new Vector3(0.55f, 5.0f, 0.32f), steelMat, true, true);

            // North Storefront Windows on West Wall: Z in [+1.2..+4.4] & [+5.0..+8.2]
            ArenaMapBuilder.CreateSubBox(shop.transform, "DoorPostW_N", new Vector3(25f, 2.5f, 1.0f), new Vector3(0.55f, 5.0f, 0.32f), steelMat, true, true);
            BuildShopWindowBay(shop.transform, dynamicRoot, "WinW_N1", new Vector3(25f, 0f, 2.8f), 3.0f, false, brickMat, steelMat, windowGlassMat);
            ArenaMapBuilder.CreateSubBox(shop.transform, "MullionW_N", new Vector3(25f, 2.1f, 4.7f), new Vector3(0.55f, 2.4f, 0.4f), brickMat, true, true);
            BuildShopWindowBay(shop.transform, dynamicRoot, "WinW_N2", new Vector3(25f, 0f, 6.6f), 3.0f, false, brickMat, steelMat, windowGlassMat);

            // North Wall (Z = +10): 2 glass windows + NE flanking doorway at X in [38.6..42.4]
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopWallN_Hdr", new Vector3(40.5f, 4.1f, 10f), new Vector3(4.6f, 1.8f, 0.55f), brickMat, true, true);
            BuildShopWindowBay(shop.transform, dynamicRoot, "WinN_1", new Vector3(28.5f, 0f, 10f), 4.2f, true, brickMat, steelMat, windowGlassMat);
            ArenaMapBuilder.CreateSubBox(shop.transform, "MullionN_M", new Vector3(31.4f, 2.1f, 10f), new Vector3(1.6f, 2.4f, 0.55f), brickMat, true, true);
            BuildShopWindowBay(shop.transform, dynamicRoot, "WinN_2", new Vector3(35.0f, 0f, 10f), 4.2f, true, brickMat, steelMat, windowGlassMat);
            ArenaMapBuilder.CreateSubBox(shop.transform, "DoorPostN_Side", new Vector3(37.8f, 2.5f, 10f), new Vector3(1.4f, 5.0f, 0.55f), brickMat, true, true);

            // South Wall (Z = -12): 2 large breakable windows
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopWallS_W", new Vector3(26.5f, 2.5f, -12f), new Vector3(2.4f, 5.0f, 0.55f), brickMat, true, true);
            BuildShopWindowBay(shop.transform, dynamicRoot, "WinS_1", new Vector3(30.4f, 0f, -12f), 4.2f, true, brickMat, steelMat, windowGlassMat);
            ArenaMapBuilder.CreateSubBox(shop.transform, "MullionS_M", new Vector3(34.0f, 2.1f, -12f), new Vector3(2.8f, 2.4f, 0.55f), brickMat, true, true);
            BuildShopWindowBay(shop.transform, dynamicRoot, "WinS_2", new Vector3(37.8f, 0f, -12f), 4.2f, true, brickMat, steelMat, windowGlassMat);
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopWallS_E", new Vector3(41.4f, 2.5f, -12f), new Vector3(2.8f, 5.0f, 0.55f), brickMat, true, true);

            // Checkout Counter & Cash Register
            ArenaMapBuilder.CreateSubBox(shop.transform, "CheckoutCounter", new Vector3(28.5f, 0.55f, -7.2f), new Vector3(1.4f, 1.1f, 5.2f), woodMat, true, true);
            ArenaMapBuilder.CreateSubBox(shop.transform, "CheckoutTop", new Vector3(28.5f, 1.13f, -7.2f), new Vector3(1.55f, 0.08f, 5.35f), tileMat, true, false);
            ArenaMapBuilder.CreateSubBox(shop.transform, "CashRegister", new Vector3(28.4f, 1.38f, -6.4f), new Vector3(0.55f, 0.42f, 0.65f), steelMat, false, false);
            ArenaMapBuilder.CreateSubBox(shop.transform, "RegisterScreen", new Vector3(28.3f, 1.66f, -6.4f), new Vector3(0.10f, 0.30f, 0.42f), neonMat, false, false);

            // 3 Supermarket Shelf Gondolas loaded with 36+ Breakable Glass Bottles!
            Material[] bottleMats = { bottleGreenMat, bottleAmberMat, bottleCyanMat, bottleRubyMat };
            Color[] bottleShardColors =
            {
                new Color(0.28f, 0.90f, 0.42f, 0.85f),
                new Color(0.95f, 0.58f, 0.16f, 0.85f),
                new Color(0.32f, 0.92f, 1.00f, 0.85f),
                new Color(0.92f, 0.24f, 0.34f, 0.85f)
            };

            float[] shelfXs = { 33.4f, 37.0f, 40.6f };
            for (int s = 0; s < shelfXs.Length; s++)
            {
                BuildShopShelfWithBottles(shop.transform, dynamicRoot, s, shelfXs[s], 0.5f, steelMat, woodMat, cardboardMat, bottleMats, bottleShardColors);
            }

            // Interior Shop Ceiling Lamps (always softly lit, brighter at sunset/night)
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopLampFix1", new Vector3(31f, 4.72f, 3.0f), new Vector3(1.6f, 0.10f, 3.6f), bulbMat, false, false);
            ArenaMapBuilder.CreateSubBox(shop.transform, "ShopLampFix2", new Vector3(38f, 4.72f, -4.0f), new Vector3(1.6f, 0.10f, 3.6f), bulbMat, false, false);
            ArenaMapBuilder.CreatePointLight("ShopInteriorLight_N", new Vector3(32f, 4.2f, 3.0f), new Color(1.0f, 0.92f, 0.78f), 18f, 2.15f, alwaysOn: true);
            ArenaMapBuilder.CreatePointLight("ShopInteriorLight_S", new Vector3(37f, 4.2f, -5.0f), new Color(1.0f, 0.92f, 0.78f), 18f, 2.15f, alwaysOn: true);
            ArenaMapBuilder.CreatePointLight("ShopNeonAlleyGlow", new Vector3(23.5f, 3.5f, -1.0f), new Color(0.26f, 0.95f, 0.70f), 15f, 1.65f, alwaysOn: false);
        }

        private static void BuildShopWindowBay(
            Transform staticParent,
            Transform dynamicRoot,
            string baseName,
            Vector3 centerBase,
            float spanWidth,
            bool runsAlongX,
            Material brickMat,
            Material frameMat,
            Material glassMat)
        {
            Vector3 sillSize = runsAlongX ? new Vector3(spanWidth + 0.2f, 1.0f, 0.55f) : new Vector3(0.55f, 1.0f, spanWidth + 0.2f);
            Vector3 hdrSize = runsAlongX ? new Vector3(spanWidth + 0.2f, 1.7f, 0.55f) : new Vector3(0.55f, 1.7f, spanWidth + 0.2f);
            Vector3 glassSize = runsAlongX ? new Vector3(spanWidth - 0.1f, 2.3f, 0.08f) : new Vector3(0.08f, 2.3f, spanWidth - 0.1f);

            ArenaMapBuilder.CreateSubBox(staticParent, baseName + "_Sill", centerBase + new Vector3(0f, 0.50f, 0f), sillSize, brickMat, true, true);
            ArenaMapBuilder.CreateSubBox(staticParent, baseName + "_Hdr", centerBase + new Vector3(0f, 4.15f, 0f), hdrSize, brickMat, true, true);
            ArenaMapBuilder.CreateSubBox(staticParent, baseName + "_Trim", centerBase + new Vector3(0f, 1.02f, 0f),
                runsAlongX ? new Vector3(spanWidth, 0.10f, 0.62f) : new Vector3(0.62f, 0.10f, spanWidth), frameMat, false, false);

            CreateBreakableGlassPane(dynamicRoot, baseName + "_Glass", centerBase + new Vector3(0f, 2.15f, 0f), glassSize, glassMat);
        }

        private static void BuildShopShelfWithBottles(
            Transform staticParent,
            Transform dynamicRoot,
            int shelfIdx,
            float xPos,
            float zCenter,
            Material steelMat,
            Material woodMat,
            Material cardboardMat,
            Material[] bottleMats,
            Color[] shardColors)
        {
            const float shelfLen = 8.4f;
            float[] tierYs = { 0.72f, 1.38f, 2.04f };

            ArenaMapBuilder.CreateSubBox(staticParent, $"ShopGondolaBase_{shelfIdx}", new Vector3(xPos, 0.16f, zCenter), new Vector3(1.1f, 0.26f, shelfLen), steelMat, true, true);
            ArenaMapBuilder.CreateSubBox(staticParent, $"ShopGondolaSpine_{shelfIdx}", new Vector3(xPos, 1.25f, zCenter), new Vector3(0.12f, 2.3f, shelfLen - 0.2f), steelMat, true, false);
            foreach (float ty in tierYs)
            {
                ArenaMapBuilder.CreateSubBox(staticParent, $"ShopShelfTier_{shelfIdx}_{ty:F1}", new Vector3(xPos, ty, zCenter), new Vector3(1.05f, 0.08f, shelfLen), woodMat, true, false);
            }

            // Fill top 2 shelves with individual colorful breakable glass bottles (+ small snack boxes on bottom shelf)
            ArenaMapBuilder.CreateSubBox(staticParent, $"ShopCarton_{shelfIdx}_A", new Vector3(xPos - 0.26f, 0.44f, zCenter - 2.0f), new Vector3(0.45f, 0.36f, 0.9f), cardboardMat, false, false);
            ArenaMapBuilder.CreateSubBox(staticParent, $"ShopCarton_{shelfIdx}_B", new Vector3(xPos + 0.26f, 0.44f, zCenter + 2.2f), new Vector3(0.45f, 0.36f, 0.9f), cardboardMat, false, false);

            for (int row = 1; row <= 2; row++)
            {
                float shelfSurfaceY = tierYs[row] + 0.04f;
                for (int b = 0; b < 6; b++)
                {
                    float bz = zCenter - 3.2f + b * 1.25f;
                    float bx = xPos + ((b % 2 == 0) ? -0.26f : 0.26f);
                    int matIdx = (shelfIdx * 3 + row + b) % bottleMats.Length;
                    CreateBreakableBottle(
                        dynamicRoot,
                        $"ShopBottle_{shelfIdx}_{row}_{b}",
                        new Vector3(bx, shelfSurfaceY, bz),
                        bottleMats[matIdx],
                        shardColors[matIdx]);
                }
            }
        }

        private static void CreateBreakableGlassPane(Transform dynamicRoot, string name, Vector3 pos, Vector3 scale, Material glassMat)
        {
            GameObject pane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pane.name = name;
            pane.transform.SetParent(dynamicRoot, false);
            pane.transform.position = pos;
            pane.transform.localScale = scale;
            Renderer r = pane.GetComponent<Renderer>();
            r.sharedMaterial = glassMat;
            r.shadowCastingMode = ShadowCastingMode.Off;

            DestructibleProp dp = pane.AddComponent<DestructibleProp>();
            dp.Initialize(_nextPropId++, isWindow: true, new Color(0.75f, 0.92f, 1.0f, 0.78f));
        }

        private static void CreateBreakableBottle(Transform dynamicRoot, string name, Vector3 basePos, Material bottleMat, Color shardColor)
        {
            var root = new GameObject(name);
            root.transform.SetParent(dynamicRoot, false);
            root.transform.position = basePos;

            // Single forgiving BoxCollider on root makes bottles responsive to shoot/slash without overly tiny clickbox
            BoxCollider col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.24f, 0f);
            col.size = new Vector3(0.24f, 0.50f, 0.24f);

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.17f, 0f);
            body.transform.localScale = new Vector3(0.14f, 0.17f, 0.14f);
            body.GetComponent<Renderer>().sharedMaterial = bottleMat;
            body.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            ArenaMapBuilder.RemoveColliderSafe(body);

            GameObject neck = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            neck.name = "Neck";
            neck.transform.SetParent(root.transform, false);
            neck.transform.localPosition = new Vector3(0f, 0.40f, 0f);
            neck.transform.localScale = new Vector3(0.06f, 0.08f, 0.06f);
            neck.GetComponent<Renderer>().sharedMaterial = bottleMat;
            neck.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            ArenaMapBuilder.RemoveColliderSafe(neck);

            DestructibleProp dp = root.AddComponent<DestructibleProp>();
            dp.Initialize(_nextPropId++, isWindow: false, shardColor);
        }

        private static void BuildSniperContainerOverlook(
            Transform staticRoot,
            Material blueMat,
            Material orangeMat,
            Material beamMat,
            Material frameMat,
            Material hazardMat)
        {
            var tower = new GameObject("WH_SniperOverlook");
            tower.transform.SetParent(staticRoot, false);

            // Bottom closed container + Top Sniper Deck at Y = 4.60m (centered at (38, 0, 34))
            ArenaMapBuilder.CreateSubBox(tower.transform, "LowerContainer", new Vector3(38f, 2.20f, 34f), new Vector3(6.2f, 4.40f, 8.8f), blueMat, true, true);
            ArenaMapBuilder.CreateSubBox(tower.transform, "UpperPlatform", new Vector3(38f, 4.48f, 34f), new Vector3(6.6f, 0.24f, 9.2f), frameMat, true, true);
            // Cover crates on top
            ArenaMapBuilder.CreateSubBox(tower.transform, "ParapetW", new Vector3(34.8f, 5.15f, 34f), new Vector3(0.28f, 1.15f, 8.8f), orangeMat, true, true);
            ArenaMapBuilder.CreateSubBox(tower.transform, "ParapetS", new Vector3(39.4f, 5.15f, 29.6f), new Vector3(3.4f, 1.15f, 0.28f), hazardMat, true, true);
            // Access ramp from South (Z = 18.2 -> Z = 29.6)
            ArenaMapBuilder.CreateRamp("OverlookRamp", new Vector3(36.2f, 2.24f, 23.9f), new Vector3(3.0f, 0.30f, 12.4f), new Vector3(-21.2f, 0f, 0f), frameMat);
            ArenaMapBuilder.CreateSubBox(tower.transform, "OverlookLampPost", new Vector3(35.0f, 6.2f, 38.2f), new Vector3(0.18f, 3.2f, 0.18f), beamMat, false, false);
        }

        private static void BuildYardStreetlampsAndProps(
            Transform staticRoot,
            Material poleMat,
            Material bulbMat,
            Material drumRedMat,
            Material drumBlueMat,
            Material plywoodMat,
            Material cardboardMat,
            Material rubberMat)
        {
            Vector3[] lampPositions =
            {
                new Vector3(21.5f, 0f, 12.0f),
                new Vector3(21.5f, 0f, -12.0f),
                new Vector3(-18.0f, 0f, 36.0f),
                new Vector3(4.0f, 0f, 36.0f),
                new Vector3(-18.0f, 0f, -36.0f),
                new Vector3(4.0f, 0f, -36.0f),
                new Vector3(-40.0f, 0f, 4.0f),
                new Vector3(46.0f, 0f, 14.0f)
            };

            for (int i = 0; i < lampPositions.Length; i++)
            {
                Vector3 p = lampPositions[i];
                ArenaMapBuilder.CreateSubCyl(staticRoot, $"StreetPole_{i}", p + new Vector3(0f, 3.4f, 0f), new Vector3(0.24f, 3.4f, 0.24f), poleMat, true, true);
                ArenaMapBuilder.CreateSubBox(staticRoot, $"StreetArm_{i}", p + new Vector3(0f, 6.7f, 0f), new Vector3(1.1f, 0.20f, 0.6f), poleMat, false, false);
                ArenaMapBuilder.CreateSubBox(staticRoot, $"StreetBulb_{i}", p + new Vector3(0f, 6.52f, 0f), new Vector3(0.85f, 0.14f, 0.45f), bulbMat, false, false);
                ArenaMapBuilder.CreatePointLight($"StreetLight_{i}", p + new Vector3(0f, 6.0f, 0f), new Color(1.0f, 0.80f, 0.48f), 26f, 2.2f, alwaysOn: false);
            }

            // Exterior cover stacks & yard clutter
            BuildPalletCluster(staticRoot, "YardCargo_N", new Vector3(-2.5f, 0f, 38.0f), plywoodMat, cardboardMat, cardboardMat, plywoodMat, 14f);
            BuildPalletCluster(staticRoot, "YardCargo_S", new Vector3(-2.5f, 0f, -38.0f), plywoodMat, cardboardMat, plywoodMat, cardboardMat, -18f);
            BuildIndustrialDrum(staticRoot, "YardDrum_W1", new Vector3(-37.5f, 0.56f, -12.0f), drumRedMat, poleMat);
            BuildIndustrialDrum(staticRoot, "YardDrum_W2", new Vector3(-38.6f, 0.56f, -12.7f), drumBlueMat, poleMat);
            ArenaMapBuilder.CreateSubCyl(staticRoot, "YardTireStack", new Vector3(46.5f, 0.35f, -8.0f), new Vector3(1.4f, 0.35f, 1.4f), rubberMat, true, false);
        }
    }
}
