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

            CreateAnchorMat("Assets/Resources/ShaderAnchorLit.mat", "Universal Render Pipeline/Lit", "Standard");
            CreateAnchorMat("Assets/Resources/ShaderAnchorUnlit.mat", "Universal Render Pipeline/Unlit", "Unlit/Color");

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[IronSight] URP shader anchors prepared in Assets/Resources.");
        }

        private static void CreateAnchorMat(string assetPath, string primaryShader, string fallbackShader)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(assetPath) != null) return;
            Shader sh = Shader.Find(primaryShader) ?? Shader.Find(fallbackShader);
            if (sh == null)
            {
                throw new Exception($"Could not find shader {primaryShader} or {fallbackShader}");
            }
            var mat = new Material(sh);
            AssetDatabase.CreateAsset(mat, assetPath);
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
            if (weaponCount != 11)
                throw new Exception($"Expected 11 weapons (10 guns + Katana), found {weaponCount}");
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

            // 5. Verify UdpPacket round-trips & real loopback UDP socket exchange
            VerifyUdpLoopback();

            // Clean up verification arena object before build
            GameObject arena = GameObject.Find("IronSightArena");
            if (arena != null) UnityEngine.Object.DestroyImmediate(arena);
            WeaponSpawner.AllSpawners.Clear();

            Debug.Log("[IronSight] ALL VERIFICATION CHECKS PASSED (11 weapons + Katana, 2x headshots, 2-zone hitboxes, 3 Laptop spots, UDP loopback).");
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

            byte[] acc = UdpPacket.BuildConnectAccept(202, 2, 15, MatchMode.GunGame, 1, "HostTester");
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
    }
}
