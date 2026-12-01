using System.Collections.Generic;
using UnityEngine;

namespace IronSight.Core
{
    /// <summary>
    /// Creates and caches URP Lit materials and crisp procedural textures for the arena,
    /// weapons, and player models. Falls back cleanly across URP/Standard shaders.
    /// </summary>
    public static class MaterialLibrary
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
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

        public static Material GetSolid(string key, Color color, float metallic = 0.05f, float smoothness = 0.35f, Color? emission = null)
        {
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            var mat = new Material(GetLitShader()) { name = key };
            SetBaseColor(mat, color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            if (emission.HasValue)
            {
                mat.EnableKeyword("_EMISSION");
                if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission.Value);
            }

            Cache[key] = mat;
            return mat;
        }

        public static Material GetUnlit(string key, Color color)
        {
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            var mat = new Material(GetUnlitShader()) { name = key };
            SetBaseColor(mat, color);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetGridFloor()
        {
            const string key = "Arena_GridFloor";
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildGridTexture(256,
                new Color(0.20f, 0.22f, 0.25f),
                new Color(0.16f, 0.18f, 0.21f),
                new Color(0.32f, 0.36f, 0.42f));
            var mat = MakeTexturedLit(key, tex, new Vector2(18f, 18f), 0.1f, 0.38f);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetConcreteWall()
        {
            const string key = "Arena_ConcreteWall";
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildPanelTexture(256,
                new Color(0.35f, 0.37f, 0.40f),
                new Color(0.27f, 0.29f, 0.32f));
            var mat = MakeTexturedLit(key, tex, new Vector2(3f, 2f), 0.05f, 0.25f);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetCrateMaterial(Color tint, string keySuffix)
        {
            string key = "Arena_Crate_" + keySuffix;
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildCrateTexture(128, tint, tint * 0.7f);
            var mat = MakeTexturedLit(key, tex, Vector2.one, 0.18f, 0.32f);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetHazardMaterial()
        {
            const string key = "Arena_Hazard";
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildHazardTexture(128);
            var mat = MakeTexturedLit(key, tex, new Vector2(4f, 1f), 0.2f, 0.45f);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetCowSpotMaterial()
        {
            const string key = "CharSkin_CowSpot";
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildCowSpotTexture(128);
            var mat = MakeTexturedLit(key, tex, new Vector2(1.4f, 1.4f), 0.04f, 0.25f);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetCircuitMaterial(Color baseCol, Color traceCol, string keySuffix)
        {
            string key = "CharSkin_Circuit_" + keySuffix;
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildCircuitTexture(128, baseCol, traceCol);
            var mat = MakeTexturedLit(key, tex, new Vector2(1.5f, 1.5f), 0.35f, 0.65f);
            mat.EnableKeyword("_EMISSION");
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", traceCol * 0.45f);
            Cache[key] = mat;
            return mat;
        }

        public static Material GetWaterMaterial()
        {
            const string key = "Arena_RiverWater";
            if (Cache.TryGetValue(key, out Material existing) && existing != null)
                return existing;

            Texture2D tex = BuildWaterTexture(128);
            var mat = MakeTexturedLit(key, tex, new Vector2(18f, 3f), 0.1f, 0.88f);
            SetBaseColor(mat, new Color(0.16f, 0.54f, 0.72f, 0.82f));
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // URP Transparent
            if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            mat.renderQueue = 3000;
            Cache[key] = mat;
            return mat;
        }

        private static Material MakeTexturedLit(string name, Texture2D tex, Vector2 tiling, float metallic, float smoothness)
        {
            var mat = new Material(GetLitShader()) { name = name };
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
            SetBaseColor(mat, Color.white);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        private static void SetBaseColor(Material mat, Color color)
        {
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        }

        private static Texture2D BuildGridTexture(int size, Color a, Color b, Color line)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            int half = size / 2;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool checker = ((x < half) ^ (y < half));
                    bool border = x < 3 || y < 3 || Mathf.Abs(x - half) < 2 || Mathf.Abs(y - half) < 2;
                    px[y * size + x] = border ? line : (checker ? a : b);
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildPanelTexture(int size, Color baseCol, Color seamCol)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool seam = (x % 64 < 2) || (y % 128 < 2);
                    float grain = (((x * 13 + y * 37) & 15) / 15f - 0.5f) * 0.04f;
                    Color c = seam ? seamCol : new Color(baseCol.r + grain, baseCol.g + grain, baseCol.b + grain, 1f);
                    px[y * size + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildCrateTexture(int size, Color face, Color frame)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool edge = x < 10 || x >= size - 10 || y < 10 || y >= size - 10;
                    bool brace = Mathf.Abs(x - y) < 6;
                    px[y * size + x] = (edge || brace) ? frame : face;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        private static Texture2D BuildHazardTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            Color yellow = new Color(0.92f, 0.70f, 0.10f);
            Color dark = new Color(0.12f, 0.13f, 0.15f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool stripe = ((x + y) / 16) % 2 == 0;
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
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (float)x / size * Mathf.PI * 4f;
                    float v = (float)y / size * Mathf.PI * 4f;
                    float ripple = 0.5f + 0.5f * Mathf.Sin(u + Mathf.Cos(v * 0.5f)) * Mathf.Cos(v);
                    px[y * size + x] = Color.Lerp(
                        new Color(0.18f, 0.56f, 0.74f, 0.78f),
                        new Color(0.36f, 0.78f, 0.92f, 0.84f),
                        ripple * 0.6f);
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
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            Color cream = new Color(0.95f, 0.94f, 0.91f);
            Color spot = new Color(0.10f, 0.09f, 0.10f);

            // Procedural organic cow blotches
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
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool line = ((x % 32 == 4) && (y % 64 < 44)) || ((y % 32 == 8) && (x % 64 < 42));
                    bool node = ((x % 32 - 4) * (x % 32 - 4) + (y % 32 - 8) * (y % 32 - 8)) < 12;
                    px[y * size + x] = (line || node) ? trace : bg;
                }
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }
    }
}
