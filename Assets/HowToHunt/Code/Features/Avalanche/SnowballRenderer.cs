using System.Collections.Generic;
using HowToHunt.Core;
using HowToHunt.Hunting;
using HowToHunt.Player;
using UnityEngine;

namespace HowToHunt.Avalanche
{
    /// <summary>
    /// Draws the snowballs and avalanche blocks: pooled low-poly orbs that follow the simulation smoothly and roll with
    /// their speed, and a burst of snow puffs when one breaks up. An avalanche is announced (2026-12-01): a deep rumble
    /// from where it lets go, heard far down the mountain, and a small shake of the view the closer you are. No
    /// allocation per frame (everything pooled).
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
        // The avalanche's rumble: loud near, still heard across the mountain (3D, from where the snow lets go).
        private const int RumbleVoices = 3;
        private const float RumbleNear = 30f, RumbleFar = 420f;
        // The shake: full within ShakeNear of the avalanche, gone beyond ShakeFar; small even at full (a warning).
        private const float ShakeNear = 40f, ShakeFar = 220f, ShakeStrength = 0.7f;

        private readonly List<Shown> _shown = new List<Shown>(64);
        private readonly Stack<Transform> _free = new Stack<Transform>(64);
        private readonly Puff[] _puffs = new Puff[PuffCount];
        private int _nextPuff;
        private Material _snow;
        private Mesh _orb;
        private readonly AudioSource[] _rumble = new AudioSource[RumbleVoices];
        private int _nextRumble;

        private void Awake()
        {
            _snow = Resources.Load<Material>("FX/M_Cloud");
            _orb = ExplosionFx.OrbMesh;
            Snowballs.Spawned += OnSpawned;
            Snowballs.Ended += OnEnded;
            Snowballs.AvalancheWarned += OnAvalancheWarned;
            AudioClip rumble = ProceduralSounds.Rumble();
            for (int i = 0; i < RumbleVoices; i++)
            {
                var go = new GameObject("Avalanche Rumble");
                go.transform.SetParent(transform, false);
                AudioSource a = go.AddComponent<AudioSource>();
                a.clip = rumble;
                a.playOnAwake = false;
                a.spatialBlend = 1f;
                a.rolloffMode = AudioRolloffMode.Logarithmic;
                a.minDistance = RumbleNear;
                a.maxDistance = RumbleFar;
                a.dopplerLevel = 0f;
                _rumble[i] = a;
            }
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
            Snowballs.AvalancheWarned -= OnAvalancheWarned;
        }

        /// <summary>An avalanche is about to let go up there: hear it rumble from that spot, feel it if you are near.</summary>
        private void OnAvalancheWarned(Vector3 at, float seconds)
        {
            AudioSource a = _rumble[_nextRumble];
            _nextRumble = (_nextRumble + 1) % RumbleVoices;
            a.transform.position = at;
            a.volume = 1f; // (the master volume is the listener's)
            a.Play();
            Camera cam = Camera.main;
            if (cam == null) return;
            float d = Vector3.Distance(cam.transform.position, at);
            float k = 1f - Mathf.Clamp01((d - ShakeNear) / (ShakeFar - ShakeNear));
            if (k > 0f) PlayerCamera.Shake(ShakeStrength * k, seconds);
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
            // A snowball thumps as it breaks off (an avalanche has rumbled already).
            if (!b.Avalanche) PlayNear("impactSoft_medium", p, 0.7f, 0.5f);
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
