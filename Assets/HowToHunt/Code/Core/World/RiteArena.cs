using System.Collections.Generic;
using UnityEngine;

namespace HowToHunt.Core
{
    /// <summary>
    /// The Yeti's arena on the Mountains' summit (owner, 2026-12-01: its fight after a famous boss fight, a pyramid in a
    /// ring of pillars): the stepped pyramid in the middle (wake the Yeti there, take jaw traps there; the Yeti perches
    /// on top), the pillars that shelter you from its blizzard roar, the sacred braziers lit between phases, and the
    /// runes that glow brighter as the fight goes on. Placed by the scene builder; the Summit feature runs the fight.
    /// </summary>
    public sealed class RiteArena : MonoBehaviour
    {
        [SerializeField] private Vector3 _center;
        [SerializeField] private float _floorY;
        [SerializeField] private float _topY;
        [SerializeField] private float _radius;
        [SerializeField] private float _pyramidHalf;
        [SerializeField] private Vector3[] _pillars = new Vector3[0];
        [Tooltip("The sacred fires (inactive until lit): each holds its flames, its light and a cooking fire for warmth.")]
        [SerializeField] private GameObject[] _fires = new GameObject[0];
        [Tooltip("Glowing rune strips (unlit material, tinted at runtime).")]
        [SerializeField] private Renderer[] _runes = new Renderer[0];

        private static readonly List<RiteArena> Registered = new List<RiteArena>(1);

        /// <summary>The arena in the loaded level (null: none).</summary>
        public static RiteArena Current => Registered.Count > 0 ? Registered[0] : null;

        /// <summary>The pyramid's centre on the summit's floor.</summary>
        public Vector3 Center => new Vector3(_center.x, _floorY, _center.z);
        public float FloorY => _floorY;
        /// <summary>Where the Yeti stands on top of the pyramid.</summary>
        public Vector3 Top => new Vector3(_center.x, _topY, _center.z);
        public float Radius => _radius;
        public float PyramidHalf => _pyramidHalf;
        public IReadOnlyList<Vector3> Pillars => _pillars;
        public IReadOnlyList<GameObject> Fires => _fires;
        public IReadOnlyList<Renderer> Runes => _runes;

        /// <summary>Where the Yeti waits before it is woken: on the ice beside the pyramid.</summary>
        public Vector3 DormantSpot => Center + new Vector3(0f, 0f, -(_pyramidHalf + 2.6f));

        public void Configure(Vector3 center, float floorY, float topY, float radius, float pyramidHalf, Vector3[] pillars, GameObject[] fires, Renderer[] runes)
        {
            _center = center;
            _floorY = floorY;
            _topY = topY;
            _radius = radius;
            _pyramidHalf = pyramidHalf;
            _pillars = pillars;
            _fires = fires;
            _runes = runes;
        }

        private void OnEnable() => Registered.Add(this);
        private void OnDisable() => Registered.Remove(this);

        /// <summary>Feet on the summit (inside its ring, not far below its floor).</summary>
        public bool OnSummit(Vector3 feet, float margin = 2f)
        {
            float dx = feet.x - _center.x, dz = feet.z - _center.z;
            float r = _radius + margin;
            return dx * dx + dz * dz <= r * r && feet.y >= _floorY - 3f;
        }

        /// <summary>Close enough to the pyramid to use it (its foot, give or take <paramref name="reach"/>).</summary>
        public bool NearPyramid(Vector3 feet, float reach)
        {
            float h = _pyramidHalf + reach;
            return Mathf.Abs(feet.x - _center.x) <= h && Mathf.Abs(feet.z - _center.z) <= h && feet.y >= _floorY - 2f && feet.y <= _topY + 3f;
        }

        /// <summary>Over the pyramid's footprint (plus a margin): no traps on its steps.</summary>
        public bool OverPyramid(Vector3 p, float margin)
        {
            float h = _pyramidHalf + margin;
            return Mathf.Abs(p.x - _center.x) <= h && Mathf.Abs(p.z - _center.z) <= h;
        }

        /// <summary>A spot on the ice just off the pyramid, toward <paramref name="toward"/> (where the Yeti leaps down).</summary>
        public Vector3 BesidePyramid(Vector3 toward, float gap)
        {
            Vector3 d = toward - Center;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = Vector3.back;
            d.Normalize();
            // Out to the square's edge along that direction, then the gap.
            float edge = _pyramidHalf / Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.z));
            return Center + d * (edge + gap);
        }

        /// <summary>Light or put out the sacred fires (every machine, from the fight's state).</summary>
        public void LightFires(bool on)
        {
            for (int i = 0; i < _fires.Length; i++)
                if (_fires[i] != null && _fires[i].activeSelf != on) _fires[i].SetActive(on);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 0.8f, 1f, 0.6f);
            Gizmos.DrawWireCube(new Vector3(_center.x, (_floorY + _topY) * 0.5f, _center.z), new Vector3(_pyramidHalf * 2f, _topY - _floorY, _pyramidHalf * 2f));
            foreach (Vector3 p in _pillars) Gizmos.DrawWireSphere(p, 1.5f);
        }
    }
}
