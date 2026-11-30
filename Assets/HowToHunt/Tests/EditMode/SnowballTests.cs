using System;
using System.Collections.Generic;
using System.Numerics;
using HowToHunt.Sim.Collision;
using HowToHunt.Sim.Hunting;
using NUnit.Framework;

namespace HowToHunt.Tests
{
    /// <summary>Snowballs and avalanche blocks (owner, 2026-12-01): they roll down a slope, grow, and stop on the flat.</summary>
    public class SnowballTests
    {
        private const float Dt = 1f / 64f;

        /// <summary>A 30 degree slope going down toward +z, then a long flat at its foot.</summary>
        private static BrushWorld Slope()
        {
            var world = new BrushWorld();
            float angle = 30f * MathF.PI / 180f;
            // The slope: a thin tilted box whose top face runs from (z 0, y 20) down to (z ~34.6, y 0).
            var tilt = Quaternion.CreateFromAxisAngle(Vector3.UnitX, angle);
            world.Add(Brush.Oriented(new Vector3(0f, 10f - 0.5f * MathF.Cos(angle), 17.32f - 0.5f * MathF.Sin(angle)), new Vector3(20f, 0.5f, 20f), tilt));
            world.Add(Brush.Box(new Vector3(0f, -0.5f, 120f), new Vector3(30f, 0.5f, 100f)));
            return world;
        }

        [Test]
        public void Snowball_RollsDownTheSlope_GrowsAndSpeedsUp()
        {
            BrushWorld world = Slope();
            var b = new SnowballBody { Position = new Vector3(0f, 19.5f, 2f), Radius = 0.8f };
            float best = 0f;
            for (int i = 0; i < 64 * 2; i++)
            {
                SnowballPhysics.Step(ref b, world, 1.6f, Dt);
                best = MathF.Max(best, b.Velocity.Length());
            }
            Assert.Greater(b.Position.Z, 15f, "it should roll a long way down in two seconds");
            Assert.Less(b.Position.Y, 12f, "and lose height");
            Assert.Greater(best, 8f, "speeding up as it goes");
            Assert.Greater(b.Radius, 0.85f, "growing as it rolls");
            Assert.LessOrEqual(b.Radius, 1.6f);
        }

        [Test]
        public void Snowball_OnTheFlat_SlowsDownAndComesToRest()
        {
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -0.5f, 0f), new Vector3(200f, 0.5f, 200f)));
            var b = new SnowballBody { Position = new Vector3(0f, 0.8f, 0f), Velocity = new Vector3(0f, 0f, 1f), Radius = 0.8f };
            for (int i = 0; i < 64 * 5; i++) SnowballPhysics.Step(ref b, world, 1.6f, Dt);
            Assert.Greater(b.StillTime, 1f, "a slow ball on the flat stops");
            Assert.Greater(b.Position.Y, 0.3f, "and stays on top of the ground");
        }

        [Test]
        public void Snowball_IsDeterministic()
        {
            BrushWorld world = Slope();
            var a = new SnowballBody { Position = new Vector3(1f, 19.5f, 2f), Radius = 0.8f };
            var c = a;
            for (int i = 0; i < 200; i++)
            {
                SnowballPhysics.Step(ref a, world, 1.6f, Dt);
                SnowballPhysics.Step(ref c, world, 1.6f, Dt);
            }
            Assert.AreEqual(a.Position, c.Position);
            Assert.AreEqual(a.Radius, c.Radius);
        }
    }
}
