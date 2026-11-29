using HowToHunt.Core;
using HowToHunt.Economy;
using HowToHunt.Sim.Collision;
using UnityEngine;

namespace HowToHunt.Editor
{
    /// <summary>
    /// The way down to the Mountains (owner, 2026-11-29: a surf route from the desert): a trail out of the Red Desert's
    /// south rim (closed by a rockfall until Dusty's "The Frozen Peak" is done) ends on a ledge over a grey canyon; four
    /// surf ramps descend ~105 m into the storm, to Storm Camp's landing at the foot of the peak. Between the forest
    /// route and the desert one in difficulty: wider ramps than the desert's (14 m down to 12), shorter gaps, each ramp a
    /// little to the side of the last. A fall puts you back on the ledge.
    /// </summary>
    public static partial class GrayboxSceneBuilder
    {
        public const float MountainRouteX = 440f;                // the route runs south (-z) along this line
        private const float MountainLedgeZ = -374f;              // the ledge's south edge, just past the desert's south band
        private const float MountainTrailHalfWidth = 6f;
        private const float MtnRampHeight = 12f, MtnRampPitch = 10f, MtnRampStep = 17f;
        public static readonly float[] MtnRampX = { 0f, -6f, 3f, -5f };
        public static readonly float[] MtnRampLength = { 56f, 54f, 56f, 58f };
        public static readonly float[] MtnRampWidth = { 14f, 13f, 13f, 12f };
        public static readonly float[] MtnRampGap = { 11f, 12f, 12f };
        private const float MountainLandingDrop = 16f;          // the landing ground below the last ramp's end

        /// <summary>Ramp i's ridge line: from its raised start (north) to its low end (south), in world space.</summary>
        public static void MtnRamp(int i, out Vector3 start, out Vector3 end)
        {
            float sin = Mathf.Sin(MtnRampPitch * Mathf.Deg2Rad), cos = Mathf.Cos(MtnRampPitch * Mathf.Deg2Rad);
            float z = MountainLedgeZ + 1f, ridge = DesertY - 1f;
            for (int k = 0; k < i; k++)
            {
                z -= MtnRampLength[k] * cos + MtnRampGap[k];
                ridge -= MtnRampLength[k] * sin + MtnRampStep;
            }
            start = new Vector3(MountainRouteX + MtnRampX[i], ridge, z);
            end = start + new Vector3(0f, -MtnRampLength[i] * sin, -MtnRampLength[i] * cos);
        }

        private static Vector3 MtnRouteEnd
        {
            get
            {
                MtnRamp(MtnRampLength.Length - 1, out _, out Vector3 end);
                return end;
            }
        }

        /// <summary>The Mountains' floor height: below the last ramp's end, where the route lands.</summary>
        public static float MountainY => MtnRouteEnd.y - MountainLandingDrop;

        public static Vector3 MountainRouteStart => new Vector3(MountainRouteX, DesertY + 0.1f, MountainLedgeZ + 3f);

        private static void BuildMountainRoute(Transform level, Transform zones, Transform signs)
        {
            Transform root = Group(level, "Surf Route to the Mountains");
            var rng = new System.Random(5501);

            Box(root, "Cold Ledge", new Vector3(MountainRouteX, DesertY - 10f + LedgeLift, MountainLedgeZ + 4f), new Vector3(2f * MountainTrailHalfWidth + 2f, 20f, 8f), "Rock");
            ZoneAt(zones, "Mountain Route Start", new Vector3(MountainRouteX, DesertY + 1f, MountainLedgeZ + 4f), new Vector3(10f, 2f, 6f), ZoneKind.Checkpoint, 180f);
            Sign(signs, "TO THE MOUNTAINS\n<size=55%>four ramps down into the storm - Storm Camp waits at the bottom</size>",
                new Vector3(MountainRouteX, DesertY + 3.6f, MountainLedgeZ + 7.5f), 180f, 1.3f);

            float cos = Mathf.Cos(MtnRampPitch * Mathf.Deg2Rad);
            for (int i = 0; i < MtnRampLength.Length; i++)
            {
                MtnRamp(i, out Vector3 start, out Vector3 end);
                Vector3 mid = (start + end) * 0.5f;
                MeshBrush(root, $"Storm Ramp {i + 1}", GeneratedAssets.SurfPrismMesh, new Vector3(mid.x, mid.y - MtnRampHeight * cos, mid.z),
                    new Vector3(MtnRampWidth[i], MtnRampHeight, MtnRampLength[i]), 0f, "SurfRamp", SurfaceFlags.Surf, -MtnRampPitch);
                float zTop = i == 0 ? MountainLedgeZ - 1f : start.z;
                MtnFallZone(zones, $"Mountain Fall {i + 1}", zTop, end.z, end.y - MtnRampHeight - 3f);
                if (i + 1 < MtnRampLength.Length)
                {
                    MtnRamp(i + 1, out Vector3 next, out _);
                    MtnFallZone(zones, $"Mountain Fall {i + 1}-{i + 2}", end.z, next.z, next.y - MtnRampHeight - 3f);
                }
            }

            // Far below: a grey, snow-dusted canyon floor and walls, so nobody looks into the void (no collision).
            float routeEnd = MtnRouteEnd.z;
            float floorY = MountainY - 40f;
            GameObject floor = Visual(root, "Gorge Floor", new Vector3(MountainRouteX, floorY, (MountainLedgeZ + routeEnd) * 0.5f), new Vector3(260f, 1f, MountainLedgeZ - routeEnd + 20f), "Snow");
            floor.layer = BackdropLayer;
            for (int s = -1; s <= 1; s += 2)
                for (int k = 0; k < 7; k++)
                {
                    float z0 = MountainLedgeZ - k * (MountainLedgeZ - routeEnd) / 7f, z1 = z0 - (MountainLedgeZ - routeEnd) / 7f;
                    float x = MountainRouteX + s * Range(rng, 46f, 58f);
                    float top = Mathf.Lerp(DesertY + 6f, MountainY + 30f, k / 6f) + Range(rng, -4f, 4f);
                    GameObject wall = Visual(root, $"Gorge Wall {(s < 0 ? "W" : "E")} {k}", new Vector3(x, (floorY + top) * 0.5f, (z0 + z1) * 0.5f),
                        new Vector3(Range(rng, 14f, 24f), top - floorY, z0 - z1 + 2f), k % 2 == 0 ? "Cliff" : "CliffDark", Range(rng, -6f, 6f));
                    wall.layer = BackdropLayer;
                }
            // Under the desert's south edge (low where the ledge is).
            float desertSouth = DMinZ - DBand - 3f;
            CliffFace(root, "Desert Cliff South W", DMinX - DBand - 20f, MountainRouteX - MountainTrailHalfWidth - 1f, MountainLedgeZ - 4f, MountainLedgeZ, floorY, DesertY + 18f, "Mesa");
            CliffFace(root, "Desert Cliff South E", MountainRouteX + MountainTrailHalfWidth + 1f, DMaxX + DBand + 20f, MountainLedgeZ - 4f, MountainLedgeZ, floorY, DesertY + 18f, "Mesa");
            CliffFace(root, "Desert Cliff Under Ledge", MountainRouteX - MountainTrailHalfWidth - 1f, MountainRouteX + MountainTrailHalfWidth + 1f, MountainLedgeZ - 4f, MountainLedgeZ, floorY, DesertY - 20f, "MesaDark");
            if (desertSouth < MountainLedgeZ - 4f) Debug.LogWarning("[HowToHunt] The mountain ledge sits inside the desert's south band");
        }

        /// <summary>A hazard box from z0 (north) to z1 (south), its top at topY, wide enough for any line.</summary>
        private static void MtnFallZone(Transform zones, string name, float z0, float z1, float topY) =>
            ZoneAt(zones, name, new Vector3(MountainRouteX, topY - 30f, (z0 + z1) * 0.5f), new Vector3(120f, 60f, Mathf.Abs(z0 - z1)), ZoneKind.Hazard);

        /// <summary>The trail across the desert's south band to the ledge is flat at the desert floor.</summary>
        private static float MountainTrailFlat(float x, float z)
        {
            if (z > DMinZ + 6f || z < MountainLedgeZ - 2f) return 0f;
            float dx = Mathf.Abs(x - MountainRouteX);
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dx - MountainTrailHalfWidth) / 6f));
        }

        private static Transform _mountainGate;

        /// <summary>What closes the trail to the mountains until "The Frozen Peak" is done (rocks across it and a sign).</summary>
        private static Transform MountainGate(Transform desert)
        {
            if (_mountainGate != null) return _mountainGate;
            _mountainGate = Group(desert, "Mountain Trail (closed)");
            _mountainGate.gameObject.AddComponent<WorldGate>().Configure(GeneratedContent.MountainRouteFlag, showWhenSet: false);
            Sign(_mountainGate, "THE WAY SOUTH\n<size=55%>rockfall - Dusty knows a way through, once you've earned it</size>",
                new Vector3(MountainRouteX, DesertY + 3.8f, DMinZ + 2f), 180f, 1.2f); // read from the desert side
            return _mountainGate;
        }
    }
}
