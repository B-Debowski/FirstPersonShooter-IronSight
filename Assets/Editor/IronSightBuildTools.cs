using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using IronSight.Core;
using IronSight.Map;
using IronSight.Networking;
using IronSight.Player;
using IronSight.Weapons;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace IronSight.Editor
{
    public static class IronSightBuildTools
    {
        [MenuItem("IronSight/1. Prepare URP Shader Anchors")]
        public static void PrepareShaderAnchors()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
                AssetDatabase.CreateFolder("Assets", "Resources");

            ConfigurePbrTextureImporters();

            Texture2D sampleDiff = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/PBR/japanese_stone_wall_diff.jpg");
            Texture2D sampleNor = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/PBR/japanese_stone_wall_nor.jpg");

            // Create explicit anchor assets for EVERY URP Lit/Unlit keyword permutation used at runtime
            // so Unity 6 URP shader stripping preserves both normal-mapped non-emissive and emissive shaders!
            SaveLitAnchor("Assets/Resources/ShaderAnchorLit.mat", normalMap: false, emission: false, instancing: false, transparent: false, sampleDiff, sampleNor);
            SaveLitAnchor("Assets/Resources/ShaderAnchorLit_Inst.mat", normalMap: false, emission: false, instancing: true, transparent: false, sampleDiff, sampleNor);
            SaveLitAnchor("Assets/Resources/ShaderAnchorLit_PBR.mat", normalMap: true, emission: false, instancing: true, transparent: false, sampleDiff, sampleNor);
            SaveLitAnchor("Assets/Resources/ShaderAnchorLit_PBR_Static.mat", normalMap: true, emission: false, instancing: false, transparent: false, sampleDiff, sampleNor);
            SaveLitAnchor("Assets/Resources/ShaderAnchorLit_Emissive.mat", normalMap: false, emission: true, instancing: true, transparent: false, sampleDiff, sampleNor);
            SaveLitAnchor("Assets/Resources/ShaderAnchorLit_PBR_Emissive.mat", normalMap: true, emission: true, instancing: true, transparent: false, sampleDiff, sampleNor);
            SaveLitAnchor("Assets/Resources/ShaderAnchorLit_PBR_Emissive_Static.mat", normalMap: true, emission: true, instancing: false, transparent: false, sampleDiff, sampleNor);
            SaveLitAnchor("Assets/Resources/ShaderAnchorLit_Water.mat", normalMap: true, emission: false, instancing: false, transparent: true, sampleDiff, sampleNor);
            SaveLitAnchor("Assets/Resources/ShaderAnchorLit_Glass.mat", normalMap: false, emission: false, instancing: false, transparent: true, null, null);

            Material unlitStatic = CreateOrGetAnchorMat("Assets/Resources/ShaderAnchorUnlit.mat", "Universal Render Pipeline/Unlit", "Unlit/Color");
            unlitStatic.enableInstancing = false;
            EditorUtility.SetDirty(unlitStatic);

            Material unlitInst = CreateOrGetAnchorMat("Assets/Resources/ShaderAnchorUnlit_Inst.mat", "Universal Render Pipeline/Unlit", "Unlit/Color");
            unlitInst.enableInstancing = true;
            EditorUtility.SetDirty(unlitInst);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[IronSight] URP shader anchors (Opaque, PBR, Emissive, Transparent, Instanced) prepared in Assets/Resources.");
        }

        private static void SaveLitAnchor(
            string path,
            bool normalMap,
            bool emission,
            bool instancing,
            bool transparent,
            Texture2D diff,
            Texture2D nor)
        {
            Material m = CreateOrGetAnchorMat(path, "Universal Render Pipeline/Lit", "Standard");
            m.enableInstancing = instancing;

            if (normalMap) m.EnableKeyword("_NORMALMAP");
            else m.DisableKeyword("_NORMALMAP");

            if (emission)
            {
                m.EnableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.white * 0.25f);
            }
            else
            {
                m.DisableKeyword("_EMISSION");
                if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            }

            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", diff);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", normalMap ? nor : null);

            if (transparent)
            {
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                m.renderQueue = 3000;
            }
            else
            {
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 0f);
                m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.Zero);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 1f);
                m.renderQueue = -1;
            }

            EditorUtility.SetDirty(m);
        }

        private static void ConfigurePbrTextureImporters()
        {
            string pbrDir = "Assets/Resources/PBR";
            if (!AssetDatabase.IsValidFolder(pbrDir)) return;
            AssetDatabase.Refresh();

            string[] files = Directory.GetFiles(pbrDir, "*.jpg");
            foreach (string fullPath in files)
            {
                string assetPath = fullPath.Replace('\\', '/');
                TextureImporter imp = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (imp == null) continue;

                bool isNormal = assetPath.EndsWith("_nor.jpg", StringComparison.OrdinalIgnoreCase);
                bool isRough = assetPath.EndsWith("_rough.jpg", StringComparison.OrdinalIgnoreCase);
                bool desiredSrgb = !isNormal && !isRough;
                TextureImporterType desiredType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                int desiredMax = isRough ? 512 : 1024;
                int desiredAniso = isRough ? 1 : 4;

                bool changed = imp.textureType != desiredType
                    || imp.sRGBTexture != desiredSrgb
                    || imp.maxTextureSize != desiredMax
                    || !imp.mipmapEnabled
                    || imp.anisoLevel != desiredAniso
                    || imp.filterMode != FilterMode.Trilinear;

                if (changed)
                {
                    imp.textureType = desiredType;
                    imp.sRGBTexture = desiredSrgb;
                    imp.maxTextureSize = desiredMax;
                    imp.mipmapEnabled = true;
                    imp.anisoLevel = desiredAniso;
                    imp.filterMode = FilterMode.Trilinear;
                    imp.wrapMode = TextureWrapMode.Repeat;
                    imp.SaveAndReimport();
                }
            }
        }

        private static Material CreateOrGetAnchorMat(string assetPath, string primaryShader, string fallbackShader)
        {
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null) return existing;
            Shader sh = Shader.Find(primaryShader) ?? Shader.Find(fallbackShader);
            if (sh == null)
            {
                throw new Exception($"Could not find shader {primaryShader} or {fallbackShader}");
            }
            var mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, assetPath);
            return mat;
        }

        [MenuItem("IronSight/2. Verify Systems & UDP Tests")]
        public static void VerifyAllSystems()
        {
            PrepareShaderAnchors();

            // 1. Verify all 10 weapons, strict 2x headshot damage at all distances, and Gun Game ladder
            int weaponCount = 0;
            foreach (WeaponSpec spec in WeaponDatabase.All())
            {
                weaponCount++;
                int bodyNear = WeaponDatabase.ComputeDamage(spec.Id, false, 0f);
                int headNear = WeaponDatabase.ComputeDamage(spec.Id, true, 0f);
                int bodyFar = WeaponDatabase.ComputeDamage(spec.Id, false, 50f);
                int headFar = WeaponDatabase.ComputeDamage(spec.Id, true, 50f);
                if (bodyNear <= 0 || headNear != bodyNear * 2 || headFar != bodyFar * 2)
                    throw new Exception($"Headshot 2x check failed for {spec.Id}");
            }
            if (weaponCount != 12)
                throw new Exception($"Expected 12 weapons (10 guns + Katana + RPG), found {weaponCount}");
            if (!WeaponDatabase.Get(WeaponId.RPG).IsProjectile || WeaponDatabase.Get(WeaponId.RPG).ExplosionRadius < 7.0f || WeaponDatabase.Get(WeaponId.RPG).BaseDamage < 120)
                throw new Exception("RPG-7V must be configured as projectile with huge splash damage and radius.");
            if (WeaponDatabase.GunGameOrder.Length != 10)
                throw new Exception($"Expected 10 GunGameOrder weapons, found {WeaponDatabase.GunGameOrder.Length}");
            int katanaDmg = WeaponDatabase.ComputeDamage(WeaponId.Katana, false, 1f);
            if (katanaDmg * 3 < 100 || katanaDmg * 2 >= 100)
                throw new Exception($"Katana should kill in exactly 3 body hits, got {katanaDmg}");
            if (WeaponDatabase.Get(WeaponId.Katana).MoveSpeedMultiplier < 1.38f)
                throw new Exception("Katana must boost movement speed significantly!");
            if (WeaponDatabase.ComputeDamage(WeaponId.Sniper, true, 240f) < 100)
                throw new Exception("Sniper headshot must 1-shot at max range!");
            if (WeaponDatabase.ComputeDamage(WeaponId.Shotgun, false, 15f) >= WeaponDatabase.ComputeDamage(WeaponId.Shotgun, false, 2f))
                throw new Exception("Shotgun damage must fall off at distance!");

            // 1b. Verify Character Skins (incl. Cow Costume), Hats, and Glasses
            if (!EconomyManager.CharacterSkins.Exists(c => c.Id == "cow_costume"))
                throw new Exception("Missing cow_costume character skin!");
            if (EconomyManager.Hats.Count < 6 || EconomyManager.Glasses.Count < 5)
                throw new Exception("Expected full Hat and Glasses catalog in EconomyManager!");

            // 2. Verify WeaponModelBuilder for all 11 weapons (muzzle + ADS sight + mag)
            foreach (WeaponSpec spec in WeaponDatabase.All())
            {
                GameObject gun = WeaponModelBuilder.BuildModel(spec.Id, false, out Transform muzzle, out Transform sight, out Transform mag);
                if (gun == null || muzzle == null || sight == null || mag == null)
                    throw new Exception($"WeaponModelBuilder failed for {spec.Id}");
                UnityEngine.Object.DestroyImmediate(gun);
            }

            // 3. Verify ArenaMapBuilder, distinct spawner positions, and 3 Laptop Capture spots
            ArenaMapBuilder.BuildArena();
            if (ArenaMapBuilder.SpawnPoints.Count < 8)
                throw new Exception("Expected at least 8 spawn points.");
            if (ArenaMapBuilder.LaptopSpawnPoints.Count != 3)
                throw new Exception("Expected 3 LaptopSpawnPoints.");
            if (WeaponSpawner.AllSpawners.Count < 11)
                throw new Exception("Expected at least 11 weapon spawners.");

            var seenPositions = new HashSet<Vector3>();
            var seenWeapons = new HashSet<WeaponId>();
            foreach (WeaponSpawner ws in WeaponSpawner.AllSpawners)
            {
                if (!seenPositions.Add(ws.transform.position))
                    throw new Exception($"Duplicate spawner position at {ws.transform.position}");
                seenWeapons.Add(ws.Weapon);
            }
            foreach (WeaponSpec spec in WeaponDatabase.All())
            {
                if (!seenWeapons.Contains(spec.Id))
                    throw new Exception($"Missing map spawner for weapon {spec.Id}");
            }

            // 3b. Verify ALL bridge, sniper, and catwalk ramps slope UP toward their decks
            VerifyRampSlopes();

            // 3c. Verify NO weapon spawner sits inside any wall or obstacle & verify stair watchtower + Japanese house
            VerifySpawnersClearOfWalls();
            VerifyTowerAndHouse();

            // 3d. Verify CC0 1K PBR textures and normal maps are bound cleanly
            VerifyPbrMaterials();

            // 3e. Verify CargoWarehouse map, Night Moon/Lights, Destructible Glass & Bottles, and Clear Spawners
            VerifyCargoWarehouseAndNight();

            // 4. Verify PlayerAvatar Head (2x) vs Body (1x) hitboxes, Prone pose, & Cosmetics (incl. Cow Costume)
            var avGo = new GameObject("VerifyAvatar");
            PlayerAvatar av = avGo.AddComponent<PlayerAvatar>();
            byte cowIdx = (byte)EconomyManager.CharacterSkins.FindIndex(s => s.Id == "cow_costume");
            av.Initialize(99, "TestUnit", false, false, Color.cyan, 0, cowIdx, 2, 1);
            av.SetPoseImmediate(Vector3.zero, 0f, 0f, false, true);
            if (!av.IsProne || av.CharSkinIndex != cowIdx)
                throw new Exception("PlayerAvatar Prone pose or Cow cosmetics failed to initialize.");
            Hitbox[] hitboxes = avGo.GetComponentsInChildren<Hitbox>();
            bool foundHead = false;
            bool foundBody = false;
            foreach (Hitbox hb in hitboxes)
            {
                if (hb.IsHeadshot)
                {
                    foundHead = true;
                    if (Mathf.Abs(hb.DamageMultiplier - 2.0f) > 0.001f)
                        throw new Exception($"Head hitbox multiplier expected 2.0, got {hb.DamageMultiplier}");
                }
                else
                {
                    foundBody = true;
                    if (Mathf.Abs(hb.DamageMultiplier - 1.0f) > 0.001f)
                        throw new Exception($"Body hitbox multiplier expected 1.0, got {hb.DamageMultiplier}");
                }
            }
            UnityEngine.Object.DestroyImmediate(avGo);
            if (!foundHead || !foundBody)
                throw new Exception("Missing Head or Body hitbox on PlayerAvatar.");

            // 5. Verify UdpPacket round-trips, real loopback UDP, TCP/Relay framing & WebSocket URI parsing
            VerifyUdpLoopback();
            if (!UdpNetworkManager.RunTcpFramingLoopbackSelfTest())
                throw new Exception("TCP/Relay packet framing loopback self-test failed.");
            if (!UdpNetworkManager.TryBuildWebSocketRelayUri("https://demo-tunnel.trycloudflare.com", out Uri testWsUri) || testWsUri.Scheme != "wss")
                throw new Exception("TryBuildWebSocketRelayUri failed to normalize Cloudflare HTTPS/WSS URL.");

            // Clean up verification arena object before build
            GameObject arena = GameObject.Find("IronSightArena");
            if (arena != null) UnityEngine.Object.DestroyImmediate(arena);
            WeaponSpawner.AllSpawners.Clear();
            DestructibleProp.AllById.Clear();

            Debug.Log("[IronSight] ALL VERIFICATION CHECKS PASSED (12 weapons incl. RPG-7V, clear spawners, stair watchtower & Japanese house, PBR 1K materials, all 10 ramp slopes, UDP & TCP loopback).");
        }

        private static void VerifySpawnersClearOfWalls()
        {
            Physics.SyncTransforms();
            foreach (WeaponSpawner ws in WeaponSpawner.AllSpawners)
            {
                Vector3 chestCenter = ws.transform.position + Vector3.up * 0.90f;
                Collider[] overlaps = Physics.OverlapSphere(chestCenter, 0.42f, ~0, QueryTriggerInteraction.Ignore);
                foreach (Collider col in overlaps)
                {
                    if (col.transform.IsChildOf(ws.transform)) continue;
                    throw new Exception($"WeaponSpawner {ws.SpawnerId} ({ws.Weapon}) at {ws.transform.position} overlaps obstacle {col.gameObject.name}!");
                }
            }
        }

        private static void VerifyTowerAndHouse()
        {
            Physics.SyncTransforms();
            (string label, Vector2 xz, float expectedMinY, float expectedMaxY)[] probes =
            {
                ("StairBase", new Vector2(27.54f, 38.0f), 0.10f, 0.50f),
                ("StairMidFlight1", new Vector2(31.6f, 38.0f), 1.6f, 2.8f),
                ("TowerMidLanding", new Vector2(38.0f, 38.0f), 4.05f, 4.35f),
                ("StairMidFlight2", new Vector2(38.0f, 43.2f), 5.8f, 7.2f),
                ("TowerTopRpgDeck", new Vector2(44.8f, 44.8f), 8.25f, 8.55f),
                ("JapaneseHouseFloor", new Vector2(33.0f, -33.5f), 0.15f, 0.35f)
            };

            foreach (var p in probes)
            {
                // Cast from ceiling clearance or just above surface height (3.0m above expectedMaxY, never hitting roofs above 10m)
                float castTop = p.expectedMaxY + 1.8f;
                if (!Physics.Raycast(new Vector3(p.xz.x, castTop, p.xz.y), Vector3.down, out RaycastHit hit, 5f, ~0, QueryTriggerInteraction.Ignore))
                    throw new Exception($"Geometry probe failed (no floor found) for {p.label} at {p.xz}");
                if (hit.point.y < p.expectedMinY || hit.point.y > p.expectedMaxY)
                    throw new Exception($"Geometry probe height out of range for {p.label}: got y={hit.point.y:0.00} on {hit.collider.name}, expected [{p.expectedMinY:0.00}..{p.expectedMaxY:0.00}]");
            }
        }

        private static void VerifyPbrMaterials()
        {
            Material[] pbrMats =
            {
                MaterialLibrary.GetGridFloor(),
                MaterialLibrary.GetConcreteWall(),
                MaterialLibrary.GetGunMetalPbr("Verify_GunSteel", Color.gray),
                MaterialLibrary.GetWeaponWoodPbr("Verify_GunWood", Color.white),
                MaterialLibrary.GetPbrSet("Verify_Roof", "clay_roof_tiles_02", Vector2.one)
            };

            foreach (Material m in pbrMats)
            {
                if (m == null) throw new Exception("Null PBR material returned by MaterialLibrary.");
                if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null)
                    throw new Exception($"PBR _BaseMap texture missing on material {m.name}");
                if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") == null)
                    throw new Exception($"PBR _BumpMap normal map missing on material {m.name}");
            }
        }

        private static void VerifyCargoWarehouseAndNight()
        {
            ArenaMapBuilder.BuildArena(ArenaMapId.CargoWarehouse, MatchTimeOfDay.Night);

            if (ArenaMapBuilder.SpawnPoints.Count < 10)
                throw new Exception($"Expected >= 10 spawns on CargoWarehouse, got {ArenaMapBuilder.SpawnPoints.Count}");
            if (ArenaMapBuilder.LaptopSpawnPoints.Count != 3)
                throw new Exception("Expected 3 LaptopSpawnPoints on CargoWarehouse.");

            var seenWhWeapons = new HashSet<WeaponId>();
            foreach (WeaponSpawner ws in WeaponSpawner.AllSpawners)
                seenWhWeapons.Add(ws.Weapon);
            foreach (WeaponSpec spec in WeaponDatabase.All())
            {
                if (!seenWhWeapons.Contains(spec.Id))
                    throw new Exception($"CargoWarehouse missing spawner for weapon {spec.Id}");
            }

            VerifySpawnersClearOfWalls();

            if (GameObject.Find("NightMoon") == null || GameObject.Find("NightSkyBodies") == null)
                throw new Exception("Night time of day failed to spawn NightMoon / NightSkyBodies.");

            if (DestructibleProp.AllById.Count < 40)
                throw new Exception($"Expected >= 40 destructible windows/bottles in CargoWarehouse, got {DestructibleProp.AllById.Count}");

            DestructibleProp sampleProp = null;
            foreach (DestructibleProp dp in DestructibleProp.AllById.Values)
            {
                sampleProp = dp;
                break;
            }
            if (sampleProp == null || sampleProp.IsBroken)
                throw new Exception("Expected intact DestructibleProp.");
            sampleProp.Shatter(false);
            if (!sampleProp.IsBroken)
                throw new Exception("DestructibleProp.Shatter failed to mark prop destroyed.");

            string[] whPacks =
            {
                "wh_asphalt", "wh_concrete_floor", "wh_corrugated_iron",
                "wh_red_brick", "wh_plywood", "wh_rusty_metal"
            };
            foreach (string pack in whPacks)
            {
                Material m = MaterialLibrary.GetPbrSet("Verify_" + pack, pack, Vector2.one);
                if (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") == null)
                    throw new Exception($"Warehouse PBR _BaseMap missing for pack {pack}");
                if (m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") == null)
                    throw new Exception($"Warehouse PBR _BumpMap missing for pack {pack}");
            }
        }

        private static void VerifyRampSlopes()
        {
            Physics.SyncTransforms();

            // (rampName, localDeckSample, localGroundSample, minHeightDelta)
            (string name, Vector3 deckLocal, Vector3 groundLocal, float minDelta)[] checks =
            {
                ("MainBridge_Ramp_N", new Vector3(0f, 0f, -0.38f), new Vector3(0f, 0f, 0.38f), 1.0f),
                ("MainBridge_Ramp_S", new Vector3(0f, 0f, 0.38f), new Vector3(0f, 0f, -0.38f), 1.0f),
                ("WestBridge_RampN", new Vector3(0f, 0f, -0.38f), new Vector3(0f, 0f, 0.38f), 0.50f),
                ("WestBridge_RampS", new Vector3(0f, 0f, 0.38f), new Vector3(0f, 0f, -0.38f), 0.50f),
                ("EastBridge_RampN", new Vector3(0f, 0f, -0.38f), new Vector3(0f, 0f, 0.38f), 0.60f),
                ("EastBridge_RampS", new Vector3(0f, 0f, 0.38f), new Vector3(0f, 0f, -0.38f), 0.60f),
                ("WestCatwalkRamp_S", new Vector3(0f, 0f, 0.38f), new Vector3(0f, 0f, -0.38f), 1.2f),
                ("WestCatwalkRamp_N", new Vector3(0f, 0f, -0.38f), new Vector3(0f, 0f, 0.38f), 1.2f),
                ("SniperRamp_West", new Vector3(0.38f, 0f, 0f), new Vector3(-0.38f, 0f, 0f), 2.5f),
                ("SniperRamp_East", new Vector3(-0.38f, 0f, 0f), new Vector3(0.38f, 0f, 0f), 2.5f)
            };

            foreach (var c in checks)
            {
                GameObject go = GameObject.Find(c.name);
                if (go == null) throw new Exception($"Missing ramp {c.name}");
                Collider col = go.GetComponent<Collider>();
                if (col == null) throw new Exception($"Missing collider on ramp {c.name}");

                Vector3 deckWorld = go.transform.TransformPoint(c.deckLocal);
                Vector3 groundWorld = go.transform.TransformPoint(c.groundLocal);

                if (!col.Raycast(new Ray(deckWorld + Vector3.up * 6f, Vector3.down), out RaycastHit deckHit, 12f))
                    throw new Exception($"Raycast failed at deck end of {c.name}");
                if (!col.Raycast(new Ray(groundWorld + Vector3.up * 6f, Vector3.down), out RaycastHit groundHit, 12f))
                    throw new Exception($"Raycast failed at ground end of {c.name}");

                float delta = deckHit.point.y - groundHit.point.y;
                if (delta < c.minDelta)
                    throw new Exception($"Ramp {c.name} slopes WRONG WAY or is too flat! deckY={deckHit.point.y:0.00}, groundY={groundHit.point.y:0.00}, delta={delta:0.00}");
            }
        }

        private static void VerifyUdpLoopback()
        {
            // Packet round-trip test
            var players = new List<PlayerNetState>
            {
                new PlayerNetState
                {
                    PlayerId = 1,
                    Name = "HostPlayer",
                    Position = new Vector3(1.5f, 2.0f, -3.5f),
                    Yaw = 45f,
                    Pitch = -10f,
                    Health = 88,
                    Kills = 7,
                    Deaths = 2,
                    Weapon = WeaponId.Sniper,
                    IsDead = false,
                    IsCrouching = false,
                    IsProne = true,
                    IsBot = false,
                    PingMs = 14,
                    CharSkinIndex = 2,
                    HatIndex = 3,
                    GlassesIndex = 1
                }
            };
            var spawners = new List<SpawnerNetState>
            {
                new SpawnerNetState { SpawnerId = 0, IsAvailable = true, RespawnRemaining = 0f },
                new SpawnerNetState { SpawnerId = 1, IsAvailable = false, RespawnRemaining = 6.5f }
            };

            byte[] snap = UdpPacket.BuildWorldSnapshot(42, 15, MatchMode.LaptopCapture, 2, 1, 2, 1, 0.5f, players, spawners);
            if (!UdpPacket.TryReadHeader(snap, snap.Length, out PacketType pType, out uint relSeq, out var br))
                throw new Exception("Failed to parse WorldSnapshot header.");
            using (br)
            {
                if (pType != PacketType.WorldSnapshot || relSeq != 0)
                    throw new Exception("Unexpected WorldSnapshot header values.");
                uint tick = br.ReadUInt32();
                ushort tk = br.ReadUInt16();
                MatchMode mode = (MatchMode)br.ReadByte();
                ushort bScore = br.ReadUInt16();
                ushort rScore = br.ReadUInt16();
                byte lapSpot = br.ReadByte();
                byte lapTeam = br.ReadByte();
                float lapProg = br.ReadSingle();
                byte pc = br.ReadByte();
                if (tick != 42 || tk != 15 || mode != MatchMode.LaptopCapture || bScore != 2 || rScore != 1 || lapSpot != 2 || lapTeam != 1 || Mathf.Abs(lapProg - 0.5f) > 0.01f || pc != 1)
                    throw new Exception("WorldSnapshot payload mismatch.");
            }

            // Real UDP socket exchange on loopback
            using var serverSock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            using var clientSock = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            serverSock.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            clientSock.Bind(new IPEndPoint(IPAddress.Loopback, 0));
            serverSock.ReceiveTimeout = 2000;
            clientSock.ReceiveTimeout = 2000;

            int serverPort = ((IPEndPoint)serverSock.LocalEndPoint).Port;
            byte[] req = UdpPacket.BuildConnectRequest(101, "ClientTester");
            clientSock.SendTo(req, new IPEndPoint(IPAddress.Loopback, serverPort));

            byte[] buf = new byte[1024];
            EndPoint fromClient = new IPEndPoint(IPAddress.Any, 0);
            int recLen = serverSock.ReceiveFrom(buf, ref fromClient);
            if (!UdpPacket.TryReadHeader(buf, recLen, out PacketType reqType, out uint reqSeq, out var reqReader))
                throw new Exception("Server failed to decode UDP ConnectRequest.");
            using (reqReader)
            {
                if (reqType != PacketType.ConnectRequest || reqSeq != 101)
                    throw new Exception("Unexpected UDP ConnectRequest.");
                ushort proto = reqReader.ReadUInt16();
                string name = reqReader.ReadString();
                if (proto != UdpPacket.ProtocolVersion || name != "ClientTester")
                    throw new Exception("ConnectRequest fields mismatch.");
            }

            byte[] acc = UdpPacket.BuildConnectAccept(202, 2, 15, MatchMode.GunGame, 1, "HostTester",
                (byte)ArenaMapId.CargoWarehouse, (byte)MatchTimeOfDay.Night);
            serverSock.SendTo(acc, fromClient);

            EndPoint fromServer = new IPEndPoint(IPAddress.Any, 0);
            int accLen = clientSock.ReceiveFrom(buf, ref fromServer);
            if (!UdpPacket.TryReadHeader(buf, accLen, out PacketType accType, out uint accSeq, out var accReader))
                throw new Exception("Client failed to decode UDP ConnectAccept.");
            using (accReader)
            {
                if (accType != PacketType.ConnectAccept || accSeq != 202)
                    throw new Exception("Unexpected UDP ConnectAccept.");
                byte assigned = accReader.ReadByte();
                if (assigned != 2) throw new Exception("Expected assignedId 2.");
                accReader.ReadUInt16();
                accReader.ReadByte();
                accReader.ReadByte();
                accReader.ReadString();
                if (accReader.ReadByte() != (byte)ArenaMapId.CargoWarehouse || accReader.ReadByte() != (byte)MatchTimeOfDay.Night)
                    throw new Exception("ConnectAccept map/timeOfDay round-trip mismatch.");
            }
        }

        [MenuItem("IronSight/1b. Generate Rifle App Icon")]
        public static void GenerateAndAssignRifleIcon()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Textures"))
                AssetDatabase.CreateFolder("Assets", "Textures");

            const int size = 512;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var px = new Color32[size * size];

            Color bgInner = new Color(0.08f, 0.11f, 0.15f, 1f);
            Color bgOuter = new Color(0.04f, 0.06f, 0.09f, 1f);
            Color borderGold = new Color(0.96f, 0.64f, 0.16f, 1f);
            Color cyanRing = new Color(0.18f, 0.82f, 0.95f, 0.45f);
            Color rifleBody = new Color(0.92f, 0.95f, 0.98f, 1f);
            Color rifleShadow = new Color(0.62f, 0.68f, 0.75f, 1f);
            Color rifleAccent = new Color(0.98f, 0.62f, 0.14f, 1f);

            float cx = size * 0.5f;
            float cy = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Rounded square SDF
                    float qx = Mathf.Abs(x - cx) - 188f;
                    float qy = Mathf.Abs(y - cy) - 188f;
                    float outDist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f)) + Mathf.Min(Mathf.Max(qx, qy), 0f) - 52f;

                    if (outDist > 2f)
                    {
                        px[y * size + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float edgeAlpha = Mathf.Clamp01(1f - outDist * 0.5f);
                    float radial = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) / 270f;
                    Color col = Color.Lerp(bgInner, bgOuter, radial);

                    // Gold outer frame border
                    if (outDist > -12f)
                    {
                        col = Color.Lerp(col, borderGold, Mathf.Clamp01((outDist + 12f) / 4f));
                    }

                    // Subtle tactical reticle ring behind rifle
                    float rDist = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy)) - 135f);
                    if (rDist < 4f)
                    {
                        col = Color.Lerp(col, cyanRing, (1f - rDist / 4f) * 0.7f);
                    }
                    // Reticle cross ticks
                    bool onHorizTick = Mathf.Abs(y - cy) < 2.5f && (Mathf.Abs(x - cx) > 118f && Mathf.Abs(x - cx) < 154f);
                    bool onVertTick = Mathf.Abs(x - cx) < 2.5f && (Mathf.Abs(y - cy) > 118f && Mathf.Abs(y - cy) < 154f);
                    if (onHorizTick || onVertTick)
                    {
                        col = Color.Lerp(col, cyanRing, 0.85f);
                    }

                    // Rotate coordinates by +24 degrees so rifle sits diagonally across icon
                    float dx = x - cx;
                    float dy = y - cy;
                    float ang = -24f * Mathf.Deg2Rad;
                    float rx = dx * Mathf.Cos(ang) - dy * Mathf.Sin(ang);
                    float ry = dx * Mathf.Sin(ang) + dy * Mathf.Cos(ang);

                    bool inRifle = false;
                    bool isAccent = false;
                    bool isShade = false;

                    // Stock (left)
                    if (rx >= -178f && rx <= -88f && ry >= -20f && ry <= 18f)
                    {
                        if (ry >= -18f + (rx + 178f) * -0.15f) inRifle = true;
                        if (rx < -148f) isShade = true;
                    }
                    // Upper & lower receiver
                    if (rx >= -92f && rx <= 48f && ry >= -16f && ry <= 24f) inRifle = true;
                    // Handguard rail
                    if (rx >= 46f && rx <= 136f && ry >= -6f && ry <= 20f)
                    {
                        inRifle = true;
                        if (ry >= 4f && ry <= 11f && rx >= 60f && rx <= 122f) isAccent = true;
                    }
                    // Long barrel & muzzle brake (right)
                    if (rx >= 134f && rx <= 188f && ry >= 4f && ry <= 14f) inRifle = true;
                    if (rx >= 176f && rx <= 194f && ry >= 0f && ry <= 18f) { inRifle = true; isShade = true; }
                    // Pistol grip (angled down-left)
                    float gripX = rx - (-66f - ry * 0.35f);
                    if (ry >= -74f && ry <= -14f && Mathf.Abs(gripX) <= 13f) { inRifle = true; isShade = true; }
                    // Trigger guard
                    if (rx >= -54f && rx <= -18f && ry >= -34f && ry <= -16f && (ry <= -29f || rx >= -23f)) inRifle = true;
                    // Curved tactical magazine
                    float magX = rx - (16f + ry * 0.24f);
                    if (ry >= -96f && ry <= -14f && Mathf.Abs(magX) <= 16f)
                    {
                        inRifle = true;
                        if (ry < -58f) isAccent = true;
                    }
                    // Red-dot optic on top rail
                    if (rx >= -32f && rx <= 22f && ry >= 24f && ry <= 46f)
                    {
                        inRifle = true;
                        if (rx >= -18f && rx <= 8f && ry >= 30f && ry <= 40f) isAccent = true;
                    }
                    // Front iron sight post
                    if (rx >= 122f && rx <= 132f && ry >= 20f && ry <= 34f) inRifle = true;

                    if (inRifle)
                    {
                        col = isAccent ? rifleAccent : (isShade ? rifleShadow : rifleBody);
                    }

                    col.a = edgeAlpha;
                    px[y * size + x] = col;
                }
            }

            tex.SetPixels32(px);
            tex.Apply();

            string iconPath = "Assets/Textures/IronSightIcon.png";
            File.WriteAllBytes(iconPath, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), "Docs"));
            File.Copy(iconPath, Path.Combine(Directory.GetCurrentDirectory(), "Docs", "icon.png"), true);

            AssetDatabase.ImportAsset(iconPath, ImportAssetOptions.ForceUpdate);
            var importer = AssetImporter.GetAtPath(iconPath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.isReadable = true;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            Texture2D imported = AssetDatabase.LoadAssetAtPath<Texture2D>(iconPath);
            if (imported != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Standalone, new[] { imported }, IconKind.Application);
                AssetDatabase.SaveAssets();
            }

            Debug.Log("[IronSight] Generated tactical rifle icon and assigned to Windows Standalone PlayerSettings.");
        }

        [MenuItem("IronSight/3. Build Windows Standalone (.exe)")]
        public static void BuildWindowsRelease()
        {
            GenerateAndAssignRifleIcon();
            VerifyAllSystems();

            string buildDir = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "IronSightFPS");
            Directory.CreateDirectory(buildDir);
            string exePath = Path.Combine(buildDir, "IronSightFPS.exe");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Windows build failed: {report.summary.result}, errors={report.summary.totalErrors}");
            }

            Debug.Log($"[IronSight] Windows build succeeded: {exePath} ({report.summary.totalSize / (1024 * 1024)} MB)");
        }

        [MenuItem("IronSight/4. Build macOS Standalone (.app)")]
        public static void BuildMacOSRelease()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneOSX))
            {
                throw new Exception("Mac Build Support (StandaloneOSX) module is not installed in this Unity Editor.");
            }

            GenerateAndAssignRifleIcon();
            VerifyAllSystems();

            string buildDir = Path.Combine(Directory.GetCurrentDirectory(), "Builds", "IronSightFPS_macOS");
            Directory.CreateDirectory(buildDir);
            string appPath = Path.Combine(buildDir, "IronSightFPS.app");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/SampleScene.unity" },
                locationPathName = appPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"macOS build failed: {report.summary.result}, errors={report.summary.totalErrors}");
            }

            Debug.Log($"[IronSight] macOS build succeeded: {appPath} ({report.summary.totalSize / (1024 * 1024)} MB)");
        }
    }
}
