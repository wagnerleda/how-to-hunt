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

namespace HowToHunt.Summit
{
    /// <summary>Host → everyone: a block of ice forms above this spot (it lets go after the delay).</summary>
    public struct IceDropBroadcast : IBroadcast
    {
        public ushort Id;
        public Vector3 Target;
        public float Delay;
        public uint Tick;
    }

    /// <summary>Host → everyone: a block of ice is gone (landed, or shot to pieces in the air).</summary>
    public struct IceDropEndBroadcast : IBroadcast
    {
        public ushort Id;
        public bool Shot;
        public Vector3 At;
    }

    /// <summary>Host → everyone: frost spreads on the ground here (it erupts after the telegraph).</summary>
    public struct FrostZoneBroadcast : IBroadcast
    {
        public ushort Id;
        public Vector3 Center;
        public uint Tick;
    }

    /// <summary>A falling block of ice (everyone keeps the same list; the host alone decides hits).</summary>
    public struct IceDrop
    {
        public bool Active;
        public ushort Id;
        public Vector3 Target;
        public float Delay;
        /// <summary>Local Time.time it formed (caught up for the network delay on clients).</summary>
        public float FormedAt;
    }

    /// <summary>A frost zone on the ground.</summary>
    public struct FrostZone
    {
        public bool Active;
        public ushort Id;
        public Vector3 Center;
        public float StartAt;
        public bool Erupted;
        public float NextBite;
    }

    /// <summary>
    /// The Yeti's storm attacks (owner, 2026-12-01, after a famous boss fight's skull rain and storm zones): blocks of
    /// ice form high above each hunter and fall (a shadow grows under them; a bullet bursts one; a hit chills and
    /// frosts your view), and frost spreads under each hunter then erupts in ice (frozen fast, hurt) and lingers (slow,
    /// biting). The host spawns and decides; every machine draws from the same messages. Fixed pools, no allocation.
    /// </summary>
    public static class RiteHazards
    {
        private const CvarFlags Sv = CvarFlags.Replicated | CvarFlags.Cheat;
        public static readonly FloatCvar RainHeight = new FloatCvar("sv_yeti_rain_height", 16f, "How high above a hunter a block of the Yeti's ice rain forms (m).", Sv, 4f, 60f);
        public static readonly FloatCvar RainDelay = new FloatCvar("sv_yeti_rain_delay", 0.9f, "Seconds a block of ice hangs up there (its shadow growing) before it falls.", Sv, 0f, 5f);
        public static readonly IntCvar RainBlocks = new IntCvar("sv_yeti_rain_blocks", 3, "Blocks of ice that come down on each hunter in one ice rain.", Sv, 1, 8);
        public static readonly FloatCvar RainReach = new FloatCvar("sv_yeti_rain_reach", 1.8f, "How close to where a block lands you must be to be hit (m).", Sv, 0.5f, 6f);
        public static readonly FloatCvar RainChill = new FloatCvar("sv_yeti_rain_chill", 3f, "Seconds a block of ice leaves you chilled (slow, frosted view).", Sv, 0f, 15f);
        public static readonly FloatCvar RainDamage = new FloatCvar("sv_yeti_rain_damage", 5f, "Health a block of ice takes off.", Sv, 0f, 100f);
        public static readonly FloatCvar FrostRadius = new FloatCvar("sv_yeti_frost_radius", 3.2f, "Radius of the frost that spreads under a hunter (m).", Sv, 1f, 10f);
        public static readonly FloatCvar FrostTelegraph = new FloatCvar("sv_yeti_frost_telegraph", 1.6f, "Seconds the frost spreads before it erupts (get out!).", Sv, 0.3f, 6f);
        public static readonly FloatCvar FrostLinger = new FloatCvar("sv_yeti_frost_linger", 3f, "Seconds the frost bites after it erupted.", Sv, 0f, 15f);
        public static readonly FloatCvar FrostFreeze = new FloatCvar("sv_yeti_frost_freeze", 1.2f, "Seconds frozen fast when the frost erupts under you.", Sv, 0f, 10f);
        public static readonly FloatCvar FrostDamage = new FloatCvar("sv_yeti_frost_damage", 15f, "Health the frost's eruption takes off.", Sv, 0f, 100f);
        public static readonly FloatCvar FrostBite = new FloatCvar("sv_yeti_frost_dps", 6f, "Health a second the lingering frost takes off (and it chills you).", Sv, 0f, 50f);

        public const float Gravity = 20f;
        /// <summary>A block's radius (what a bullet must hit) and its drawn size.</summary>
        public const float BlockRadius = 0.85f;
        private const float RainSpacing = 0.45f, RainSpread = 1.6f, Lead = 0.8f;
        private const float BiteEvery = 0.5f, BiteChill = 0.7f, ZoneHeight = 1.6f;
        private const int MaxDrops = 32, MaxZones = 8;

        public static readonly IceDrop[] Drops = new IceDrop[MaxDrops];
        public static readonly FrostZone[] Zones = new FrostZone[MaxZones];
        /// <summary>Everyone: a block formed / ended (index into Drops; shot or landed, where).</summary>
        public static event System.Action<int> DropFormed;
        public static event System.Action<int, bool, Vector3> DropEnded;
        /// <summary>Everyone: frost spreads (index into Zones), then erupts.</summary>
        public static event System.Action<int> ZoneSpread;
        public static event System.Action<int> ZoneErupted;

        private static NetworkManager _manager;
        private static ushort _nextId = 1;
        private static readonly System.Random Rng = new System.Random(7781);

        private static bool IsHost => _manager != null && _manager.IsServerStarted;

        public static void Register(ModuleRegistrar r)
        {
            r.Cvar(RainHeight); r.Cvar(RainDelay); r.Cvar(RainBlocks); r.Cvar(RainReach); r.Cvar(RainChill); r.Cvar(RainDamage);
            r.Cvar(FrostRadius); r.Cvar(FrostTelegraph); r.Cvar(FrostLinger); r.Cvar(FrostFreeze); r.Cvar(FrostDamage); r.Cvar(FrostBite);
        }

        public static void Attach(NetworkManager m)
        {
            Clear();
            _manager = m;
            m.ClientManager.RegisterBroadcast<IceDropBroadcast>(OnDrop);
            m.ClientManager.RegisterBroadcast<IceDropEndBroadcast>(OnDropEnd);
            m.ClientManager.RegisterBroadcast<FrostZoneBroadcast>(OnZone);
            PlayerTools.AddShotBlocker(HostShot);
        }

        public static void Detach()
        {
            PlayerTools.RemoveShotBlocker(HostShot);
            _manager = null;
            Clear();
        }

        /// <summary>Everything gone (a reset, the end of the fight, leaving the session).</summary>
        public static void Clear()
        {
            for (int i = 0; i < Drops.Length; i++)
                if (Drops[i].Active) { Drops[i].Active = false; DropEnded?.Invoke(i, false, Drops[i].Target); }
            for (int i = 0; i < Zones.Length; i++) Zones[i].Active = false;
        }

        public static float FallSeconds => RiteRules.FallSeconds(RainHeight.Value, Gravity);

        /// <summary>Where a block is now (hanging up there, then falling), by local time.</summary>
        public static Vector3 DropPosition(in IceDrop d, float now)
        {
            float t = now - d.FormedAt - d.Delay;
            return RiteRules.FallingAt(d.Target.ToSim(), RainHeight.Value, Gravity, Mathf.Max(0f, t)).ToUnity();
        }

        /// <summary>0 while it forms, rising to 1 as it lands.</summary>
        public static float DropProgress(in IceDrop d, float now)
            => Mathf.Clamp01((now - d.FormedAt) / Mathf.Max(0.01f, d.Delay + FallSeconds));

        // --- host -------------------------------------------------------------------------------------------

        /// <summary>Host: ice rain on a hunter standing (feet) here, moving at this velocity: a few blocks round where they are going.</summary>
        public static void HostRain(Vector3 feet, Vector3 velocity)
        {
            if (!IsHost) return;
            int n = RainBlocks.Value;
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            for (int k = 0; k < n; k++)
            {
                // The first block falls where they will be; the others a step either side (keep moving).
                float delay = RainDelay.Value + k * RainSpacing;
                Vector3 at = feet + flat * (Lead + k * RainSpacing * 0.5f);
                if (k > 0)
                {
                    float a = (float)Rng.NextDouble() * Mathf.PI * 2f;
                    at += new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * RainSpread;
                }
                at.y = GroundBelow(at, feet.y);
                HostDrop(at, delay);
            }
        }

        /// <summary>Host: frost spreads under a hunter standing here.</summary>
        public static void HostFrost(Vector3 feet)
        {
            if (!IsHost) return;
            int slot = FreeZone();
            if (slot < 0) return;
            Vector3 c = new Vector3(feet.x, GroundBelow(feet, feet.y), feet.z);
            ushort id = NextId();
            Zones[slot] = new FrostZone { Active = true, Id = id, Center = c, StartAt = Time.time };
            ZoneSpread?.Invoke(slot);
            SendOthers(new FrostZoneBroadcast { Id = id, Center = c, Tick = _manager.TimeManager.Tick });
        }

        private static void HostDrop(Vector3 target, float delay)
        {
            int slot = FreeDrop();
            if (slot < 0) return;
            ushort id = NextId();
            Drops[slot] = new IceDrop { Active = true, Id = id, Target = target, Delay = delay, FormedAt = Time.time };
            DropFormed?.Invoke(slot);
            SendOthers(new IceDropBroadcast { Id = id, Target = target, Delay = delay, Tick = _manager.TimeManager.Tick });
        }

        /// <summary>Host, every tick: blocks that land hit who is under them; frost erupts and bites.</summary>
        public static void HostTick()
        {
            if (!IsHost) return;
            float now = Time.time;
            float fall = FallSeconds;
            IReadOnlyList<PlayerHealth> players = PlayerHealth.All;
            float hullY = MovementCvars.Config.HullHalfExtents.Y;
            for (int i = 0; i < Drops.Length; i++)
            {
                ref IceDrop d = ref Drops[i];
                if (!d.Active || now - d.FormedAt < d.Delay + fall) continue;
                // Landed: whoever is under it is chilled (slow, frosted view) and a little hurt.
                for (int k = 0; k < players.Count; k++)
                {
                    PlayerHealth h = players[k];
                    if (h == null || h.Downed || h.Motor == null) continue;
                    Vector3 feet = h.Motor.transform.position - Vector3.up * hullY;
                    if (!RiteRules.InRing(d.Target.ToSim(), RainReach.Value, feet.ToSim(), 2.5f)) continue;
                    h.Motor.HostChill(RainChill.Value);
                    h.HostDamage(RainDamage.Value, -1);
                }
                HostEnd(i, false);
            }
            float telegraph = FrostTelegraph.Value, linger = FrostLinger.Value, r = FrostRadius.Value;
            for (int i = 0; i < Zones.Length; i++)
            {
                ref FrostZone z = ref Zones[i];
                if (!z.Active) continue;
                float e = now - z.StartAt;
                if (e < telegraph) continue;
                if (!z.Erupted)
                {
                    z.Erupted = true;
                    z.NextBite = now + BiteEvery;
                    ZoneErupted?.Invoke(i);
                    for (int k = 0; k < players.Count; k++)
                    {
                        PlayerHealth h = players[k];
                        if (h == null || h.Downed || h.Motor == null) continue;
                        Vector3 feet = h.Motor.transform.position - Vector3.up * hullY;
                        if (!RiteRules.InRing(z.Center.ToSim(), r, feet.ToSim(), ZoneHeight)) continue;
                        h.Motor.HostFreeze(FrostFreeze.Value);
                        h.HostDamage(FrostDamage.Value, -1);
                    }
                    continue;
                }
                if (e >= telegraph + linger) { z.Active = false; continue; }
                if (now < z.NextBite) continue;
                z.NextBite = now + BiteEvery;
                for (int k = 0; k < players.Count; k++)
                {
                    PlayerHealth h = players[k];
                    if (h == null || h.Downed || h.Motor == null) continue;
                    Vector3 feet = h.Motor.transform.position - Vector3.up * hullY;
                    if (!RiteRules.InRing(z.Center.ToSim(), r, feet.ToSim(), ZoneHeight)) continue;
                    h.Motor.HostChill(BiteChill);
                    h.HostDamage(FrostBite.Value * BiteEvery, -1);
                }
            }
        }

        /// <summary>
        /// Host, a PlayerTools shot blocker: the first block of ice on a bullet's path (hanging or falling) bursts and
        /// stops it. Returns how far along that was, or -1.
        /// </summary>
        public static float HostShot(Vector3 from, Vector3 dir, float length)
        {
            if (!IsHost) return -1f;
            float now = Time.time;
            int hit = -1;
            float best = length;
            float r = BlockRadius;
            for (int i = 0; i < Drops.Length; i++)
            {
                if (!Drops[i].Active) continue;
                Vector3 c = DropPosition(in Drops[i], now) - from;
                float along = Vector3.Dot(c, dir);
                float miss2 = c.sqrMagnitude - along * along;
                if (miss2 > r * r) continue;
                float t = Mathf.Max(0f, along - Mathf.Sqrt(r * r - miss2));
                if (t <= best) { best = t; hit = i; }
            }
            if (hit < 0) return -1f;
            HostEnd(hit, true);
            return best;
        }

        private static void HostEnd(int i, bool shot)
        {
            Vector3 at = shot ? DropPosition(in Drops[i], Time.time) : Drops[i].Target;
            ushort id = Drops[i].Id;
            Drops[i].Active = false;
            DropEnded?.Invoke(i, shot, at);
            SendOthers(new IceDropEndBroadcast { Id = id, Shot = shot, At = at });
        }

        /// <summary>The ground under a spot (the summit's ice, a rock patch), searched from a little above the hunter's feet.</summary>
        private static float GroundBelow(Vector3 at, float feetY)
        {
            var from = new System.Numerics.Vector3(at.x, feetY + 1f, at.z);
            var tr = SimWorld.Current.TraceBox(from, from - new System.Numerics.Vector3(0f, 12f, 0f), new System.Numerics.Vector3(0.05f, 0.05f, 0.05f));
            return tr.Hit && !tr.StartSolid ? tr.EndPosition.Y - 0.05f : feetY;
        }

        private static ushort NextId()
        {
            ushort id = _nextId++;
            if (_nextId == 0) _nextId = 1;
            return id;
        }

        private static int FreeDrop()
        {
            for (int i = 0; i < Drops.Length; i++) if (!Drops[i].Active) return i;
            return -1;
        }

        private static int FreeZone()
        {
            for (int i = 0; i < Zones.Length; i++) if (!Zones[i].Active) return i;
            return -1;
        }

        private static void SendOthers<T>(T msg) where T : struct, IBroadcast
        {
            foreach (NetworkConnection c in _manager.ServerManager.Clients.Values)
                if (c.IsAuthenticated && !c.IsLocalClient) _manager.ServerManager.Broadcast(c, msg);
        }

        // --- clients ----------------------------------------------------------------------------------------

        private static float CaughtUp(uint tick)
        {
            int behind = Mathf.Clamp((int)(_manager.TimeManager.Tick - tick), 0, 512);
            return Time.time - behind * (float)_manager.TimeManager.TickDelta;
        }

        private static void OnDrop(IceDropBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            int slot = FreeDrop();
            if (slot < 0) return;
            Drops[slot] = new IceDrop { Active = true, Id = msg.Id, Target = msg.Target, Delay = msg.Delay, FormedAt = CaughtUp(msg.Tick) };
            DropFormed?.Invoke(slot);
        }

        private static void OnDropEnd(IceDropEndBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            for (int i = 0; i < Drops.Length; i++)
            {
                if (!Drops[i].Active || Drops[i].Id != msg.Id) continue;
                Drops[i].Active = false;
                DropEnded?.Invoke(i, msg.Shot, msg.At);
                return;
            }
        }

        private static void OnZone(FrostZoneBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            int slot = FreeZone();
            if (slot < 0) return;
            Zones[slot] = new FrostZone { Active = true, Id = msg.Id, Center = msg.Center, StartAt = CaughtUp(msg.Tick) };
            ZoneSpread?.Invoke(slot);
        }

        /// <summary>Clients: frost erupts and fades on its own clock (the host sends nothing more).</summary>
        public static void ClientTick()
        {
            if (IsHost || _manager == null) return;
            float now = Time.time, telegraph = FrostTelegraph.Value, linger = FrostLinger.Value;
            for (int i = 0; i < Zones.Length; i++)
            {
                ref FrostZone z = ref Zones[i];
                if (!z.Active) continue;
                float e = now - z.StartAt;
                if (!z.Erupted && e >= telegraph) { z.Erupted = true; ZoneErupted?.Invoke(i); }
                if (e >= telegraph + linger) z.Active = false;
            }
        }
    }
}
