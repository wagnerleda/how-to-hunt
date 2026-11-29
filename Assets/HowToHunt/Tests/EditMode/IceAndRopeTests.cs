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

        /// <summary>A snow slope tilted by <paramref name="degrees"/> going down toward +z; returns how far you went in 3 s.</summary>
        private float SlopeRun(float degrees, MoveButtons buttons, SurfaceFlags surface = SurfaceFlags.Snow)
        {
            var world = new BrushWorld();
            Quaternion tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, degrees * System.MathF.PI / 180f);
            world.Add(Brush.Oriented(Vector3.Zero, new Vector3(60f, 0.5f, 400f), tilt, surface));
            float top = 0.5f / System.MathF.Cos(degrees * System.MathF.PI / 180f) + 0.05f;
            MoveState s = Spawn(new Vector3(0f, top, 0f));
            Run(world, ref s, new MoveCmd { Buttons = buttons }, 192);
            return s.Position.Z;
        }

        [Test]
        public void Snow_CrouchGlidesDownhill_StandingStaysPut()
        {
            float stand = SlopeRun(20f, MoveButtons.None);
            float glide = SlopeRun(20f, MoveButtons.Duck);
            Assert.Less(System.MathF.Abs(stand), 1f, $"standing on a gentle snow slope holds ({stand:0.0} m)");
            Assert.Greater(glide, 10f, $"crouched, you glide down ({glide:0.0} m)");
        }

        [Test]
        public void SteepSnow_GlidesByItself_UnlessYouWearSnowshoes()
        {
            float bare = SlopeRun(40f, MoveButtons.None);
            float shoes = SlopeRun(40f, MoveButtons.Snowshoes);
            float shoesCrouched = SlopeRun(40f, MoveButtons.Snowshoes | MoveButtons.Duck);
            float rock = SlopeRun(40f, MoveButtons.None, SurfaceFlags.None);
            Assert.Greater(bare, 10f, $"steep snow glides you down ({bare:0.0} m)");
            Assert.Less(System.MathF.Abs(shoes), 1f, $"snowshoes hold you ({shoes:0.0} m)");
            Assert.Greater(shoesCrouched, 10f, "crouching still glides with snowshoes");
            Assert.Less(System.MathF.Abs(rock), 1f, "rock at that slope holds you");
        }

        [Test]
        public void Snowshoes_GripOnIce()
        {
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -0.5f, 0f), new Vector3(200f, 0.5f, 200f), SurfaceFlags.Ice));
            MoveState s = Spawn(new Vector3(0f, 0f, -150f));
            var shoes = new MoveCmd { Forward = 1f, Buttons = MoveButtons.Snowshoes };
            Run(world, ref s, shoes, 640);
            float from = s.Position.Z;
            Run(world, ref s, new MoveCmd { Buttons = MoveButtons.Snowshoes }, 640);
            Assert.Less(s.Position.Z - from, 3f, "with snowshoes you stop on ice like on rock");
        }

        [Test]
        public void Crouching_GlidesPastRopes()
        {
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -0.5f, 0f), new Vector3(50f, 0.5f, 50f)));
            world.Add(Brush.Box(new Vector3(0f, 10f, 0f), new Vector3(1f, 10f, 1f), SurfaceFlags.Climb));
            MoveState s = Spawn(new Vector3(0f, 6f, 0f));
            Run(world, ref s, new MoveCmd { Buttons = MoveButtons.Duck }, 64);
            Assert.IsFalse(s.OnRope, "crouching, the rope doesn't hold you");
            Assert.Less(s.Position.Y, 3f, "you fell");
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
