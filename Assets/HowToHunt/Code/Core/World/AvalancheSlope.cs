using System.Collections.Generic;
using HowToHunt.Sim.Collision;
using UnityEngine;

namespace HowToHunt.Core
{
    /// <summary>
    /// A snowy peak where snowballs and avalanches come down (owner, 2026-12-01). Placed by the scene builder on the
    /// Mountains: the peak's centre, the height of its foot and summit, and how far out its slopes go. The host's
    /// avalanche feature asks it where the slope is and where to let snow go above a player. Not networked: every machine
    /// has the same slopes.
    /// </summary>
    public sealed class AvalancheSlope : MonoBehaviour
    {
        [SerializeField] private Vector3 _center;      // on the foot's level
        [SerializeField] private float _footRadius;
        [SerializeField] private float _summitY;
        [SerializeField] private float _summitRadius;
        [SerializeField] private SimTerrain _terrain;   // the peak's ground (without the course's ledges)

        private const float UphillStep = 1f;            // metres per step when climbing the fall line
        private const int UphillSteps = 400;
        private const float FlatGradient = 0.03f;       // flatter than this is the summit: stop climbing

        private static readonly List<AvalancheSlope> Registered = new List<AvalancheSlope>(2);

        public Vector3 Center => _center;
        public float FootY => _center.y;
        public float SummitY => _summitY;
        public float FootRadius => _footRadius;
        public float SummitRadius => _summitRadius;

        public void Configure(Vector3 center, float footRadius, float summitY, float summitRadius, SimTerrain terrain)
        {
            _terrain = terrain;
            _center = center;
            _footRadius = footRadius;
            _summitY = summitY;
            _summitRadius = summitRadius;
        }

        private void OnEnable() => Registered.Add(this);
        private void OnDisable() => Registered.Remove(this);

        /// <summary>The slope this point is on or over (inside the foot's circle, between foot and summit + margin).</summary>
        public static AvalancheSlope At(Vector3 point)
        {
            for (int i = 0; i < Registered.Count; i++)
            {
                AvalancheSlope s = Registered[i];
                Vector2 d = new Vector2(point.x - s._center.x, point.z - s._center.z);
                if (d.sqrMagnitude <= s._footRadius * s._footRadius && point.y > s.FootY - 10f && point.y < s._summitY + 40f) return s;
            }
            return null;
        }

        /// <summary>Height of whatever is solid under this spot (terrain, ledges), traced in the collision world.</summary>
        public float GroundY(float x, float z, ICollisionWorld world)
        {
            var top = new System.Numerics.Vector3(x, _summitY + 60f, z);
            var bottom = new System.Numerics.Vector3(x, FootY - 20f, z);
            TraceResult tr = world.TraceBox(top, bottom, new System.Numerics.Vector3(0.05f, 0.05f, 0.05f));
            return tr.Hit ? tr.EndPosition.Y : FootY;
        }

        /// <summary>
        /// The point on the slope at this height, on the line from the peak's centre through (x, z): where snow let go
        /// here rolls down onto that spot. Searched along the radius (the slope rises toward the centre).
        /// </summary>
        public Vector3 PointAbove(float x, float z, float height, ICollisionWorld world)
        {
            Vector2 dir = new Vector2(x - _center.x, z - _center.z);
            if (dir.sqrMagnitude < 1e-4f) dir = Vector2.up;
            dir.Normalize();
            float lo = _summitRadius * 0.5f, hi = _footRadius;
            for (int k = 0; k < 24; k++)
            {
                float mid = (lo + hi) * 0.5f;
                float y = GroundY(_center.x + dir.x * mid, _center.z + dir.y * mid, world);
                if (y > height) lo = mid; else hi = mid;
            }
            float r = (lo + hi) * 0.5f;
            float px = _center.x + dir.x * r, pz = _center.z + dir.y * r;
            return new Vector3(px, GroundY(px, pz, world), pz);
        }

        /// <summary>
        /// Up the fall line from (x, z) to this height (or the summit's flat): snow let go there rolls back down that same
        /// line onto (x, z). Climbs the terrain's own slope, which isn't quite straight out from the centre (a ball let
        /// go on the radius passed 4-6 m wide of you). Falls back to <see cref="PointAbove"/> without a terrain.
        /// </summary>
        public Vector3 PointUphill(float x, float z, float height, ICollisionWorld world)
        {
            if (_terrain == null) return PointAbove(x, z, height, world);
            float h = _terrain.HeightAt(x, z);
            if (float.IsNaN(h)) return PointAbove(x, z, height, world);
            for (int i = 0; i < UphillSteps && h < height; i++)
            {
                float gx = (_terrain.HeightAt(x + 1f, z) - _terrain.HeightAt(x - 1f, z)) * 0.5f;
                float gz = (_terrain.HeightAt(x, z + 1f) - _terrain.HeightAt(x, z - 1f)) * 0.5f;
                float g = Mathf.Sqrt(gx * gx + gz * gz);
                if (float.IsNaN(g) || g < FlatGradient) break;
                x += gx / g * UphillStep;
                z += gz / g * UphillStep;
                float next = _terrain.HeightAt(x, z);
                if (float.IsNaN(next)) break;
                h = next;
            }
            return new Vector3(x, GroundY(x, z, world), z);
        }

        /// <summary>Downhill on the ground plane here: straight out from the peak's centre.</summary>
        public Vector3 Downhill(Vector3 point)
        {
            Vector3 d = new Vector3(point.x - _center.x, 0f, point.z - _center.z);
            return d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward;
        }
    }
}
