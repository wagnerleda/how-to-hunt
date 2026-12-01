using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using HowToHunt.Avalanche;
using HowToHunt.Core;
using HowToHunt.Economy;
using HowToHunt.Foundation;
using HowToHunt.Hunting;
using HowToHunt.Player;
using HowToHunt.Sim.Hunting;
using UnityEngine;

namespace HowToHunt.Summit
{
    /// <summary>Host → everyone: where the Yeti's rite stands.</summary>
    public struct RiteStateBroadcast : IBroadcast
    {
        public byte Phase;
        public byte Gates;
        public bool Exposed;
        public bool FireLit;
        public byte Hunters;
    }

    /// <summary>What just happened in the rite (sounds, announcements).</summary>
    public enum RiteCue : byte { Wake, Wolves, Rain, Frost, RoarCharge, RoarBlast, Guardians, GuardiansDown, Trapped, Freed, Victory, Reset, Leap, Land, FinalPhase }

    /// <summary>Host → everyone: a moment of the rite, here, lasting this long.</summary>
    public struct RiteCueBroadcast : IBroadcast
    {
        public byte Cue;
        public Vector3 Position;
        public float Seconds;
    }

    public enum RiteRequestKind : byte { Wake, TakeTrap, SetTrap, TakeBack }

    /// <summary>Client → host: wake the Yeti, take a jaw trap at the pyramid, set it here, take it back.</summary>
    public struct RiteRequestBroadcast : IBroadcast
    {
        public byte Kind;
    }

    public enum TrapState : byte { Gone, Set, Sprung }

    /// <summary>Host → everyone: a jaw trap on the summit (set, sprung on the Yeti, or gone).</summary>
    public struct TrapBroadcast : IBroadcast
    {
        public ushort Id;
        public byte State;
        public Vector3 Position;
        public int Owner;
    }

    /// <summary>Host → one hunter: their jaw trap (carried, set, or kills still needed for the next).</summary>
    public struct TrapCarryBroadcast : IBroadcast
    {
        public bool Carrying;
        public bool Set;
        public byte KillsLeft;
    }

    /// <summary>A jaw trap on the summit, as everyone sees it.</summary>
    public struct TrapView
    {
        public ushort Id;
        public TrapState State;
        public Vector3 Position;
        public int Owner;
    }

    /// <summary>
    /// The Yeti's rite (owner, 2026-12-01: its fight after a famous boss fight's, adapted to the game): the Yeti waits by
    /// the stepped pyramid on the summit until a hunter wakes it there. Then it fights on the ice, now and then raining
    /// ice on everyone, spreading frost under them and calling a pack of frost wolves; every so often it leaps onto its
    /// pyramid and draws the storm in for a blizzard roar that freezes whoever isn't behind a pillar. Its hide turns most
    /// of a bullet; lured onto a jaw trap (taken at the pyramid, one each, recharged by killing its wolves and guardians)
    /// it is held with its heart bared. At two thirds and one third of its health it perches on the pyramid while its ice
    /// guardians fight; once they are down, the sacred fires burn (healed and warm) and it comes back down. If nobody is
    /// left standing up there, it heals and goes back to its watch. Host-authoritative; clients get the state and cues.
    /// </summary>
    public static class YetiRite
    {
        private const CvarFlags Sv = CvarFlags.Replicated | CvarFlags.Cheat;
        public static readonly BoolCvar Enabled = new BoolCvar("sv_yeti_rite", true, "The Yeti's rite on the summit (its fight in phases: traps, guardians, blizzard roar). Off: it fights like any boss.", Sv);
        public static readonly FloatCvar Hide = new FloatCvar("sv_yeti_hide", 0.2f, "Share of a hit that gets through the Yeti's hide.", Sv, 0f, 1f);
        public static readonly FloatCvar Heart = new FloatCvar("sv_yeti_heart", 4f, "Damage multiplier on the Yeti's bared heart (held in a jaw trap).", Sv, 0f, 20f);
        public static readonly FloatCvar PerHunter = new FloatCvar("sv_yeti_per_hunter", 0.6f, "Extra share of the Yeti's health for each hunter after the first who woke it.", Sv, 0f, 3f);
        public static readonly FloatCvar TrapTime = new FloatCvar("sv_yeti_trap_time", 8f, "Seconds a jaw trap holds the Yeti with its heart bared.", Sv, 1f, 60f);
        public static readonly IntCvar TrapKills = new IntCvar("sv_yeti_trap_kills", 3, "Kills (a frost wolf 1, an ice guardian 2) before a hunter can take another jaw trap.", Sv, 0, 50);
        public static readonly FloatCvar TrapImmune = new FloatCvar("sv_yeti_trap_immune", 6f, "Seconds after breaking free before another trap can hold the Yeti.", Sv, 0f, 60f);
        public static readonly FloatCvar TrapRadius = new FloatCvar("sv_yeti_trap_radius", 1.5f, "How close to a set trap the Yeti's feet must come to spring it (m).", Sv, 0.3f, 5f);
        public static readonly FloatCvar RainEvery = new FloatCvar("sv_yeti_rain_every", 16f, "Seconds between the Yeti's ice rains (0 = never).", Sv, 0f, 600f);
        public static readonly FloatCvar FrostEvery = new FloatCvar("sv_yeti_frost_every", 18f, "Seconds between the Yeti's frost zones (0 = never).", Sv, 0f, 600f);
        public static readonly FloatCvar WolvesEvery = new FloatCvar("sv_yeti_wolves_every", 35f, "Seconds between the Yeti's wolf packs, counted once the last pack is down (0 = never).", Sv, 0f, 600f);
        public static readonly FloatCvar RoarEvery = new FloatCvar("sv_yeti_roar_every", 55f, "Seconds between the Yeti's blizzard roars (0 = never).", Sv, 0f, 600f);
        public static readonly FloatCvar RoarCharge = new FloatCvar("sv_yeti_roar_charge", 4.5f, "Seconds the Yeti draws the storm in before its blizzard roar (time to reach a pillar).", Sv, 1f, 20f);
        public static readonly FloatCvar RoarDamage = new FloatCvar("sv_yeti_roar_damage", 60f, "Health the blizzard roar takes off a hunter not behind a pillar.", Sv, 0f, 200f);
        public static readonly FloatCvar RoarFreeze = new FloatCvar("sv_yeti_roar_freeze", 3f, "Seconds the blizzard roar freezes a hunter not behind a pillar.", Sv, 0f, 20f);
        public static readonly IntCvar GuardiansMax = new IntCvar("sv_yeti_guardians", 5, "Most ice guardians in one phase (one plus one per hunter, up to this).", Sv, 1, 8);
        public static readonly FloatCvar FireSeconds = new FloatCvar("sv_yeti_fire_time", 25f, "Seconds the sacred fires burn once the guardians are down.", Sv, 0f, 300f);
        public static readonly FloatCvar ResetAfter = new FloatCvar("sv_yeti_reset_after", 4f, "Seconds with no hunter standing on the summit before the Yeti heals and goes back to its watch.", Sv, 0.5f, 120f);

        public const string YetiKey = "prey.yeti", WolfKey = "prey.frost_wolf", GuardianKey = "prey.ice_guardian", FurKey = "upgrade.yeti_fur";

        private const float WakeSeconds = 3f;
        private const float FirstRain = 10f, FirstFrost = 18f, FirstWolves = 22f, FirstRoar = 40f;
        private const float FinalTempo = 0.75f;           // the last third: everything comes sooner
        private const float LeapSeconds = 1f, LeapArc = 3.2f, LeapDownGap = 3f;
        private const float LandRadius = 4.5f, LandDamage = 20f, LandPush = 14f, LandLift = 0.35f;
        private const float BlastHold = 1.3f, GuardianDelay = 1.2f, FireLeapDelay = 4f, ChestHeight = 2.2f;
        private const float StuckSeconds = 1.4f, StuckMove = 0.9f, StuckMinRange = 4.5f, StuckLeapArc = 6f, StuckLeapShort = 2.5f;
        private const float WolfRingInset = 5f;
        private const float GuardianInset = 2.7f;
        private const float ShardEvery = 5.5f, ShardMin = 8f, ShardMax = 40f, ShardSpeed = 18f, ShardRadius = 0.45f, ShardDamage = 10f, ShardHand = 2.6f;
        private const float FireReach = 2.4f;
        private const float WakeReach = 3.5f, TrapReach = 2.2f;
        private const int WolvesBase = 2, WolvesMax = 6, MaxTraps = 8;

        // --- shared state (host decides; clients mirror) ---------------------------------------------------------
        public static RitePhase Phase { get; private set; } = RitePhase.Dormant;
        public static int GatesPassed { get; private set; }
        public static bool Exposed { get; private set; }
        public static bool FireLit { get; private set; }
        public static int Hunters { get; private set; } = 1;
        /// <summary>Local Time.time the current phase started.</summary>
        public static float PhaseStartedAt { get; private set; }
        public static bool Active => Phase == RitePhase.Waking || Phase == RitePhase.Hunt || Phase == RitePhase.Trapped || Phase == RitePhase.Roar || Phase == RitePhase.Guardians;
        /// <summary>The Yeti out of reach on its pyramid (its blizzard roar, its guardians' phase).</summary>
        public static bool Perched => Phase == RitePhase.Roar || Phase == RitePhase.Guardians;

        public static event System.Action Changed;
        public static event System.Action<RiteCue, Vector3, float> Cued;
        public static event System.Action TrapsChanged;

        private static readonly List<TrapView> TrapList = new List<TrapView>(MaxTraps);
        public static IReadOnlyList<TrapView> Traps => TrapList;

        /// <summary>The local hunter's trap: carried, set, or kills still needed for the next.</summary>
        public static bool LocalCarrying { get; private set; }
        public static bool LocalSet { get; private set; }
        public static int LocalKillsLeft { get; private set; }

        // --- host ------------------------------------------------------------------------------------------
        private enum Step : byte { None, LeapUp, Charge, Hold, LeapDown, Waiting, Fire }

        private struct Leap
        {
            public bool Active;
            public Vector3 From, To;
            public float Start, Duration, Arc;
            public bool Slam;
        }

        private sealed class HunterTraps
        {
            public bool Carrying;
            public int KillsLeft;
            public ushort SetId;
        }

        private static NetworkManager _manager;
        private static PreyInstance _yeti;
        private static float _phaseTime;
        private static Step _step;
        private static float _stepEnd;
        private static Leap _leap;
        private static float _nextRain, _nextFrost, _nextWolves, _nextRoar;
        private static float _noHuntersSince = -1f;
        private static float _trapImmuneUntil, _trappedUntil, _fireUntil;
        private static ushort _trapSprung;
        private static bool _wakeRequested;
        private static Vector3 _stuckFrom;
        private static float _stuckSince;
        private static ushort _nextTrapId = 1;
        private static readonly Dictionary<int, HunterTraps> HunterState = new Dictionary<int, HunterTraps>(8);
        private static readonly List<PlayerHealth> OnTop = new List<PlayerHealth>(8);
        private static readonly HashSet<int> Healed = new HashSet<int>();
        private static readonly Dictionary<ushort, float> NextShard = new Dictionary<ushort, float>(8);
        private static readonly System.Random Rng = new System.Random(1993);
        private static PreyDefinition _wolfDef, _guardianDef;

        private static bool IsHost => _manager != null && _manager.IsServerStarted;

        public static void Register(ModuleRegistrar r)
        {
            r.Cvar(Enabled); r.Cvar(Hide); r.Cvar(Heart); r.Cvar(PerHunter); r.Cvar(TrapTime); r.Cvar(TrapKills); r.Cvar(TrapImmune); r.Cvar(TrapRadius);
            r.Cvar(RainEvery); r.Cvar(FrostEvery); r.Cvar(WolvesEvery); r.Cvar(RoarEvery); r.Cvar(RoarCharge); r.Cvar(RoarDamage); r.Cvar(RoarFreeze);
            r.Cvar(GuardiansMax); r.Cvar(FireSeconds); r.Cvar(ResetAfter);
            r.Command("yeti_wake", "yeti_wake: wake the Yeti on the summit now (host, sv_cheats 1).", _ => Cheat(r.Console, () => { _wakeRequested = true; return "The Yeti wakes."; }), CommandFlags.Cheat);
            r.Command("yeti_gate", "yeti_gate: bring the Yeti down to its next phase gate (host, sv_cheats 1).", _ => Cheat(r.Console, CheatGate), CommandFlags.Cheat);
            r.Command("yeti_trap", "yeti_trap: hand yourself a jaw trap (host, sv_cheats 1).", _ => Cheat(r.Console, CheatTrap), CommandFlags.Cheat);
            r.Command("yeti_status", "yeti_status: where the Yeti's rite stands (as this machine sees it).", _ => r.Console.Print(Status()));
        }

        public static void Attach(NetworkManager m)
        {
            _manager = m;
            ResetLocal();
            m.TimeManager.OnTick += OnTick;
            m.ClientManager.RegisterBroadcast<RiteStateBroadcast>(OnState);
            m.ClientManager.RegisterBroadcast<RiteCueBroadcast>(OnCue);
            m.ClientManager.RegisterBroadcast<TrapBroadcast>(OnTrap);
            m.ClientManager.RegisterBroadcast<TrapCarryBroadcast>(OnCarry);
            m.ServerManager.RegisterBroadcast<RiteRequestBroadcast>(OnRequest);
            m.SceneManager.OnClientLoadedStartScenes += OnClientLoaded;
            PreyWorld.HostHitRule = HitRule;
            EventBus.Subscribe<PreyTakenDown>(OnTakenDown);
            EventBus.Subscribe<BossDefeated>(OnBossDefeated);
        }

        public static void Detach()
        {
            if (PreyWorld.HostHitRule == HitRule) PreyWorld.HostHitRule = null;
            EventBus.Unsubscribe<PreyTakenDown>(OnTakenDown);
            EventBus.Unsubscribe<BossDefeated>(OnBossDefeated);
            if (_manager != null)
            {
                _manager.TimeManager.OnTick -= OnTick;
                _manager.SceneManager.OnClientLoadedStartScenes -= OnClientLoaded;
            }
            _manager = null;
            ResetLocal();
        }

        private static void ResetLocal()
        {
            _yeti = null;
            Phase = RitePhase.Dormant;
            GatesPassed = 0;
            Exposed = false;
            FireLit = false;
            Hunters = 1;
            _step = Step.None;
            _leap.Active = false;
            _wakeRequested = false;
            _noHuntersSince = -1f;
            HunterState.Clear();
            NextShard.Clear();
            Healed.Clear();
            TrapList.Clear();
            LocalCarrying = LocalSet = false;
            LocalKillsLeft = 0;
            RiteArena.Current?.LightFires(false);
            Changed?.Invoke();
            TrapsChanged?.Invoke();
        }

        /// <summary>The Yeti's prey slot in this level (null: no summit here).</summary>
        public static PreyInstance Yeti
        {
            get
            {
                if (_yeti != null && PreyWorld.Get(_yeti.Id) == _yeti) return _yeti;
                _yeti = null;
                IReadOnlyList<PreyInstance> all = PreyWorld.All;
                for (int i = 0; i < all.Count; i++)
                    if (all[i].Def != null && all[i].Def.Key == YetiKey) { _yeti = all[i]; break; }
                return _yeti;
            }
        }

        // --- host: the tick ------------------------------------------------------------------------------------

        private static void OnTick()
        {
            if (_manager == null) return;
            RiteHazards.ClientTick();
            if (!IsHost) return;
            RiteArena arena = RiteArena.Current;
            PreyInstance yeti = Yeti;
            if (arena == null || yeti == null) return;
            if (!Enabled.Value)
            {
                if (Phase != RitePhase.Dormant || yeti.Scripted) HostStandDown(yeti);
                return;
            }
            float now = Time.time;
            CollectOnTop(arena);
            RiteHazards.HostTick();
            HostShards(now);
            HostFire(arena, now);
            if (_leap.Active) StepLeap(yeti, now);

            switch (Phase)
            {
                case RitePhase.Fallen:
                    if (yeti.Alive) EnterDormant(arena, yeti);
                    return;
                case RitePhase.Dormant:
                    if (!yeti.Alive) { SetPhase(RitePhase.Fallen); return; }
                    HoldDormant(arena, yeti);
                    if (_wakeRequested && OnTop.Count > 0) EnterWaking(yeti);
                    _wakeRequested = false;
                    return;
            }

            // A fight is on.
            if (!yeti.Alive) { Victory(arena, yeti); return; }
            if (OnTop.Count == 0)
            {
                if (_noHuntersSince < 0f) _noHuntersSince = now;
                else if (now - _noHuntersSince >= ResetAfter.Value) { HostReset(arena, yeti); return; }
            }
            else _noHuntersSince = -1f;

            switch (Phase)
            {
                case RitePhase.Waking:
                    Hold(yeti, yeti.State.Position.ToUnity(), PreyAiState.Attack);
                    FaceNearest(yeti);
                    if (now - _phaseTime >= WakeSeconds) EnterHunt(yeti, now, first: true);
                    break;
                case RitePhase.Hunt: StepHunt(arena, yeti, now); break;
                case RitePhase.Trapped: StepTrapped(arena, yeti, now); break;
                case RitePhase.Roar: StepRoar(arena, yeti, now); break;
                case RitePhase.Guardians: StepGuardians(arena, yeti, now); break;
            }
        }

        /// <summary>Hunters on their feet on the summit (the fight's participants this tick).</summary>
        private static void CollectOnTop(RiteArena arena)
        {
            OnTop.Clear();
            IReadOnlyList<PlayerHealth> all = PlayerHealth.All;
            float hullY = MovementCvars.Config.HullHalfExtents.Y;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerHealth h = all[i];
                if (h == null || h.Downed || h.Motor == null) continue;
                if (arena.OnSummit(h.Motor.transform.position - Vector3.up * hullY)) OnTop.Add(h);
            }
        }

        private static void SetPhase(RitePhase phase)
        {
            Phase = phase;
            _phaseTime = Time.time;
            PhaseStartedAt = Time.time;
            _step = Step.None;
            SendState();
        }

        private static void EnterDormant(RiteArena arena, PreyInstance yeti)
        {
            Exposed = false;
            GatesPassed = 0;
            _leap.Active = false;
            yeti.Scripted = true;
            yeti.Directed = true;
            yeti.Waiting = true;
            yeti.State.Position = arena.DormantSpot.ToSim();
            yeti.State.Yaw = 180f;
            yeti.State.Ai = PreyAiState.Idle;
            yeti.State.Knock = default;
            SetPhase(RitePhase.Dormant);
        }

        /// <summary>The rite switched off: the Yeti fights like any boss again.</summary>
        private static void HostStandDown(PreyInstance yeti)
        {
            HostClearAdds();
            yeti.Scripted = false;
            yeti.Directed = false;
            yeti.Waiting = false;
            Exposed = false;
            FireLit = false;
            RiteArena.Current?.LightFires(false);
            SetPhase(RitePhase.Dormant);
        }

        private static void HoldDormant(RiteArena arena, PreyInstance yeti)
        {
            yeti.Scripted = true;
            yeti.Directed = true;
            yeti.Waiting = true;
            Hold(yeti, arena.DormantSpot, PreyAiState.Idle);
            if (yeti.Health < yeti.Def.MaxHealth)
            {
                yeti.Health = yeti.Def.MaxHealth;
                yeti.State.Health = yeti.Health;
            }
        }

        private static void EnterWaking(PreyInstance yeti)
        {
            Hunters = Mathf.Clamp(OnTop.Count, 1, 4);
            GatesPassed = 0;
            Exposed = false;
            yeti.Waiting = false;
            yeti.Damagers.Clear();
            HostClearTraps();
            HunterState.Clear();
            for (int i = 0; i < OnTop.Count; i++) HunterOf(OnTop[i].OwnerId);
            SetPhase(RitePhase.Waking);
            Cue(RiteCue.Wake, yeti.State.Position.ToUnity(), WakeSeconds);
            SendCarryAll();
        }

        private static void EnterHunt(PreyInstance yeti, float now, bool first)
        {
            yeti.Directed = false;
            yeti.State.Ai = PreyAiState.Chase;
            yeti.State.Cooldown = 0.6f;
            yeti.State.ProvokedUntil = now + 30f;
            _stuckFrom = yeti.State.Position.ToUnity();
            _stuckSince = now;
            float tempo = GatesPassed >= RiteRules.Gates ? FinalTempo : 1f;
            if (first)
            {
                _nextRain = now + FirstRain;
                _nextFrost = now + FirstFrost;
                _nextWolves = now + FirstWolves;
                _nextRoar = now + FirstRoar;
            }
            else
            {
                // Back from its pyramid: a breath before its storm comes again.
                _nextRain = Mathf.Max(_nextRain, now + FirstRain * 0.6f * tempo);
                _nextFrost = Mathf.Max(_nextFrost, now + FirstFrost * 0.6f * tempo);
                _nextWolves = Mathf.Max(_nextWolves, now + FirstWolves * 0.6f * tempo);
                _nextRoar = Mathf.Max(_nextRoar, now + FirstRoar * tempo);
            }
            SetPhase(RitePhase.Hunt);
        }

        private static void StepHunt(RiteArena arena, PreyInstance yeti, float now)
        {
            if (_leap.Active) return; // leaping at someone who hid (lands with a slam)
            yeti.Directed = false;
            if (RiteRules.AtGate(yeti.Health, yeti.Def.MaxHealth, GatesPassed)) { EnterGuardians(arena, yeti); return; }

            Vector3 feet = yeti.State.Position.ToUnity();
            // A jaw trap under its feet: held, heart bared.
            if (now >= _trapImmuneUntil)
                for (int i = 0; i < TrapList.Count; i++)
                {
                    TrapView t = TrapList[i];
                    if (t.State != TrapState.Set || !RiteRules.OnTrap(t.Position.ToSim(), yeti.State.Position, TrapRadius.Value)) continue;
                    EnterTrapped(yeti, i, now);
                    return;
                }

            // Stuck against a pillar or the pyramid while its prey hides behind it (charging, yet going nowhere): it leaps
            // at them. Winding up, striking or circling in reach doesn't count.
            PlayerHealth target = Nearest(feet);
            bool charging = yeti.State.Ai == PreyAiState.Chase && yeti.State.Speed > 1f;
            if (!charging || (feet - _stuckFrom).sqrMagnitude > StuckMove * StuckMove) { _stuckFrom = feet; _stuckSince = now; }
            else if (target != null && now - _stuckSince > StuckSeconds)
            {
                Vector3 to = target.Motor.transform.position - Vector3.up * MovementCvars.Config.HullHalfExtents.Y;
                Vector3 flat = to - feet;
                flat.y = 0f;
                if (flat.magnitude > StuckMinRange)
                {
                    Vector3 land = to - flat.normalized * StuckLeapShort;
                    if (arena.OverPyramid(land, 0.5f)) land = arena.BesidePyramid(land, LeapDownGap);
                    land.y = arena.FloorY;
                    StartLeap(yeti, feet, land, StuckLeapArc, LeapSeconds * 1.1f, slam: true);
                    _stuckFrom = land;
                    _stuckSince = now + LeapSeconds;
                    return;
                }
            }

            float tempo = GatesPassed >= RiteRules.Gates ? FinalTempo : 1f;
            if (RoarEvery.Value > 0f && now >= _nextRoar) { EnterRoar(arena, yeti); return; }
            if (WolvesEvery.Value > 0f && now >= _nextWolves && !AnyAlive(WolfKey))
            {
                HostWolves(arena, yeti);
                _nextWolves = now + WolvesEvery.Value * tempo;
            }
            if (RainEvery.Value > 0f && now >= _nextRain)
            {
                _nextRain = now + RainEvery.Value * tempo;
                for (int i = 0; i < OnTop.Count; i++) RiteHazards.HostRain(Feet(OnTop[i]), OnTop[i].Motor.State.Velocity.ToUnity());
                Cue(RiteCue.Rain, feet, 0f);
            }
            if (FrostEvery.Value > 0f && now >= _nextFrost)
            {
                _nextFrost = now + FrostEvery.Value * tempo;
                for (int i = 0; i < OnTop.Count; i++) RiteHazards.HostFrost(Feet(OnTop[i]));
                Cue(RiteCue.Frost, feet, RiteHazards.FrostTelegraph.Value);
            }
        }

        private static void EnterTrapped(PreyInstance yeti, int trapIndex, float now)
        {
            TrapView t = TrapList[trapIndex];
            t.State = TrapState.Sprung;
            TrapList[trapIndex] = t;
            SendTrap(t);
            _trapSprung = t.Id;
            _trappedUntil = now + TrapTime.Value;
            yeti.Directed = true;
            yeti.State.Position = t.Position.ToSim();
            yeti.State.Knock = default;
            Exposed = true;
            SetPhase(RitePhase.Trapped);
            Cue(RiteCue.Trapped, t.Position, TrapTime.Value);
        }

        private static void StepTrapped(RiteArena arena, PreyInstance yeti, float now)
        {
            Hold(yeti, yeti.State.Position.ToUnity(), PreyAiState.Stunned);
            bool gate = RiteRules.AtGate(yeti.Health, yeti.Def.MaxHealth, GatesPassed);
            if (now < _trappedUntil && !gate) return;
            // It tears free (or its health reached a gate: straight up its pyramid).
            Exposed = false;
            HostRemoveTrap(_trapSprung);
            _trapImmuneUntil = now + TrapImmune.Value;
            Cue(RiteCue.Freed, yeti.State.Position.ToUnity(), 0f);
            if (gate) EnterGuardians(arena, yeti);
            else EnterHunt(yeti, now, first: false);
        }

        private static void EnterRoar(RiteArena arena, PreyInstance yeti)
        {
            Exposed = false;
            SetPhase(RitePhase.Roar);
            _step = Step.LeapUp;
            StartLeap(yeti, yeti.State.Position.ToUnity(), arena.Top, LeapArc, LeapSeconds, slam: true);
        }

        private static void StepRoar(RiteArena arena, PreyInstance yeti, float now)
        {
            switch (_step)
            {
                case Step.LeapUp:
                    if (_leap.Active) return;
                    _step = Step.Charge;
                    _stepEnd = now + RoarCharge.Value;
                    Cue(RiteCue.RoarCharge, arena.Top, RoarCharge.Value);
                    return;
                case Step.Charge:
                    Hold(yeti, arena.Top, PreyAiState.Attack);
                    FaceNearest(yeti);
                    if (now < _stepEnd) return;
                    HostBlast(arena);
                    _step = Step.Hold;
                    _stepEnd = now + BlastHold;
                    return;
                case Step.Hold:
                    Hold(yeti, arena.Top, PreyAiState.Idle);
                    if (now < _stepEnd) return;
                    _step = Step.LeapDown;
                    LeapDown(arena, yeti);
                    return;
                case Step.LeapDown:
                    if (_leap.Active) return;
                    float tempo = GatesPassed >= RiteRules.Gates ? FinalTempo : 1f;
                    _nextRoar = now + RoarEvery.Value * tempo;
                    EnterHunt(yeti, now, first: false);
                    return;
            }
        }

        /// <summary>The blizzard roar: everyone on the summit the Yeti can see from its pyramid is frozen and hurt.</summary>
        private static void HostBlast(RiteArena arena)
        {
            Vector3 chest = arena.Top + Vector3.up * ChestHeight;
            Cue(RiteCue.RoarBlast, chest, 0f);
            for (int i = 0; i < OnTop.Count; i++)
            {
                PlayerHealth h = OnTop[i];
                Vector3 body = h.Motor.transform.position;
                if (RiteRules.Covered(SimWorld.Current, chest.ToSim(), body.ToSim())) continue; // behind a pillar
                h.Motor.HostFreeze(RoarFreeze.Value);
                h.HostDamage(RoarDamage.Value, -1);
            }
        }

        private static void EnterGuardians(RiteArena arena, PreyInstance yeti)
        {
            Exposed = false;
            SetPhase(RitePhase.Guardians);
            _step = Step.LeapUp;
            StartLeap(yeti, yeti.State.Position.ToUnity(), arena.Top, LeapArc, LeapSeconds, slam: true);
            Cue(RiteCue.Guardians, arena.Top, 0f);
        }

        private static void StepGuardians(RiteArena arena, PreyInstance yeti, float now)
        {
            switch (_step)
            {
                case Step.LeapUp:
                    if (_leap.Active) return;
                    _step = Step.Hold;
                    _stepEnd = now + GuardianDelay;
                    return;
                case Step.Hold:
                    Hold(yeti, arena.Top, PreyAiState.Attack);
                    FaceNearest(yeti);
                    if (now < _stepEnd) return;
                    HostGuardians(arena);
                    _step = Step.Waiting;
                    return;
                case Step.Waiting:
                    Hold(yeti, arena.Top, PreyAiState.Idle);
                    FaceNearest(yeti);
                    if (AnyAlive(GuardianKey)) return;
                    // Its guardians are down: the next third of the fight, after the sacred fire.
                    GatesPassed++;
                    FireLit = FireSeconds.Value > 0f;
                    _fireUntil = now + FireSeconds.Value;
                    Healed.Clear();
                    arena.LightFires(FireLit);
                    SendState();
                    Cue(RiteCue.GuardiansDown, arena.Center, FireSeconds.Value);
                    _step = Step.Fire;
                    _stepEnd = now + FireLeapDelay;
                    return;
                case Step.Fire:
                    Hold(yeti, arena.Top, PreyAiState.Idle);
                    if (now < _stepEnd) return;
                    _step = Step.LeapDown;
                    LeapDown(arena, yeti);
                    if (GatesPassed >= RiteRules.Gates) Cue(RiteCue.FinalPhase, arena.Top, 0f);
                    return;
                case Step.LeapDown:
                    if (_leap.Active) return;
                    EnterHunt(yeti, now, first: false);
                    return;
            }
        }

        private static void LeapDown(RiteArena arena, PreyInstance yeti)
        {
            PlayerHealth target = Nearest(arena.Center);
            Vector3 toward = target != null ? target.Motor.transform.position : arena.DormantSpot;
            Vector3 land = arena.BesidePyramid(toward, LeapDownGap);
            land.y = arena.FloorY;
            StartLeap(yeti, arena.Top, land, LeapArc, LeapSeconds, slam: true);
        }

        private static void HostWolves(RiteArena arena, PreyInstance yeti)
        {
            int want = Mathf.Min(WolvesMax, WolvesBase + Mathf.Clamp(OnTop.Count, 1, 4));
            float start = (float)Rng.NextDouble() * Mathf.PI * 2f;
            int spawned = 0;
            IReadOnlyList<PreyInstance> all = PreyWorld.All;
            for (int i = 0; i < all.Count && spawned < want; i++)
            {
                PreyInstance p = all[i];
                if (p.Alive || p.Def == null || p.Def.Key != WolfKey) continue;
                float a = start + spawned * Mathf.PI * 2f / want;
                Vector3 at = arena.Center + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (arena.Radius - WolfRingInset) + Vector3.up;
                if (!PreyWorld.HostSpawnAt(p, at)) continue;
                p.Scripted = true;
                p.State.ProvokedUntil = Time.time + 60f;
                spawned++;
            }
            if (spawned > 0) Cue(RiteCue.Wolves, yeti.State.Position.ToUnity(), 0f);
        }

        private static void HostGuardians(RiteArena arena)
        {
            int want = Mathf.Min(GuardiansMax.Value, 1 + Mathf.Clamp(OnTop.Count, 1, 4));
            IReadOnlyList<Vector3> pillars = arena.Pillars;
            int start = Rng.Next(Mathf.Max(1, pillars.Count));
            int spawned = 0;
            IReadOnlyList<PreyInstance> all = PreyWorld.All;
            for (int i = 0; i < all.Count && spawned < want; i++)
            {
                PreyInstance p = all[i];
                if (p.Alive || p.Def == null || p.Def.Key != GuardianKey) continue;
                Vector3 at = arena.Center + Vector3.forward * (arena.Radius * 0.5f);
                if (pillars.Count > 0)
                {
                    // Out of the ice at the foot of a pillar, on its inner side (every other pillar first: spread out).
                    Vector3 pillar = pillars[(start + spawned * 2 + spawned / Mathf.Max(1, (pillars.Count + 1) / 2)) % pillars.Count];
                    Vector3 inward = arena.Center - pillar;
                    inward.y = 0f;
                    at = pillar + inward.normalized * GuardianInset;
                }
                at.y = arena.FloorY + 1f;
                if (!PreyWorld.HostSpawnAt(p, at)) continue;
                p.Scripted = true;
                p.State.ProvokedUntil = Time.time + 120f;
                NextShard[p.Id] = Time.time + ShardEvery * (0.6f + 0.8f * (float)Rng.NextDouble());
                spawned++;
            }
        }

        /// <summary>Host: ice guardians lob shards of ice at hunters keeping their distance (they burst when shot).</summary>
        private static void HostShards(float now)
        {
            IReadOnlyList<PreyInstance> all = PreyWorld.All;
            for (int i = 0; i < all.Count; i++)
            {
                PreyInstance p = all[i];
                if (!p.Alive || p.Directed || p.Def == null || p.Def.Key != GuardianKey) continue;
                if (p.State.Ai != PreyAiState.Chase) continue;
                if (NextShard.TryGetValue(p.Id, out float next) && now < next) continue;
                Vector3 from = p.State.Position.ToUnity();
                PlayerHealth target = null;
                float best = ShardMax;
                for (int k = 0; k < OnTop.Count; k++)
                {
                    Vector3 d = OnTop[k].Motor.transform.position - from;
                    d.y = 0f;
                    float dist = d.magnitude;
                    if (dist < ShardMin || dist >= best) continue;
                    best = dist;
                    target = OnTop[k];
                }
                NextShard[p.Id] = now + ShardEvery * (0.8f + 0.4f * (float)Rng.NextDouble());
                if (target == null) continue;
                Vector3 to = Feet(target);
                Vector3 flat = to - from;
                flat.y = 0f;
                Snowballs.HostThrow(from + Vector3.up * ShardHand + flat.normalized, to, ShardSpeed, ShardRadius, ShardDamage);
            }
        }

        /// <summary>Host: the sacred fires heal (fully, once per fire) and warm whoever comes to them.</summary>
        private static void HostFire(RiteArena arena, float now)
        {
            if (!FireLit) return;
            if (now >= _fireUntil)
            {
                FireLit = false;
                arena.LightFires(false);
                SendState();
                return;
            }
            IReadOnlyList<GameObject> fires = arena.Fires;
            for (int i = 0; i < OnTop.Count; i++)
            {
                PlayerHealth h = OnTop[i];
                if (Healed.Contains(h.OwnerId)) continue;
                Vector3 at = h.Motor.transform.position;
                for (int f = 0; f < fires.Count; f++)
                {
                    if (fires[f] == null || (fires[f].transform.position - at).sqrMagnitude > FireReach * FireReach * 4f) continue;
                    Vector3 d = fires[f].transform.position - at;
                    d.y *= 0.5f;
                    if (d.sqrMagnitude > FireReach * FireReach) continue;
                    h.HostHeal(PlayerHealth.MaxHealth);
                    Healed.Add(h.OwnerId);
                    break;
                }
            }
        }

        private static void Victory(RiteArena arena, PreyInstance yeti)
        {
            Exposed = false;
            FireLit = false;
            arena.LightFires(false);
            _leap.Active = false;
            Cue(RiteCue.Victory, yeti.State.Position.ToUnity(), 0f);
            HostClearAdds();
            SetPhase(RitePhase.Fallen);
        }

        /// <summary>Nobody left standing up there: the Yeti heals and goes back to its watch.</summary>
        private static void HostReset(RiteArena arena, PreyInstance yeti)
        {
            HostClearAdds();
            FireLit = false;
            arena.LightFires(false);
            yeti.Health = yeti.Def.MaxHealth;
            yeti.State.Health = yeti.Health;
            yeti.Damagers.Clear();
            Cue(RiteCue.Reset, arena.Center, 0f);
            EnterDormant(arena, yeti);
        }

        /// <summary>Wolves and guardians sent away, traps and storm gone.</summary>
        private static void HostClearAdds()
        {
            IReadOnlyList<PreyInstance> all = PreyWorld.All;
            for (int i = 0; i < all.Count; i++)
            {
                PreyInstance p = all[i];
                if (p.Def == null || (p.Def.Key != WolfKey && p.Def.Key != GuardianKey)) continue;
                p.Scripted = false;
                if (p.Alive) PreyWorld.HostDespawn(p);
            }
            NextShard.Clear();
            HostClearTraps();
            RiteHazards.Clear();
            foreach (KeyValuePair<int, HunterTraps> kv in HunterState) { kv.Value.Carrying = false; kv.Value.KillsLeft = 0; kv.Value.SetId = 0; }
            SendCarryAll();
        }

        // --- host: moving the Yeti itself ------------------------------------------------------------------

        private static void StartLeap(PreyInstance yeti, Vector3 from, Vector3 to, float arc, float seconds, bool slam)
        {
            _leap = new Leap { Active = true, From = from, To = to, Start = Time.time, Duration = seconds, Arc = arc, Slam = slam };
            yeti.Directed = true;
            yeti.State.Ai = PreyAiState.Pounce;
            yeti.State.Knock = default;
            Vector3 d = to - from;
            if (new Vector2(d.x, d.z).sqrMagnitude > 0.01f) yeti.State.Yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            Cue(RiteCue.Leap, from, seconds);
        }

        private static void StepLeap(PreyInstance yeti, float now)
        {
            float u = (now - _leap.Start) / Mathf.Max(0.05f, _leap.Duration);
            yeti.State.Position = RiteRules.LeapAt(_leap.From.ToSim(), _leap.To.ToSim(), _leap.Arc, u);
            yeti.State.Ai = PreyAiState.Pounce;
            if (u < 1f) return;
            _leap.Active = false;
            yeti.State.Ai = PreyAiState.Idle;
            if (_leap.Slam) HostLand(_leap.To);
            if (Phase == RitePhase.Hunt)
            {
                yeti.Directed = false;
                yeti.State.Ai = PreyAiState.Chase;
                yeti.State.Cooldown = 0.5f;
            }
        }

        /// <summary>It lands: hunters close by are hurt and thrown outward (off the pyramid's top, too).</summary>
        private static void HostLand(Vector3 at)
        {
            Cue(RiteCue.Land, at, 0f);
            float hullY = MovementCvars.Config.HullHalfExtents.Y;
            IReadOnlyList<PlayerHealth> all = PlayerHealth.All;
            for (int i = 0; i < all.Count; i++)
            {
                PlayerHealth h = all[i];
                if (h == null || h.Downed || h.Motor == null) continue;
                Vector3 feet = h.Motor.transform.position - Vector3.up * hullY;
                if (!RiteRules.InRing(at.ToSim(), LandRadius, feet.ToSim(), 2.5f)) continue;
                Vector3 away = feet - at;
                away.y = 0f;
                away = away.sqrMagnitude > 1e-3f ? away.normalized : Vector3.forward;
                h.HostDamage(LandDamage, -1);
                h.Motor.HostPush(away * LandPush + Vector3.up * (LandPush * LandLift));
            }
        }

        private static void Hold(PreyInstance yeti, Vector3 at, PreyAiState ai)
        {
            if (_leap.Active) return;
            yeti.Directed = true;
            yeti.State.Position = at.ToSim();
            yeti.State.Ai = ai;
            yeti.State.Speed = 0f;
            yeti.State.Knock = default;
        }

        private static void FaceNearest(PreyInstance yeti)
        {
            Vector3 at = yeti.State.Position.ToUnity();
            PlayerHealth h = Nearest(at);
            if (h == null) return;
            Vector3 d = h.Motor.transform.position - at;
            if (new Vector2(d.x, d.z).sqrMagnitude < 0.01f) return;
            yeti.State.Yaw = Mathf.MoveTowardsAngle(yeti.State.Yaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, 240f * (float)_manager.TimeManager.TickDelta);
        }

        private static PlayerHealth Nearest(Vector3 at)
        {
            PlayerHealth best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < OnTop.Count; i++)
            {
                float d = (OnTop[i].Motor.transform.position - at).sqrMagnitude;
                if (d < bestD) { bestD = d; best = OnTop[i]; }
            }
            return best;
        }

        private static Vector3 Feet(PlayerHealth h) => h.Motor.transform.position - Vector3.up * MovementCvars.Config.HullHalfExtents.Y;

        private static bool AnyAlive(string key)
        {
            IReadOnlyList<PreyInstance> all = PreyWorld.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i].Alive && all[i].Def != null && all[i].Def.Key == key) return true;
            return false;
        }

        // --- host: hits, kills, the boss's fall ------------------------------------------------------------

        /// <summary>PreyWorld.HostHitRule: the Yeti's hide, its bared heart, the phase gates; a hit wakes it if it waits.</summary>
        private static float HitRule(PreyInstance prey, out float floor)
        {
            floor = 0f;
            if (!Enabled.Value || prey != _yeti) return 1f;
            switch (Phase)
            {
                case RitePhase.Dormant:
                    _wakeRequested = true;
                    return 0f;
                case RitePhase.Waking:
                case RitePhase.Fallen:
                    return 0f;
            }
            if (Perched) return 0f;
            floor = RiteRules.GateHealth(prey.Def.MaxHealth, GatesPassed);
            return RiteRules.DamageScale(false, Exposed, Hunters, Hide.Value, Heart.Value, PerHunter.Value);
        }

        /// <summary>A wolf or a guardian down: its killer is closer to their next jaw trap.</summary>
        private static void OnTakenDown(in PreyTakenDown e)
        {
            if (!IsHost || !Active) return;
            _wolfDef ??= ContentRegistry.Get<PreyDefinition>(WolfKey);
            _guardianDef ??= ContentRegistry.Get<PreyDefinition>(GuardianKey);
            int worth = _wolfDef != null && e.Prey == _wolfDef.Id ? 1 : _guardianDef != null && e.Prey == _guardianDef.Id ? 2 : 0;
            if (worth == 0) return;
            HunterTraps h = HunterOf(e.ClientId);
            if (h.KillsLeft <= 0) return;
            h.KillsLeft = Mathf.Max(0, h.KillsLeft - worth);
            SendCarry(e.ClientId, h);
        }

        /// <summary>The Yeti fell: the first time, each hunter who fought it wins its fur.</summary>
        private static void OnBossDefeated(in BossDefeated e)
        {
            if (!IsHost || _yeti == null || e.Instance != _yeti.Id) return;
            UpgradeDefinition fur = ContentRegistry.Get<UpgradeDefinition>(FurKey);
            if (fur == null) return;
            for (int i = 0; i < _yeti.Damagers.Count; i++) EconomyNet.HostGive(_yeti.Damagers[i], fur);
        }

        // --- host: jaw traps -------------------------------------------------------------------------------

        private static HunterTraps HunterOf(int clientId)
        {
            if (!HunterState.TryGetValue(clientId, out HunterTraps h))
            {
                h = new HunterTraps();
                HunterState[clientId] = h;
            }
            return h;
        }

        private static void OnRequest(NetworkConnection conn, RiteRequestBroadcast msg, Channel channel)
        {
            RiteArena arena = RiteArena.Current;
            PreyInstance yeti = Yeti;
            if (arena == null || yeti == null || !Enabled.Value) return;
            PlayerHealth me = HealthOf(conn.ClientId);
            if (me == null || me.Downed || me.Motor == null) return;
            Vector3 feet = Feet(me);
            HunterTraps h = HunterOf(conn.ClientId);
            switch ((RiteRequestKind)msg.Kind)
            {
                case RiteRequestKind.Wake:
                    if (Phase == RitePhase.Dormant && yeti.Alive && arena.NearPyramid(feet, WakeReach + 1f)) _wakeRequested = true;
                    return;
                case RiteRequestKind.TakeTrap:
                    if (!Active || h.Carrying || h.SetId != 0 || h.KillsLeft > 0 || !arena.NearPyramid(feet, WakeReach + 1f)) return;
                    h.Carrying = true;
                    SendCarry(conn.ClientId, h);
                    return;
                case RiteRequestKind.SetTrap:
                {
                    if (!Active || !h.Carrying || !me.Motor.State.OnGround || !arena.OnSummit(feet, 0f) || arena.OverPyramid(feet, 0.6f)) return;
                    if (TrapList.Count >= MaxTraps) return;
                    var t = new TrapView { Id = _nextTrapId++, State = TrapState.Set, Position = feet, Owner = conn.ClientId };
                    if (_nextTrapId == 0) _nextTrapId = 1;
                    TrapList.Add(t);
                    h.Carrying = false;
                    h.SetId = t.Id;
                    h.KillsLeft = TrapKills.Value;
                    SendTrap(t);
                    SendCarry(conn.ClientId, h);
                    return;
                }
                case RiteRequestKind.TakeBack:
                    for (int i = 0; i < TrapList.Count; i++)
                    {
                        TrapView t = TrapList[i];
                        if (t.Owner != conn.ClientId || t.State != TrapState.Set) continue;
                        if ((t.Position - feet).sqrMagnitude > (TrapReach + 0.5f) * (TrapReach + 0.5f)) continue;
                        HostRemoveTrap(t.Id);
                        h.Carrying = true;
                        h.KillsLeft = 0;
                        SendCarry(conn.ClientId, h);
                        return;
                    }
                    return;
            }
        }

        private static void HostRemoveTrap(ushort id)
        {
            for (int i = 0; i < TrapList.Count; i++)
            {
                if (TrapList[i].Id != id) continue;
                TrapView t = TrapList[i];
                TrapList.RemoveAt(i);
                t.State = TrapState.Gone;
                SendTrap(t);
                foreach (KeyValuePair<int, HunterTraps> kv in HunterState)
                    if (kv.Value.SetId == id) { kv.Value.SetId = 0; SendCarry(kv.Key, kv.Value); }
                return;
            }
        }

        private static void HostClearTraps()
        {
            while (TrapList.Count > 0) HostRemoveTrap(TrapList[TrapList.Count - 1].Id);
        }

        private static PlayerHealth HealthOf(int clientId)
        {
            IReadOnlyList<PlayerHealth> all = PlayerHealth.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i] != null && all[i].OwnerId == clientId) return all[i];
            return null;
        }

        // --- network ---------------------------------------------------------------------------------------

        private static RiteStateBroadcast StateMessage() => new RiteStateBroadcast
        {
            Phase = (byte)Phase, Gates = (byte)GatesPassed, Exposed = Exposed, FireLit = FireLit, Hunters = (byte)Hunters,
        };

        private static void SendState()
        {
            Changed?.Invoke();
            if (!IsHost) return;
            SendOthers(StateMessage());
        }

        private static void Cue(RiteCue cue, Vector3 at, float seconds)
        {
            Cued?.Invoke(cue, at, seconds);
            if (IsHost) SendOthers(new RiteCueBroadcast { Cue = (byte)cue, Position = at, Seconds = seconds });
        }

        private static void SendTrap(TrapView t)
        {
            TrapsChanged?.Invoke();
            if (IsHost) SendOthers(new TrapBroadcast { Id = t.Id, State = (byte)t.State, Position = t.Position, Owner = t.Owner });
        }

        private static void SendCarry(int clientId, HunterTraps h)
        {
            var msg = new TrapCarryBroadcast { Carrying = h.Carrying, Set = h.SetId != 0, KillsLeft = (byte)Mathf.Clamp(h.KillsLeft, 0, 255) };
            NetworkConnection conn = null;
            foreach (NetworkConnection c in _manager.ServerManager.Clients.Values)
                if (c.ClientId == clientId) { conn = c; break; }
            if (conn == null) return;
            if (conn.IsLocalClient) ApplyCarry(msg);
            else _manager.ServerManager.Broadcast(conn, msg);
        }

        private static void SendCarryAll()
        {
            foreach (KeyValuePair<int, HunterTraps> kv in HunterState) SendCarry(kv.Key, kv.Value);
        }

        private static void SendOthers<T>(T msg) where T : struct, IBroadcast
        {
            foreach (NetworkConnection c in _manager.ServerManager.Clients.Values)
                if (c.IsAuthenticated && !c.IsLocalClient) _manager.ServerManager.Broadcast(c, msg);
        }

        private static void OnClientLoaded(NetworkConnection conn, bool asServer)
        {
            if (!asServer || conn.IsLocalClient || !IsHost) return;
            _manager.ServerManager.Broadcast(conn, StateMessage());
            for (int i = 0; i < TrapList.Count; i++)
            {
                TrapView t = TrapList[i];
                _manager.ServerManager.Broadcast(conn, new TrapBroadcast { Id = t.Id, State = (byte)t.State, Position = t.Position, Owner = t.Owner });
            }
        }

        /// <summary>Client: ask the host (wake the Yeti, take a trap, set it, take it back).</summary>
        public static void Request(RiteRequestKind kind)
        {
            if (_manager == null || !_manager.IsClientStarted) return;
            _manager.ClientManager.Broadcast(new RiteRequestBroadcast { Kind = (byte)kind });
        }

        private static void OnState(RiteStateBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            var phase = (RitePhase)msg.Phase;
            if (phase != Phase) PhaseStartedAt = Time.time;
            Phase = phase;
            GatesPassed = msg.Gates;
            Exposed = msg.Exposed;
            FireLit = msg.FireLit;
            Hunters = msg.Hunters;
            PreyInstance yeti = Yeti;
            if (yeti != null) yeti.Waiting = Phase == RitePhase.Dormant || Phase == RitePhase.Fallen;
            RiteArena.Current?.LightFires(FireLit);
            Changed?.Invoke();
        }

        private static void OnCue(RiteCueBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            Cued?.Invoke((RiteCue)msg.Cue, msg.Position, msg.Seconds);
        }

        private static void OnTrap(TrapBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            for (int i = 0; i < TrapList.Count; i++)
            {
                if (TrapList[i].Id != msg.Id) continue;
                if (msg.State == (byte)TrapState.Gone) TrapList.RemoveAt(i);
                else TrapList[i] = new TrapView { Id = msg.Id, State = (TrapState)msg.State, Position = msg.Position, Owner = msg.Owner };
                TrapsChanged?.Invoke();
                return;
            }
            if (msg.State != (byte)TrapState.Gone && TrapList.Count < MaxTraps)
                TrapList.Add(new TrapView { Id = msg.Id, State = (TrapState)msg.State, Position = msg.Position, Owner = msg.Owner });
            TrapsChanged?.Invoke();
        }

        private static void OnCarry(TrapCarryBroadcast msg, Channel channel)
        {
            if (IsHost) return;
            ApplyCarry(msg);
        }

        private static void ApplyCarry(TrapCarryBroadcast msg)
        {
            LocalCarrying = msg.Carrying;
            LocalSet = msg.Set;
            LocalKillsLeft = msg.KillsLeft;
            TrapsChanged?.Invoke();
        }

        /// <summary>What this machine knows of the rite, in one line (yeti_status; the two-instance test reads it off a guest).</summary>
        private static string Status()
        {
            PreyInstance yeti = Yeti;
            int ice = 0, frost = 0, wolves = 0, guardians = 0;
            for (int i = 0; i < RiteHazards.Drops.Length; i++) if (RiteHazards.Drops[i].Active) ice++;
            for (int i = 0; i < RiteHazards.Zones.Length; i++) if (RiteHazards.Zones[i].Active) frost++;
            IReadOnlyList<PreyInstance> all = PreyWorld.All;
            for (int i = 0; i < all.Count; i++)
            {
                if (!all[i].Alive || all[i].Def == null) continue;
                if (all[i].Def.Key == WolfKey) wolves++;
                else if (all[i].Def.Key == GuardianKey) guardians++;
            }
            string trap = LocalCarrying ? "carried" : LocalSet ? "set" : LocalKillsLeft > 0 ? $"{LocalKillsLeft} kills to go" : "ready";
            return $"Yeti rite: {Phase}, gates passed {GatesPassed}, heart {(Exposed ? "bared" : "hidden")}, fire {(FireLit ? "lit" : "out")}, hunters {Hunters}" +
                   (yeti != null ? $", health {yeti.Health:0}/{yeti.Def.MaxHealth:0}{(yeti.Waiting ? " (waiting)" : "")}" : "") +
                   $"; traps {TrapList.Count}, ice {ice}, frost {frost}, wolves {wolves}, guardians {guardians}, your trap {trap}, fur capes {FurCapes.Worn}";
        }

        // --- cheats ----------------------------------------------------------------------------------------

        private static void Cheat(ConsoleSystem console, System.Func<string> act)
        {
            if (!IsHost) { console.Warn("Only the host can do that."); return; }
            if (RiteArena.Current == null || Yeti == null) { console.Warn("No summit in this level."); return; }
            console.Print(act());
        }

        private static string CheatGate()
        {
            PreyInstance yeti = Yeti;
            if (!Active) return "The rite hasn't started (yeti_wake first).";
            float gate = RiteRules.GateHealth(yeti.Def.MaxHealth, GatesPassed);
            yeti.Health = gate > 0f ? gate : 1f;
            yeti.State.Health = yeti.Health;
            return gate > 0f ? $"The Yeti is at its gate ({gate:0})." : "The Yeti is one hit from falling.";
        }

        private static string CheatTrap()
        {
            PlayerHealth me = PlayerHealth.Local;
            if (me == null) return "No local hunter.";
            HunterTraps h = HunterOf(me.OwnerId);
            h.Carrying = true;
            h.KillsLeft = 0;
            SendCarry(me.OwnerId, h);
            return "You carry a jaw trap.";
        }
    }
}
