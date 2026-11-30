using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using HowToHunt.Core;
using HowToHunt.Foundation;
using HowToHunt.Hunting;
using HowToHunt.Player;
using HowToHunt.Sim.Hunting;
using UnityEngine;

namespace HowToHunt.Avalanche
{
    /// <summary>Host → everyone: a snowball (or an avalanche block) let go here, at this tick.</summary>
    public struct SnowballSpawnBroadcast : IBroadcast
    {
        public ushort Id;
        public Vector3 Position;
        public Vector3 Velocity;
        public float Radius;
        public bool Avalanche;
        public uint Tick;
    }

    /// <summary>Host → everyone: a snowball broke up (stopped, reached the foot, or too old).</summary>
    public struct SnowballEndBroadcast : IBroadcast
    {
        public ushort Id;
    }

    public sealed class Snowball
    {
        public ushort Id;
        public SnowballBody Body;
        public Vector3 Previous;
        public bool Avalanche;
        public float MaxRadius;
        public float Age;
        public AvalancheSlope Slope;
        /// <summary>Host: when each hunter (by client id) may be hit by this ball again.</summary>
        public readonly Dictionary<int, float> HitAgain = new Dictionary<int, float>(4);
    }

    /// <summary>
    /// Snowballs and avalanches on the Mountains' peak (owner, 2026-12-01: "an avalanche or falling snowballs to make it
    /// harder; set avalanches off with the grenade launcher, or anything explosive"). The host lets a snowball go up the
    /// slope above every hunter on it now and then, an avalanche (a row of big blocks) every so often, and one wherever
    /// an explosion goes off on the snow. Every machine rolls them with <see cref="SnowballPhysics"/> from the spawn
    /// message; the host alone decides who is hit (thrown downhill, hurt).
    /// </summary>
    public static class Snowballs
    {
        private const CvarFlags Sv = CvarFlags.Replicated | CvarFlags.Cheat;
        public static readonly BoolCvar Enabled = new BoolCvar("sv_snowballs", true, "Snowballs and avalanches come down the Mountains' peak.", Sv);
        public static readonly FloatCvar Interval = new FloatCvar("sv_snowball_interval", 6f, "Seconds between snowballs let go above each hunter on the peak.", Sv, 1f, 600f);
        public static readonly FloatCvar DropHeight = new FloatCvar("sv_snowball_height", 24f, "How far above the hunter (m) a snowball is let go.", Sv, 5f, 200f);
        public static readonly FloatCvar Radius = new FloatCvar("sv_snowball_radius", 0.8f, "A snowball's radius when let go (m); it grows as it rolls.", Sv, 0.2f, 5f);
        public static readonly FloatCvar MaxRadius = new FloatCvar("sv_snowball_max_radius", 1.6f, "The most a snowball grows to (m).", Sv, 0.2f, 8f);
        public static readonly FloatCvar Push = new FloatCvar("sv_snowball_push", 10f, "Speed (m/s) a snowball knocks a hunter downhill with.", Sv, 0f, 60f);
        public static readonly FloatCvar Damage = new FloatCvar("sv_snowball_damage", 8f, "Health a snowball takes off.", Sv, 0f, 100f);
        public static readonly FloatCvar AvalancheInterval = new FloatCvar("sv_avalanche_interval", 50f, "Seconds between avalanches while hunters are on the peak (0 = only explosions).", Sv, 0f, 3600f);
        public static readonly IntCvar AvalancheBlocks = new IntCvar("sv_avalanche_blocks", 7, "Blocks of snow in an avalanche.", Sv, 1, 24);
        public static readonly FloatCvar AvalancheRadius = new FloatCvar("sv_avalanche_radius", 1.6f, "An avalanche block's radius (m).", Sv, 0.3f, 6f);
        public static readonly FloatCvar AvalancheWidth = new FloatCvar("sv_avalanche_width", 22f, "How wide an avalanche is (m).", Sv, 2f, 120f);
        public static readonly FloatCvar AvalancheDamage = new FloatCvar("sv_avalanche_damage", 20f, "Health an avalanche block takes off.", Sv, 0f, 100f);
        public static readonly BoolCvar ExplosionsTrigger = new BoolCvar("sv_avalanche_explosions", true, "An explosion on the peak's snow sets off an avalanche.", Sv);
        public static readonly FloatCvar ExplosionCooldown = new FloatCvar("sv_avalanche_cooldown", 2f, "Seconds before another explosion can set off an avalanche.", Sv, 0f, 60f);

        private const int MaxBalls = 64;
        private const float MaxAge = 40f;
        private const float StillSeconds = 1.5f;
        private const float HitCooldown = 1f;
        private const float HitSpeed = 2.5f;           // slower than this, a snowball only bumps you
        private const float PlayerHalfWidth = 0.45f, PlayerHalfHeight = 0.95f;
        private const float AboveFoot = 8f;             // hunters lower than this on the slope get no snowballs
        private const float AvalancheAhead = 30f;      // timed avalanches start this far above the highest hunter
        private const float Spread = 1.2f;             // m: a snowball comes down up to this far to either side of you
        private const float LobHeight = 6f;            // m above the slope where it breaks off
        private const float LobSpeed = 14f;            // m/s along the ground on its way down to you...
        private const float LobTimeMin = 1f, LobTimeMax = 2.2f; // ...taking this long (time to see it and move)
        private const float AvalancheKick = 4f;         // m/s downhill as an avalanche lets go
        private const float ExplosionReach = 5f;        // how far below the snow surface a blast still sets it off

        private static readonly List<Snowball> Balls = new List<Snowball>(MaxBalls);
        private static readonly Dictionary<int, float> NextFor = new Dictionary<int, float>(8);
        private static NetworkManager _manager;
        private static ushort _nextId = 1;
        private static float _nextAvalanche, _explosionReady;
        private static System.Random _rng = new System.Random(4242);

        public static IReadOnlyList<Snowball> All => Balls;
        public static event System.Action<Snowball> Spawned;
        public static event System.Action<Snowball> Ended;

        private static bool IsHost => _manager != null && _manager.IsServerStarted;

        public static void Register(ModuleRegistrar r)
        {
            r.Cvar(Enabled); r.Cvar(Interval); r.Cvar(DropHeight); r.Cvar(Radius); r.Cvar(MaxRadius); r.Cvar(Push); r.Cvar(Damage);
            r.Cvar(AvalancheInterval); r.Cvar(AvalancheBlocks); r.Cvar(AvalancheRadius); r.Cvar(AvalancheWidth); r.Cvar(AvalancheDamage);
            r.Cvar(ExplosionsTrigger); r.Cvar(ExplosionCooldown);
            r.Command("avalanche", "avalanche: set off an avalanche up the slope above you on the peak (host, sv_cheats 1).", _ => CheatAvalanche(r.Console), CommandFlags.Cheat);
        }

        public static void Attach(NetworkManager m)
        {
            Clear();
            _manager = m;
            _rng = new System.Random(4242);
            _nextAvalanche = Time.time + AvalancheInterval.Value;
            m.TimeManager.OnTick += OnTick;
            m.ClientManager.RegisterBroadcast<SnowballSpawnBroadcast>(OnSpawn);
            m.ClientManager.RegisterBroadcast<SnowballEndBroadcast>(OnEnd);
            PlayerTools.HostExplosion -= OnExplosion;
            PlayerTools.HostExplosion += OnExplosion;
        }

        public static void Detach()
        {
            PlayerTools.HostExplosion -= OnExplosion;
            _manager = null;
            Clear();
        }

        private static void Clear()
        {
            for (int i = Balls.Count - 1; i >= 0; i--) Ended?.Invoke(Balls[i]);
            Balls.Clear();
            NextFor.Clear();
        }

        // --- host -------------------------------------------------------------------------------------------

        /// <summary>Host: let a snowball (or an avalanche block) go here.</summary>
        public static Snowball HostSpawn(Vector3 position, Vector3 velocity, float radius, float maxRadius, bool avalanche)
        {
            if (!IsHost || Balls.Count >= MaxBalls) return null;
            var b = new Snowball
            {
                Id = _nextId++,
                Body = new SnowballBody { Position = position.ToSim(), Velocity = velocity.ToSim(), Radius = radius },
                Previous = position,
                Avalanche = avalanche,
                MaxRadius = maxRadius,
                Slope = AvalancheSlope.At(position),
            };
            if (_nextId == 0) _nextId = 1;
            Balls.Add(b);
            Spawned?.Invoke(b);
            var msg = new SnowballSpawnBroadcast { Id = b.Id, Position = position, Velocity = velocity, Radius = radius, Avalanche = avalanche, Tick = _manager.TimeManager.Tick };
            foreach (NetworkConnection c in _manager.ServerManager.Clients.Values)
                if (c.IsAuthenticated && !c.IsLocalClient) _manager.ServerManager.Broadcast(c, msg);
            return b;
        }

        /// <summary>Host: a row of big blocks across the slope at this point, let go downhill.</summary>
        public static void HostAvalanche(AvalancheSlope slope, Vector3 at)
        {
            if (slope == null) return;
            Vector3 down = slope.Downhill(at);
            Vector3 across = new Vector3(down.z, 0f, -down.x);
            int n = AvalancheBlocks.Value;
            float r = AvalancheRadius.Value, width = AvalancheWidth.Value;
            for (int i = 0; i < n; i++)
            {
                float t = n == 1 ? 0f : i / (float)(n - 1) - 0.5f;
                Vector3 p = at + across * (t * width) + down * (float)(_rng.NextDouble() * 2.0);
                p.y = slope.GroundY(p.x, p.z, SimWorld.Current) + r + 0.3f;
                HostSpawn(p, down * AvalancheKick, r, r * 1.3f, true);
            }
        }

        private static void OnExplosion(Vector3 point, float radius, float force)
        {
            if (!IsHost || !Enabled.Value || !ExplosionsTrigger.Value || Time.time < _explosionReady) return;
            AvalancheSlope slope = AvalancheSlope.At(point);
            if (slope == null) return;
            float ground = slope.GroundY(point.x, point.z, SimWorld.Current);
            if (point.y - ground > radius + ExplosionReach) return; // an airburst high above the snow
            if (ground < slope.FootY + AboveFoot) return;            // the flat at the foot doesn't slide
            _explosionReady = Time.time + ExplosionCooldown.Value;
            HostAvalanche(slope, new Vector3(point.x, ground, point.z));
        }

        private static void CheatAvalanche(ConsoleSystem console)
        {
            if (!IsHost) { console.Warn("Only the host can set off an avalanche."); return; }
            PlayerHealth me = PlayerHealth.Local;
            if (me == null) return;
            AvalancheSlope slope = AvalancheSlope.At(me.transform.position);
            if (slope == null) { console.Warn("Not on the peak."); return; }
            Vector3 p = me.transform.position;
            HostAvalanche(slope, slope.PointUphill(p.x, p.z, Mathf.Min(slope.SummitY, p.y + DropHeight.Value), SimWorld.Current));
        }

        private static void HostSpawnTimed()
        {
            float now = Time.time;
            IReadOnlyList<PlayerHealth> players = PlayerHealth.All;
            AvalancheSlope busiest = null;
            float highest = float.MinValue;
            Vector3 highestAt = Vector3.zero;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerHealth p = players[i];
                if (p == null || p.Downed) continue;
                Vector3 at = p.transform.position;
                AvalancheSlope slope = AvalancheSlope.At(at);
                if (slope == null || at.y < slope.FootY + AboveFoot) { NextFor.Remove(p.OwnerId); continue; }
                if (at.y > highest) { highest = at.y; highestAt = at; busiest = slope; }
                if (!NextFor.TryGetValue(p.OwnerId, out float next)) { NextFor[p.OwnerId] = now + Interval.Value * (0.5f + (float)_rng.NextDouble()); continue; }
                if (now < next) continue;
                NextFor[p.OwnerId] = now + Interval.Value * (0.7f + 0.6f * (float)_rng.NextDouble());
                // A lump of snow breaks off above you, up your fall line, and comes down on where you stand (give or take
                // a metre): rolling, the course's ledges above you threw it 4-8 m wide, so it is lobbed instead (over
                // the face) and rolls on from wherever it lands. Keep moving and it misses.
                float side = ((float)_rng.NextDouble() * 2f - 1f) * Spread;
                Vector3 across = Vector3.Cross(Vector3.up, slope.Downhill(at));
                Vector3 target = at + across * side;
                float height = Mathf.Min(slope.SummitY - 1f, at.y + DropHeight.Value);
                Vector3 from = slope.PointUphill(target.x, target.z, height, SimWorld.Current) + Vector3.up * LobHeight;
                Vector3 d = target - from;
                float t = Mathf.Clamp(new Vector2(d.x, d.z).magnitude / LobSpeed, LobTimeMin, LobTimeMax);
                var v = new Vector3(d.x / t, (d.y + 0.5f * SnowballPhysics.Gravity * t * t) / t, d.z / t);
                HostSpawn(from, v, Radius.Value, MaxRadius.Value, false);
            }
            if (busiest == null) { _nextAvalanche = now + AvalancheInterval.Value; return; }
            if (AvalancheInterval.Value > 0f && now >= _nextAvalanche)
            {
                _nextAvalanche = now + AvalancheInterval.Value * (0.8f + 0.4f * (float)_rng.NextDouble());
                Vector3 target = highestAt;
                float h = Mathf.Min(busiest.SummitY - 1f, highest + AvalancheAhead);
                HostAvalanche(busiest, busiest.PointUphill(target.x, target.z, h, SimWorld.Current));
            }
        }

        private static void HostHits(Snowball b)
        {
            float speed = b.Body.Velocity.Length();
            if (speed < HitSpeed) return;
            Vector3 c = b.Body.Position.ToUnity();
            float r = b.Body.Radius;
            IReadOnlyList<PlayerHealth> players = PlayerHealth.All;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerHealth p = players[i];
                if (p == null || p.Downed || p.Motor == null) continue;
                Vector3 at = p.transform.position;
                Vector3 d = at - c;
                if (Mathf.Abs(d.y) > r + PlayerHalfHeight) continue;
                d.y = 0f;
                if (d.sqrMagnitude > (r + PlayerHalfWidth) * (r + PlayerHalfWidth)) continue;
                if (b.HitAgain.TryGetValue(p.OwnerId, out float again) && Time.time < again) continue;
                b.HitAgain[p.OwnerId] = Time.time + HitCooldown;
                Vector3 dir = new Vector3(b.Body.Velocity.X, 0f, b.Body.Velocity.Z);
                dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : (d.sqrMagnitude > 1e-4f ? d.normalized : Vector3.forward);
                float push = Push.Value * (b.Avalanche ? 1.5f : 1f) + speed * 0.4f;
                p.Motor.HostKnock(dir, push, push * 0.45f, 0.5f);
                p.HostDamage(b.Avalanche ? AvalancheDamage.Value : Damage.Value, -1);
            }
        }

        private static void HostEnd(Snowball b)
        {
            Balls.Remove(b);
            Ended?.Invoke(b);
            var msg = new SnowballEndBroadcast { Id = b.Id };
            foreach (NetworkConnection c in _manager.ServerManager.Clients.Values)
                if (c.IsAuthenticated && !c.IsLocalClient) _manager.ServerManager.Broadcast(c, msg);
        }

        // --- everyone ---------------------------------------------------------------------------------------

        private static void OnTick()
        {
            if (_manager == null) return;
            if (IsHost && Enabled.Value) HostSpawnTimed();
            float dt = (float)_manager.TimeManager.TickDelta;
            for (int i = Balls.Count - 1; i >= 0; i--)
            {
                Snowball b = Balls[i];
                b.Previous = b.Body.Position.ToUnity();
                SnowballPhysics.Step(ref b.Body, SimWorld.Current, b.MaxRadius, dt);
                b.Age += dt;
                if (!IsHost) continue;
                HostHits(b);
                bool atFoot = b.Slope != null && b.Body.Position.Y - b.Body.Radius < b.Slope.FootY + 0.5f && b.Body.Grounded && b.Body.StillTime > 0.3f;
                if (b.Body.StillTime > StillSeconds || b.Age > MaxAge || atFoot || (b.Slope != null && AvalancheSlope.At(b.Body.Position.ToUnity()) == null))
                    HostEnd(b);
            }
        }

        private static Snowball Get(ushort id)
        {
            for (int i = 0; i < Balls.Count; i++) if (Balls[i].Id == id) return Balls[i];
            return null;
        }

        private static void OnSpawn(SnowballSpawnBroadcast msg, Channel channel)
        {
            if (IsHost || Get(msg.Id) != null) return;
            var b = new Snowball
            {
                Id = msg.Id,
                Body = new SnowballBody { Position = msg.Position.ToSim(), Velocity = msg.Velocity.ToSim(), Radius = msg.Radius },
                Avalanche = msg.Avalanche,
                MaxRadius = msg.Avalanche ? msg.Radius * 1.3f : MaxRadius.Value,
                Slope = AvalancheSlope.At(msg.Position),
            };
            // Catch up to now: the host started rolling it at msg.Tick.
            int behind = Mathf.Clamp((int)(_manager.TimeManager.Tick - msg.Tick), 0, 256);
            float dt = (float)_manager.TimeManager.TickDelta;
            for (int i = 0; i < behind; i++) SnowballPhysics.Step(ref b.Body, SimWorld.Current, b.MaxRadius, dt);
            b.Previous = b.Body.Position.ToUnity();
            Balls.Add(b);
            Spawned?.Invoke(b);
        }

        private static void OnEnd(SnowballEndBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            Snowball b = Get(msg.Id);
            if (b == null) return;
            Balls.Remove(b);
            Ended?.Invoke(b);
        }
    }
}
