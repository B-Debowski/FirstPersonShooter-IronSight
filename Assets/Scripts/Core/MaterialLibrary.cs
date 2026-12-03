using System.Collections.Generic;
using UnityEngine;

namespace IronSight.Core
{
    /// <summary>
    /// Creates and caches URP Lit materials backed by CC0 1K photogrammetry PBR texture sets
    /// (Diffuse + tangent-space NormalMap + GPU Instancing) with crisp procedural fallbacks.
    /// </summary>
    public static class MaterialLibrary
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>();
        private static Shader _cachedLitShader;
        private static Shader _cachedUnlitShader;

        private static Shader GetLitShader()
        {
            if (_cachedLitShader != null) return _cachedLitShader;

            Material anchor = Resources.Load<Material>("ShaderAnchorLit");
            if (anchor != null && anchor.shader != null)
            {
                _cachedLitShader = anchor.shader;
                return _cachedLitShader;
            }

            _cachedLitShader = Shader.Find("Universal Render Pipeline/Lit")
                ?? Shader.Find("Standard")
                ?? Shader.Find("Sprites/Default");
            return _cachedLitShader;
        }

        private static Shader GetUnlitShader()
        {
            if (_cachedUnlitShader != null) return _cachedUnlitShader;

            Material anchor = Resources.Load<Material>("ShaderAnchorUnlit");
            if (anchor != null && anchor.shader != null)
            {
                _cachedUnlitShader = anchor.shader;
                return _cachedUnlitShader;
            }

            _cachedUnlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Unlit/Color")
                ?? GetLitShader();
            return _cachedUnlitShader;
        }

        private static Texture2D LoadPbrTexture(string resourceSubPath)
        {
            if (string.IsNullOrEmpty(resourceSubPath)) return null;
            if (TextureCache.TryGetValue(resourceSubPath, out Texture2D cached))
                return cached;

            Texture2D tex = Resources.Load<Texture2D>("PBR/" + resourceSubPath);
            TextureCache[resourceSubPath] = tex;
            return tex;
        }

        public static Material GetSolid(string key, Color color, float metallic = 0.05f, float smoothness = 0.35f, Color? emission = null)
        {
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            var mat = new Material(GetLitShader())
            {
                name = key,
                enableInstancing = true
            };
            SetBaseColor(mat, color);
            ApplySurfaceParams(mat, metallic, smoothness, emission);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetUnlit(string key, Color color)
        {
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            var mat = new Material(GetUnlitShader())
            {
                name = key,
                enableInstancing = true
            };
            SetBaseColor(mat, color);
            Cache[key] = mat;
            return mat;
        }

        /// <summary>
        /// Loads a full PBR texture pack from Resources/PBR/{packName}_diff and _nor.
        /// </summary>
        public static Material GetPbrSet(
            string key,
            string packName,
            Vector2 tiling,
            Color? tint = null,
            float metallic = 0.04f,
            float smoothness = 0.38f,
            float bumpScale = 1.0f,
            Color? emission = null)
        {
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D diff = LoadPbrTexture(packName + "_diff");
            Texture2D norm = LoadPbrTexture(packName + "_nor");

            var mat = new Material(GetLitShader())
            {
                name = key,
                enableInstancing = true
            };

            if (diff != null)
            {
                AssignAlbedoMap(mat, diff, tiling);
            }
            if (norm != null)
            {
                AssignNormalMap(mat, norm, tiling, bumpScale);
            }

            SetBaseColor(mat, tint ?? Color.white);
            ApplySurfaceParams(mat, metallic, smoothness, emission);
            Cache[key] = mat;
            return mat;
        }

        /// <summary>
        /// Solid architectural/tactical color enriched with a 1K photogrammetry normal map.
        /// </summary>
        public static Material GetPbrNormalTint(
            string key,
            Color color,
            string normalPack,
            Vector2 tiling,
            float metallic = 0.1f,
            float smoothness = 0.38f,
            float bumpScale = 0.85f,
            Color? emission = null)
        {
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D norm = LoadPbrTexture(normalPack + "_nor");
            var mat = new Material(GetLitShader())
            {
                name = key,
                enableInstancing = true
            };

            if (norm != null)
            {
                AssignNormalMap(mat, norm, tiling, bumpScale);
            }

            SetBaseColor(mat, color);
            ApplySurfaceParams(mat, metallic, smoothness, emission);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetGunMetalPbr(string key, Color tint, float metallic = 0.78f, float smoothness = 0.56f, float bumpScale = 0.45f)
        {
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D diff = LoadPbrTexture("blue_metal_plate_diff");
            Texture2D norm = LoadPbrTexture("blue_metal_plate_nor");
            var mat = new Material(GetLitShader())
            {
                name = key,
                enableInstancing = true
            };

            Vector2 tiling = new Vector2(2.4f, 2.4f);
            if (diff != null) AssignAlbedoMap(mat, diff, tiling);
            if (norm != null) AssignNormalMap(mat, norm, tiling, bumpScale);

            // Brighten tint slightly when multiplying over slate-toned metal plate albedo.
            Color compensated = diff != null
                ? new Color(
                    Mathf.Clamp01(tint.r * 1.45f + 0.08f),
                    Mathf.Clamp01(tint.g * 1.45f + 0.08f),
                    Mathf.Clamp01(tint.b * 1.45f + 0.08f),
                    tint.a)
                : tint;

            SetBaseColor(mat, compensated);
            ApplySurfaceParams(mat, metallic, smoothness, null);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetGunGripPbr(string key, Color tint, float bumpScale = 0.9f)
        {
            return GetPbrSet(
                key,
                "fabric_leather_02",
                new Vector2(3f, 3f),
                tint,
                metallic: 0.04f,
                smoothness: 0.28f,
                bumpScale: bumpScale);
        }

        public static Material GetWeaponWoodPbr(string key, Color tint)
        {
            return GetPbrSet(
                key,
                "dark_wooden_planks",
                new Vector2(2f, 2f),
                tint,
                metallic: 0.02f,
                smoothness: 0.34f,
                bumpScale: 0.85f);
        }

        public static Material GetArmorWeavePbr(string key, Color tint, float metallic = 0.14f, float smoothness = 0.36f, float bumpScale = 0.9f)
        {
            return GetPbrNormalTint(
                key,
                tint,
                "fabric_pattern_05",
                new Vector2(3.5f, 3.5f),
                metallic,
                smoothness,
                bumpScale);
        }

        public static Material GetPaintedMetalPbr(string key, Color tint, float metallic = 0.58f, float smoothness = 0.52f, Color? emission = null)
        {
            return GetPbrNormalTint(
                key,
                tint,
                "blue_metal_plate",
                new Vector2(2.2f, 2.2f),
                metallic,
                smoothness,
                0.5f,
                emission);
        }

        public static Material GetGridFloor()
        {
            return GetPbrSet(
                "Arena_GridFloor",
                "grassy_cobblestone",
                new Vector2(28f, 28f),
                new Color(0.95f, 0.94f, 0.90f),
                metallic: 0.03f,
                smoothness: 0.28f,
                bumpScale: 1.15f);
        }

        public static Material GetConcreteWall()
        {
            return GetPbrSet(
                "Arena_ConcreteWall",
                "japanese_stone_wall",
                new Vector2(2.4f, 1.3f),
                new Color(0.96f, 0.95f, 0.93f),
                metallic: 0.02f,
                smoothness: 0.22f,
                bumpScale: 1.2f);
        }

        public static Material GetCrateMaterial(Color tint, string keySuffix)
        {
            return GetPbrSet(
                "Arena_Crate_" + keySuffix,
                "japanese_cedar_planks",
                new Vector2(1.4f, 1.4f),
                new Color(
                    Mathf.Clamp01(tint.r * 1.15f + 0.10f),
                    Mathf.Clamp01(tint.g * 1.15f + 0.10f),
                    Mathf.Clamp01(tint.b * 1.15f + 0.10f),
                    1f),
                metallic: 0.04f,
                smoothness: 0.30f,
                bumpScale: 1.0f);
        }

        public static Material GetHazardMaterial()
        {
            const string key = "Arena_Hazard";
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildHazardTexture(256);
            var mat = MakeTexturedLit(key, tex, new Vector2(4f, 1f), 0.22f, 0.48f);
            Texture2D norm = LoadPbrTexture("blue_metal_plate_nor");
            if (norm != null) AssignNormalMap(mat, norm, new Vector2(4f, 1f), 0.55f);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetCowSpotMaterial()
        {
            const string key = "CharSkin_CowSpot";
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildCowSpotTexture(256);
            var mat = MakeTexturedLit(key, tex, new Vector2(1.4f, 1.4f), 0.03f, 0.24f);
            Texture2D norm = LoadPbrTexture("fabric_pattern_05_nor");
            if (norm != null) AssignNormalMap(mat, norm, new Vector2(3.5f, 3.5f), 0.75f);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetCircuitMaterial(Color baseCol, Color traceCol, string keySuffix)
        {
            string key = "CharSkin_Circuit_" + keySuffix;
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildCircuitTexture(256, baseCol, traceCol);
            var mat = MakeTexturedLit(key, tex, new Vector2(1.8f, 1.8f), 0.42f, 0.68f);
            Texture2D norm = LoadPbrTexture("blue_metal_plate_nor");
            if (norm != null) AssignNormalMap(mat, norm, new Vector2(2.4f, 2.4f), 0.65f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", traceCol * 0.5f);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetWaterMaterial()
        {
            const string key = "Arena_RiverWater";
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildWaterTexture(256);
            var mat = MakeTexturedLit(key, tex, new Vector2(16f, 3f), 0.15f, 0.91f);
            Texture2D norm = LoadPbrTexture("dry_riverbed_rock_nor");
            if (norm != null) AssignNormalMap(mat, norm, new Vector2(14f, 4f), 0.42f);

            SetBaseColor(mat, new Color(0.14f, 0.48f, 0.62f, 0.80f));
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3000;
            Cache[key] = mat;
            return mat;
        }

        public static Material GetGlassMaterial(string key, Color tint)
        {
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Shader shader = GetLitShader();
            Material anchor = Resources.Load<Material>("ShaderAnchorLit_Glass");
            if (anchor != null && anchor.shader != null)
                shader = anchor.shader;

            var mat = new Material(shader)
            {
                name = key,
                enableInstancing = false
            };

            SetBaseColor(mat, tint);
            ApplySurfaceParams(mat, metallic: 0.08f, smoothness: 0.95f, emission: null);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3000;
            Cache[key] = mat;
            return mat;
        }

        private static Material MakeTexturedLit(string name, Texture2D tex, Vector2 tiling, float metallic, float smoothness)
        {
            var mat = new Material(GetLitShader())
            {
                name = name,
                enableInstancing = true
            };
            AssignAlbedoMap(mat, tex, tiling);
            SetBaseColor(mat, Color.white);
            ApplySurfaceParams(mat, metallic, smoothness, null);
            return mat;
        }

        private static void AssignAlbedoMap(Material mat, Texture2D tex, Vector2 tiling)
        {
            if (mat.HasProperty("_BaseMap"))
            {
                mat.SetTexture("_BaseMap", tex);
                mat.SetTextureScale("_BaseMap", tiling);
            }
            if (mat.HasProperty("_MainTex"))
            {
                mat.SetTexture("_MainTex", tex);
                mat.SetTextureScale("_MainTex", tiling);
            }
        }

        private static void AssignNormalMap(Material mat, Texture2D norm, Vector2 tiling, float bumpScale)
        {
            mat.EnableKeyword("_NORMALMAP");
            if (mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", norm);
                mat.SetTextureScale("_BumpMap", tiling);
            }
            if (mat.HasProperty("_BumpScale"))
            {
                mat.SetFloat("_BumpScale", bumpScale);
            }
        }

        private static void ApplySurfaceParams(Material mat, float metallic, float smoothness, Color? emission)
        {
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }
        }

        private static void SetBaseColor(Material mat, Color color)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        private static Texture2D BuildHazardTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            var px = new Color[size * size];
            Color yellow = new Color(0.88f, 0.66f, 0.12f);
            Color dark = new Color(0.14f, 0.15f, 0.17f);
            int stripeWidth = Mathf.Max(8, size / 8);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool stripe = ((x + y) / stripeWidth) % 2 == 0;
                    px[y * size + x] = stripe ? yellow : dark;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildWaterTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size * Mathf.PI * 6f;
                    float v = (float)y / size * Mathf.PI * 6f;
                    float r1 = 0.5f + 0.5f * Mathf.Sin(u + Mathf.Cos(v * 0.5f)) * Mathf.Cos(v);
                    float r2 = 0.5f + 0.5f * Mathf.Sin(u * 2f - v * 1.5f);
                    float ripple = r1 * 0.65f + r2 * 0.35f;
                    px[y * size + x] = Color.Lerp(
                        new Color(0.14f, 0.45f, 0.58f, 0.78f),
                        new Color(0.32f, 0.72f, 0.84f, 0.85f),
                        ripple * 0.65f);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildCowSpotTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            var px = new Color[size * size];
            Color cream = new Color(0.94f, 0.93f, 0.89f);
            Color spot = new Color(0.11f, 0.10f, 0.11f);

            Vector2[] centers =
            {
                new Vector2(0.22f, 0.25f),
                new Vector2(0.74f, 0.20f),
                new Vector2(0.48f, 0.60f),
                new Vector2(0.14f, 0.78f),
                new Vector2(0.84f, 0.76f),
                new Vector2(0.55f, 0.12f)
            };
            float[] radii = { 0.16f, 0.14f, 0.19f, 0.15f, 0.15f, 0.12f };

            for (int y = 0; y < size; y++)
            {
                float v = (float)y / size;
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size;
                    bool isSpot = false;
                    for (int i = 0; i < centers.Length; i++)
                    {
                        float du = Mathf.Abs(u - centers[i].x);
                        if (du > 0.5f) du = 1f - du;
                        float dv = Mathf.Abs(v - centers[i].y);
                        if (dv > 0.5f) dv = 1f - dv;
                        float wobble = 0.03f * Mathf.Sin((u + v + i) * 18f);
                        float d = Mathf.Sqrt(du * du + dv * dv);
                        if (d < radii[i] + wobble)
                        {
                            isSpot = true;
                            break;
                        }
                    }
                    px[y * size + x] = isSpot ? spot : cream;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildCircuitTexture(int size, Color bg, Color trace)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear
            };
            var px = new Color[size * size];
            int step = Mathf.Max(16, size / 4);
            int halfStep = step / 2;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool line = ((x % halfStep == 4) && (y % step < step * 0.7f))
                        || ((y % halfStep == 8) && (x % step < step * 0.65f));
                    int dx = (x % halfStep) - 4;
                    int dy = (y % halfStep) - 8;
                    bool node = (dx * dx + dy * dy) < 16;
                    px[y * size + x] = (line || node) ? trace : bg;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
