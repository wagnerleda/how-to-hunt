using System.Collections.Generic;
using HowToHunt.Core;
using HowToHunt.Hunting;
using UnityEngine;

namespace HowToHunt.Avalanche
{
    /// <summary>
    /// Draws the snowballs and avalanche blocks: pooled low-poly orbs that follow the simulation smoothly and roll with
    /// their speed, a rumble when an avalanche lets go, and a burst of snow puffs when one breaks up. No allocation per
    /// frame (everything pooled).
    /// </summary>
    public sealed class SnowballRenderer : MonoBehaviour
    {
        private sealed class Shown
        {
            public Snowball Ball;
            public Transform Tf;
            public Vector3 Pos;
            public Quaternion Rot = Quaternion.identity;
        }

        private struct Puff
        {
            public Transform Tf;
            public Vector3 Velocity;
            public float Life, MaxLife, Size;
        }

        private const int PuffCount = 96, PuffsPerBreak = 8;
        private const float Follow = 22f;           // how fast the drawn ball catches up with the simulated one
        private const float RumbleRange = 90f;

        private readonly List<Shown> _shown = new List<Shown>(64);
        private readonly Stack<Transform> _free = new Stack<Transform>(64);
        private readonly Puff[] _puffs = new Puff[PuffCount];
        private int _nextPuff;
        private Material _snow;
        private Mesh _orb;

        private void Awake()
        {
            _snow = Resources.Load<Material>("FX/M_Cloud");
            _orb = ExplosionFx.OrbMesh;
            Snowballs.Spawned += OnSpawned;
            Snowballs.Ended += OnEnded;
            for (int i = 0; i < PuffCount; i++)
            {
                Transform t = MakeOrb("Snow Puff");
                t.gameObject.SetActive(false);
                _puffs[i].Tf = t;
            }
        }

        private void OnDestroy()
        {
            Snowballs.Spawned -= OnSpawned;
            Snowballs.Ended -= OnEnded;
        }

        private Transform MakeOrb(string name)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.GetComponent<MeshFilter>().sharedMesh = _orb;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = _snow;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            return go.transform;
        }

        private void OnSpawned(Snowball b)
        {
            Transform t = _free.Count > 0 ? _free.Pop() : MakeOrb("Snowball");
            t.gameObject.SetActive(true);
            Vector3 p = b.Body.Position.ToUnity();
            t.position = p;
            t.localScale = Vector3.one * (2f * b.Body.Radius);
            _shown.Add(new Shown { Ball = b, Tf = t, Pos = p });
            // A warning: an avalanche rumbles, a snowball thumps as it breaks off.
            if (b.Avalanche) PlayNear("impactSoft_heavy", p, 1f, 0.35f);
            else PlayNear("impactSoft_medium", p, 0.7f, 0.5f);
        }

        private void OnEnded(Snowball b)
        {
            for (int i = 0; i < _shown.Count; i++)
            {
                if (_shown[i].Ball != b) continue;
                Shown s = _shown[i];
                Burst(s.Pos, b.Body.Radius);
                s.Tf.gameObject.SetActive(false);
                _free.Push(s.Tf);
                _shown.RemoveAt(i);
                PlayNear("impactSoft_medium", s.Pos, 0.6f, 0.7f);
                return;
            }
        }

        private static void PlayNear(string family, Vector3 at, float volume, float pitch)
        {
            Camera cam = Camera.main;
            if (cam != null && (cam.transform.position - at).sqrMagnitude > RumbleRange * RumbleRange) return;
            Sfx.PlayAt(family, at, volume, pitch);
        }

        private void Burst(Vector3 at, float radius)
        {
            for (int k = 0; k < PuffsPerBreak; k++)
            {
                ref Puff p = ref _puffs[_nextPuff];
                _nextPuff = (_nextPuff + 1) % PuffCount;
                Vector3 dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.3f;
                p.Velocity = dir * Random.Range(2f, 5f) * Mathf.Max(0.6f, radius);
                p.MaxLife = p.Life = Random.Range(0.5f, 0.9f);
                p.Size = radius * Random.Range(0.5f, 0.9f);
                p.Tf.position = at + dir * radius * 0.5f;
                p.Tf.localScale = Vector3.one * p.Size;
                p.Tf.gameObject.SetActive(true);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            float k = 1f - Mathf.Exp(-Follow * dt);
            for (int i = 0; i < _shown.Count; i++)
            {
                Shown s = _shown[i];
                Vector3 target = s.Ball.Body.Position.ToUnity();
                Vector3 before = s.Pos;
                s.Pos = Vector3.Lerp(s.Pos, target, k);
                Vector3 moved = s.Pos - before;
                moved.y = 0f;
                float r = Mathf.Max(0.1f, s.Ball.Body.Radius);
                if (moved.sqrMagnitude > 1e-6f)
                {
                    Vector3 axis = Vector3.Cross(Vector3.up, moved.normalized);
                    s.Rot = Quaternion.AngleAxis(moved.magnitude / r * Mathf.Rad2Deg, axis) * s.Rot;
                }
                s.Tf.SetPositionAndRotation(s.Pos, s.Rot);
                s.Tf.localScale = Vector3.one * (2f * r);
            }
            for (int i = 0; i < PuffCount; i++)
            {
                ref Puff p = ref _puffs[i];
                if (p.Life <= 0f) continue;
                p.Life -= dt;
                if (p.Life <= 0f) { p.Tf.gameObject.SetActive(false); continue; }
                p.Velocity.y -= 6f * dt;
                p.Velocity *= 1f - 2f * dt;
                p.Tf.position += p.Velocity * dt;
                p.Tf.localScale = Vector3.one * (p.Size * (0.4f + 0.6f * p.Life / p.MaxLife));
            }
        }
    }
}
