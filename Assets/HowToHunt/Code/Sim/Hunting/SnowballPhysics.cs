#nullable enable
using System;
using System.Numerics;
using HowToHunt.Sim.Collision;

namespace HowToHunt.Sim.Hunting
{
    /// <summary>A snowball or a block of an avalanche rolling down the mountain. Small, copyable, deterministic.</summary>
    public struct SnowballBody
    {
        public Vector3 Position; // centre
        public Vector3 Velocity;
        public float Radius;
        /// <summary>Seconds spent nearly still (it breaks up after a while).</summary>
        public float StillTime;
        public bool Grounded;
        /// <summary>Cosmetic roll, degrees.</summary>
        public float Roll;
    }

    /// <summary>
    /// Snowballs and avalanche blocks (owner, 2026-12-01: "snowballs and avalanches coming down to make it harder").
    /// Like <see cref="ItemPhysics"/> but made to roll: gravity on the slope pulls it down (the collision keeps only the
    /// part along the ground), little friction, a soft bounce off ledges, and it grows as it rolls. Same code and same
    /// world on every machine, so clients roll them from the spawn message.
    /// </summary>
    public static class SnowballPhysics
    {
        public const float Gravity = 20f;
        private const float Restitution = 0.25f;
        private const float RollFriction = 0.6f;    // m/s lost per second rolling
        private const float MaxSpeed = 26f;
        private const float GrowPerMetre = 0.015f;  // radius gained per metre rolled
        private const float HullShare = 0.7f;       // the collision box is a little inside the drawn ball
        public const float StillSpeed = 0.8f;

        public static void Step(ref SnowballBody b, ICollisionWorld world, float maxRadius, float dt)
        {
            b.Velocity.Y -= Gravity * dt;
            float h = b.Radius * HullShare;
            var half = new Vector3(h, h, h);
            Vector3 remaining = b.Velocity * dt;
            bool grounded = false;
            for (int bump = 0; bump < 3 && remaining.LengthSquared() > 1e-8f; bump++)
            {
                TraceResult tr = world.TraceBox(b.Position, b.Position + remaining, half);
                if (tr.StartSolid)
                {
                    b.Position.Y += 0.1f; // grew into the ground: climb out
                    break;
                }
                b.Position = tr.EndPosition;
                if (!tr.Hit) break;
                Vector3 n = tr.Normal;
                float into = Vector3.Dot(b.Velocity, n);
                if (into < 0f) b.Velocity -= (1f + (n.Y > 0.7f ? 0f : Restitution)) * into * n;
                if (n.Y > 0.3f) grounded = true;
                remaining *= 1f - tr.Fraction;
                remaining -= Vector3.Dot(remaining, n) * n;
            }
            bool rolling = grounded || b.Grounded; // a hop between two contacts still counts as rolling
            b.Grounded = grounded;
            float speed = b.Velocity.Length();
            if (grounded && speed > 0f)
            {
                float drop = RollFriction * dt;
                b.Velocity *= speed > drop ? (speed - drop) / speed : 0f;
            }
            if (speed > MaxSpeed) b.Velocity *= MaxSpeed / speed;
            float flat = new Vector3(b.Velocity.X, 0f, b.Velocity.Z).Length() * dt;
            if (rolling) b.Radius = MathF.Min(maxRadius, b.Radius + flat * GrowPerMetre);
            b.Roll += flat / MathF.Max(0.1f, b.Radius) * (180f / MathF.PI);
            b.StillTime = speed < StillSpeed ? b.StillTime + dt : 0f;
        }
    }
}
