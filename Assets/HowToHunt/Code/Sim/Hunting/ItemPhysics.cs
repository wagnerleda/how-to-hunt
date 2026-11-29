#nullable enable
using System;
using System.Numerics;
using HowToHunt.Sim.Collision;

namespace HowToHunt.Sim.Hunting
{
    /// <summary>A thrown, dropped or flung item (carcass, catch). Small, copyable, deterministic.</summary>
    public struct ItemBody
    {
        public Vector3 Position; // centre
        public Vector3 Velocity;
        public bool Resting;
        /// <summary>Visual spin while airborne, degrees (cosmetic, but deterministic too).</summary>
        public float Spin;
    }

    /// <summary>
    /// Item motion against the brush world: gravity, bounces that lose most of their energy, friction on the ground,
    /// and a rest state so settled items cost nothing. Same code and same world on every machine, so clients
    /// simulate thrown items themselves from the spawn message.
    /// </summary>
    public static class ItemPhysics
    {
        public const float Gravity = 20f;
        private const float Restitution = 0.12f;  // carcasses thud, they don't bounce
        private const float GroundFriction = 13f; // speed lost per second on the ground (m/s per s): rolls a little, not away (Phase 3.5)
        private const float RestSpeed = 0.9f;
        private const float ImpactGrip = 0.55f;  // share of sliding speed lost when it lands
        private const float RollDegreesPerMetre = 140f; // cosmetic roll while sliding on the ground
        // On snow or ice that isn't flat (owner, 2026-11-29: a goat killed on the slopes must slide down to where you can
        // get it): little friction and no settling until the slope flattens out.
        private const float SnowFriction = 1.2f;
        private const float SnowFlatNormalY = 0.97f;

        public static void Step(ref ItemBody b, ICollisionWorld world, Vector3 halfExtents, float dt)
        {
            if (b.Resting) return;
            b.Velocity.Y -= Gravity * dt;
            Vector3 remaining = b.Velocity * dt;
            bool grounded = false;
            bool snowSlope = false;
            for (int bump = 0; bump < 3 && remaining.LengthSquared() > 1e-8f; bump++)
            {
                TraceResult tr = world.TraceBox(b.Position, b.Position + remaining, halfExtents);
                if (tr.StartSolid)
                {
                    // Spawned overlapping something (thrown point-blank into a wall): pop up and stop.
                    b.Position.Y += 0.05f;
                    b.Velocity = Vector3.Zero;
                    return;
                }
                b.Position = tr.EndPosition;
                if (!tr.Hit) break;
                Vector3 n = tr.Normal;
                float into = Vector3.Dot(b.Velocity, n);
                if (into < 0f)
                {
                    b.Velocity -= (1f + Restitution) * into * n;
                    // Landing on the ground: the body grips and loses most of its sliding speed at once (a carcass
                    // thuds down, it doesn't skate). Walls only bounce.
                    if (n.Y > 0.7f && into < -1f) b.Velocity -= (b.Velocity - Vector3.Dot(b.Velocity, n) * n) * ImpactGrip;
                }
                if (n.Y > 0.7f) grounded = true;
                if ((tr.Surface & (SurfaceFlags.Snow | SurfaceFlags.Ice)) != 0 && n.Y < SnowFlatNormalY) snowSlope = true;
                remaining = (remaining * (1f - tr.Fraction));
                remaining -= Vector3.Dot(remaining, n) * n;
            }
            if (grounded)
            {
                var flat = new Vector3(b.Velocity.X, 0f, b.Velocity.Z);
                float speed = flat.Length();
                float drop = (snowSlope ? SnowFriction : GroundFriction) * dt;
                flat = speed > drop ? flat * ((speed - drop) / speed) : Vector3.Zero;
                b.Velocity = new Vector3(flat.X, b.Velocity.Y, flat.Z);
                if (!snowSlope && b.Velocity.Length() < RestSpeed)
                {
                    b.Velocity = Vector3.Zero;
                    b.Resting = true;
                }
            }
            // Tumble in the air; on the ground it rolls a little with its speed as it slows to a stop.
            if (!b.Resting && !grounded) b.Spin += 540f * dt * MathF.Min(1f, b.Velocity.Length() / 6f);
            else if (!b.Resting) b.Spin += RollDegreesPerMetre * dt * new Vector3(b.Velocity.X, 0f, b.Velocity.Z).Length();
        }
    }
}
