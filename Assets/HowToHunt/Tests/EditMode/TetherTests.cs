using System;
using System.Numerics;
using HowToHunt.Sim.Collision;
using HowToHunt.Sim.Hunting;
using HowToHunt.Sim.Movement;
using NUnit.Framework;

namespace HowToHunt.Tests
{
    /// <summary>
    /// A rope between two hunters (owner, 2026-12-01): the one who falls hangs if the other crouches (standing, the other
    /// is dragged toward the edge); hanging, climbing takes the rope in and ends on the ledge.
    /// </summary>
    public class TetherTests
    {
        private const float Dt = 1f / 64f;
        private MoveConfig _cfg;

        [SetUp]
        public void SetUp() => _cfg = new MoveConfig();

        /// <summary>A ledge (top at y 0) from z -20 to its edge at z 0; nothing below it for a long way.</summary>
        private static BrushWorld Ledge()
        {
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -5f, -10f), new Vector3(10f, 5f, 10f)));
            world.Add(Brush.Box(new Vector3(0f, -200.5f, 0f), new Vector3(100f, 0.5f, 100f))); // far below
            return world;
        }

        private Vector3 Standing(float z) => new Vector3(0f, _cfg.HullHalfExtents.Y + 0.01f, z);

        private static TetherLink Link(in MoveState partner, float length) => new TetherLink
        {
            Active = true, Partner = partner.Position, PartnerOnGround = partner.OnGround, PartnerDucked = partner.Ducked, Length = length,
        };

        private MoveState Settle(BrushWorld world, Vector3 at, bool duck)
        {
            var s = new MoveState { Position = at };
            var cmd = new MoveCmd { Buttons = duck ? MoveButtons.Duck : MoveButtons.None };
            for (int i = 0; i < 32; i++) PlayerMove.Step(ref s, in cmd, _cfg, world, Dt);
            return s;
        }

        [Test]
        public void Falling_HangsOffACrouchedPartner()
        {
            BrushWorld world = Ledge();
            MoveState anchor = Settle(world, Standing(-1.5f), duck: true);
            Assert.IsTrue(anchor.OnGround && anchor.Ducked);
            var faller = new MoveState { Position = new Vector3(0f, anchor.Position.Y, 1.2f), Velocity = new Vector3(0f, 0f, 2f) };
            var none = new MoveCmd();
            for (int i = 0; i < 64 * 3; i++)
            {
                PlayerMove.Step(ref faller, in none, _cfg, world, Dt);
                TetherLink l = Link(in anchor, 4f);
                Tether.Constrain(ref faller, in l, _cfg, world);
            }
            Assert.Less(Vector3.Distance(faller.Position, anchor.Position), 4.1f, "the rope holds them");
            Assert.Greater(faller.Position.Y, anchor.Position.Y - 4.2f, "hanging, not falling");
            Assert.IsTrue(faller.Hanging);
            Assert.IsTrue(Tether.IsHanging(in faller, Link(in anchor, 4f), _cfg));
        }

        [Test]
        public void StandingPartner_IsDraggedToTheEdge_CrouchedHolds()
        {
            BrushWorld world = Ledge();
            // Below the ledge in the air, or on the snow under it (gliding): either way their weight is on the rope.
            foreach (bool belowOnGround in new[] { false, true })
            foreach (bool crouched in new[] { false, true })
            {
                var hanger = new MoveState { Position = new Vector3(0f, -3f, 1.2f), OnGround = belowOnGround };
                MoveState anchor = Settle(world, Standing(-3f), crouched);
                float z0 = anchor.Position.Z;
                var cmd = new MoveCmd { Buttons = crouched ? MoveButtons.Duck : MoveButtons.None };
                for (int i = 0; i < 64; i++)
                {
                    TetherLink l = Link(in hanger, 3f);
                    PlayerMove.Step(ref anchor, in cmd, _cfg, world, Dt);
                    Tether.Constrain(ref anchor, in l, _cfg, world);
                }
                if (crouched) Assert.Less(Math.Abs(anchor.Position.Z - z0), 0.1f, $"crouched, you hold (partner on the ground: {belowOnGround})");
                else Assert.Greater(anchor.Position.Z - z0, 1f, $"standing, the weight drags you toward the edge (partner on the ground: {belowOnGround})");
            }
        }

        [Test]
        public void Hanging_ClimbsTheRope_OntoTheLedge()
        {
            BrushWorld world = Ledge();
            MoveState anchor = Settle(world, Standing(-1.5f), duck: true);
            var climber = new MoveState { Position = new Vector3(0f, anchor.Position.Y - 3.8f, 1.2f) };
            float length = 4f;
            var forward = new MoveCmd { Forward = 1f, Yaw = 180f }; // facing the ledge and the partner on it
            bool onTop = false;
            for (int i = 0; i < 64 * 6 && !onTop; i++)
            {
                PlayerMove.Step(ref climber, in forward, _cfg, world, Dt);
                TetherLink l = Link(in anchor, length);
                bool hanging = Tether.IsHanging(in climber, in l, _cfg);
                Tether.Constrain(ref climber, in l, _cfg, world);
                if (hanging) length = Math.Max(_cfg.TetherMinLength, length - 2.2f * Dt); // what the host does while they climb
                onTop = climber.OnGround && climber.Position.Y > 0.5f && climber.Position.Z < 0f;
            }
            Assert.IsTrue(onTop, $"climbed onto the ledge (ended at {climber.Position}, rope {length:0.0} m)");
        }

        [Test]
        public void HoistedUnderAnOverhang_IsSetDownBesideThePartner()
        {
            // A 3 m ledge standing out in the air (the summit course's ledges stand off the face), top at y 0; the one
            // below is right under it: pulled straight up into its underside, they would never get over the lip.
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -0.6f, 0f), new Vector3(1.5f, 0.6f, 1.5f)));
            world.Add(Brush.Box(new Vector3(0f, -200.5f, 0f), new Vector3(100f, 0.5f, 100f)));
            MoveState anchor = Settle(world, Standing(-0.6f), duck: true);
            var climber = new MoveState { Position = new Vector3(0f, -3f, 0.6f) };
            float length = 3f;
            var none = new MoveCmd();
            bool onTop = false;
            for (int i = 0; i < 64 * 4 && !onTop; i++)
            {
                PlayerMove.Step(ref climber, in none, _cfg, world, Dt);
                TetherLink l = Link(in anchor, length);
                Tether.Constrain(ref climber, in l, _cfg, world);
                length = Math.Max(_cfg.TetherMinLength, length - 2.8f * Dt); // hoisted
                onTop = climber.OnGround && climber.Position.Y > 0.5f;
            }
            Assert.IsTrue(onTop, $"set down on the ledge beside the partner (ended at {climber.Position})");
        }

        [Test]
        public void SlackRope_DoesNothing()
        {
            BrushWorld world = Ledge();
            MoveState a = Settle(world, Standing(-2f), duck: false);
            MoveState b = Settle(world, Standing(-6f), duck: false);
            MoveState before = a;
            TetherLink l = Link(in b, 8f);
            Tether.Constrain(ref a, in l, _cfg, world);
            Assert.AreEqual(before.Position, a.Position);
            Assert.AreEqual(before.Velocity, a.Velocity);
            Assert.IsFalse(a.Hanging);
        }

        [Test]
        public void TetherAndSnowballs_DoNotAllocate()
        {
            BrushWorld world = Ledge();
            MoveState anchor = Settle(world, Standing(-1.5f), duck: true);
            var faller = new MoveState { Position = new Vector3(0f, anchor.Position.Y - 3f, 1.2f) };
            var ball = new SnowballBody { Position = new Vector3(0f, 3f, -5f), Radius = 0.8f };
            TetherLink l = Link(in anchor, 4f);
            var none = new MoveCmd();
            Tether.Constrain(ref faller, in l, _cfg, world);
            SnowballPhysics.Step(ref ball, world, 1.6f, Dt);
            AllocationAssert.None(() =>
            {
                for (int i = 0; i < 500; i++)
                {
                    PlayerMove.Step(ref faller, in none, _cfg, world, Dt);
                    Tether.Constrain(ref faller, in l, _cfg, world);
                    SnowballPhysics.Step(ref ball, world, 1.6f, Dt);
                }
            });
        }
    }
}
