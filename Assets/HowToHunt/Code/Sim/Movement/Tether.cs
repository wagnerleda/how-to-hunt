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
    /// <item>Taut, you below your partner (in the air, or gliding down the snow under the ledge): you are held (pulled
    /// back onto the rope's length; in the air, no steering); once the rope is taken all the way in, you are lifted over
    /// the edge.</item>
    /// <item>Taut, you on the ground with your partner below: crouched, you hold them (and may back off slowly, hoisting
    /// them); standing, you are dragged toward the edge.</item>
    /// <item>Otherwise (level with each other): a leash, each pulled back half the way.</item>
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
        // Hauled up but caught under the ledge (further than the rope by this much): set down beside the partner, this
        // far from their hull, this much above their feet, with ground within BesideGround below.
        private const float StuckSlack = 0.6f, BesideGap = 0.1f, BesideLift = 0.05f, BesideGround = 0.6f;

        /// <summary>Below the partner on the rope (feet lower than theirs), taut or not.</summary>
        public static bool IsBelow(in MoveState s, in TetherLink t, MoveConfig cfg) => t.Active && Below(in s, in t, cfg);

        /// <summary>Held by the rope: below the partner with the rope taut (in the air, or on the snow under the ledge).</summary>
        public static bool IsHeld(in MoveState s, in TetherLink t, MoveConfig cfg)
            => IsBelow(in s, in t, cfg) && Vector3.Distance(s.Position, t.Partner) >= t.Length - TautSlack;

        /// <summary>Hanging off the rope: held, in the air.</summary>
        public static bool IsHanging(in MoveState s, in TetherLink t, MoveConfig cfg) => !s.OnGround && IsHeld(in s, in t, cfg);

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
            bool partnerBelow = PartnerFeet(in t, cfg) < s.Position.Y - cfg.Hull(s.Ducked).Y - BelowMargin;
            if (s.OnGround && partnerBelow)
            {
                // Taking the weight of a partner below you, hanging or sliding (their own constraint keeps them on the rope).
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
            // Pulled back onto the rope: all the way toward a partner standing above you (or one you jumped away from);
            // half each when both are in the air (falling together) or level on the ground (a leash).
            float share = below ? (t.PartnerOnGround ? 1f : 0.5f) : (!s.OnGround && t.PartnerOnGround ? 1f : 0.5f);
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
            if (!below) return;
            s.Hanging = !s.OnGround;
            // Taken all the way in (climbed, or hoisted by a braced partner): over the edge.
            // (Only against a partner standing on something: two falling together just fall.)
            if (t.Length <= cfg.TetherMinLength + 0.01f && s.RopeCooldown <= 0f && t.PartnerOnGround)
            {
                // Still well short of them: caught under the ledge they stand on. Hauled up beside them.
                if (Vector3.Distance(s.Position, t.Partner) > t.Length + StuckSlack && TryBeside(ref s, in t, cfg, world))
                {
                    s.RopeCooldown = MantleCooldown;
                    s.Hanging = false;
                    return;
                }
                s.Velocity = new Vector3(0f, cfg.TetherMantleSpeed, 0f) + FlatDir(-n) * MantleInward;
                s.RopeCooldown = MantleCooldown;
                s.Hanging = false;
            }
        }

        /// <summary>
        /// Stand the hauled-up player next to the partner (the side facing them first, then the far side, then left and
        /// right): a spot where the hull fits with ground just under it. False if there is none.
        /// </summary>
        private static bool TryBeside(ref MoveState s, in TetherLink t, MoveConfig cfg, ICollisionWorld world)
        {
            Vector3 half = cfg.Hull(false);
            Vector3 toMe = FlatDir(s.Position - t.Partner);
            if (toMe.LengthSquared() < 0.5f) toMe = Vector3.UnitZ;
            var side = new Vector3(toMe.Z, 0f, -toMe.X);
            float feet = PartnerFeet(in t, cfg);
            float gap = 2f * half.X + BesideGap;
            for (int k = 0; k < 4; k++)
            {
                Vector3 dir = k == 0 ? toMe : k == 1 ? -toMe : k == 2 ? side : -side;
                var spot = new Vector3(t.Partner.X + dir.X * gap, feet + half.Y + BesideLift, t.Partner.Z + dir.Z * gap);
                if (world.TraceBox(spot, spot, half).StartSolid) continue;
                TraceResult down = world.TraceBox(spot, spot - new Vector3(0f, BesideGround, 0f), half);
                if (!down.Hit || down.StartSolid || down.Normal.Y < cfg.StandableNormalY) continue;
                s.Position = down.EndPosition;
                s.Velocity = Vector3.Zero;
                s.Ducked = false;
                return true;
            }
            return false;
        }

        private static Vector3 FlatDir(Vector3 v)
        {
            v.Y = 0f;
            float l = v.Length();
            return l > 1e-5f ? v / l : Vector3.Zero;
        }
    }
}
