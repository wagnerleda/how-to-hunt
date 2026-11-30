using System.Collections.Generic;
using HowToHunt.Core;
using HowToHunt.Sim.Collision;
using UnityEngine;

namespace HowToHunt.Editor
{
    /// <summary>
    /// The way down to the Mountains, remade 2026-11-30 (owner: "completely improve the surf between the desert and the
    /// mountain, inspired by surf_boreas"). Like surf_boreas it is a linear course split by checkpoints (start, CP 1, CP 2,
    /// finish), and it asks for real surfing: a bend of three joined ramps to follow round without leaving them, a
    /// transfer (jump from one ramp onto the far face of the next), a 30 m drop onto a long ramp, a tight bend on narrow
    /// ramps, and a last ramp to the landing. A fall puts you back on the last checkpoint's ledge. The trail out of the
    /// desert's south rim is always open (2026-11-30: the mountain can always be reached; the cold is the danger).
    /// <see cref="MtnSegments"/> is the single description of the ramps: the builder, the pilot demo
    /// (MovementLabTools.MountainPilot) and the tests all read it.
    /// </summary>
    public static partial class GrayboxSceneBuilder
    {
        public const float MountainRouteX = 440f;                // the route leaves the desert along this line, heading south
        private const float MountainLedgeZ = -374f;              // the ledge's south edge, just past the desert's south band
        private const float MountainTrailHalfWidth = 6f;
        private const float MtnRampHeight = 12f, MtnRampPitch = 10f;
        private const float MountainLandingDrop = 16f;          // the landing ground below the last ramp's end
        private const float JoinOverlap = 1.5f, JoinDrop = 0.1f; // a bend's next ramp starts a little back and lower: no lip to catch

        /// <summary>One ramp of the route: its raised ridge start, heading (degrees, 180 = south), size, and what it is.</summary>
        public struct MtnSegment
        {
            public Vector3 Start;
            public float Yaw, Length, Width;
            public bool Joined;        // continues the ramp before it (a bend), no gap
            public bool Glass;         // an ice ramp
            public string Name;
            public Vector3 Dir => new Vector3(Mathf.Sin(Yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(Yaw * Mathf.Deg2Rad));
            /// <summary>Right of the heading, on the ground plane.</summary>
            public Vector3 Right => new Vector3(Mathf.Cos(Yaw * Mathf.Deg2Rad), 0f, -Mathf.Sin(Yaw * Mathf.Deg2Rad));
            public Vector3 End => Start + Dir * (Length * Mathf.Cos(MtnRampPitch * Mathf.Deg2Rad)) + Vector3.down * (Length * Mathf.Sin(MtnRampPitch * Mathf.Deg2Rad));
        }

        // The course, ramp by ramp: heading, length, width; then how it is reached from the ramp before: gap (along the
        // last heading), sideways offset (to its right), drop of the ridge; joined = a bend's next piece; glass = an ice
        // ramp (surf_boreas's glass ramps; it surfs the same, it only looks different).
        private static readonly (string name, float yaw, float length, float width, float gap, float offset, float step, bool joined, bool glass)[] MtnCourse =
        {
            ("Start",           180f, 60f, 13f,  0f,   0f,  0f, false, false),
            ("Into the Ravine", 180f, 50f, 11f, 14f,  -9f, 18f, false, false),
            ("Ravine Run",      180f, 56f, 10f, 13f,   8f, 17f, false, false),
            ("Glass Bend 1",    180f, 26f, 11f, 13f,  -7f, 17f, false, true),
            ("Glass Bend 2",    165f, 24f, 11f,  0f,   0f,  0f, true,  true),
            ("Glass Bend 3",    150f, 24f, 11f,  0f,   0f,  0f, true,  true),
            ("Glass Bend 4",    140f, 26f, 10f,  0f,   0f,  0f, true,  true),
            ("Bend Exit",       140f, 44f, 10f, 14f,   7f, 17f, false, false),
            ("Switchback",      165f, 40f,  9f, 15f, -10f, 19f, false, false),
            ("Narrow",          180f, 50f,  8f, 13f,   8f, 17f, false, false),
            ("The Long Fall",   180f, 70f, 14f, 22f,  -4f, 36f, false, false),
            ("Thin Ice",        190f, 40f,  8f, 14f,   7f, 17f, false, true),
            ("Icicle Bend 1",   205f, 24f,  8f,  0f,   0f,  0f, true,  true),
            ("Icicle Bend 2",   220f, 26f,  8f,  0f,   0f,  0f, true,  true),
            ("Out of the Bend", 220f, 42f,  9f, 14f,  -6f, 18f, false, false),
            ("Side Switch",     205f, 44f,  9f,  8f,  10f, 15f, false, false),
            ("Over the Gap",    190f, 46f,  9f, 20f,  -5f, 26f, false, false),
            ("Glass Sweep 1",   180f, 28f, 10f, 14f,   6f, 17f, false, true),
            ("Glass Sweep 2",   165f, 24f, 10f,  0f,   0f,  0f, true,  true),
            ("Glass Sweep 3",   155f, 26f, 10f,  0f,   0f,  0f, true,  true),
            ("The Last Drop",   170f, 62f, 13f, 20f,  -4f, 32f, false, false),
            ("Needle",          180f, 44f,  7f, 13f,   7f, 17f, false, false),
            ("Finish",          180f, 52f, 10f, 14f,  -6f, 17f, false, false),
        };

        private static MtnSegment[] _mtnSegments;

        /// <summary>The ramps in order, placed one after another from the ledge at the desert's south rim.</summary>
        public static MtnSegment[] MtnSegments
        {
            get
            {
                if (_mtnSegments != null) return _mtnSegments;
                var list = new MtnSegment[MtnCourse.Length];
                Vector3 start = new Vector3(MountainRouteX, DesertY - 1f, MountainLedgeZ + 1f);
                for (int i = 0; i < MtnCourse.Length; i++)
                {
                    var c = MtnCourse[i];
                    if (i > 0)
                    {
                        MtnSegment prev = list[i - 1];
                        start = c.joined
                            ? prev.End - prev.Dir * JoinOverlap + Vector3.down * BendDrop(prev, c.yaw, c.width)
                            : prev.End + prev.Dir * c.gap + prev.Right * c.offset + Vector3.down * c.step;
                    }
                    list[i] = new MtnSegment { Start = start, Yaw = c.yaw, Length = c.length, Width = c.width, Joined = c.joined, Glass = c.glass, Name = c.name };
                }
                _mtnSegments = list;
                return list;
            }
        }

        /// <summary>
        /// How much lower a bend's next ramp starts: rotated, the new ramp's surface would stand proud of the previous
        /// one somewhere across the join (a lip that throws you off at speed), on the inside or the outside of the turn.
        /// Measured: the most the new surface rises above the old one (extended past its end) over the join, on both faces.
        /// </summary>
        private static float BendDrop(MtnSegment prev, float yaw, float width)
        {
            var next = new MtnSegment { Start = prev.End - prev.Dir * JoinOverlap, Yaw = yaw, Width = width, Length = 30f };
            float worst = 0f, half = prev.Width * 0.5f - 0.01f;
            for (int a = -16; a <= 16; a++)
                for (int l = -20; l <= 20; l++)
                {
                    Vector3 at = prev.End + prev.Dir * (a * 0.25f) + prev.Right * (half * l / 20f);
                    float newY = RampSurfaceY(next, at, false), oldY = RampSurfaceY(prev, at, true);
                    if (float.IsNaN(newY) || float.IsNaN(oldY)) continue; // (a NaN here would spread to the whole map)
                    worst = Mathf.Max(worst, newY - oldY);
                }
            return JoinDrop + worst;
        }

        /// <summary>The top of a ramp's prism at this spot (NaN outside it; extended = past its far end too).</summary>
        private static float RampSurfaceY(MtnSegment s, Vector3 at, bool extended)
        {
            Vector3 d = at - s.Start;
            float along = Vector3.Dot(d, s.Dir), lat = Mathf.Abs(Vector3.Dot(d, s.Right)), half = s.Width * 0.5f;
            if (lat > half || along < 0f || (!extended && along > s.Length * Mathf.Cos(MtnRampPitch * Mathf.Deg2Rad))) return float.NaN;
            return s.Start.y - along * Mathf.Tan(MtnRampPitch * Mathf.Deg2Rad) - MtnRampHeight * Mathf.Cos(MtnRampPitch * Mathf.Deg2Rad) * lat / half;
        }

        private static Vector3 MtnRouteEnd => MtnSegments[MtnSegments.Length - 1].End;

        /// <summary>Where the route lands: the Mountains are laid out round this line (the course drifts east in its bends).</summary>
        public static float MountainLandX => MtnRouteEnd.x;

        /// <summary>The Mountains' floor height: below the last ramp's end, where the route lands.</summary>
        public static float MountainY => MtnRouteEnd.y - MountainLandingDrop;

        public static Vector3 MountainRouteStart => new Vector3(MountainRouteX, DesertY + 0.1f, MountainLedgeZ + 3f);

        private static void BuildMountainRoute(Transform level, Transform zones, Transform signs)
        {
            Transform root = Group(level, "Surf Route to the Mountains");
            var rng = new System.Random(5501);
            MtnSegment[] segs = MtnSegments;

            Box(root, "Cold Ledge", new Vector3(MountainRouteX, DesertY - 10f + LedgeLift, MountainLedgeZ + 4f), new Vector3(2f * MountainTrailHalfWidth + 2f, 20f, 8f), "Rock");
            ZoneAt(zones, "Mountain Route Start", new Vector3(MountainRouteX, DesertY + 1f, MountainLedgeZ + 4f), new Vector3(10f, 2f, 6f), ZoneKind.Checkpoint, 180f);
            Sign(signs, "TO THE MOUNTAINS\n<size=55%>start - a bend, a transfer, the drop, a tight bend: two checkpoints on the way</size>",
                new Vector3(MountainRouteX, DesertY + 3.6f, MountainLedgeZ + 7.5f), 180f, 1.3f);
            Sign(signs, "COLD AHEAD\n<size=55%>without a down jacket you freeze up there - Storm Camp sells them</size>",
                new Vector3(MountainRouteX, DesertY + 6.4f, MountainLedgeZ + 7.6f), 180f, 1f);

            float cos = Mathf.Cos(MtnRampPitch * Mathf.Deg2Rad);
            float floorY = MountainY - 40f;
            for (int i = 0; i < segs.Length; i++)
            {
                MtnSegment s = segs[i];
                Vector3 mid = (s.Start + s.End) * 0.5f;
                // The prism's raised end is its local +z: turned to face back up the course. Pitched about its base, its
                // ridge would sit height x sin(pitch) further down the course than described: the base goes back that much.
                Vector3 basePos = new Vector3(mid.x, mid.y - MtnRampHeight * cos, mid.z) - s.Dir * (MtnRampHeight * Mathf.Sin(MtnRampPitch * Mathf.Deg2Rad));
                MeshBrush(root, $"Storm Ramp {i + 1} ({s.Name})", GeneratedAssets.SurfPrismMesh, basePos,
                    new Vector3(s.Width, MtnRampHeight, s.Length), s.Yaw + 180f, s.Glass ? "Ice" : "SurfRamp", SurfaceFlags.Surf, -MtnRampPitch);

                // A fall is only a fall once you are below anything you could still land on: under this ramp, below its
                // lowest base; over the gap after it, below the next ramp's base.
                float baseLow = s.End.y - MtnRampHeight - 3f;
                MtnFallZone(zones, $"Mountain Fall {i + 1}", s.Start, s.End, s.Width * 0.5f + 14f, baseLow);
                if (i + 1 < segs.Length && !segs[i + 1].Joined)
                    MtnFallZone(zones, $"Mountain Fall {i + 1}-{i + 2}", s.End, segs[i + 1].Start, s.Width * 0.5f + 14f, segs[i + 1].Start.y - MtnRampHeight - 3f);

                // The canyon: walls of grey rock on both sides of every ramp, stepping down with the course (no collision).
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 wallAt = mid + s.Right * (side * Range(rng, 46f, 58f));
                    float top = s.Start.y + Range(rng, 4f, 14f);
                    GameObject wall = Visual(root, $"Gorge Wall {(side < 0 ? "L" : "R")} {i + 1}", new Vector3(wallAt.x, (floorY + top) * 0.5f, wallAt.z),
                        new Vector3(Range(rng, 14f, 24f), top - floorY, s.Length + 14f), i % 2 == 0 ? "Cliff" : "CliffDark", s.Yaw + Range(rng, -6f, 6f));
                    wall.layer = BackdropLayer;
                }
            }
            // A net far below everything: a fall nobody saw coming still ends back at the start.
            Bounds all = new Bounds(segs[0].Start, Vector3.zero);
            foreach (MtnSegment s in segs) { all.Encapsulate(s.Start); all.Encapsulate(s.End); }
            ZoneAt(zones, "Mountain Fall (canyon floor)", new Vector3(all.center.x, floorY - 5f, all.center.z), new Vector3(all.size.x + 200f, 30f, all.size.z + 40f), ZoneKind.Hazard);
            GameObject floor = Visual(root, "Gorge Floor", new Vector3(all.center.x, floorY, all.center.z), new Vector3(all.size.x + 200f, 1f, all.size.z + 30f), "Snow");
            floor.layer = BackdropLayer;

            // Under the desert's south edge (low where the ledge is).
            CliffFace(root, "Desert Cliff South W", DMinX - DBand - 20f, MountainRouteX - MountainTrailHalfWidth - 1f, MountainLedgeZ - 4f, MountainLedgeZ, floorY, DesertY + 18f, "Mesa");
            CliffFace(root, "Desert Cliff South E", MountainRouteX + MountainTrailHalfWidth + 1f, DMaxX + DBand + 20f, MountainLedgeZ - 4f, MountainLedgeZ, floorY, DesertY + 18f, "Mesa");
            CliffFace(root, "Desert Cliff Under Ledge", MountainRouteX - MountainTrailHalfWidth - 1f, MountainRouteX + MountainTrailHalfWidth + 1f, MountainLedgeZ - 4f, MountainLedgeZ, floorY, DesertY - 20f, "MesaDark");
        }

        /// <summary>A hazard box under the stretch from a to b (axis-aligned round it), its top at topY.</summary>
        private static void MtnFallZone(Transform zones, string name, Vector3 a, Vector3 b, float halfWidth, float topY)
        {
            float minX = Mathf.Min(a.x, b.x) - halfWidth, maxX = Mathf.Max(a.x, b.x) + halfWidth;
            float minZ = Mathf.Min(a.z, b.z), maxZ = Mathf.Max(a.z, b.z);
            if (maxZ - minZ < 2f) { minZ -= 1f; maxZ += 1f; }
            ZoneAt(zones, name, new Vector3((minX + maxX) * 0.5f, topY - 30f, (minZ + maxZ) * 0.5f), new Vector3(maxX - minX, 60f, maxZ - minZ), ZoneKind.Hazard);
        }

        /// <summary>The trail across the desert's south band to the ledge is flat at the desert floor.</summary>
        private static float MountainTrailFlat(float x, float z)
        {
            if (z > DMinZ + 6f || z < MountainLedgeZ - 2f) return 0f;
            float dx = Mathf.Abs(x - MountainRouteX);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dx - MountainTrailHalfWidth) / 6f));
        }
    }
}
