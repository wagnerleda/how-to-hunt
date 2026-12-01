using System.Numerics;
using HowToHunt.Sim.Collision;
using HowToHunt.Sim.Hunting;
using HowToHunt.Sim.Movement;
using NUnit.Framework;

namespace HowToHunt.Tests
{
    /// <summary>
    /// The Yeti's rite (owner, 2026-12-01): phase gates, its hide and bared heart, the pillars' shelter from its blizzard
    /// roar, falling ice, and the frozen and chilled hunters its storm leaves behind.
    /// </summary>
    public class RiteTests
    {
        private const float Dt = 1f / 64f;

        [Test]
        public void Gates_HoldItAtTwoThirdsThenOneThird()
        {
            Assert.AreEqual(6000f, RiteRules.GateHealth(9000f, 0), 0.01f);
            Assert.AreEqual(3000f, RiteRules.GateHealth(9000f, 1), 0.01f);
            Assert.AreEqual(0f, RiteRules.GateHealth(9000f, 2), "no gate in the last third");
            Assert.IsTrue(RiteRules.AtGate(6000f, 9000f, 0));
            Assert.IsFalse(RiteRules.AtGate(6100f, 9000f, 0));
            Assert.IsFalse(RiteRules.AtGate(1f, 9000f, 2), "the last third runs to the end");
        }

        [Test]
        public void Hide_TurnsMostOfAHit_HeartTakesMore_PerchedNothing()
        {
            Assert.AreEqual(0.2f, RiteRules.DamageScale(false, false, 1, 0.2f, 4f, 0.6f), 1e-5f);
            Assert.AreEqual(4f, RiteRules.DamageScale(false, true, 1, 0.2f, 4f, 0.6f), 1e-5f);
            Assert.AreEqual(4f / 2.2f, RiteRules.DamageScale(false, true, 3, 0.2f, 4f, 0.6f), 1e-4f, "three hunters: 2.2 times its health");
            Assert.AreEqual(0f, RiteRules.DamageScale(true, true, 1, 0.2f, 4f, 0.6f), "out of reach on its pyramid");
        }

        [Test]
        public void Pillar_SheltersFromTheRoar()
        {
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -0.5f, 0f), new Vector3(60f, 0.5f, 60f)));  // the ice
            world.Add(Brush.Box(new Vector3(0f, 3.5f, 17f), new Vector3(1.2f, 3.5f, 1.2f)));  // a 7 m pillar 17 m out
            var chest = new Vector3(0f, 3.2f + 2.2f, 0f); // the Yeti on its pyramid
            Assert.IsTrue(RiteRules.Covered(world, chest, new Vector3(0f, 0.95f, 19f)), "right behind the pillar");
            Assert.IsTrue(RiteRules.Covered(world, chest, new Vector3(0.4f, 0.95f, 30f)), "far behind it, in its shadow");
            Assert.IsFalse(RiteRules.Covered(world, chest, new Vector3(5f, 0.95f, 19f)), "beside it: seen");
            Assert.IsFalse(RiteRules.Covered(world, chest, new Vector3(0f, 0.95f, 12f)), "in front of it: seen");
        }

        [Test]
        public void Ice_FallsFromItsHeightOntoTheTarget()
        {
            var target = new Vector3(3f, 1f, -2f);
            float fall = RiteRules.FallSeconds(16f, 20f);
            Assert.AreEqual(target.Y + 16f, RiteRules.FallingAt(target, 16f, 20f, 0f).Y, 1e-4f);
            Assert.AreEqual(target.Y, RiteRules.FallingAt(target, 16f, 20f, fall).Y, 1e-3f);
            Assert.IsTrue(RiteRules.InRing(target, 1.8f, target + new Vector3(1.2f, 0.4f, 0.8f), 2.5f));
            Assert.IsFalse(RiteRules.InRing(target, 1.8f, target + new Vector3(2f, 0f, 0f), 2.5f));
        }

        [Test]
        public void Leap_ArcsAndLands()
        {
            var a = new Vector3(0f, 0f, -7f);
            var b = new Vector3(0f, 3.2f, 0f);
            Assert.AreEqual(a, RiteRules.LeapAt(a, b, 3f, 0f));
            Assert.AreEqual(b, RiteRules.LeapAt(a, b, 3f, 1f));
            Assert.Greater(RiteRules.LeapAt(a, b, 3f, 0.5f).Y, (a.Y + b.Y) * 0.5f + 2.9f);
        }

        private static BrushWorld Floor()
        {
            var world = new BrushWorld();
            world.Add(Brush.Box(new Vector3(0f, -0.5f, 0f), new Vector3(100f, 0.5f, 100f)));
            return world;
        }

        private static MoveState Standing(MoveConfig cfg) => new MoveState { Position = new Vector3(0f, cfg.HullHalfExtents.Y + 0.01f, 0f), OnGround = true };

        [Test]
        public void Frozen_CantWalkOrJump_ThenThaws()
        {
            var cfg = new MoveConfig();
            BrushWorld world = Floor();
            MoveState s = Standing(cfg);
            s.FrozenTime = 1f;
            var run = new MoveCmd { Forward = 1f, Buttons = MoveButtons.Jump };
            for (int i = 0; i < 48; i++) PlayerMove.Step(ref s, in run, cfg, world, Dt); // 0.75 s
            Assert.Less(new Vector2(s.Position.X, s.Position.Z).Length(), 0.01f, "held fast");
            Assert.Less(s.Position.Y, cfg.HullHalfExtents.Y + 0.05f, "no jump");
            var walk = new MoveCmd { Forward = 1f };
            for (int i = 0; i < 64; i++) PlayerMove.Step(ref s, in walk, cfg, world, Dt);
            Assert.AreEqual(0f, s.FrozenTime);
            Assert.Greater(new Vector2(s.Position.X, s.Position.Z).Length(), 1f, "thawed, walking again");
        }

        [Test]
        public void Chilled_IsMuchSlower()
        {
            var cfg = new MoveConfig();
            BrushWorld world = Floor();
            MoveState warm = Standing(cfg), cold = Standing(cfg);
            cold.ChillTime = 5f;
            var walk = new MoveCmd { Forward = 1f };
            for (int i = 0; i < 128; i++)
            {
                PlayerMove.Step(ref warm, in walk, cfg, world, Dt);
                PlayerMove.Step(ref cold, in walk, cfg, world, Dt);
            }
            float w = new Vector2(warm.Position.X, warm.Position.Z).Length(), c = new Vector2(cold.Position.X, cold.Position.Z).Length();
            Assert.Less(c, w * (cfg.ChillSlowFactor + 0.08f), $"chilled {c:0.0} m vs warm {w:0.0} m");
            Assert.Greater(cold.ChillTime, 2.9f);
        }

        [Test]
        public void RiteRulesAndFrozenMovement_DoNotAllocate()
        {
            var cfg = new MoveConfig();
            BrushWorld world = Floor();
            world.Add(Brush.Box(new Vector3(0f, 3.5f, 17f), new Vector3(1.2f, 3.5f, 1.2f)));
            MoveState s = Standing(cfg);
            var walk = new MoveCmd { Forward = 1f };
            var chest = new Vector3(0f, 5.4f, 0f);
            RiteRules.Covered(world, chest, new Vector3(0f, 1f, 20f));
            PlayerMove.Step(ref s, in walk, cfg, world, Dt);
            AllocationAssert.None(() =>
            {
                for (int i = 0; i < 300; i++)
                {
                    s.FrozenTime = i % 2 == 0 ? 0.1f : 0f;
                    s.ChillTime = 0.2f;
                    PlayerMove.Step(ref s, in walk, cfg, world, Dt);
                    RiteRules.Covered(world, chest, new Vector3(i * 0.01f, 1f, 20f));
                    RiteRules.FallingAt(chest, 16f, 20f, i * 0.01f);
                    RiteRules.DamageScale(false, i % 3 == 0, 2, 0.2f, 4f, 0.6f);
                    RiteRules.AtGate(5000f, 9000f, 1);
                }
            });
        }
    }
}
