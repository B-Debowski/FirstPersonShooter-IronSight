using IronSight.Core;
using IronSight.Networking;
using IronSight.Player;
using UnityEngine;

namespace IronSight.Map
{
    /// <summary>
    /// Interactive Laptop objective for Laptop Capture mode:
    /// spawns across 3 arena spots with an animated green Matrix-style falling code screen,
    /// tracks team capture progress, and notifies GameManager when a team reaches 100% (3 captures = win).
    /// </summary>
    public sealed class LaptopObjective : MonoBehaviour
    {
        public static LaptopObjective Instance { get; private set; }

        public const float CaptureRadius = 3.6f;
        private const float CaptureDuration = 6.5f;

        public byte ActiveSpotIndex { get; private set; }
        public byte CapturingTeam { get; private set; } // 0=none, 1=Blue, 2=Red
        public float CaptureProgress { get; private set; } // 0..1
        public bool IsContested { get; private set; }

        private Texture2D _matrixTex;
        private Color32[] _matrixPixels;
        private int[] _dropY;
        private float _matrixTick;
        private Renderer _screenRenderer;
        private Renderer _ringRenderer;
        private TextMesh _label;
        private Material _ringNeutralMat;
        private Material _ringBlueMat;
        private Material _ringRedMat;

        private const int TexSize = 64;

        public static LaptopObjective EnsureInstance()
        {
            if (Instance != null) return Instance;
            var go = new GameObject("LaptopObjective");
            Instance = go.AddComponent<LaptopObjective>();
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildLaptopVisual();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void BuildLaptopVisual()
        {
            Material deskMat = MaterialLibrary.GetSolid("Laptop_Desk", new Color(0.18f, 0.20f, 0.23f), 0.35f, 0.4f);
            Material bodyMat = MaterialLibrary.GetSolid("Laptop_Chassis", new Color(0.09f, 0.10f, 0.12f), 0.6f, 0.5f);

            _ringNeutralMat = MaterialLibrary.GetSolid("LaptopRing_N", new Color(0.15f, 0.92f, 0.40f), 0.2f, 0.7f, new Color(0.10f, 0.85f, 0.35f));
            _ringBlueMat = MaterialLibrary.GetSolid("LaptopRing_B", new Color(0.18f, 0.56f, 1.0f), 0.2f, 0.7f, new Color(0.15f, 0.55f, 1.0f));
            _ringRedMat = MaterialLibrary.GetSolid("LaptopRing_R", new Color(0.95f, 0.24f, 0.22f), 0.2f, 0.7f, new Color(0.95f, 0.20f, 0.18f));

            // Zone floor ring
            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "CaptureRing";
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            ring.transform.localScale = new Vector3(CaptureRadius * 2f, 0.02f, CaptureRadius * 2f);
            _ringRenderer = ring.GetComponent<Renderer>();
            _ringRenderer.sharedMaterial = _ringNeutralMat;
            Destroy(ring.GetComponent<Collider>());

            // Pedestal crate
            GameObject crate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            crate.name = "TerminalCrate";
            crate.transform.SetParent(transform, false);
            crate.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            crate.transform.localScale = new Vector3(1.1f, 0.90f, 0.85f);
            crate.GetComponent<Renderer>().sharedMaterial = deskMat;

            // Laptop base
            GameObject lBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lBase.name = "LaptopBase";
            lBase.transform.SetParent(transform, false);
            lBase.transform.localPosition = new Vector3(0f, 0.93f, 0f);
            lBase.transform.localScale = new Vector3(0.68f, 0.04f, 0.48f);
            lBase.GetComponent<Renderer>().sharedMaterial = bodyMat;
            Destroy(lBase.GetComponent<Collider>());

            // Laptop lid
            GameObject lid = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lid.name = "LaptopLid";
            lid.transform.SetParent(transform, false);
            lid.transform.localPosition = new Vector3(0f, 1.15f, 0.22f);
            lid.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);
            lid.transform.localScale = new Vector3(0.68f, 0.44f, 0.03f);
            lid.GetComponent<Renderer>().sharedMaterial = bodyMat;
            Destroy(lid.GetComponent<Collider>());

            // Animated Matrix screen quad
            GameObject screen = GameObject.CreatePrimitive(PrimitiveType.Quad);
            screen.name = "MatrixScreen";
            screen.transform.SetParent(lid.transform, false);
            screen.transform.localPosition = new Vector3(0f, 0f, -0.58f);
            screen.transform.localScale = new Vector3(0.90f, 0.86f, 1f);
            Destroy(screen.GetComponent<Collider>());
            _screenRenderer = screen.GetComponent<Renderer>();

            InitMatrixTexture();

            // Overhead floating label
            var lblGo = new GameObject("LaptopLabel");
            lblGo.transform.SetParent(transform, false);
            lblGo.transform.localPosition = new Vector3(0f, 2.05f, 0f);
            _label = lblGo.AddComponent<TextMesh>();
            _label.fontSize = 36;
            _label.characterSize = 0.055f;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.color = new Color(0.25f, 1f, 0.45f);
            _label.text = "HACK LAPTOP";
        }

        private void InitMatrixTexture()
        {
            _matrixTex = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            _matrixPixels = new Color32[TexSize * TexSize];
            _dropY = new int[TexSize / 2];
            for (int i = 0; i < _dropY.Length; i++)
                _dropY[i] = Random.Range(0, TexSize);

            Material mat = new Material(MaterialLibrary.GetUnlit("LaptopMatrixMat", Color.white).shader);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", _matrixTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", _matrixTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
            _screenRenderer.sharedMaterial = mat;
        }

        public void MoveToSpot(byte spotIndex)
        {
            if (ArenaMapBuilder.LaptopSpawnPoints.Count == 0) return;
            ActiveSpotIndex = (byte)(spotIndex % ArenaMapBuilder.LaptopSpawnPoints.Count);
            transform.position = ArenaMapBuilder.LaptopSpawnPoints[ActiveSpotIndex];
            CapturingTeam = 0;
            CaptureProgress = 0f;
            IsContested = false;
        }

        public void ApplyNetworkState(byte spotIndex, byte capTeam, float progress)
        {
            if (spotIndex != ActiveSpotIndex && ArenaMapBuilder.LaptopSpawnPoints.Count > 0)
            {
                ActiveSpotIndex = (byte)(spotIndex % ArenaMapBuilder.LaptopSpawnPoints.Count);
                transform.position = ArenaMapBuilder.LaptopSpawnPoints[ActiveSpotIndex];
            }
            CapturingTeam = capTeam;
            CaptureProgress = Mathf.Clamp01(progress);
        }

        private void Update()
        {
            if (GameManager.Instance == null) return;
            bool active = GameManager.Instance.Mode == MatchMode.LaptopCapture &&
                          (GameManager.Instance.Phase == MatchPhase.Playing || GameManager.Instance.Phase == MatchPhase.Paused);

            for (int i = 0; i < transform.childCount; i++)
            {
                transform.GetChild(i).gameObject.SetActive(active);
            }
            if (!active) return;

            AnimateMatrixScreen();
            UpdateVisualStatus();

            bool isAuthority = UdpNetworkManager.Instance == null || UdpNetworkManager.Instance.Role != NetworkRole.Client;
            if (isAuthority && GameManager.Instance.Phase == MatchPhase.Playing)
            {
                EvaluateCaptureAuthority();
            }
        }

        private void EvaluateCaptureAuthority()
        {
            int blueCount = 0;
            int redCount = 0;
            foreach (PlayerAvatar av in GameManager.Instance.AllAvatars)
            {
                if (av == null || av.IsDead) continue;
                if (Vector3.Distance(av.transform.position, transform.position) <= CaptureRadius)
                {
                    if (av.Team == 1) blueCount++;
                    else if (av.Team == 2) redCount++;
                }
            }

            IsContested = blueCount > 0 && redCount > 0;
            if (IsContested) return;

            byte activeTeam = blueCount > 0 ? (byte)1 : (redCount > 0 ? (byte)2 : (byte)0);
            if (activeTeam == 0)
            {
                if (CaptureProgress > 0f)
                {
                    CaptureProgress = Mathf.Max(0f, CaptureProgress - 0.08f * Time.deltaTime);
                    if (CaptureProgress <= 0f) CapturingTeam = 0;
                }
                return;
            }

            float speedBoost = 1f + (Mathf.Max(blueCount, redCount) - 1) * 0.35f;
            if (CapturingTeam == 0 || CapturingTeam == activeTeam)
            {
                CapturingTeam = activeTeam;
                CaptureProgress += (Time.deltaTime / CaptureDuration) * speedBoost;
                if (CaptureProgress >= 1f)
                {
                    CaptureProgress = 1f;
                    GameManager.Instance.ServerHandleLaptopCaptured(activeTeam);
                }
            }
            else
            {
                // Drain enemy progress first
                CaptureProgress -= (Time.deltaTime / (CaptureDuration * 0.7f)) * speedBoost;
                if (CaptureProgress <= 0f)
                {
                    CaptureProgress = 0f;
                    CapturingTeam = activeTeam;
                }
            }
        }

        private void UpdateVisualStatus()
        {
            if (_ringRenderer != null)
            {
                _ringRenderer.sharedMaterial = CapturingTeam == 1 ? _ringBlueMat : (CapturingTeam == 2 ? _ringRedMat : _ringNeutralMat);
            }

            if (_label != null)
            {
                int pct = Mathf.RoundToInt(CaptureProgress * 100f);
                if (IsContested)
                {
                    _label.text = $"LAPTOP #{ActiveSpotIndex + 1} [CONTESTED]";
                    _label.color = Color.yellow;
                }
                else if (CapturingTeam == 1)
                {
                    _label.text = $"BLUE HACKING: {pct}%";
                    _label.color = new Color(0.35f, 0.75f, 1.0f);
                }
                else if (CapturingTeam == 2)
                {
                    _label.text = $"RED HACKING: {pct}%";
                    _label.color = new Color(1.0f, 0.38f, 0.35f);
                }
                else
                {
                    _label.text = $"LAPTOP #{ActiveSpotIndex + 1} — HACK TO WIN";
                    _label.color = new Color(0.25f, 1.0f, 0.45f);
                }

                if (Camera.main != null)
                {
                    Vector3 toCam = _label.transform.position - Camera.main.transform.position;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude > 0.001f)
                        _label.transform.rotation = Quaternion.LookRotation(toCam);
                }
            }
        }

        private void AnimateMatrixScreen()
        {
            if (_matrixTex == null || Time.time < _matrixTick) return;
            _matrixTick = Time.time + 0.075f;

            // Fade existing pixels toward dark green-black
            for (int i = 0; i < _matrixPixels.Length; i++)
            {
                Color32 c = _matrixPixels[i];
                _matrixPixels[i] = new Color32(0, (byte)(c.g * 0.72f), (byte)(c.b * 0.65f), 255);
            }

            // Advance falling green Matrix glyphs (every 2 px column)
            for (int col = 0; col < _dropY.Length; col++)
            {
                _dropY[col] = (_dropY[col] - 1 + TexSize) % TexSize;
                int pxX = col * 2;
                int headY = _dropY[col];

                // Bright white-green head pixel + glyph trail
                _matrixPixels[headY * TexSize + pxX] = new Color32(190, 255, 200, 255);
                for (int t = 1; t <= 4; t++)
                {
                    int ty = (headY + t) % TexSize;
                    byte gVal = (byte)(240 - t * 42);
                    if ((t + col + headY) % 2 == 0)
                        _matrixPixels[ty * TexSize + pxX] = new Color32(0, gVal, 45, 255);
                }

                if (Random.value < 0.04f)
                    _dropY[col] = TexSize - 1;
            }

            _matrixTex.SetPixels32(_matrixPixels);
            _matrixTex.Apply(false);
        }
    }
}
