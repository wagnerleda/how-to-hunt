using System.Numerics;
using HowToHunt.Sim.Collision;
using HowToHunt.Sim.Movement;
using NUnit.Framework;

namespace HowToHunt.Tests
{
    /// <summary>The mountain's footing (owner, 2026-11-29): ice is slippery, ropes take you up.</summary>
    public class IceAndRopeTests
    {
        private const float Dt = 1f / 64f;
        private MoveConfig _cfg;

        [SetUp]
        public void SetUp() => _cfg = new MoveConfig();

        private MoveState Spawn(Vector3 feet) => new MoveState { Position = feet + new Vector3(0f, _cfg.HullHalfExtents.Y, 0f) };

        private void Run(BrushWorld world, ref MoveState s, MoveCmd cmd, int ticks)
        {
            for (int i = 0; i < ticks; i++) PlayerMove.Step(ref s, in cmd, _cfg, world, Dt);
        }

        /// <summary>Run to full speed, let go, and measure how far you slide before stopping.</summary>
        private float StoppingDistance(SurfaceFlags floor)
        {
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -0.5f, 0f), new Vector3(200f, 0.5f, 200f), floor));
            MoveState s = Spawn(new Vector3(0f, 0f, -150f));
            Run(world, ref s, new MoveCmd { Forward = 1f }, 640);
            float from = s.Position.Z;
            Run(world, ref s, default, 640);
            return s.Position.Z - from;
        }

        [Test]
        public void Ice_SlidesFarBeforeStopping()
        {
            float rock = StoppingDistance(SurfaceFlags.None);
            float ice = StoppingDistance(SurfaceFlags.Ice);
            Assert.Greater(ice, rock * 5f, $"ice {ice:0.0} m vs rock {rock:0.0} m");
        }

        [Test]
        public void Ice_TakesLongerToGetGoing()
        {
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -0.5f, 0f), new Vector3(100f, 0.5f, 100f), SurfaceFlags.Ice));
            MoveState s = Spawn(Vector3.Zero);
            Run(world, ref s, new MoveCmd { Forward = 1f }, 16); // a quarter second
            Assert.Less(PlayerMove.HorizontalSpeed(s.Velocity), _cfg.MaxSpeed * 0.5f);
        }

        [Test]
        public void Rope_ClimbsAlongTheView_HangsStill_AndJumpLetsGo()
        {
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -0.5f, 0f), new Vector3(50f, 0.5f, 50f)));
            // A 20 m rope going straight up.
            world.Add(Brush.Box(new Vector3(0f, 10f, 0f), new Vector3(1f, 10f, 1f), SurfaceFlags.Climb));
            Assert.IsTrue(world.InVolume(new Vector3(0f, 5f, 0f), SurfaceFlags.Climb));
            Assert.IsFalse(world.InWater(new Vector3(0f, 5f, 0f)), "a rope is not water");

            MoveState s = Spawn(new Vector3(0f, 1f, 0f));
            var up = new MoveCmd { Forward = 1f, Pitch = -89f };
            Run(world, ref s, up, 128); // two seconds
            Assert.IsTrue(s.OnRope);
            Assert.Greater(s.Position.Y, 5f, "climbed");

            float y = s.Position.Y;
            Run(world, ref s, new MoveCmd { Pitch = -89f }, 64);
            Assert.AreEqual(y, s.Position.Y, 0.01f, "hangs still without input");

            Run(world, ref s, new MoveCmd { Buttons = MoveButtons.Jump }, 1);
            Assert.IsFalse(s.OnRope);
            Assert.Greater(s.RopeCooldown, 0f);
            Run(world, ref s, default, 512);
            Assert.IsTrue(s.OnGround, "let go and fell back down");
        }
    }
}
