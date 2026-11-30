using System;
using System.IO;
using HowToHunt.Core;
using HowToHunt.Player;
using HowToHunt.Sim.Collision;
using HowToHunt.Sim.Movement;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vec3 = System.Numerics.Vector3;

namespace HowToHunt.Editor
{
    /// <summary>
    /// Movement regression tooling: exports the open scene's collision to Tests/Data/Worlds and generates scripted
    /// demos (bhop, surf, gaps, stairs, crouch-jump) into Tests/Data/Demos. ReplayTests re-simulate every demo and
    /// fail if the end state changes. Regenerate on purpose after an intended movement or map change.
    /// </summary>
    public static class MovementLabTools
    {
        public const string WorldsFolder = "Assets/HowToHunt/Tests/Data/Worlds";
        private const float Dt = 1f / 64f;

        [MenuItem("How to Hunt/Movement/Export Collision World", priority = 30)]
        public static void ExportWorld()
        {
            // Brushes only: terrain (thousands of prisms) stays out of the test data; the lab courses don't touch it.
            var world = new BrushWorld();
            SimWorld.AddBrushes(world);
            string name = SceneManager.GetActiveScene().name;
            string path = Path.Combine(ProjectRoot, WorldsFolder, name + BrushWorldCodec.Extension);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, BrushWorldCodec.Write(world.Brushes));
            AssetDatabase.Refresh();
            Debug.Log($"[MovementLab] Exported {world.BrushCount} brushes to {path}");
        }

        [MenuItem("How to Hunt/Movement/Regenerate Scripted Demos", priority = 31)]
        public static string GenerateScriptedDemos()
        {
            string worldPath = Path.Combine(ProjectRoot, WorldsFolder, "Graybox" + BrushWorldCodec.Extension);
            BrushWorld world = BrushWorldCodec.Read(File.ReadAllText(worldPath));
            var cfg = new MoveConfig();
            var report = new System.Text.StringBuilder();

            report.AppendLine(Save("scripted_stairs", world, cfg, Feet(16f, 0.02f, -7f), 0f, 192, (i, s) => new MoveCmd { Forward = 1f, Yaw = 0f }));

            report.AppendLine(Save("scripted_crouch_ledge", world, cfg, Feet(-16f, 0.02f, -16f), 0f, 128, (i, s) =>
            {
                var c = new MoveCmd { Forward = 1f, Yaw = 0f };
                if (i == 14) c.Buttons |= MoveButtons.Jump;
                else if (i > 14 && i < 70 && !s.OnGround) c.Buttons |= MoveButtons.Duck;
                return c;
            }));

            // Bhop on flat ground along the sprint lane: run, then auto-hop with a strafe autopilot (look along the
            // velocity, strafe left/right alternately every 6 ticks). Shows the speed gain air strafing gives.
            report.AppendLine(Save("scripted_bhop_flat", world, cfg, Feet(-8f, 0.02f, 8f), 270f, 64 * 6, (i, s) => StrafeBot(i, s, 270f, 20)));

            // Same autopilot on the bhop strip (lands wherever it lands: a regression demo, not a perfect run).
            report.AppendLine(Save("scripted_bhop", world, cfg, ToV(GrayboxSceneBuilder.BhopStart), 0f, 64 * 6, (i, s) => StrafeBot(i, s, 0f, 12)));

            // Surf: step off the tower (east) onto the ramp's west face, look down the course and hold strafe into the ramp.
            report.AppendLine(Save("scripted_surf", world, cfg, ToV(GrayboxSceneBuilder.SurfStart), 90f, 64 * 7, (i, s) =>
            {
                if (s.OnGround && s.Position.Y > 10f) return new MoveCmd { Forward = 1f, Yaw = 90f };
                // Aim 2° down the slope: gravity along the view direction becomes forward speed.
                return new MoveCmd { Side = -1f, Yaw = 182f };
            }));

            // Gaps: run to the edge, jump, and keep hopping forward.
            report.AppendLine(Save("scripted_gaps", world, cfg, ToV(GrayboxSceneBuilder.GapsStart), 270f, 64 * 6, (i, s) =>
            {
                bool past = s.Position.X <= -22.6f;
                return new MoveCmd { Forward = 1f, Yaw = 270f, Buttons = past ? MoveButtons.Jump | MoveButtons.AutoHop : MoveButtons.None };
            }));

            // The hard route to the desert (2026-11-24): proof it can be done (a run that reaches the landing).
            report.AppendLine(Save("scripted_desert_surf", world, cfg, ToV(GrayboxSceneBuilder.DesertRouteStart), 180f, 64 * 15, DesertPilot));

            // The route down to the Mountains (remade 2026-11-30, surf_boreas-style): proof it can be done.
            _pilotSeg = 0;
            report.AppendLine(Save("scripted_mountain_surf", world, cfg, ToV(GrayboxSceneBuilder.MountainRouteStart), 180f, 64 * 70, MountainPilot));

            // The summit course (2026-11-30): proof every jump can be made.
            _summitStep = 0;
            _summitLanded = 0;
            report.AppendLine(Save("scripted_summit_course", world, cfg, ToV(GrayboxSceneBuilder.SummitSteps[0].Top), GrayboxSceneBuilder.SummitSteps[0].Yaw, 64 * 270, SummitPilot) + $", reached step {_summitStep} of {GrayboxSceneBuilder.SummitSteps.Count - 1}");

            AssetDatabase.Refresh();
            Debug.Log("[MovementLab] Scripted demos regenerated:\n" + report);
            return report.ToString();
        }

        private static string Save(string name, BrushWorld world, MoveConfig cfg, Vec3 feet, float startYaw, int ticks, Func<int, MoveState, MoveCmd> script)
        {
            var demo = new MoveDemo { Map = "Graybox", TickDelta = Dt, Config = cfg.Clone() };
            demo.Start = new MoveState { Position = feet + new Vec3(0f, cfg.HullHalfExtents.Y, 0f) };
            MoveState s = demo.Start;
            float maxSpeed = 0f;
            for (int i = 0; i < ticks; i++)
            {
                MoveCmd cmd = script(i, s);
                demo.Cmds.Add(cmd);
                PlayerMove.Step(ref s, in cmd, demo.Config, world, Dt);
                maxSpeed = Mathf.Max(maxSpeed, PlayerMove.HorizontalSpeed(s.Velocity));
            }
            demo.End = s;
            demo.End.Events = MoveEvents.None;
            demo.End.LandSpeed = 0f;
            string path = Path.Combine(ProjectRoot, DemoRecorder.TestDemosFolder, name + MoveDemo.Extension);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, demo.Write());
            return $"{name}: {ticks} ticks, end {s.Position.X:0.0} {s.Position.Y:0.0} {s.Position.Z:0.0}, max speed {maxSpeed:0.0} m/s, ground={s.OnGround}";
        }

        /// <summary>
        /// Surfs the hard desert route like a good player: on a ramp, look down the course (a little down the slope)
        /// and hold strafe into the face; between ramps, air-strafe toward the face of the next ramp on the side you
        /// come from (look along the velocity, strafe toward the target line).
        /// </summary>
        public static MoveCmd DesertPilot(int tick, MoveState s)
        {
            float z = s.Position.Z, x = s.Position.X;
            if (z > GrayboxSceneBuilder.DesertRouteStart.z - 4.5f) return new MoveCmd { Forward = 1f, Yaw = 172f }; // walk off the ledge, a little east of the ridge
            int n = GrayboxSceneBuilder.HardRampLength.Length, on = n - 1;
            for (int i = 0; i < n; i++)
            {
                GrayboxSceneBuilder.HardRamp(i, out Vector3 start, out Vector3 end);
                if (z > end.z) { on = i; break; }
            }
            GrayboxSceneBuilder.HardRamp(on, out Vector3 rs, out _);
            float ridge = rs.x;
            // Still north of this ramp's ridge start (it tilts back ~2 m): flying the gap toward it.
            bool between = on > 0 && z > rs.z - 2.1f;
            bool west = x < ridge;
            if (!between)
            {
                // On the face: strafe into it (facing -z, Side -1 pushes +x), look 2 degrees down the slope.
                return new MoveCmd { Side = west ? -1f : 1f, Yaw = west ? 182f : 178f };
            }
            // In the air: air-strafe toward the face on our side of the next ridge, a few metres off it.
            float e = ridge + (west ? -3f : 3f) - x;
            if (Math.Abs(e) < 0.8f) return new MoveCmd { Yaw = 180f };
            return new MoveCmd { Side = e > 0f ? -1f : 1f, Yaw = Heading(s, 180f) };
        }


        private static int _pilotSeg;

        /// <summary>
        /// A good surfer on the Mountains route (any heading, bends, transfers): on a ramp, look down it (2 degrees
        /// toward the face's foot) and strafe into the face; in the air between ramps, air-strafe toward the face of the
        /// next ramp on the side you are on. Moves to the next ramp once past the current one's end (or into a bend).
        /// </summary>
        public static MoveCmd MountainPilot(int tick, MoveState s)
        {
            if (tick == 0) _pilotSeg = 0;
            GrayboxSceneBuilder.MtnSegment[] segs = GrayboxSceneBuilder.MtnSegments;
            var p = new Vector3(s.Position.X, s.Position.Y, s.Position.Z);
            Vector3 start = GrayboxSceneBuilder.MountainRouteStart;
            // Walk off the ledge to one side of the ridge (on the ridge itself you balance and go nowhere).
            if (_pilotSeg == 0 && Vector3.Dot(p - start, segs[0].Dir) < 4.5f && (s.OnGround || tick < 8)) return new MoveCmd { Forward = 1f, Yaw = segs[0].Yaw - 20f };
            // Next ramp: once we are past this one's end (a bend: once over the next piece).
            while (_pilotSeg + 1 < segs.Length)
            {
                GrayboxSceneBuilder.MtnSegment next = segs[_pilotSeg + 1];
                float into = Vector3.Dot(p - next.Start, next.Dir);
                float pastEnd = Vector3.Dot(p - segs[_pilotSeg].End, segs[_pilotSeg].Dir);
                if ((next.Joined && into > 0f) || (!next.Joined && pastEnd > 0f)) _pilotSeg++;
                else break;
            }
            GrayboxSceneBuilder.MtnSegment seg = segs[_pilotSeg];
            float along = Vector3.Dot(p - seg.Start, seg.Dir);
            float lat = Vector3.Dot(p - seg.Start, seg.Right);
            bool before = _pilotSeg > 0 && !seg.Joined && along < -2.1f; // still flying the gap toward it
            if (!before)
            {
                // On the face: Side -1 is left (toward the ridge from the right face).
                return new MoveCmd { Side = lat > 0f ? -1f : 1f, Yaw = seg.Yaw + (lat > 0f ? -2f : 2f) };
            }
            // Flying the gap: turn the velocity (air-strafe with the view on it) toward a point on the face of the next
            // ramp on our side, a few metres in; let go once it points there.
            Vector3 aim = seg.Start + seg.Right * (lat > 0f ? 3f : -3f) + seg.Dir * 4f;
            float want = Mathf.Atan2(aim.x - p.x, aim.z - p.z) * Mathf.Rad2Deg;
            float heading = Heading(s, seg.Yaw);
            float turn = Mathf.DeltaAngle(heading, want);
            if (Math.Abs(turn) < 1.5f) return new MoveCmd { Yaw = heading };
            return new MoveCmd { Side = turn > 0f ? 1f : -1f, Yaw = heading };
        }

        private static int _summitStep, _summitLanded;
        private static bool _summitCentred;
        private static readonly MoveConfig PilotConfig = new MoveConfig();

        /// <summary>
        /// A careful player on the summit course: run at the next step's centre (a slab: walk up it), jump off the
        /// current step's front edge when the next is a jump away (crouching in the air for a crouch-jump, hopping as it
        /// lands for a hop chain), and count a step done once standing on it.
        /// </summary>
        public static MoveCmd SummitPilot(int tick, MoveState s)
        {
            if (tick == 0) { _summitStep = 0; _summitLanded = 0; _summitCentred = false; }
            var steps = GrayboxSceneBuilder.SummitSteps;
            var p = new Vector3(s.Position.X, s.Position.Y - 0.9144f, s.Position.Z); // feet
            if (_summitStep + 1 >= steps.Count) return new MoveCmd { Yaw = steps[steps.Count - 1].Yaw }; // at the top: stay
            GrayboxSceneBuilder.CourseStep cur = steps[_summitStep], next = steps[_summitStep + 1];
            if (s.OnGround && OnStep(next, p)) { _summitStep++; _summitLanded = tick; _summitCentred = false; cur = next; if (_summitStep + 1 >= steps.Count) return new MoveCmd { Yaw = cur.Yaw }; next = steps[_summitStep + 1]; }
            // Landed on a ledge (not mid hop chain): settle at its back edge first (as seen from the next step), then
            // take the run-up across it and jump.
            // Off a hop pad (too small to take a run-up on) you jump again as you land, whatever comes next.
            bool chain = cur.How == GrayboxSceneBuilder.StepHow.Hop && next.How != GrayboxSceneBuilder.StepHow.Walk;
            if (cur.Rise <= 0f && !chain && !_summitCentred && s.OnGround && next.How != GrayboxSceneBuilder.StepHow.Walk && cur.Size.z <= cur.Size.x + 1f)
            {
                Vector3 runDir = Flat(next.Top - cur.Top).normalized; // (a long ledge is run-up enough as it is)
                Vector3 back = cur.Top - runDir * Mathf.Max(0f, HalfExtent(cur, runDir) - 0.5f);
                Vector3 c = Flat(back - p);
                float speed = PlayerMove.HorizontalSpeed(s.Velocity);
                if (c.magnitude < 0.3f && speed < 1.5f) _summitCentred = true;
                else if (c.magnitude < 1.2f && speed > 2.5f) return new MoveCmd { Forward = 1f, Yaw = Heading(s, 0f) + 180f };
                else return new MoveCmd { Forward = c.magnitude < 0.3f ? 0f : Mathf.Clamp01(c.magnitude), Yaw = Mathf.Atan2(c.x, c.z) * Mathf.Rad2Deg };
            }
            // Aim: up a slab, along its middle a few metres ahead; a ledge's centre.
            Vector3 aim = next.Rise > 0f ? SlabAim(next, p) : next.Top;
            if (cur.Rise > 0f) aim = next.Rise > 0f ? aim : (Vector3.Dot(p - cur.Top, cur.Fwd) < cur.Size.z - 0.6f ? SlabAim(cur, p) : next.Top);
            // A long ledge (a beam, an ice run): along its middle line to its far end first.
            bool along = s.OnGround && cur.Rise <= 0f && cur.Size.z > cur.Size.x + 1f;
            if (along) aim = cur.Top + cur.Fwd * (cur.Size.z * 0.5f + 1.5f);
            Vector3 to = aim - p;
            to.y = 0f;
            float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            var cmd = new MoveCmd { Forward = 1f, Yaw = yaw };
            // In the air: predict where we come down on the next step's level and correct it like a player would,
            // strafing sideways onto the line and pulling back when it would carry us past the middle.
            if (!s.OnGround && next.Rise <= 0f && PlayerMove.HorizontalSpeed(s.Velocity) > 0.5f)
            {
                float speed = PlayerMove.HorizontalSpeed(s.Velocity);
                Vector3 v = new Vector3(s.Velocity.X / speed, 0f, s.Velocity.Z / speed);
                float g = PilotConfig.Gravity, h = p.y - next.Top.y, vy = s.Velocity.Y, disc = vy * vy + 2f * g * h;
                float t = disc > 0f ? (vy + Mathf.Sqrt(disc)) / g : Mathf.Max(0f, vy / g);
                Vector3 err = next.Top - (p + v * speed * t);
                err.y = 0f;
                float ahead = Vector3.Dot(err, v), side = Vector3.Dot(err, new Vector3(v.z, 0f, -v.x));
                return new MoveCmd
                {
                    // Just enough pull-back (air acceleration is strong) to take the overshoot off over the rest of the flight.
                    Forward = ahead < -0.2f ? -Mathf.Min(1f, -ahead / Mathf.Max(t, 0.1f) / (PilotConfig.AirAccelerate * PilotConfig.MaxSpeed / 64f)) : 0f,
                    Side = Mathf.Abs(side) > 0.12f ? (side > 0f ? 1f : -1f) : 0f,
                    Yaw = Heading(s, yaw),
                    Buttons = next.How == GrayboxSceneBuilder.StepHow.CrouchJump ? MoveButtons.Duck : MoveButtons.None,
                };
            }
            if (next.How == GrayboxSceneBuilder.StepHow.Walk) return cmd;
            // Jump off the front edge: how far the feet are from leaving the current step, toward the next.
            Vector3 dir = to.sqrMagnitude > 1e-4f ? to.normalized : cur.Fwd;
            float left;
            if (cur.Rise > 0f) left = cur.Size.z - Vector3.Dot(p - cur.Top, cur.Fwd); // a slab: jump off its high edge
            else if (along) left = cur.Size.z * 0.5f - Vector3.Dot(p - cur.Top, cur.Fwd);
            else left = HalfExtent(cur, dir) - Vector3.Dot(p - cur.Top, dir);
            if (s.OnGround && OnStep(cur, p) && (left < 0.35f || (chain && tick - _summitLanded > 1 && Aligned(s, dir)))) cmd.Buttons |= MoveButtons.Jump;
            if (!s.OnGround && next.How == GrayboxSceneBuilder.StepHow.CrouchJump) cmd.Buttons |= MoveButtons.Duck;
            return cmd;
        }

        /// <summary>How far a ledge reaches from its centre in this (flat, unit) direction.</summary>
        private static float HalfExtent(GrayboxSceneBuilder.CourseStep st, Vector3 dir) =>
            Mathf.Abs(Vector3.Dot(dir, st.Fwd)) * st.Size.z * 0.5f + Mathf.Abs(Vector3.Dot(dir, new Vector3(st.Fwd.z, 0f, -st.Fwd.x))) * st.Size.x * 0.5f;

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Running toward this direction already (within 12 degrees, at a run)?</summary>
        private static bool Aligned(MoveState s, Vector3 dir)
        {
            float speed = PlayerMove.HorizontalSpeed(s.Velocity);
            return speed > 3.5f && (s.Velocity.X * dir.x + s.Velocity.Z * dir.z) / speed > 0.978f;
        }

        /// <summary>A point on the slab's middle line, a few metres ahead of where we are along it.</summary>
        private static Vector3 SlabAim(GrayboxSceneBuilder.CourseStep slab, Vector3 feet)
        {
            float along = Mathf.Clamp(Vector3.Dot(feet - slab.Top, slab.Fwd) + 3f, 1.2f, slab.Size.z + 1f);
            return slab.Top + slab.Fwd * along;
        }

        /// <summary>Feet over the step's top (inside its outline, a little above or on it).</summary>
        private static bool OnStep(GrayboxSceneBuilder.CourseStep st, Vector3 feet)
        {
            Vector3 d = feet - st.Top;
            Vector3 right = new Vector3(st.Fwd.z, 0f, -st.Fwd.x);
            float along = Vector3.Dot(d, st.Fwd), across = Vector3.Dot(d, right);
            if (st.Rise > 0f) return along > 0f && along < st.Size.z && Mathf.Abs(across) < st.Size.x * 0.5f + 0.42f && feet.y > st.Top.y - 0.4f;
            return Mathf.Abs(along) < st.Size.z * 0.5f + 0.42f && Mathf.Abs(across) < st.Size.x * 0.5f + 0.42f && feet.y > st.Top.y - 0.4f;
        }

        /// <summary>Air-strafe autopilot: aim along the velocity and alternate strafe sides, auto-hopping.</summary>
        private static MoveCmd StrafeBot(int tick, MoveState s, float startYaw, int runUpTicks)
        {
            if (tick < runUpTicks) return new MoveCmd { Forward = 1f, Yaw = startYaw };
            bool right = ((tick - runUpTicks) / 6) % 2 == 0;
            return new MoveCmd { Side = right ? 1f : -1f, Yaw = Heading(s, startYaw), Buttons = MoveButtons.Jump | MoveButtons.AutoHop };
        }

        /// <summary>Yaw of the horizontal velocity (falls back when nearly stopped).</summary>
        private static float Heading(MoveState s, float fallback)
        {
            if (PlayerMove.HorizontalSpeed(s.Velocity) < 0.5f) return fallback;
            return Mathf.Atan2(s.Velocity.X, s.Velocity.Z) * Mathf.Rad2Deg;
        }

        private static Vec3 Feet(float x, float y, float z) => new Vec3(x, y, z);
        private static Vec3 ToV(Vector3 v) => new Vec3(v.x, v.y + 0.02f, v.z);
        private static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);
    }
}
