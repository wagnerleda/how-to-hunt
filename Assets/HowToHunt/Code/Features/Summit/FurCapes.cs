using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using HowToHunt.Economy;
using HowToHunt.Hunting;
using HowToHunt.Player;
using UnityEngine;

namespace HowToHunt.Summit
{
    /// <summary>Host → everyone: the hunters who wear the Yeti's fur (client ids).</summary>
    public struct FurWearersBroadcast : IBroadcast
    {
        public int[] Ids;
    }

    /// <summary>
    /// The Yeti's fur, won by beating it (owner, 2026-12-01: "visible and warm"): a white fur cape over the shoulders of
    /// every hunter who owns it, seen by everyone. The host knows who owns it (their ledger) and tells everyone when that
    /// changes (checked every two seconds; nothing sent while it stays the same); each machine dresses the stick figures.
    /// </summary>
    public sealed class FurCapes : MonoBehaviour
    {
        private const float CheckEvery = 2f;
        private static readonly Color FurWhite = new Color(0.93f, 0.94f, 0.96f), FurShade = new Color(0.8f, 0.83f, 0.88f);
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        private static NetworkManager _manager;
        private static readonly List<int> Wearers = new List<int>(8);
        private static readonly List<int> Scratch = new List<int>(8);
        private static bool _dirty;

        private readonly Dictionary<PlayerMotor, GameObject> _capes = new Dictionary<PlayerMotor, GameObject>(8);
        private readonly List<PlayerMotor> _gone = new List<PlayerMotor>(4);
        private float _nextCheck;
        private Material _fur;
        private Mesh _cube;
        private MaterialPropertyBlock _block;

        private static bool IsHost => _manager != null && _manager.IsServerStarted;

        /// <summary>How many fur capes this machine is showing (yeti_status).</summary>
        public static int Worn { get; private set; }

        public static void Attach(NetworkManager m)
        {
            _manager = m;
            Wearers.Clear();
            _dirty = true;
            m.ClientManager.RegisterBroadcast<FurWearersBroadcast>(OnWearers);
            m.SceneManager.OnClientLoadedStartScenes += OnClientLoaded;
        }

        public static void Detach()
        {
            if (_manager != null) _manager.SceneManager.OnClientLoadedStartScenes -= OnClientLoaded;
            _manager = null;
            Wearers.Clear();
            _dirty = true;
        }

        private static void OnWearers(FurWearersBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            Wearers.Clear();
            if (msg.Ids != null) Wearers.AddRange(msg.Ids);
            _dirty = true;
        }

        private static void OnClientLoaded(NetworkConnection conn, bool asServer)
        {
            if (!asServer || conn.IsLocalClient || !IsHost) return;
            _manager.ServerManager.Broadcast(conn, new FurWearersBroadcast { Ids = Wearers.ToArray() });
        }

        private void Awake()
        {
            _fur = Resources.Load<Material>("FX/M_Cloud");
            _block = new MaterialPropertyBlock();
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cube = cube.GetComponent<MeshFilter>().sharedMesh;
            Destroy(cube);
        }

        private void Update()
        {
            if (IsHost && Time.time >= _nextCheck)
            {
                _nextCheck = Time.time + CheckEvery;
                HostCheck();
            }
            if (!_dirty && !Membership()) return;
            _dirty = false;
            Dress();
        }

        /// <summary>Host: who owns the fur now? Tell everyone when that changed.</summary>
        private static void HostCheck()
        {
            Scratch.Clear();
            IReadOnlyList<PlayerMotor> all = PlayerMotor.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && EconomyNet.HostOwns(all[i].OwnerId, UpgradeEffect.YetiFur)) Scratch.Add(all[i].OwnerId);
            if (Same(Scratch, Wearers)) return;
            Wearers.Clear();
            Wearers.AddRange(Scratch);
            _dirty = true;
            var msg = new FurWearersBroadcast { Ids = Wearers.ToArray() };
            foreach (NetworkConnection c in _manager.ServerManager.Clients.Values)
                if (c.IsAuthenticated && !c.IsLocalClient) _manager.ServerManager.Broadcast(c, msg);
        }

        private static bool Same(List<int> a, List<int> b)
        {
            if (a.Count != b.Count) return false;
            for (int i = 0; i < a.Count; i++) if (!b.Contains(a[i])) return false;
            return true;
        }

        /// <summary>A hunter joined or left since the capes were last put on (cheap: compares counts and keys).</summary>
        private bool Membership()
        {
            IReadOnlyList<PlayerMotor> all = PlayerMotor.All;
            int wearing = 0;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerMotor m = all[i];
                if (m == null) continue;
                bool should = Wearers.Contains(m.OwnerId);
                bool has = _capes.TryGetValue(m, out GameObject cape) && cape != null;
                if (should != has) return true;
                if (has) wearing++;
            }
            return wearing != _capes.Count;
        }

        private void Dress()
        {
            _gone.Clear();
            foreach (KeyValuePair<PlayerMotor, GameObject> kv in _capes)
                if (kv.Key == null || kv.Value == null || !Wearers.Contains(kv.Key.OwnerId)) _gone.Add(kv.Key);
            for (int i = 0; i < _gone.Count; i++)
            {
                if (_capes.TryGetValue(_gone[i], out GameObject cape) && cape != null) Destroy(cape);
                _capes.Remove(_gone[i]);
            }
            IReadOnlyList<PlayerMotor> all = PlayerMotor.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerMotor m = all[i];
                if (m == null || !Wearers.Contains(m.OwnerId) || _capes.ContainsKey(m)) continue;
                Transform torso = m.transform.Find("Visual/Figure/Torso");
                if (torso == null) continue;
                _capes[m] = MakeCape(torso);
            }
            Worn = _capes.Count;
        }

        /// <summary>A shaggy white mantle on the shoulders and a cape down the back (blocks, art direction A).</summary>
        private GameObject MakeCape(Transform torso)
        {
            var root = new GameObject("Yeti Fur");
            root.layer = torso.gameObject.layer;
            root.transform.SetParent(torso, false);
            // The torso is a scaled capsule (0.4 x 0.6 x 0.24 m): undo its scale so the pieces below are in metres from
            // its centre (+Z forward, +Y up); it follows the torso as it crouches or lies down.
            Vector3 s = torso.localScale;
            root.transform.localScale = new Vector3(1f / Mathf.Max(0.01f, s.x), 1f / Mathf.Max(0.01f, s.y), 1f / Mathf.Max(0.01f, s.z));
            Piece(root.transform, new Vector3(0f, 0.26f, -0.02f), new Vector3(0.5f, 0.12f, 0.3f), 0f, FurWhite);   // mantle
            Piece(root.transform, new Vector3(0f, 0.18f, 0.13f), new Vector3(0.36f, 0.1f, 0.06f), 0f, FurShade);  // collar in front
            Piece(root.transform, new Vector3(0f, -0.12f, -0.16f), new Vector3(0.46f, 0.66f, 0.05f), 8f, FurWhite); // cape down the back
            Piece(root.transform, new Vector3(0f, -0.48f, -0.21f), new Vector3(0.5f, 0.12f, 0.06f), 12f, FurShade); // shaggy hem
            return root;
        }

        private void Piece(Transform parent, Vector3 at, Vector3 size, float tilt, Color color)
        {
            var go = new GameObject("Fur", typeof(MeshFilter), typeof(MeshRenderer));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = Quaternion.Euler(tilt, 0f, 0f);
            go.transform.localScale = size;
            go.GetComponent<MeshFilter>().sharedMesh = _cube;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _fur;
            _block.SetColor(BaseColor, color);
            r.SetPropertyBlock(_block);
        }
    }
}
