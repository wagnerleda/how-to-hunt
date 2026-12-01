#nullable enable
using System;
using System.Numerics;
using HowToHunt.Sim.Collision;

namespace HowToHunt.Sim.Movement
{
    /// <summary>A rope to a partner, seen from one player for one tick (the Rope feature fills it in).</summary>
    public struct TetherLink
    {
        public bool Active;
        /// <summary>The partner's hull centre.</summary>
        public Vector3 Partner;
        public bool PartnerOnGround;
        public bool PartnerDucked;
        /// <summary>How much rope is out: climbing and hoisting take it in (down to MoveConfig.TetherMinLength).</summary>
        public float Length;
    }

    /// <summary>
    /// Two players roped together (owner, 2026-12-01: "hang on to another player so as not to fall, or to climb back
    /// up"). Applied to each player after their move, against where the partner is:
    /// <list type="bullet">
    /// <item>Slack rope: nothing.</item>
    /// <item>Taut, you in the air below your partner: you hang (pulled back onto the rope's length, no air steering);
    /// once the rope is taken all the way in, you are lifted over the edge.</item>
    /// <item>Taut, you on the ground with your partner hanging below: crouched, you hold them (and may back off slowly,
    /// hoisting them); standing, you are dragged toward the edge.</item>
    /// <item>Otherwise (both in the air, or both on the ground): a leash, each pulled back half the way.</item>
    /// </list>
    /// Deterministic and collision-aware (the pull is a hull trace), so prediction and the host agree up to where each
    /// thinks the partner is.
    /// </summary>
    public static class Tether
    {
        /// <summary>Feet this much lower than the partner's feet: below them (hanging off their rope).</summary>
        public const float BelowMargin = 0.25f;
        /// <summary>Over the edge after a hoist: sideways speed toward the partner, and how long before it can happen again.</summary>
        private const float MantleInward = 2.5f, MantleCooldown = 0.5f;
        private const float TautSlack = 0.05f;
        private const int PullBumps = 3;
        private const float MinPullForSpeed = 0.01f; // a pull smaller than this tells nothing about its direction

        /// <summary>Is this player hanging off the rope (in the air, below the partner, rope taut)?</summary>
        public static bool IsHanging(in MoveState s, in TetherLink t, MoveConfig cfg)
            => t.Active && !s.OnGround && Below(in s, in t, cfg) && Vector3.Distance(s.Position, t.Partner) >= t.Length - TautSlack;

        /// <summary>My feet lower than my partner's (a crouched partner's centre is lower, their feet are not).</summary>
        private static bool Below(in MoveState s, in TetherLink t, MoveConfig cfg)
            => s.Position.Y - cfg.Hull(s.Ducked).Y < PartnerFeet(in t, cfg) - BelowMargin;

        private static float PartnerFeet(in TetherLink t, MoveConfig cfg) => t.Partner.Y - cfg.Hull(t.PartnerDucked).Y;

        public static void Constrain(ref MoveState s, in TetherLink t, MoveConfig cfg, ICollisionWorld world)
        {
            s.Hanging = false;
            if (!t.Active || s.Mode == MoveMode.Noclip) return;
            Vector3 d = s.Position - t.Partner;
            // Just lifted over the edge (or off a climbing rope): the rope lets you go up and over for a moment, still
            // carrying you toward your partner (the face takes that speed away until your feet clear the lip).
            if (s.RopeCooldown > 0f && !s.OnGround)
            {
                Vector3 inward = FlatDir(-d);
                float along = s.Velocity.X * inward.X + s.Velocity.Z * inward.Z;
                if (along < MantleInward) s.Velocity += inward * (MantleInward - along);
                return;
            }
            float dist = d.Length();
            if (dist < 1e-4f) return;
            Vector3 n = d / dist; // from the partner toward me
            bool below = Below(in s, in t, cfg);
            if (dist <= t.Length)
            {
                // Slack. Still "hanging" when held just short of taut in mid-air below the partner (no steering, climbs).
                s.Hanging = !s.OnGround && below && dist >= t.Length - TautSlack;
                return;
            }
            float stretch = dist - t.Length;
            bool partnerHangs = !t.PartnerOnGround && PartnerFeet(in t, cfg) < s.Position.Y - cfg.Hull(s.Ducked).Y - BelowMargin;
            if (s.OnGround && partnerHangs)
            {
                // Taking a hanging partner's weight (their own constraint keeps them on the rope).
                Vector3 toward = FlatDir(-n);
                Vector3 flatVel = new Vector3(s.Velocity.X, 0f, s.Velocity.Z);
                if (s.Ducked)
                {
                    // Braced: you hold. Backing off slowly hoists them.
                    float away = -Vector3.Dot(flatVel, toward);
                    if (away > cfg.TetherHoistWalkSpeed) s.Velocity += toward * (away - cfg.TetherHoistWalkSpeed);
                }
                else
                {
                    // Standing: their weight drags you toward the edge.
                    float along = Vector3.Dot(flatVel, toward);
                    if (along < cfg.TetherDragSpeed) s.Velocity += toward * (cfg.TetherDragSpeed - along);
                }
                return;
            }
            // Pulled back onto the rope: all the way when the partner stands (hanging, or jumping off); half each when
            // both are in the air (falling together) or both on the ground (a leash).
            float share = !s.OnGround && t.PartnerOnGround ? 1f : 0.5f;
            // The pull slides along what it meets (hanging against a cliff, pulled up into it, you slide up the face).
            Vector3 half = cfg.Hull(s.Ducked);
            Vector3 move = -n * (stretch * share);
            Vector3 pos = s.Position;
            for (int bump = 0; bump < PullBumps && move.LengthSquared() > 1e-8f; bump++)
            {
                TraceResult tr = world.TraceBox(pos, pos + move, half);
                if (tr.StartSolid) break;
                pos = tr.EndPosition;
                if (!tr.Hit) break;
                move *= 1f - tr.Fraction;
                move -= Vector3.Dot(move, tr.Normal) * tr.Normal;
            }
            // The rope takes away the speed it holds back: along where it actually pulled (up a face it holds you
            // from sliding down it), and away from the partner.
            Vector3 pulled = pos - s.Position;
            s.Position = pos;
            float outward = Vector3.Dot(s.Velocity, n);
            if (outward > 0f) s.Velocity -= n * outward;
            float pulledLength = pulled.Length();
            if (pulledLength > MinPullForSpeed)
            {
                Vector3 p = pulled / pulledLength;
                float against = Vector3.Dot(s.Velocity, p);
                if (against < 0f) s.Velocity -= p * against;
            }
            if (!(!s.OnGround && below)) return;
            s.Hanging = true;
            // Taken all the way in (climbed, or hoisted by a braced partner): over the edge.
            if (t.Length <= cfg.TetherMinLength + 0.01f && s.RopeCooldown <= 0f)
            {
                s.Velocity = new Vector3(0f, cfg.TetherMantleSpeed, 0f) + FlatDir(-n) * MantleInward;
                s.RopeCooldown = MantleCooldown;
                s.Hanging = false;
            }
        }

        private static Vector3 FlatDir(Vector3 v)
        {
            v.Y = 0f;
            float l = v.Length();
            return l > 1e-5f ? v / l : Vector3.Zero;
        }
    }
}
