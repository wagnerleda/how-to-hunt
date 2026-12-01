#nullable enable
using System;
using System.Numerics;
using HowToHunt.Sim.Collision;

namespace HowToHunt.Sim.Hunting
{
    public enum PreyAiState : byte { Idle, Wander, Flee, Stunned, Captured, Dead, Chase, Attack, Slam, Pounce }

    /// <summary>What an aggressive animal's tick ended with (the caller hurts whoever it reaches).</summary>
    public enum PreyStrike : byte
    {
        None,
        /// <summary>A swipe (or the landing of a pounce): hunters in reach in front of it (<see cref="PreyBrain.StrikeReaches"/>).</summary>
        Swipe,
        /// <summary>A ground slam: every hunter on the ground around it (<see cref="PreyBrain.SlamReaches"/>).</summary>
        Slam,
    }

    /// <summary>Does this animal fight back? (Bosses and boars; everything else only flees.)</summary>
    public enum PreyAggression : byte
    {
        /// <summary>Flees, never attacks.</summary>
        None,
        /// <summary>Flees like any prey, but charges whoever hurts it for a while (a boar).</summary>
        WhenHurt,
        /// <summary>Charges any hunter it can reach from its home (a boss guarding its den).</summary>
        Always,
    }

    /// <summary>Behavior profile numbers (from content).</summary>
    public struct PreyBehavior
    {
        public float WalkSpeed;
        public float FleeSpeed;
        public float FleeRadius;
        public float CalmDownSeconds;
        public float HomeRadius;
        public float StunSeconds;
        public Vector3 HalfExtents;
        /// <summary>Seconds of full-speed flight before tiring (0 = never tires).</summary>
        public float StaminaSeconds;
        /// <summary>Flee speed once tired: below a running player, so a chase pays off.</summary>
        public float TiredSpeed;
        /// <summary>Flees from a player it can see this far away (clear line of sight). 0 = only the close FleeRadius.</summary>
        public float SightRange;
        /// <summary>Flees from gunshots heard within this distance (0 = unbothered: predators, deaf prey).</summary>
        public float HearingRange;

        // Aggression (bosses, boars). Ignored when Aggression is None.
        public PreyAggression Aggression;
        /// <summary>Always-aggressive animals charge a hunter this close (m).</summary>
        public float AggroRange;
        /// <summary>Never chases a hunter further than this from its home: lead it away and it gives up and goes back.</summary>
        public float LeashRadius;
        /// <summary>A hit lands on hunters within this distance in front of it (m).</summary>
        public float AttackRange;
        /// <summary>The visible wind-up before a strike (s): long enough to dodge.</summary>
        public float AttackWindup;
        /// <summary>Pause after a strike before the next (s).</summary>
        public float AttackCooldown;
        public float ChargeSpeed;
        /// <summary>How long a hurt WhenHurt animal keeps charging (s).</summary>
        public float ProvokeSeconds;

        // Boss moves (0 = never). ADR 0014.
        public float MaxHealth;
        /// <summary>Every Nth strike is a ground slam instead of a swipe (0 = never).</summary>
        public int SlamEvery;
        /// <summary>A slam hits every hunter on the ground this close, all around (m).</summary>
        public float SlamRadius;
        /// <summary>The slam's wind-up (s): longer than a swipe's, time to get away or jump.</summary>
        public float SlamWindup;
        /// <summary>A hunter whose feet are this far above the animal's when it lands (jumping) is not hit (m).</summary>
        public float SlamDodgeHeight;
        /// <summary>Leaps at a hunter between ~1.6x its attack range and this far (m). 0 = never pounces.</summary>
        public float PounceRange;
        public float PounceSpeed;
        /// <summary>The crouch before a pounce (s): the cue to sidestep.</summary>
        public float PounceWindup;
        public float PounceCooldown;
        /// <summary>Below this share of its health it is enraged (0 = never): quicker strikes, faster charge.</summary>
        public float EnrageBelow;
        /// <summary>Enraged: wind-ups and pauses x this (below 1 is quicker).</summary>
        public float EnrageTempo;
        /// <summary>Enraged: charge and pounce speed x this.</summary>
        public float EnrageSpeed;
        /// <summary>
        /// Never further than this from home, whatever it does (0 = no limit): a boss on a ledge-less summit (the Yeti,
        /// 2026-12-01) charges to the lip and stops there instead of running off the top.
        /// </summary>
        public float ArenaRadius;
    }

    /// <summary>Everything the host simulates for one ground prey. Small, copyable, deterministic.</summary>
    public struct PreyState
    {
        public Vector3 Position;   // feet
        public float Yaw;
        public Vector3 Home;
        public PreyAiState Ai;
        public float Timer;
        public float Health;
        public uint Rng;
        public Vector3 MoveDir;
        public float LastThreatTime;
        public float Speed;        // current horizontal speed (animation)
        public float Stamina;      // seconds of sprint left
        public float JinkTimer;    // seconds until the next sharp turn while fleeing
        public Vector3 Knock;      // horizontal shove from a hit, m/s, fades quickly
        public float SlowTime;     // seconds left slowed by a thrown item
        public float SlowFactor;   // speed multiplier meanwhile
        public float ProvokedUntil; // time: a WhenHurt animal charges until then
        public float Cooldown;      // seconds until it may strike again
        public float PounceCooldown; // seconds until it may pounce again
        public bool Lunging;        // in a pounce: in the air (false: still crouched)
        public int Strikes;         // strikes since it spawned (every SlamEvery-th is a slam)
    }

    /// <summary>
    /// Cheap bounded prey AI: idle, wander near home, flee from the nearest player, stunned when hit.
    /// Moves with box traces against the brush world and snaps to the ground. Pure and deterministic.
    /// </summary>
    public static class PreyBrain
    {
        private const float Gravity = 20f;
        private const float StepHeight = 0.45f;
        private const float SpawnDropHeight = 8f; // m: spawns search this far above and below for ground
        private const float KnockDrag = 7f;       // per second
        private const float KnockStopSpeed = 0.1f;

        public static void Step(ref PreyState s, in PreyBehavior b, Vector3 nearestThreat, bool hasThreat, ICollisionWorld world, float time, float dt)
            => Step(ref s, in b, nearestThreat, hasThreat, false, world, time, dt);

        /// <param name="seesThreat">The prey has spotted the threat (see <see cref="CanSee"/>): flee even beyond FleeRadius.</param>
        public static void Step(ref PreyState s, in PreyBehavior b, Vector3 nearestThreat, bool hasThreat, bool seesThreat, ICollisionWorld world, float time, float dt)
        {
            if (s.Ai == PreyAiState.Dead || s.Ai == PreyAiState.Captured) return;

            float threatDist = hasThreat ? Horizontal(nearestThreat - s.Position).Length() : float.MaxValue;
            if (s.Ai == PreyAiState.Stunned)
            {
                s.Timer -= dt;
                if (s.Timer <= 0f) Enter(ref s, PreyAiState.Flee, 2f);
            }
            else if (threatDist < b.FleeRadius || (hasThreat && seesThreat))
            {
                s.LastThreatTime = time;
                if (s.Ai != PreyAiState.Flee) Enter(ref s, PreyAiState.Flee, b.CalmDownSeconds);
                Vector3 away = Horizontal(s.Position - nearestThreat);
                s.JinkTimer -= dt;
                if (away.LengthSquared() > 1e-4f && s.JinkTimer <= 0f)
                {
                    // Jink: a sharp turn every second or so (left or right of straight away), so chases need aim and speed.
                    float side = Rand01(ref s.Rng) < 0.5f ? -1f : 1f;
                    s.MoveDir = Rotate(Vector3.Normalize(away), side * (0.35f + Rand01(ref s.Rng) * 0.45f));
                    s.JinkTimer = 0.7f + Rand01(ref s.Rng) * 0.6f;
                }
            }

            switch (s.Ai)
            {
                case PreyAiState.Idle:
                    s.Speed = 0f;
                    s.Timer -= dt;
                    if (s.Timer <= 0f)
                    {
                        Enter(ref s, PreyAiState.Wander, 1.5f + Rand01(ref s.Rng) * 2.5f);
                        float angle = Rand01(ref s.Rng) * MathF.PI * 2f;
                        s.MoveDir = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
                        Vector3 toHome = Horizontal(s.Home - s.Position);
                        if (toHome.Length() > b.HomeRadius) s.MoveDir = Vector3.Normalize(toHome);
                    }
                    break;
                case PreyAiState.Wander:
                    s.Speed = b.WalkSpeed;
                    s.Timer -= dt;
                    if (s.Timer <= 0f) Enter(ref s, PreyAiState.Idle, 1f + Rand01(ref s.Rng) * 2.5f);
                    break;
                case PreyAiState.Flee:
                    // Sprint faster than anyone can run, then tire: runners lose them, bunny hoppers catch them.
                    if (b.StaminaSeconds > 0f) s.Stamina -= dt;
                    s.Speed = b.StaminaSeconds <= 0f || s.Stamina > 0f ? b.FleeSpeed : b.TiredSpeed;
                    if (time - s.LastThreatTime > b.CalmDownSeconds) Enter(ref s, PreyAiState.Idle, 0.5f);
                    break;
                case PreyAiState.Stunned:
                    s.Speed = 0f;
                    break;
            }

            if (s.SlowTime > 0f)
            {
                s.Speed *= s.SlowFactor;
                s.SlowTime = MathF.Max(0f, s.SlowTime - dt);
            }

            if (s.Ai != PreyAiState.Flee && b.StaminaSeconds > 0f) s.Stamina = MathF.Min(b.StaminaSeconds, s.Stamina + dt * 0.5f);

            Move(ref s, b, world, dt);
        }

        public static void Stun(ref PreyState s, in PreyBehavior b) => Enter(ref s, PreyAiState.Stunned, b.StunSeconds);

        /// <summary>Hurt by a hunter: an aggressive animal turns on them (WhenHurt animals for ProvokeSeconds).</summary>
        public static void Provoke(ref PreyState s, in PreyBehavior b, float time)
        {
            if (b.Aggression == PreyAggression.None || s.Ai == PreyAiState.Dead || s.Ai == PreyAiState.Captured) return;
            s.ProvokedUntil = MathF.Max(s.ProvokedUntil, time + MathF.Max(b.ProvokeSeconds, b.CalmDownSeconds));
        }

        /// <summary>
        /// One tick for an animal that fights back. <paramref name="target"/> is the nearest hunter still standing.
        /// It charges while the target is in reach of its home (always-aggressive: within AggroRange; WhenHurt: while
        /// provoked), winds up when close, then strikes: returns the strike on its tick, and the caller hurts whoever it
        /// reaches (a swipe: within AttackRange in front; a slam: everyone on the ground around it). Bosses also pounce at
        /// hunters kiting them at mid range, and quicken when enraged. Past its leash it walks home. Otherwise it behaves like
        /// any prey (WhenHurt animals still flee; always-aggressive ones never do). Deterministic, no allocations.
        /// </summary>
        public static PreyStrike StepAggressive(ref PreyState s, in PreyBehavior b, Vector3 target, bool hasTarget, bool seesTarget, ICollisionWorld world, float time, float dt)
        {
            if (s.Ai == PreyAiState.Dead || s.Ai == PreyAiState.Captured) return PreyStrike.None;
            s.Cooldown = MathF.Max(0f, s.Cooldown - dt);
            s.PounceCooldown = MathF.Max(0f, s.PounceCooldown - dt);
            if (s.SlowTime > 0f) s.SlowTime = MathF.Max(0f, s.SlowTime - dt);

            if (s.Ai == PreyAiState.Stunned)
            {
                s.Lunging = false;
                s.Timer -= dt;
                if (s.Timer <= 0f) Enter(ref s, PreyAiState.Chase, 0f);
                s.Speed = 0f;
                Move(ref s, b, world, dt);
                return PreyStrike.None;
            }

            // Enraged (a boss low on health): quicker wind-ups and pauses, a faster charge.
            bool enraged = IsEnraged(in s, in b);
            float tempo = enraged ? b.EnrageTempo : 1f;
            float pace = enraged ? b.EnrageSpeed : 1f;

            Vector3 toTarget = hasTarget ? Horizontal(target - s.Position) : Vector3.Zero;
            float dist = toTarget.Length();
            bool inLeash = hasTarget && Horizontal(target - s.Home).Length() <= b.LeashRadius;
            bool provoked = time < s.ProvokedUntil;
            bool engage = inLeash && (provoked || (b.Aggression == PreyAggression.Always && dist <= b.AggroRange));

            if (!engage)
            {
                s.Lunging = false;
                bool fighting = s.Ai == PreyAiState.Chase || s.Ai == PreyAiState.Attack || s.Ai == PreyAiState.Slam || s.Ai == PreyAiState.Pounce;
                if (fighting)
                {
                    // Lost the fight (target out of reach, down or gone): head home before anything else.
                    s.ProvokedUntil = 0f;
                    Vector3 home = Horizontal(s.Home - s.Position);
                    if (home.Length() > HomeArrival)
                    {
                        s.Ai = PreyAiState.Chase;
                        s.MoveDir = Vector3.Normalize(home);
                        s.Speed = b.WalkSpeed * ReturnSpeedFactor;
                        Move(ref s, b, world, dt);
                        if (Horizontal(s.Home - s.Position).Length() > HomeArrival) return PreyStrike.None;
                    }
                    Enter(ref s, PreyAiState.Idle, 1f);
                    return PreyStrike.None;
                }
                // Calm: graze and wander like any prey. A boss holds its ground; a boar still runs from hunters.
                bool flees = b.Aggression == PreyAggression.WhenHurt;
                Step(ref s, in b, target, flees && hasTarget, flees && seesTarget, world, time, dt);
                return PreyStrike.None;
            }

            s.LastThreatTime = time;
            if (s.Ai == PreyAiState.Pounce && s.Lunging)
            {
                // In the air: straight along the line it chose, no steering; lands on the target or at the end of the leap.
                s.Speed = b.PounceSpeed * pace;
                s.Timer -= dt;
                Move(ref s, b, world, dt);
                if (s.Timer > 0f && Horizontal(target - s.Position).Length() > b.AttackRange * PounceLandShare) return PreyStrike.None;
                s.Lunging = false;
                Enter(ref s, PreyAiState.Chase, 0f);
                s.Cooldown = b.AttackCooldown * tempo;
                s.PounceCooldown = b.PounceCooldown;
                s.Strikes++;
                return PreyStrike.Swipe;
            }

            if (dist > 1e-3f) s.MoveDir = toTarget / dist;
            if (s.Ai == PreyAiState.Attack || s.Ai == PreyAiState.Slam || s.Ai == PreyAiState.Pounce)
            {
                // Winding up: rooted, turning to follow the target, then the strike (or the leap).
                s.Speed = 0f;
                s.Yaw = LerpAngle(s.Yaw, MathF.Atan2(s.MoveDir.X, s.MoveDir.Z) * 180f / MathF.PI, MathF.Min(1f, dt * AttackTurnRate));
                s.Timer -= dt;
                Move(ref s, b, world, dt);
                if (s.Timer > 0f) return PreyStrike.None;
                if (s.Ai == PreyAiState.Pounce)
                {
                    // Leap along its facing, far enough to reach where the target stands now and a little past it.
                    float yaw = s.Yaw * MathF.PI / 180f;
                    s.MoveDir = new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
                    s.Lunging = true;
                    s.Timer = MathF.Min(b.PounceRange, dist + b.AttackRange) / MathF.Max(0.1f, b.PounceSpeed * pace);
                    return PreyStrike.None;
                }
                PreyStrike strike = s.Ai == PreyAiState.Slam ? PreyStrike.Slam : PreyStrike.Swipe;
                Enter(ref s, PreyAiState.Chase, 0f);
                s.Cooldown = b.AttackCooldown * tempo * (strike == PreyStrike.Slam ? SlamRecoveryFactor : 1f);
                s.Strikes++;
                return strike;
            }

            s.Ai = PreyAiState.Chase;
            if (dist <= b.AttackRange && s.Cooldown <= 0f)
            {
                bool slam = b.SlamEvery > 0 && (s.Strikes + 1) % b.SlamEvery == 0;
                Enter(ref s, slam ? PreyAiState.Slam : PreyAiState.Attack, (slam ? b.SlamWindup : b.AttackWindup) * tempo);
                s.Speed = 0f;
                Move(ref s, b, world, dt);
                return PreyStrike.None;
            }
            if (b.PounceRange > 0f && s.PounceCooldown <= 0f && s.Cooldown <= 0f && dist > b.AttackRange * PounceMinShare && dist <= b.PounceRange)
            {
                // Too far to swipe, close enough to leap (hunters kiting it at the edge of its reach): crouch, then pounce.
                Enter(ref s, PreyAiState.Pounce, b.PounceWindup * tempo);
                s.Lunging = false;
                s.Speed = 0f;
                Move(ref s, b, world, dt);
                return PreyStrike.None;
            }
            // Close in; just after a strike it circles in at half speed (a window to hit back).
            s.Speed = dist <= b.AttackRange * 0.8f ? 0f : b.ChargeSpeed * pace * (s.Cooldown > 0f ? 0.5f : 1f);
            if (s.SlowTime > 0f) s.Speed *= s.SlowFactor;
            Move(ref s, b, world, dt);
            return PreyStrike.None;
        }

        /// <summary>Below its enrage threshold (bosses).</summary>
        public static bool IsEnraged(in PreyState s, in PreyBehavior b)
            => b.EnrageBelow > 0f && b.MaxHealth > 0f && s.Health > 0f && s.Health < b.MaxHealth * b.EnrageBelow;

        /// <summary>Would a ground slam from this pose hit a hunter standing at <paramref name="hunterFeet"/>? (all around it, on the ground)</summary>
        public static bool SlamReaches(in PreyState s, in PreyBehavior b, Vector3 hunterFeet, float reachSlack, float heightSlack)
        {
            Vector3 d = hunterFeet - s.Position;
            if (d.Y > b.SlamDodgeHeight || d.Y < -heightSlack) return false; // jumped over the shock wave, or far below
            return Horizontal(d).Length() <= b.SlamRadius + reachSlack;
        }

        private const float PounceMinShare = 1.6f;    // pounces only at hunters further than this x its attack range
        private const float PounceLandShare = 0.6f;   // lands early once this close (x attack range)
        private const float SlamRecoveryFactor = 1.4f; // a slam leaves it open a little longer than a swipe

        private const float HomeArrival = 2f;        // m: close enough to its home to settle down
        private const float ReturnSpeedFactor = 1.6f; // walks home a little faster than it wanders
        private const float AttackTurnRate = 6f;      // per second while winding up

        /// <summary>Would a strike from this pose hit a hunter standing at <paramref name="hunterFeet"/>? (in front, in reach, level)</summary>
        public static bool StrikeReaches(in PreyState s, in PreyBehavior b, Vector3 hunterFeet, float reachSlack, float heightSlack)
        {
            Vector3 d = hunterFeet - s.Position;
            if (MathF.Abs(d.Y) > heightSlack) return false;
            Vector3 flat = Horizontal(d);
            float dist = flat.Length();
            if (dist > b.AttackRange + reachSlack) return false;
            if (dist < 0.5f) return true;
            float yaw = s.Yaw * MathF.PI / 180f;
            var facing = new Vector3(MathF.Sin(yaw), 0f, MathF.Cos(yaw));
            return Vector3.Dot(flat / dist, facing) > StrikeCone;
        }

        private const float StrikeCone = 0.2f; // cos of ~78 degrees each side: a wide swipe

        /// <summary>A hit shoves the prey along the ground (m/s, horizontal); it slides to a stop within half a second.</summary>
        public static void Knock(ref PreyState s, Vector3 velocity) => s.Knock += Horizontal(velocity);

        /// <summary>Hit by a thrown item: runs at <paramref name="factor"/> speed for a moment. Never a stun.</summary>
        public static void Slow(ref PreyState s, float factor, float seconds)
        {
            if (s.Ai == PreyAiState.Dead || s.Ai == PreyAiState.Captured) return;
            s.SlowFactor = factor;
            s.SlowTime = MathF.Max(s.SlowTime, seconds);
        }

        /// <summary>Drop a prey onto the ground below (or above) its position: spawns use a spawner's height, not the terrain's.</summary>
        public static void PlaceOnGround(ref PreyState s, in PreyBehavior b, ICollisionWorld world)
        {
            Vector3 ext = b.HalfExtents;
            Vector3 top = s.Position + new Vector3(0f, SpawnDropHeight, 0f);
            TraceResult down = world.TraceBox(top, top - new Vector3(0f, SpawnDropHeight * 2f, 0f), ext);
            if (down.Hit && !down.StartSolid) s.Position = down.EndPosition - new Vector3(0f, ext.Y + 0.02f, 0f);
        }

        /// <summary>Eye height above the feet.</summary>
        public static float EyeHeight(in PreyBehavior b) => b.HalfExtents.Y * 2f + 0.05f;

        /// <summary>
        /// Can the prey see a player's eye? Within SightRange × rangeScale (crouching players are harder to spot)
        /// and with nothing solid in between (trees, rocks, hills).
        /// </summary>
        public static bool CanSee(in PreyState s, in PreyBehavior b, Vector3 threatEye, float rangeScale, ICollisionWorld world)
        {
            float range = b.SightRange * rangeScale;
            if (range <= 0f) return false;
            Vector3 eye = s.Position + new Vector3(0f, EyeHeight(b), 0f);
            if (Vector3.DistanceSquared(eye, threatEye) > range * range) return false;
            TraceResult tr = world.TraceBox(eye, threatEye, Vector3.Zero);
            return !tr.Hit && !tr.StartSolid;
        }

        /// <summary>A loud noise (gunshot) at <paramref name="source"/>: bolt away from it if within hearing range.</summary>
        public static bool Startle(ref PreyState s, in PreyBehavior b, Vector3 source, float time)
        {
            if (s.Ai == PreyAiState.Dead || s.Ai == PreyAiState.Captured || s.Ai == PreyAiState.Stunned) return false;
            if (b.HearingRange <= 0f) return false;
            Vector3 away = Horizontal(s.Position - source);
            if (away.LengthSquared() > b.HearingRange * b.HearingRange) return false;
            s.LastThreatTime = time;
            if (s.Ai != PreyAiState.Flee) Enter(ref s, PreyAiState.Flee, b.CalmDownSeconds);
            if (away.LengthSquared() > 1e-4f) s.MoveDir = Vector3.Normalize(away);
            s.JinkTimer = 0.7f;
            return true;
        }

        private static void Move(ref PreyState s, in PreyBehavior b, ICollisionWorld world, float dt)
        {
            Vector3 ext = b.HalfExtents;
            Vector3 center = s.Position + new Vector3(0f, ext.Y + 0.02f, 0f);
            bool walking = s.Speed > 0f && s.MoveDir.LengthSquared() > 1e-4f;
            bool knocked = s.Knock.LengthSquared() > KnockStopSpeed * KnockStopSpeed;
            if (walking || knocked)
            {
                // Step up first (hills, small ledges), move, then drop back onto the ground below.
                TraceResult up = world.TraceBox(center, center + new Vector3(0f, StepHeight, 0f), ext);
                center = up.EndPosition;
                Vector3 delta = (walking ? s.MoveDir * s.Speed : Vector3.Zero) * dt + (knocked ? s.Knock * dt : Vector3.Zero);
                TraceResult tr = world.TraceBox(center, center + delta, ext);
                if (tr.Hit)
                {
                    // Blocked: turn away from the wall for next time; a knock stops dead.
                    if (walking) s.MoveDir = Vector3.Normalize(Horizontal(Vector3.Reflect(s.MoveDir, tr.Normal)) + new Vector3(0.001f, 0f, 0f));
                    s.Knock = Vector3.Zero;
                }
                center = tr.EndPosition;
                if (walking)
                {
                    float targetYaw = MathF.Atan2(s.MoveDir.X, s.MoveDir.Z) * 180f / MathF.PI;
                    s.Yaw = LerpAngle(s.Yaw, targetYaw, Math.Min(1f, dt * 10f));
                }
            }
            if (knocked) s.Knock *= MathF.Max(0f, 1f - KnockDrag * dt);
            else s.Knock = Vector3.Zero;
            // An arena with no walls: held at its edge (a charge or a pounce stops at the lip).
            if (b.ArenaRadius > 0f)
            {
                Vector3 out_ = Horizontal(center - s.Home);
                float r = out_.Length();
                if (r > b.ArenaRadius)
                {
                    Vector3 back = out_ * (b.ArenaRadius / r) - out_;
                    center += back;
                    s.Knock = Vector3.Zero;
                }
            }
            // Ground snap / fall.
            TraceResult down = world.TraceBox(center, center - new Vector3(0f, 2f + StepHeight + Gravity * dt, 0f), ext);
            if (down.Hit && !down.StartSolid) center = down.EndPosition;
            s.Position = center - new Vector3(0f, ext.Y + 0.02f, 0f);
        }

        private static void Enter(ref PreyState s, PreyAiState state, float timer)
        {
            s.Ai = state;
            s.Timer = timer;
        }

        private static Vector3 Horizontal(Vector3 v) => new Vector3(v.X, 0f, v.Z);

        private static Vector3 Rotate(Vector3 v, float radians)
        {
            float c = MathF.Cos(radians), sn = MathF.Sin(radians);
            return new Vector3(v.X * c - v.Z * sn, 0f, v.X * sn + v.Z * c);
        }

        private static float LerpAngle(float a, float b, float t)
        {
            float d = ((b - a) % 360f + 540f) % 360f - 180f;
            return a + d * t;
        }

        /// <summary>xorshift32: deterministic per prey.</summary>
        public static float Rand01(ref uint state)
        {
            if (state == 0) state = 2463534242u;
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state & 0xFFFFFF) / 16777216f;
        }
    }

    /// <summary>
    /// Butterflies: deterministic flight from (seed, tick) like the target dummies. Hundreds cost no bandwidth:
    /// only catch/kill events are sent; the host checks a shot or swing against the pose at the player's view tick.
    /// </summary>
    public static class ButterflyFlight
    {
        public static Combat.EntityPose PoseAt(uint seed, Vector3 home, float radius, double tick, int tickRate)
        {
            uint rng = seed * 747796405u + 2891336453u;
            float p1 = PreyBrain.Rand01(ref rng) * 6.283f, p2 = PreyBrain.Rand01(ref rng) * 6.283f, p3 = PreyBrain.Rand01(ref rng) * 6.283f;
            float f1 = 0.13f + PreyBrain.Rand01(ref rng) * 0.1f, f2 = 0.11f + PreyBrain.Rand01(ref rng) * 0.1f;
            double t = tick / tickRate;
            Vector3 pos = Sample(home, radius, t, p1, p2, p3, f1, f2);
            Vector3 ahead = Sample(home, radius, t + 0.05, p1, p2, p3, f1, f2);
            Vector3 d = ahead - pos;
            return new Combat.EntityPose { Position = pos, Yaw = MathF.Atan2(d.X, d.Z) * 180f / MathF.PI };
        }

        private static Vector3 Sample(Vector3 home, float radius, double t, float p1, float p2, float p3, float f1, float f2)
        {
            double a = t * f1 * 2 * Math.PI + p1;
            double b = t * f2 * 2 * Math.PI + p2;
            float x = (float)(Math.Sin(a) + 0.35 * Math.Sin(a * 3.1 + p3)) * radius * 0.75f;
            float z = (float)(Math.Cos(b) + 0.35 * Math.Cos(b * 2.7 + p1)) * radius * 0.75f;
            float y = 1.1f + 0.45f * (float)Math.Sin(t * 1.9 + p3) + 0.12f * (float)Math.Sin(t * 11.0 + p2); // flutter
            return home + new Vector3(x, y, z);
        }
    }
}
