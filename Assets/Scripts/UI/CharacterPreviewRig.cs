using IronSight.Core;
using IronSight.Player;
using IronSight.Weapons;
using UnityEngine;

namespace IronSight.UI
{
    /// <summary>
    /// Isolated studio stage at y = -500 rendering a live rotating 3D preview of the local operator
    /// (Character Skin / Cow Costume, Hat, Glasses, and Weapon Skin) into a RenderTexture for the Menu & Shop.
    /// </summary>
    public sealed class CharacterPreviewRig : MonoBehaviour
    {
        public RenderTexture Texture { get; private set; }

        private Camera _cam;
        private PlayerAvatar _avatar;
        private WeaponId _previewWeapon = WeaponId.AssaultRifle;
        private float _renderTimer;

        public void Initialize()
        {
            transform.position = new Vector3(0f, -500f, 0f);

            Texture = new RenderTexture(448, 560, 16, RenderTextureFormat.ARGB32);
            Texture.Create();

            var camGo = new GameObject("PreviewCamera");
            camGo.transform.SetParent(transform, false);
            camGo.transform.localPosition = new Vector3(0.32f, 1.12f, 2.75f);
            camGo.transform.LookAt(transform.position + new Vector3(0.02f, 1.05f, 0f));

            _cam = camGo.AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = new Color(0.055f, 0.075f, 0.115f, 1f);
            _cam.fieldOfView = 36f;
            _cam.nearClipPlane = 0.2f;
            _cam.farClipPlane = 18f;
            _cam.targetTexture = Texture;
            _cam.enabled = false; // Manual 24 Hz render to cut GPU load by 75%+

            // Studio pedestal
            GameObject ped = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ped.name = "PreviewPedestal";
            ped.transform.SetParent(transform, false);
            ped.transform.localPosition = new Vector3(0f, -0.06f, 0f);
            ped.transform.localScale = new Vector3(1.18f, 0.06f, 1.18f);
            ped.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetSolid("Prev_Ped", new Color(0.14f, 0.18f, 0.24f), 0.55f, 0.7f);
            Destroy(ped.GetComponent<Collider>());

            GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "PreviewGlowRing";
            ring.transform.SetParent(transform, false);
            ring.transform.localPosition = new Vector3(0f, -0.04f, 0f);
            ring.transform.localScale = new Vector3(1.24f, 0.025f, 1.24f);
            ring.GetComponent<Renderer>().sharedMaterial = MaterialLibrary.GetSolid("Prev_Ring", new Color(0.18f, 0.82f, 0.95f), 0.3f, 0.8f, new Color(0.12f, 0.65f, 0.82f) * 1.1f);
            Destroy(ring.GetComponent<Collider>());

            // Studio Key & Rim lights (only point lights near y=-500)
            CreateLight("KeyLight", new Vector3(2.2f, 2.6f, 2.4f), new Color(1.0f, 0.95f, 0.88f), 14f, 2.6f);
            CreateLight("RimLight", new Vector3(-2.4f, 1.8f, -1.6f), new Color(0.25f, 0.82f, 1.0f), 12f, 2.2f);

            var avGo = new GameObject("PreviewSoldier");
            avGo.transform.SetParent(transform, false);
            avGo.transform.localPosition = Vector3.zero;
            avGo.transform.localRotation = Quaternion.Euler(0f, 160f, 0f);

            _avatar = avGo.AddComponent<PlayerAvatar>();
            EconomyManager.EnsureLoaded();
            _avatar.Initialize(
                0,
                "Preview",
                false,
                false,
                new Color(0.24f, 0.56f, 0.90f),
                0,
                EconomyManager.GetEquippedCharSkinIndex(),
                EconomyManager.GetEquippedHatIndex(),
                EconomyManager.GetEquippedGlassesIndex(),
                isPreview: true);
            RefreshPreview();
        }

        private void CreateLight(string name, Vector3 localPos, Color col, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.range = range;
            l.intensity = intensity;
        }

        public void SetActive(bool active)
        {
            if (gameObject.activeSelf != active)
                gameObject.SetActive(active);
            if (active) RefreshPreview();
        }

        public void CyclePreviewWeapon()
        {
            int next = ((int)_previewWeapon + 1) % 12;
            _previewWeapon = (WeaponId)next;
            RefreshPreview();
        }

        public void RefreshPreview()
        {
            if (_avatar == null) return;
            EconomyManager.EnsureLoaded();
            _avatar.SetCosmetics(
                EconomyManager.GetEquippedCharSkinIndex(),
                EconomyManager.GetEquippedHatIndex(),
                EconomyManager.GetEquippedGlassesIndex(),
                forceRebuild: true);
            _avatar.SetEquippedWeapon(_previewWeapon, true, true);
            if (_cam != null && gameObject.activeInHierarchy) _cam.Render();
        }

        private void Update()
        {
            if (_cam == null || !gameObject.activeInHierarchy) return;
            _renderTimer += Time.unscaledDeltaTime;
            if (_renderTimer >= 1f / 24f)
            {
                _renderTimer = 0f;
                _cam.Render();
            }
        }

        private void OnDestroy()
        {
            if (Texture != null)
            {
                Texture.Release();
                Destroy(Texture);
            }
        }
    }
}
