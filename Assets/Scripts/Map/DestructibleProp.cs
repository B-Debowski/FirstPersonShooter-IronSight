using System.Collections.Generic;
using IronSight.Core;
using IronSight.Networking;
using UnityEngine;
using UnityEngine.Rendering;

namespace IronSight.Map
{
    /// <summary>
    /// Destructible glass panes (Shop windows / Warehouse office windows) and glass bottles on shop shelves.
    /// Shatters cleanly when hit by bullets, Katana slashes, or RPG explosions, spawning sparkling glass shards
    /// and 3D shattering sound, and synchronizes destruction across multiplayer peers.
    /// </summary>
    public sealed class DestructibleProp : MonoBehaviour
    {
        public static readonly Dictionary<ushort, DestructibleProp> AllById = new Dictionary<ushort, DestructibleProp>();

        public ushort PropId { get; private set; }
        public bool IsWindow { get; private set; }
        public bool IsBroken { get; private set; }
        public Color ShardColor { get; private set; } = new Color(0.75f, 0.90f, 0.98f, 0.85f);

        private Renderer[] _renderers;
        private Collider[] _colliders;

        public void Initialize(ushort id, bool isWindow, Color shardColor)
        {
            PropId = id;
            IsWindow = isWindow;
            ShardColor = shardColor;
            IsBroken = false;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            AllById[id] = this;
        }

        private void OnDestroy()
        {
            if (AllById.TryGetValue(PropId, out DestructibleProp existing) && existing == this)
                AllById.Remove(PropId);
        }

        public static void ClearRegistry()
        {
            AllById.Clear();
        }

        public static void BreakInRadius(Vector3 center, float radius, bool broadcastIfHost)
        {
            var snapshot = new List<DestructibleProp>(AllById.Values);
            foreach (DestructibleProp prop in snapshot)
            {
                if (prop == null || prop.IsBroken) continue;
                if (Vector3.Distance(center, prop.transform.position) <= radius)
                {
                    prop.Shatter(broadcastIfHost);
                }
            }
        }

        public void Shatter(bool broadcastIfHost)
        {
            if (IsBroken) return;
            IsBroken = true;

            if (_renderers != null)
            {
                foreach (Renderer r in _renderers)
                {
                    if (r != null) r.enabled = false;
                }
            }
            if (_colliders != null)
            {
                foreach (Collider c in _colliders)
                {
                    if (c != null) c.enabled = false;
                }
            }

            if (Application.isPlaying)
            {
                ProceduralAudio.Instance?.PlayGlassBreak(transform.position);
                SpawnGlassShards(transform.position, IsWindow, ShardColor);
            }

            if (broadcastIfHost && Application.isPlaying &&
                UdpNetworkManager.Instance != null &&
                UdpNetworkManager.Instance.Role == NetworkRole.Host)
            {
                UdpNetworkManager.Instance.BroadcastPropDestroyed(PropId);
            }
        }

        private static void SpawnGlassShards(Vector3 center, bool isWindow, Color color)
        {
            int count = isWindow ? 14 : 9;
            float spread = isWindow ? 0.55f : 0.14f;
            Material shardMat = MaterialLibrary.GetSolid(
                "VFX_GlassShard_" + ColorUtility.ToHtmlStringRGB(color),
                new Color(color.r, color.g, color.b, 1f),
                0.75f,
                0.95f,
                color * 0.25f);

            for (int i = 0; i < count; i++)
            {
                GameObject shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                shard.name = "GlassShard";
                Collider c = shard.GetComponent<Collider>();
                if (c != null) Destroy(c);

                shard.transform.position = center + new Vector3(
                    Random.Range(-spread, spread),
                    Random.Range(-spread * 0.7f, spread * 0.7f),
                    Random.Range(-spread * 0.4f, spread * 0.4f));
                shard.transform.localScale = isWindow
                    ? new Vector3(Random.Range(0.06f, 0.14f), Random.Range(0.06f, 0.16f), 0.015f)
                    : new Vector3(Random.Range(0.03f, 0.07f), Random.Range(0.04f, 0.09f), 0.014f);
                shard.transform.rotation = Random.rotation;

                Renderer r = shard.GetComponent<Renderer>();
                r.sharedMaterial = shardMat;
                r.shadowCastingMode = ShadowCastingMode.Off;

                GlassShardBehaviour b = shard.AddComponent<GlassShardBehaviour>();
                b.Velocity = Random.insideUnitSphere * (isWindow ? 4.2f : 3.2f) + Vector3.up * Random.Range(1.2f, 3.6f);
                b.AngularVel = Random.insideUnitSphere * 420f;
            }
        }

        private sealed class GlassShardBehaviour : MonoBehaviour
        {
            public Vector3 Velocity;
            public Vector3 AngularVel;
            private float _life = 1.15f;

            private void Update()
            {
                float dt = Time.deltaTime;
                _life -= dt;
                if (_life <= 0f)
                {
                    Destroy(gameObject);
                    return;
                }

                Velocity.y -= 16f * dt;
                transform.position += Velocity * dt;
                transform.Rotate(AngularVel * dt);
                if (_life < 0.28f)
                {
                    transform.localScale *= Mathf.Max(0f, 1f - 3.5f * dt);
                }
            }
        }
    }
}
