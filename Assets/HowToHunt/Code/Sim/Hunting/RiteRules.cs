#nullable enable
using System;
using System.Numerics;
using HowToHunt.Sim.Collision;

namespace HowToHunt.Sim.Hunting
{
    /// <summary>Where the Yeti's rite stands (the summit's boss fight, owner 2026-12-01).</summary>
    public enum RitePhase : byte
    {
        /// <summary>Waiting by its pyramid; a hunter wakes it at the pyramid (or by hurting it).</summary>
        Dormant,
        /// <summary>Rising, roaring: the fight starts in a moment.</summary>
        Waking,
        /// <summary>It fights on the ice (and throws its storm at you): lure it onto a jaw trap.</summary>
        Hunt,
        /// <summary>Caught in a jaw trap: its heart is bare.</summary>
        Trapped,
        /// <summary>On top of its pyramid drawing the storm in: hide behind a pillar before the blizzard roar.</summary>
        Roar,
        /// <summary>On top of its pyramid while its ice guardians fight for it; then the sacred fire.</summary>
        Guardians,
        /// <summary>Dead: back after its spawner's respawn time.</summary>
        Fallen,
    }

    /// <summary>
    /// The pure rules of the Yeti's rite (the summit's boss fight, owner 2026-12-01, after a famous boss fight: a
    /// pyramid in a ring of pillars, a heart bared by traps, waves of adds between phases). Deterministic, no allocations.
    /// </summary>
    public static class RiteRules
    {
        /// <summary>Phase gates: the fight stops twice on the way down (at two thirds and one third of its health).</summary>
        public const int Gates = 2;

        /// <summary>
        /// The health the Yeti can't be brought below until the next phase has been fought (0: the last third, no gate).
        /// </summary>
        public static float GateHealth(float maxHealth, int gatesPassed)
            => gatesPassed >= Gates ? 0f : maxHealth * (Gates - gatesPassed) / (Gates + 1f);

        /// <summary>Has it reached its gate (the guardians come)?</summary>
        public static bool AtGate(float health, float maxHealth, int gatesPassed)
            => gatesPassed < Gates && health <= GateHealth(maxHealth, gatesPassed) + 0.01f;

        /// <summary>
        /// What a hit on the Yeti is multiplied by: nothing while it is out of reach on its pyramid, a little through its
        /// hide (<paramref name="hide"/>), a lot on its bared heart (<paramref name="heart"/>); spread over the hunters who
        /// woke it (each extra one adds <paramref name="perHunter"/> of its health).
        /// </summary>
        public static float DamageScale(bool perched, bool exposed, int hunters, float hide, float heart, float perHunter)
        {
            if (perched) return 0f;
            float health = 1f + MathF.Max(0f, perHunter) * Math.Max(0, hunters - 1);
            return (exposed ? heart : hide) / health;
        }

        /// <summary>
        /// Is a line from <paramref name="from"/> to <paramref name="to"/> blocked (a pillar between the Yeti and you)?
        /// The last few centimetres don't count (the hunter's own ground).
        /// </summary>
        public static bool Covered(ICollisionWorld world, Vector3 from, Vector3 to)
        {
            TraceResult tr = world.TraceBox(from, to, Vector3.Zero);
            return tr.Hit && !tr.StartSolid && tr.Fraction < 0.97f;
        }

        /// <summary>
        /// Where a falling block of ice is, <paramref name="t"/> seconds after it let go <paramref name="height"/> m above
        /// <paramref name="target"/> (falling from rest under <paramref name="gravity"/>; it lands at <see cref="FallSeconds"/>).
        /// </summary>
        public static Vector3 FallingAt(Vector3 target, float height, float gravity, float t)
        {
            float drop = 0.5f * gravity * t * t;
            return target + new Vector3(0f, MathF.Max(0f, height - drop), 0f);
        }

        public static float FallSeconds(float height, float gravity) => MathF.Sqrt(2f * MathF.Max(0f, height) / MathF.Max(0.01f, gravity));

        /// <summary>Feet within a ring on the ground (a frost zone, an ice block's landing): horizontally inside, roughly at its height.</summary>
        public static bool InRing(Vector3 center, float radius, Vector3 feet, float height)
        {
            float dx = feet.X - center.X, dz = feet.Z - center.Z;
            return dx * dx + dz * dz <= radius * radius && MathF.Abs(feet.Y - center.Y) <= height;
        }

        /// <summary>Is the Yeti's feet on a set jaw trap?</summary>
        public static bool OnTrap(Vector3 trap, Vector3 yetiFeet, float radius) => InRing(trap, radius, yetiFeet, 1.5f);

        /// <summary>A leap's height above the straight line between its ends, at <paramref name="u"/> (0..1) of the way.</summary>
        public static Vector3 LeapAt(Vector3 from, Vector3 to, float arc, float u)
        {
            u = Math.Clamp(u, 0f, 1f);
            return Vector3.Lerp(from, to, u) + new Vector3(0f, 4f * arc * u * (1f - u), 0f);
        }
    }
}
