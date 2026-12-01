using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using HowToHunt.Core;
using HowToHunt.Economy;
using HowToHunt.Foundation;
using HowToHunt.Hunting;
using HowToHunt.Net;
using HowToHunt.Player;
using HowToHunt.Sim.Movement;
using UnityEngine;

namespace HowToHunt.Rope
{
    /// <summary>Client → host: rope up with this teammate (Tie), or untie from them.</summary>
    public struct RopeRequestBroadcast : IBroadcast
    {
        public int Partner;
        public bool Tie;
    }

    /// <summary>Host → everyone: one rope slot changed (two hunters roped up, untied, or the rope taken in or let out).</summary>
    public struct RopePairBroadcast : IBroadcast
    {
        public byte Slot;
        public bool Active;
        public int A, B;
        public float Length;
    }

    /// <summary>One rope between two hunters (client ids), with how much of it is out.</summary>
    public struct RopePair
    {
        public bool Active;
        public int A, B;
        public float Length;
        public float SentLength;
        public uint SentTick;

        public bool Has(int id) => Active && (A == id || B == id);
        public int Other(int id) => A == id ? B : A;
    }

    /// <summary>
    /// Ropes between two hunters (owner, 2026-12-01: "hang on to another player so as not to fall into the void, or to
    /// climb back up when you do the course together"). Bought once (the Climbing Rope upgrade, no slot); look at a
    /// teammate within reach and press Interact to rope up (again to untie, both standing). The movement sim does the
    /// rest (Sim/Movement/Tether.cs): crouch to hold a partner who falls (standing, you are dragged); hanging, push forward
    /// to climb; the one holding can hold Interact to hoist. The host owns who is roped to whom and how much rope is out;
    /// every machine applies the rope to every player's movement (PlayerMotor.Tethers).
    /// </summary>
    public static class Ropes
    {
        private const CvarFlags Sv = CvarFlags.Replicated | CvarFlags.Cheat;
        public static readonly FloatCvar MaxLength = new FloatCvar("sv_rope_length", 8f, "Length of a climbing rope between two hunters, m.", Sv, 2f, 30f);
        public static readonly FloatCvar Reach = new FloatCvar("sv_rope_reach", 3.5f, "How close a teammate must be to rope up with them, m.", Sv, 1f, 10f);
        public static readonly FloatCvar ClimbSpeed = new FloatCvar("sv_rope_climb", 2.2f, "Hanging on the rope and pushing forward: climbing speed, m/s.", Sv, 0f, 10f);
        public static readonly FloatCvar HoistSpeed = new FloatCvar("sv_rope_hoist", 2.8f, "Crouched and holding Interact: how fast you hoist the one hanging on your rope, m/s.", Sv, 0f, 10f);
        public static readonly FloatCvar BreakDistance = new FloatCvar("sv_rope_break", 30f, "Hunters further apart than this (a respawn, a totem trip) are untied, m.", Sv, 5f, 500f);

        public const int MaxPairs = 4; // eight hunters at most
        private const float ClimbInput = 0.5f;          // forward pushed this far climbs
        private const int SendEveryTicks = 6;           // the length goes out about ten times a second while it changes
        private const float SendStep = 0.05f;
        private const float ReachSlack = 1.5f;          // the host allows this much more (lag)

        private static readonly RopePair[] Pairs = new RopePair[MaxPairs];
        private static NetworkManager _manager;

        /// <summary>Everyone: a rope slot changed (roped up, untied). Not raised for the length alone.</summary>
        public static event System.Action<RopePair, bool> PairChanged;

        public static IReadOnlyList<RopePair> All => Pairs;
        private static bool IsHost => _manager != null && _manager.IsServerStarted;

        public static void Register(ModuleRegistrar r)
        {
            r.Cvar(MaxLength); r.Cvar(Reach); r.Cvar(ClimbSpeed); r.Cvar(HoistSpeed); r.Cvar(BreakDistance);
        }

        public static void Attach(NetworkManager m)
        {
            Clear();
            _manager = m;
            m.TimeManager.OnTick += OnTick;
            m.ServerManager.RegisterBroadcast<RopeRequestBroadcast>(OnRequest);
            m.ClientManager.RegisterBroadcast<RopePairBroadcast>(OnPair);
            m.SceneManager.OnClientLoadedStartScenes += OnClientLoaded;
        }

        public static void Detach()
        {
            _manager = null;
            Clear();
        }

        private static void Clear()
        {
            for (int i = 0; i < Pairs.Length; i++)
            {
                if (Pairs[i].Active) PairChanged?.Invoke(Pairs[i], false);
                Pairs[i] = default;
            }
        }

        // --- everyone -----------------------------------------------------------------------------------------

        /// <summary>The rope slot this hunter is in, or -1.</summary>
        public static int SlotOf(int clientId)
        {
            for (int i = 0; i < Pairs.Length; i++) if (Pairs[i].Has(clientId)) return i;
            return -1;
        }

        public static PlayerMotor Motor(int clientId)
        {
            IReadOnlyList<PlayerMotor> all = PlayerMotor.All;
            for (int i = 0; i < all.Count; i++) if (all[i] != null && all[i].OwnerId == clientId) return all[i];
            return null;
        }

        /// <summary>PlayerMotor.Tethers: the rope this player is on, against where the partner is now.</summary>
        public static bool TetherFor(PlayerMotor me, out TetherLink link)
        {
            link = default;
            int slot = SlotOf(me.OwnerId);
            if (slot < 0) return false;
            PlayerMotor partner = Motor(Pairs[slot].Other(me.OwnerId));
            if (partner == null) return false;
            link = LinkTo(partner, Pairs[slot].Length);
            return true;
        }

        public static TetherLink LinkTo(PlayerMotor partner, float length)
        {
            MoveState p = partner.State;
            return new TetherLink { Active = true, Partner = p.Position, PartnerOnGround = p.OnGround, PartnerDucked = p.Ducked, Length = length };
        }

        /// <summary>
        /// Is <paramref name="who"/> held by the rope that ties them to <paramref name="partner"/> (below them, rope taut:
        /// hanging in the air or sliding on the snow under the ledge)?
        /// </summary>
        public static bool Hangs(PlayerMotor who, PlayerMotor partner, float length)
        {
            TetherLink l = LinkTo(partner, length);
            MoveState s = who.State;
            return Tether.IsHeld(in s, in l, MovementCvars.Config);
        }

        /// <summary>Is <paramref name="who"/> below <paramref name="partner"/> on their rope (taut or not)?</summary>
        public static bool Below(PlayerMotor who, PlayerMotor partner)
        {
            TetherLink l = LinkTo(partner, MaxLength.Value);
            MoveState s = who.State;
            return Tether.IsBelow(in s, in l, MovementCvars.Config);
        }

        public static string NameOf(int clientId) => PartyRoster.TryGet(clientId, out PartyMember m) && !string.IsNullOrEmpty(m.Name) ? m.Name : "your partner";

        /// <summary>Client: ask the host to rope up with (or untie from) this teammate.</summary>
        public static void Request(int partner, bool tie)
        {
            if (_manager == null || !_manager.IsClientStarted) return;
            _manager.ClientManager.Broadcast(new RopeRequestBroadcast { Partner = partner, Tie = tie });
        }

        private static void OnPair(RopePairBroadcast msg, Channel channel)
        {
            if (IsHost || msg.Slot >= Pairs.Length) return;
            Apply(msg);
        }

        private static void Apply(in RopePairBroadcast msg)
        {
            ref RopePair p = ref Pairs[msg.Slot];
            bool changed = p.Active != msg.Active || p.A != msg.A || p.B != msg.B;
            RopePair before = p;
            p.Active = msg.Active;
            p.A = msg.A;
            p.B = msg.B;
            p.Length = msg.Length;
            if (!changed) return;
            if (before.Active) PairChanged?.Invoke(before, false);
            if (p.Active) PairChanged?.Invoke(p, true);
        }

        // --- host ---------------------------------------------------------------------------------------------

        private static void OnRequest(NetworkConnection conn, RopeRequestBroadcast msg, Channel channel)
        {
            if (!IsHost) return;
            int me = conn.ClientId;
            PlayerMotor a = Motor(me), b = Motor(msg.Partner);
            if (a == null || b == null || me == msg.Partner) return;
            int slot = SlotOf(me);
            if (!msg.Tie)
            {
                // Untie: only from your own partner, and not while one of you hangs off the rope.
                if (slot < 0 || Pairs[slot].Other(me) != msg.Partner) return;
                float len = Pairs[slot].Length;
                if (Hangs(a, b, len) || Hangs(b, a, len)) return;
                HostSet(slot, default);
                return;
            }
            if (slot >= 0 || SlotOf(msg.Partner) >= 0) return;                  // one of you is roped to someone already
            EconomyProfile profile = EconomyNet.LedgerOf(me);
            if (profile == null || !EconomyNet.Owns(profile, UpgradeEffect.ClimbingRope)) return; // bought, not lent
            if (Vector3.Distance(a.transform.position, b.transform.position) > Reach.Value + ReachSlack) return;
            if (Downed(a) || Downed(b)) return;
            for (int i = 0; i < Pairs.Length; i++)
            {
                if (Pairs[i].Active) continue;
                HostSet(i, new RopePair { Active = true, A = me, B = msg.Partner, Length = MaxLength.Value });
                return;
            }
        }

        private static bool Downed(PlayerMotor m)
        {
            PlayerHealth h = m.GetComponent<PlayerHealth>();
            return h != null && h.Downed;
        }

        private static void HostSet(int slot, RopePair pair)
        {
            pair.SentLength = pair.Length;
            pair.SentTick = _manager.TimeManager.Tick;
            var msg = new RopePairBroadcast { Slot = (byte)slot, Active = pair.Active, A = pair.A, B = pair.B, Length = pair.Length };
            RopePair before = Pairs[slot];
            Pairs[slot] = pair;
            if (before.Active && (!pair.Active || before.A != pair.A || before.B != pair.B)) PairChanged?.Invoke(before, false);
            if (pair.Active && (!before.Active || before.A != pair.A || before.B != pair.B)) PairChanged?.Invoke(pair, true);
            Send(msg);
        }

        private static void Send(in RopePairBroadcast msg)
        {
            foreach (NetworkConnection c in _manager.ServerManager.Clients.Values)
                if (c.IsAuthenticated && !c.IsLocalClient) _manager.ServerManager.Broadcast(c, msg);
        }

        private static void OnClientLoaded(NetworkConnection conn, bool asServer)
        {
            if (!asServer || conn.IsLocalClient || !IsHost) return;
            for (int i = 0; i < Pairs.Length; i++)
                if (Pairs[i].Active)
                    _manager.ServerManager.Broadcast(conn, new RopePairBroadcast { Slot = (byte)i, Active = true, A = Pairs[i].A, B = Pairs[i].B, Length = Pairs[i].Length });
        }

        /// <summary>Host, every tick: climbing and hoisting take rope in; standing together lets it out; far apart, untied.</summary>
        private static void OnTick()
        {
            if (!IsHost) return;
            float dt = (float)_manager.TimeManager.TickDelta;
            uint tick = _manager.TimeManager.Tick;
            float max = MaxLength.Value, min = MovementCvars.Config.TetherMinLength;
            for (int i = 0; i < Pairs.Length; i++)
            {
                if (!Pairs[i].Active) continue;
                PlayerMotor a = Motor(Pairs[i].A), b = Motor(Pairs[i].B);
                if (a == null || b == null || Vector3.Distance(a.transform.position, b.transform.position) > BreakDistance.Value)
                {
                    HostSet(i, default); // left, respawned far away, or travelled
                    continue;
                }
                float len = Pairs[i].Length;
                float dist = Vector3.Distance(a.transform.position, b.transform.position);
                bool aHangs = Hangs(a, b, len), bHangs = Hangs(b, a, len);
                bool aBelow = Below(a, b), bBelow = Below(b, a);
                if (aBelow) len = TakeIn(len, dist, a, b, aHangs, dt);
                else if (bBelow) len = TakeIn(len, dist, b, a, bHangs, dt);
                if (!aBelow && !bBelow && a.State.OnGround && b.State.OnGround) len = max; // level on the ground together: the rope is let out
                len = Mathf.Clamp(len, min, max);
                Pairs[i].Length = len;
                bool due = tick - Pairs[i].SentTick >= SendEveryTicks;
                if (due && Mathf.Abs(len - Pairs[i].SentLength) >= SendStep || len >= max && Pairs[i].SentLength < max)
                {
                    Pairs[i].SentLength = len;
                    Pairs[i].SentTick = tick;
                    Send(new RopePairBroadcast { Slot = (byte)i, Active = true, A = Pairs[i].A, B = Pairs[i].B, Length = len });
                }
            }
        }

        /// <summary>
        /// Rope taken in for the one below: they climb it while it holds them (pushing forward); the one above hoists,
        /// crouched, holding Interact (first taking in any slack, then pulling them up).
        /// </summary>
        private static float TakeIn(float len, float dist, PlayerMotor below, PlayerMotor above, bool held, float dt)
        {
            float rate = 0f;
            if (held && below.LastCmd.Forward > ClimbInput) rate += ClimbSpeed.Value;
            MoveState h = above.State;
            bool hoisting = h.OnGround && h.Ducked && above.LastCmd.Has(MoveButtons.Interact);
            if (hoisting) rate += HoistSpeed.Value;
            if (rate <= 0f) return len;
            if (hoisting && dist < len) len = dist; // the slack comes in at once
            return len - rate * dt;
        }
    }
}
