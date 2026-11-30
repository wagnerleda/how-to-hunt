using System.Collections.Generic;
using HowToHunt.Core;
using HowToHunt.Sim.Collision;
using UnityEditor;
using UnityEngine;

namespace HowToHunt.Editor
{
    /// <summary>
    /// The way up the peak (owner, 2026-11-30: "a complicated course with technical jumps to the summit, rather than
    /// simple ropes"): rock ledges spiralling up the faces from the foot of the steep part to the summit's lip. Every
    /// stage starts with a slab you walk up, then one technical section, in turn: gaps, narrow pillars, crouch-jump
    /// ledges, an ice slab before a jump, a narrow beam, a bunny-hop chain; a rest ledge ends it, and every third rest
    /// ledge is a checkpoint (a fall puts you back there). The ledges stand out from the face so the rock never gets in
    /// the way of a jump. <see cref="SummitSteps"/> is the single description: the builder, the pilot demo
    /// (MovementLabTools.SummitPilot) and the tests read it. Jump sizes stay inside what a run and a jump can do (6.35 m/s,
    /// 1.45 m up; 1.9 m crouched): the pilot proves every one.
    /// </summary>
    public static partial class GrayboxSceneBuilder
    {
        public enum StepHow : byte { Start, Walk, Jump, CrouchJump, Hop }

        /// <summary>One piece of the summit course: top centre, size (width across, thickness, length along), heading.</summary>
        public struct CourseStep
        {
            public Vector3 Top;
            public Vector3 Size;
            public float Yaw;
            public StepHow How;     // how you get onto it from the step before
            public float Rise;      // a slab you walk up: how much higher its far end is than Top (Top is its low end)
            public bool Ice, Checkpoint;
            public int Stage;
            public string Name;
            public Vector3 Fwd => new Vector3(Mathf.Sin(Yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(Yaw * Mathf.Deg2Rad));
            /// <summary>Where you stand when you're done with it (a slab: its high end; a ledge: its centre).</summary>
            public Vector3 Exit => Rise > 0f ? Top + Fwd * Size.z + Vector3.up * Rise : Top;
        }

        private const float SlabRise = 6f, SlabLength = 14f, SlabWidth = 3.2f;   // ~23 degrees: a brisk walk
        private const float FaceClear = 2f;     // the face 2 m inward of a ledge's centre is still below its top
        private const float CourseFootNormalY = 0.86f, CourseFootSpare = 3f;

        private static List<CourseStep> _summitSteps;

        /// <summary>The course from the foot to the summit's lip, built once (deterministic).</summary>
        public static List<CourseStep> SummitSteps
        {
            get
            {
                if (_summitSteps != null) return _summitSteps;
                var steps = new List<CourseStep>();
                float theta = 0f; // start on the north face, toward Storm Camp
                Vector3 c = PeakCenter;
                float footR = CourseFootRadius(theta);
                Vector3 foot = OnFace(theta, MountainHeight(c.x + Mathf.Sin(theta) * footR, c.z + Mathf.Cos(theta) * footR) + 0.3f);
                steps.Add(new CourseStep { Top = foot, Size = new Vector3(5f, 1.2f, 5f), Yaw = TangentYaw(theta), How = StepHow.Start, Checkpoint = true, Name = "Foot", Stage = 0 });
                float top = foot.y, lastHalf = 2.5f;
                int stage = 0;
                while (true)
                {
                    stage++;
                    if (top + SlabRise > SummitY - 2f) break;
                    Slab(steps, ref theta, ref top, ref lastHalf, SlabRise, SlabLength, 0f, stage, $"Slab {stage}");
                    // A landing at its top: the slab cuts in toward the peak, the jumps follow the spiral, turn here.
                    Ledge(steps, ref theta, ref top, ref lastHalf, LandingSize, LandingSize, 0.05f, 0f, StepHow.Walk, false, stage, $"Landing {stage}");

                    switch ((stage - 1) % 6)
                    {
                        case 0: // gaps: three ledges, a running jump each, a little higher every time
                            for (int k = 0; k < 3; k++) Ledge(steps, ref theta, ref top, ref lastHalf, 2.6f, 2.6f, 3f, 0.7f, StepHow.Jump, false, stage, $"Gap {stage}.{k + 1}");
                            break;
                        case 1: // pillars: small tops, shorter gaps
                            for (int k = 0; k < 4; k++) Ledge(steps, ref theta, ref top, ref lastHalf, 1.4f, 1.4f, 2.4f, 0.4f, StepHow.Jump, false, stage, $"Pillar {stage}.{k + 1}");
                            break;
                        case 2: // crouch-jumps: ledges too high for a plain jump
                            for (int k = 0; k < 2; k++) Ledge(steps, ref theta, ref top, ref lastHalf, 3f, 3f, 1.1f, 1.6f, StepHow.CrouchJump, false, stage, $"Crouch {stage}.{k + 1}");
                            break;
                        case 3: // ice: a slippery slab to run across, then a long jump off its end
                            Ledge(steps, ref theta, ref top, ref lastHalf, 2.6f, 7f, 2.2f, 0.4f, StepHow.Jump, true, stage, $"Ice {stage}");
                            Ledge(steps, ref theta, ref top, ref lastHalf, 2.6f, 2.6f, 3.2f, 0.3f, StepHow.Jump, false, stage, $"Ice End {stage}");
                            break;
                        case 4: // a narrow beam, then a jump
                            Ledge(steps, ref theta, ref top, ref lastHalf, 0.7f, 7f, 2f, 0.4f, StepHow.Jump, false, stage, $"Beam {stage}");
                            Ledge(steps, ref theta, ref top, ref lastHalf, 2.4f, 2.4f, 2.6f, 0.5f, StepHow.Jump, false, stage, $"Beam End {stage}");
                            break;
                        default: // a bunny-hop chain: small pads, keep jumping as you land
                            for (int k = 0; k < 4; k++) Ledge(steps, ref theta, ref top, ref lastHalf, 1.8f, 1.8f, 2.8f, 0.2f, StepHow.Hop, false, stage, $"Hop {stage}.{k + 1}");
                            break;
                    }
                    // The rest ledge: every third one is a checkpoint.
                    Ledge(steps, ref theta, ref top, ref lastHalf, 3.6f, 3.6f, 2.4f, 0.5f, StepHow.Jump, false, stage, $"Rest {stage}");
                    if (stage % 3 == 0)
                    {
                        CourseStep rest = steps[steps.Count - 1];
                        rest.Checkpoint = true;
                        steps[steps.Count - 1] = rest;
                    }
                }
                // The last slab up onto the summit's lip.
                float lipRise = SummitY + 0.3f - top;
                Slab(steps, ref theta, ref top, ref lastHalf, lipRise, Mathf.Max(6f, lipRise * 2.4f), 0f, stage, "To the Top");
                _summitSteps = steps;
                return steps;
            }
        }

        private const float LandingSize = 3.6f;

        /// <summary>A slab you walk up, from the last step's front edge to a point higher up the spiral.</summary>
        private static void Slab(List<CourseStep> steps, ref float theta, ref float top, ref float lastHalf, float rise, float length, float unused, int stage, string name)
        {
            Vector3 from = steps[steps.Count - 1].Exit;
            theta = FindTheta(theta, from, lastHalf + 0.05f, top);
            Vector3 low = OnFace(theta, top);
            theta = FindTheta(theta, low, length, top + rise);
            Vector3 high = OnFace(theta, top + rise);
            Vector3 d = high - low;
            d.y = 0f;
            steps.Add(new CourseStep { Top = low, Size = new Vector3(SlabWidth, 1f, d.magnitude), Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, How = StepHow.Walk, Rise = rise, Stage = stage, Name = name });
            top += rise;
            lastHalf = 0f;
        }

        /// <summary>A ledge after a gap, a little higher: placed along the spiral, standing out from the face.</summary>
        private static void Ledge(List<CourseStep> steps, ref float theta, ref float top, ref float lastHalf, float width, float length, float gap, float rise, StepHow how, bool ice, int stage, string name)
        {
            Vector3 from = steps[steps.Count - 1].Exit;
            top += rise;
            theta = FindTheta(theta, from, lastHalf + gap + length * 0.5f, top);
            Vector3 at = OnFace(theta, top);
            Vector3 d = at - from;
            d.y = 0f;
            steps.Add(new CourseStep { Top = at, Size = new Vector3(width, 1.2f, length), Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, How = how, Ice = ice, Stage = stage, Name = name });
            lastHalf = length * 0.5f;
        }

        /// <summary>The angle further round where the course, at this height, is this far (on the ground plane) from a point.</summary>
        private static float FindTheta(float theta, Vector3 from, float distance, float top)
        {
            float Gap(float t)
            {
                Vector3 p = OnFace(t, top);
                return new Vector2(p.x - from.x, p.z - from.z).magnitude;
            }
            float lo = theta, hi = theta;
            for (int k = 0; k < 2000 && Gap(hi) < distance; k++) { lo = hi; hi += 0.004f; }
            for (int k = 0; k < 30; k++)
            {
                float mid = (lo + hi) * 0.5f;
                if (Gap(mid) < distance) lo = mid; else hi = mid;
            }
            return hi;
        }

        /// <summary>Heading along the spiral at this angle (going round clockwise seen from above).</summary>
        private static float TangentYaw(float theta) => theta * Mathf.Rad2Deg + 90f;

        /// <summary>
        /// The ledge's top centre at this angle and height: as far out as needed for the face FaceClear metres inward
        /// of it to be below the top (so a jump never brushes the rock).
        /// </summary>
        private static Vector3 OnFace(float theta, float top)
        {
            Vector3 c = PeakCenter;
            float sin = Mathf.Sin(theta), cos = Mathf.Cos(theta);
            float lo = SummitRadius, hi = PeakRadius + 40f;
            for (int k = 0; k < 40; k++)
            {
                float mid = (lo + hi) * 0.5f, inner = Mathf.Max(0f, mid - FaceClear);
                if (MountainHeight(c.x + sin * inner, c.z + cos * inner) > top - 0.3f) lo = mid; else hi = mid;
            }
            return new Vector3(c.x + sin * hi, top, c.z + cos * hi);
        }

        /// <summary>Where the course starts: walking in along this angle, just before the snow gets too steep to stand on.</summary>
        private static float CourseFootRadius(float theta)
        {
            Vector3 c = PeakCenter;
            for (float r = PeakRadius + 30f; r > SummitRadius; r -= 1f)
                if (SlopeNormalY(c.x + Mathf.Sin(theta) * r, c.z + Mathf.Cos(theta) * r) < CourseFootNormalY) return r + CourseFootSpare;
            return PeakRadius;
        }

        /// <summary>The up component of the ground's normal at a point (1 = flat), from the height function.</summary>
        private static float SlopeNormalY(float x, float z)
        {
            const float e = 1.5f;
            float dx = (MountainHeight(x + e, z) - MountainHeight(x - e, z)) / (2f * e);
            float dz = (MountainHeight(x, z + e) - MountainHeight(x, z - e)) / (2f * e);
            return 1f / Mathf.Sqrt(1f + dx * dx + dz * dz);
        }

        private static void BuildSummitCourse(Transform root, Transform zones, Transform signs)
        {
            Transform course = Group(root, "Summit Course");
            List<CourseStep> steps = SummitSteps;
            Sign(signs, "THE SUMMIT COURSE\n<size=55%>ledges up the face: run, jump, crouch-jump the high ones, hop the pads - every third rest ledge saves your place</size>",
                steps[0].Top + new Vector3(0f, 3.4f, 0f) + steps[0].Fwd * -1f, steps[0].Yaw, 1.1f);
            int checkpoint = 0;
            for (int i = 0; i < steps.Count; i++)
            {
                CourseStep s = steps[i];
                string material = s.Ice ? "Ice" : s.Rise > 0f ? "Cliff" : s.Checkpoint ? "Wood" : "CliffDark";
                if (s.Rise > 0f)
                {
                    // A slab you walk up: a wedge from its low end (at the last ledge's height) to its high end.
                    Vector3 basePos = s.Top + s.Fwd * (s.Size.z * 0.5f);
                    MeshBrush(course, s.Name, GeneratedAssets.WedgeMesh, basePos, new Vector3(s.Size.x, s.Rise, s.Size.z), s.Yaw, material, SurfaceFlags.None);
                    // Its underside: a rock block under the slab down into the face (looks held up, no gap below).
                    Visual(course, s.Name + " Footing", basePos + Vector3.down * 2.5f, new Vector3(s.Size.x, 5f, s.Size.z), "CliffDark", s.Yaw);
                }
                else
                {
                    GameObject ledge = Box(course, s.Name, s.Top + Vector3.down * (s.Size.y * 0.5f), s.Size, material, s.Yaw);
                    if (s.Ice) ledge.GetComponent<SimBrush>().Surface = SurfaceFlags.Ice;
                    // A rock strut down into the face, so the ledge reads as part of the mountain.
                    float face = MountainHeight(s.Top.x, s.Top.z);
                    float strut = Mathf.Max(0.5f, s.Top.y - s.Size.y - face + 1f);
                    Visual(course, s.Name + " Strut", s.Top + Vector3.down * (s.Size.y + strut * 0.5f), new Vector3(s.Size.x * 0.6f, strut, s.Size.z * 0.6f), "CliffDark", s.Yaw);
                }
                if (s.Checkpoint)
                {
                    checkpoint++;
                    ZoneAt(zones, $"Summit Checkpoint {checkpoint}", s.Top + new Vector3(0f, 0.1f + 3f, 0f), new Vector3(s.Size.x, 6f, s.Size.z), ZoneKind.Checkpoint, s.Yaw);
                    Visual(course, $"Summit Flag {checkpoint}", s.Top + new Vector3(0f, 1.2f, 0f) + s.Fwd * -1f, new Vector3(0.12f, 2.4f, 0.12f), "Wood");
                    Visual(course, $"Summit Flag Cloth {checkpoint}", s.Top + new Vector3(0f, 2.1f, 0f) + s.Fwd * -0.6f, new Vector3(0.05f, 0.5f, 0.8f), "Hazard", s.Yaw);
                }
            }
            // Falls: under each stage, a band just below its ledges (the face is there) sends you back to the last
            // checkpoint, shallow enough never to reach the turn of the course below it.
            var byStage = new Dictionary<int, Bounds>();
            foreach (CourseStep s in steps)
            {
                var b = new Bounds(s.Top, new Vector3(s.Size.z + 8f, 0.1f, s.Size.z + 8f));
                if (s.Rise > 0f) b.Encapsulate(new Bounds(s.Exit, new Vector3(8f, 0.1f, 8f)));
                if (byStage.TryGetValue(s.Stage, out Bounds have)) { have.Encapsulate(b); byStage[s.Stage] = have; }
                else byStage[s.Stage] = b;
            }
            foreach (KeyValuePair<int, Bounds> kv in byStage)
            {
                float low = float.MaxValue;
                foreach (CourseStep s in steps) if (s.Stage == kv.Key) low = Mathf.Min(low, s.Top.y);
                float topY = low - 3.5f;
                // Never over another stage's step below (the band is a box, the course a spiral): stay under its feet.
                Bounds band = kv.Value;
                foreach (CourseStep s in steps)
                {
                    if (s.Stage == kv.Key || s.Top.y > topY + 2f) continue;
                    float r = Mathf.Max(s.Size.x, s.Size.z) * 0.5f + 1f;
                    Vector3 far = s.Rise > 0f ? s.Exit : s.Top;
                    float minX = Mathf.Min(s.Top.x, far.x) - r, maxX = Mathf.Max(s.Top.x, far.x) + r;
                    float minZ = Mathf.Min(s.Top.z, far.z) - r, maxZ = Mathf.Max(s.Top.z, far.z) + r;
                    if (maxX > band.min.x && minX < band.max.x && maxZ > band.min.z && minZ < band.max.z) topY = Mathf.Min(topY, s.Top.y - 2f);
                }
                ZoneAt(zones, $"Summit Fall {kv.Key}", new Vector3(kv.Value.center.x, topY - 5f, kv.Value.center.z), new Vector3(kv.Value.size.x, 10f, kv.Value.size.z), ZoneKind.Hazard);
            }
        }
    }
}
