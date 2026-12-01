using System;
using System.Collections.Generic;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using HowToHunt.Core;
using HowToHunt.Foundation;
using HowToHunt.Hunting;
using HowToHunt.Player;
using HowToHunt.Sim.Economy;
using HowToHunt.Sim.Hunting;
using UnityEngine;

namespace HowToHunt.Economy
{
    public enum EconomyEvent : byte
    {
        /// <summary>Client → host: here is my profile (on joining).</summary>
        Join,
        /// <summary>Host → client: your ledger, nothing special happened.</summary>
        Synced,
        /// <summary>Caught alive: straight into the inventory.</summary>
        Caught,
        /// <summary>Killed: a carcass dropped where it died (go and pick it up).</summary>
        Killed,
        PickedUp,
        Sold,
        Bought,
        Refused,
        /// <summary>No room: the catch fell at the player's feet.</summary>
        InventoryFull,
        /// <summary>The outfitter handed back lost tools.</summary>
        ToolsReturned,
        /// <summary>The gunsmith sold an attachment (EventContent) or fitted / took one off.</summary>
        AttachmentBought,
        AttachmentFitted,
        /// <summary>A quest was accepted (EventContent) or turned in (EventCoins: the reward).</summary>
        QuestAccepted,
        QuestDone,
        QuestProgress,
        /// <summary>A boss this hunter fought fell: EventContent the boss, EventCoins the reward (trophies in EventCount).</summary>
        BossReward,
        /// <summary>A new section of the world was reached (EventContent: the RegionDefinition): a totem can take you there.</summary>
        Discovered,
        /// <summary>Ate a catch (EventContent: the prey, EventCount: health gained, EventFlags: 1 = cooked).</summary>
        Ate,
        /// <summary>Cooked a catch over a camp fire (EventContent: the prey, EventCount: how many).</summary>
        Cooked,
        /// <summary>Won an upgrade (EventContent: the UpgradeDefinition), not bought: the Yeti's fur.</summary>
        Gifted,
    }

    public enum EconomyRefusal : byte { None, NotAtStation, NothingToSell, TooPoor, AlreadyOwned, Locked, Unknown, TooFar, InventoryFull, BossAwake, NoBossHere, NotFood, StillAlive, NotHungry, NoFire, AlreadyCooked }

    /// <summary>A whole economy profile on the wire, plus what just happened. Small (tens of bytes plus the slots).</summary>
    public struct EconomyStateBroadcast : IBroadcast
    {
        public byte Event;
        public byte Refusal;
        public uint EventContent;
        public byte EventFlags;
        public string EventCoins;
        public int EventCount;

        public string Coins;
        public double Trophies;
        public uint[] Upgrades;
        public uint[] Attachments;
        public uint[] FittedTools;
        public uint[] FittedAttachments;
        public uint[] ResearchPrey;
        public int[] ResearchCount;
        /// <summary>Every slot in order (exact layout, so slot numbers match on both sides).</summary>
        public byte[] SlotKind;
        public uint[] SlotContent;
        public byte[] SlotFlags;
        public ushort[] SlotCount;
        public int Captures;
        public int Kills;
        public string LifetimeCoins;
        public uint[] QuestIds;
        public int[] QuestProgress;
        public uint[] QuestsDone;
        public uint[] Discovered;
    }

    public enum EconomyRequestKind : byte { Sell, Buy, PickUp, Throw, Drop, ReclaimTools, BuyAttachment, FitAttachment, UnfitAttachment, AcceptQuest, TurnInQuest, Eat, Cook }

    /// <summary>Client → host: sell, buy, pick an item up, throw or drop the held prey.</summary>
    public struct EconomyRequestBroadcast : IBroadcast
    {
        public byte Kind;
        public uint Upgrade;
        public ushort Item;
        public byte Slot;
        public Vector3 Origin;
        public Vector3 Direction;
        /// <summary>Throw charge, 0..255.</summary>
        public byte Power;
        /// <summary>Gunsmith: the tool an attachment goes on or comes off.</summary>
        public uint Tool;
    }

    /// <summary>
    /// Host-authoritative economy and inventory. Each player's profile is theirs and persists on their machine, but
    /// during a party the host keeps the live copy (ledger): the client sends its profile once on joining; the host
    /// puts catches in the inventory, drops carcasses for kills, handles pick-ups, throws, drops, sales and purchases,
    /// and returns the whole ledger after every change, which the client saves. Clients never change their own coins
    /// or items. (Trusting the joining profile is a v1 choice for co-op with friends: docs/adr/0011.)
    /// </summary>
    public static partial class EconomyNet
    {
        public static readonly FloatCvar EatSeconds = new FloatCvar("sv_eat_seconds", 1.2f, "Seconds of holding Fire to eat the carcass in your hands.", CvarFlags.Replicated | CvarFlags.Cheat, 0.1f, 10f);
        public static readonly FloatCvar CookedHeal = new FloatCvar("sv_cooked_heal", 2.5f, "Cooked meat heals this many times what it does raw.", CvarFlags.Replicated | CvarFlags.Cheat, 1f, 10f);
        public static readonly FloatCvar RuinedFood = new FloatCvar("sv_ruined_food", 0.5f, "Share of the food left in a ruined (overkilled) carcass.", CvarFlags.Replicated | CvarFlags.Cheat, 0f, 1f);
        public static readonly FloatCvar FireReach = new FloatCvar("sv_fire_reach", 1.5f, "Extra distance (m) beyond a camp fire's reach at which the host still accepts cooking.", CvarFlags.Replicated | CvarFlags.Cheat, 0f, 20f);
        public static readonly FloatCvar StationReach =new FloatCvar("sv_station_reach", 3.5f, "Extra distance (m) beyond a camp station's radius at which the host still accepts its use.", CvarFlags.Replicated | CvarFlags.Cheat, 0f, 50f);
        public static readonly FloatCvar ThrowSpeed = new FloatCvar("sv_throw_speed", 18f, "How fast a fully charged throw leaves your hand (m/s).", CvarFlags.Replicated | CvarFlags.Cheat, 1f, 60f);
        public static readonly FloatCvar ThrowTapTime = new FloatCvar("cl_throw_tap", 0.18f, "Holding Throw shorter than this (s) drops instead of throwing.", CvarFlags.Archive, 0.02f, 1f);
        public static readonly FloatCvar ThrowSpeedMin = new FloatCvar("sv_throw_speed_min", 4f, "How fast a barely charged throw leaves your hand (m/s).", CvarFlags.Replicated | CvarFlags.Cheat, 0.5f, 60f);
        public static readonly FloatCvar ThrowChargeTime = new FloatCvar("sv_throw_charge", 0.9f, "Seconds of holding Throw to reach full power (the cap).", CvarFlags.Replicated | CvarFlags.Cheat, 0.05f, 5f);
        public static readonly FloatCvar ThrowSlowTime = new FloatCvar("sv_throw_slow_time", 0.75f, "Seconds a prey or player hit by a thrown item stays slowed (sv_throw_slow).", CvarFlags.Replicated | CvarFlags.Cheat, 0f, 5f);

        /// <summary>The local player's profile (persistent, mirrored from the host during a party).</summary>
        public static readonly EconomyProfile Local = new EconomyProfile();

        /// <summary>Raised on this machine after the local profile changed (HUD, shop, inventory bar).</summary>
        public static event Action<EconomyStateBroadcast> LocalChanged;

        private static readonly Dictionary<int, EconomyProfile> Ledger = new Dictionary<int, EconomyProfile>();
        private static readonly ModifierStack Scratch = new ModifierStack();
        private static NetworkManager _manager;
        private static bool _joined;

        private static bool IsHost => _manager != null && _manager.IsServerStarted;

        public static void Attach(NetworkManager m)
        {
            _manager = m;
            _joined = false;
            Ledger.Clear();
            Flags.Clear();
            m.ServerManager.RegisterBroadcast<EconomyStateBroadcast>(OnJoinFromClient);
            m.ServerManager.RegisterBroadcast<EconomyRequestBroadcast>(OnRequest);
            m.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
            m.ClientManager.RegisterBroadcast<EconomyStateBroadcast>(OnStateFromHost);
            m.ClientManager.RegisterBroadcast<WorldFlagsBroadcast>(OnWorldFlags);
            Flags.Clear();
            WorldItems.Attach(m);
            // Using a tool requires carrying it (tools can be dropped, lost or picked up by someone else).
            // Snowshoes are honoured only for hunters who bought a pair (2026-11-29).
            PlayerMotor.HostOwnsSnowshoes = clientId => Ledger.TryGetValue(clientId, out EconomyProfile s) && OwnsSnowshoes(s);
            // The cold (2026-11-30): a down jacket keeps a hunter warm; so does standing by any camp fire.
            PlayerHealth.HostWarmlyDressed = clientId => Ledger.TryGetValue(clientId, out EconomyProfile w) && (Owns(w, UpgradeEffect.ColdProtection) || Owns(w, UpgradeEffect.YetiFur));
            PlayerHealth.HostNearFire = point => CookingFire.Near(point, WarmthSlack) != null;
            PlayerTools.HostHasTool = (clientId, tool) =>
                HuntingCvars.AllTools.Value || (Ledger.TryGetValue(clientId, out EconomyProfile l) && l.Inventory.HasTool(tool));
            PlayerHealth.HostBledOut -= OnBledOut;
            PlayerHealth.HostBledOut += OnBledOut;
        }

        public static void Detach()
        {
            _manager = null;
            _joined = false;
            Ledger.Clear();
            Flags.Clear();
            PlayerTools.HostHasTool = null;
            PlayerMotor.HostOwnsSnowshoes = null;
            PlayerHealth.HostWarmlyDressed = null;
            PlayerHealth.HostNearFire = null;
            PlayerHealth.HostBledOut -= OnBledOut;
            WorldItems.Detach();
        }

        // --- client -----------------------------------------------------------------------------------------

        /// <summary>Our player spawned: hand our profile to the host.</summary>
        public static void SendJoin()
        {
            if (_manager == null || !_manager.IsClientStarted || _joined) return;
            _joined = true;
            _manager.ClientManager.Broadcast(Pack(Local, EconomyEvent.Join));
        }

        private static void Request(EconomyRequestBroadcast req)
        {
            if (_manager != null && _manager.IsClientStarted) _manager.ClientManager.Broadcast(req);
        }

        public static void RequestSell() => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.Sell });

        /// <summary>Eat one catch from this slot (the client has held Fire for sv_eat_seconds).</summary>
        public static void RequestEat(int slot) => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.Eat, Slot = (byte)slot });

        /// <summary>Cook the catch in this slot over the camp fire you stand by.</summary>
        public static void RequestCook(int slot) => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.Cook, Slot = (byte)slot });

        public static void RequestBuy(UpgradeDefinition upgrade)
        {
            if (upgrade != null) Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.Buy, Upgrade = upgrade.Id.Value });
        }

        public static void RequestReclaimTools() => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.ReclaimTools });

        /// <summary>Buys an attachment and fits it straight onto that gun (tool 0: just buy it).</summary>
        public static void RequestBuyAttachment(uint attachment, uint tool = 0)
            => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.BuyAttachment, Tool = tool, Upgrade = attachment });

        public static void RequestFitAttachment(uint tool, uint attachment)
            => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.FitAttachment, Tool = tool, Upgrade = attachment });

        public static void RequestUnfitAttachment(uint tool, AttachmentSlot slot)
            => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.UnfitAttachment, Tool = tool, Slot = (byte)slot });

        /// <summary>Pick up a world item; with a full bag it swaps with what is in the selected slot (owner, 2026-11-29).</summary>
        public static void RequestPickUp(ushort item) => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.PickUp, Item = item, Slot = (byte)InventoryBar.Selected });

        /// <param name="power">Charge 0..1 (how long Throw was held, capped).</param>
        public static void RequestThrow(int slot, Vector3 origin, Vector3 direction, float power)
            => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.Throw, Slot = (byte)slot, Origin = origin, Direction = direction, Power = (byte)Mathf.RoundToInt(Mathf.Clamp01(power) * 255f) });

        public static void RequestDrop(int slot, Vector3 origin, Vector3 direction)
            => Request(new EconomyRequestBroadcast { Kind = (byte)EconomyRequestKind.Drop, Slot = (byte)slot, Origin = origin, Direction = direction });

        private static void OnStateFromHost(EconomyStateBroadcast msg, Channel channel)
        {
            Unpack(msg, Local, exact: true);
            Local.ApplyTo(Loadouts.Local);
            ProfileStore.MarkDirty();
            LocalChanged?.Invoke(msg);
        }

        /// <summary>The profile was loaded from disk (or reset): refresh what depends on it.</summary>
        public static void OnLocalLoaded()
        {
            Local.ApplyTo(Loadouts.Local);
            Local.ApplyCapacity();
            LocalChanged?.Invoke(new EconomyStateBroadcast { Event = (byte)EconomyEvent.Synced });
        }

        // --- host -------------------------------------------------------------------------------------------

        private static void OnJoinFromClient(NetworkConnection conn, EconomyStateBroadcast msg, Channel channel)
        {
            if (msg.Event != (byte)EconomyEvent.Join || Ledger.ContainsKey(conn.ClientId)) return;
            var p = new EconomyProfile();
            Unpack(msg, p, exact: false); // re-lays the slots with this build's tools and capacity
            Ledger[conn.ClientId] = p;
            CountOwnedGear(p); // purchase quests accepted before owning everything (see CountOwnedGear)
            p.ApplyTo(Loadouts.ForClient(conn.ClientId));
            HostPushFlags(); // what the party has unlocked, including anything this player brought
            Send(conn, p, EconomyEvent.Synced);
        }

        private static void OnRemoteConnectionState(NetworkConnection conn, RemoteConnectionStateArgs args)
        {
            if (args.ConnectionState != RemoteConnectionState.Stopped) return;
            Ledger.Remove(conn.ClientId);
            Loadouts.Remove(conn.ClientId);
        }

        /// <summary>
        /// Host: a player caught or killed something (published by the hunting feature). Catches go straight into the
        /// inventory; kills leave a carcass where the prey died, flung by the hit.
        /// </summary>
        public static void OnPreyTakenDown(in PreyTakenDown e)
        {
            if (!IsHost || !Ledger.TryGetValue(e.ClientId, out EconomyProfile p)) return;
            NetworkConnection conn = Connection(e.ClientId);
            if (conn == null) return;
            var item = ItemStack.Prey(e.Prey.Value, e.Captured, e.Quality);
            CatchReward value = p.ValueOf(item, EconomyRules.Default, Scratch);
            if (!e.Captured && ContentRegistry.Get<PreyDefinition>(e.Prey) is PreyDefinition def && def.LeavesNothing)
            {
                // Shattered (an ice guardian): the kill counts, nothing to pick up.
                p.Kills++;
                CountQuest(e.ClientId, p, QuestObjective.TakeDown, e.Prey.Value, false, 1);
                return;
            }
            if (!e.Captured)
            {
                p.Kills++;
                WorldItems.HostSpawn(item, e.Position, e.Fling);
                Send(conn, p, EconomyEvent.Killed, content: e.Prey.Value, flags: item.Flags, coins: value.Coins);
                CountQuest(e.ClientId, p, QuestObjective.TakeDown, e.Prey.Value, false, 1);
                return;
            }
            p.Captures++;
            p.Research[e.Prey.Value] = p.ResearchOf(e.Prey.Value) + 1;
            CountQuest(e.ClientId, p, QuestObjective.TakeDown, e.Prey.Value, true, 1);
            if (p.Inventory.Add(item, EconomyProfile.StackSize(item.Content)) > 0)
            {
                DropAtFeet(e.ClientId, item);
                Send(conn, p, EconomyEvent.InventoryFull, content: e.Prey.Value, flags: item.Flags);
                return;
            }
            Send(conn, p, EconomyEvent.Caught, content: e.Prey.Value, flags: item.Flags, coins: value.Coins);
        }

        private static void OnRequest(NetworkConnection conn, EconomyRequestBroadcast req, Channel channel)
        {
            if (!Ledger.TryGetValue(conn.ClientId, out EconomyProfile p)) return;
            switch ((EconomyRequestKind)req.Kind)
            {
                case EconomyRequestKind.Sell: Sell(conn, p); break;
                case EconomyRequestKind.Buy: Buy(conn, p, req.Upgrade); break;
                case EconomyRequestKind.PickUp: PickUp(conn, p, req.Item, req.Slot); break;
                case EconomyRequestKind.Throw: Release(conn, p, req, thrown: true); break;
                case EconomyRequestKind.Drop: Release(conn, p, req, thrown: false); break;
                case EconomyRequestKind.ReclaimTools: Reclaim(conn, p); break;
                case EconomyRequestKind.BuyAttachment: BuyAttachment(conn, p, req.Upgrade, req.Tool); break;
                case EconomyRequestKind.FitAttachment: FitAttachment(conn, p, req.Tool, req.Upgrade); break;
                case EconomyRequestKind.UnfitAttachment: UnfitAttachment(conn, p, req.Tool, (AttachmentSlot)req.Slot); break;
                case EconomyRequestKind.AcceptQuest: HostAcceptQuest(conn, p, req.Upgrade); break;
                case EconomyRequestKind.TurnInQuest: HostTurnInQuest(conn, p, req.Upgrade); break;
                case EconomyRequestKind.Eat: Eat(conn, p, req.Slot); break;
                case EconomyRequestKind.Cook: Cook(conn, p, req.Slot); break;
            }
        }

        /// <summary>Health one carcass gives (raw, cooked, ruined), 0 if it isn't food or is still alive.</summary>
        public static float FoodOf(in ItemStack item)
        {
            if (item.Kind != ItemKind.Prey || item.Captured) return 0f;
            PreyDefinition def = ContentRegistry.Get<PreyDefinition>(new ContentId(item.Content));
            if (def == null || def.FoodHealth <= 0f) return 0f;
            float food = def.FoodHealth;
            if (item.Cooked) food *= CookedHeal.Value;
            if (item.Quality == CarcassQuality.Ruined) food *= RuinedFood.Value;
            return food;
        }

        /// <summary>Host: eat one carcass from a slot. Not a live catch, not when full or down.</summary>
        private static void Eat(NetworkConnection conn, EconomyProfile p, byte slot)
        {
            ItemStack item = p.Inventory[slot];
            PlayerMotor motor = MotorOf(conn.ClientId);
            PlayerHealth health = motor != null ? motor.GetComponent<PlayerHealth>() : null;
            EconomyRefusal why = EconomyRefusal.None;
            if (item.Kind != ItemKind.Prey || health == null) why = EconomyRefusal.NotFood;
            else if (item.Captured) why = EconomyRefusal.StillAlive;
            else if (FoodOf(item) <= 0f) why = EconomyRefusal.NotFood;
            else if (health.Downed || health.Health >= PlayerHealth.MaxHealth) why = EconomyRefusal.NotHungry;
            if (why != EconomyRefusal.None) { Refuse(conn, p, why, item.Content); return; }
            float food = FoodOf(item);
            p.Inventory.TakeOne(slot, out _);
            float gained = health.HostHeal(food);
            Send(conn, p, EconomyEvent.Ate, content: item.Content, flags: (byte)(item.Cooked ? 1 : 0), count: Mathf.RoundToInt(gained));
        }

        /// <summary>Host: cook every carcass in a slot over the camp fire the hunter stands by.</summary>
        private static void Cook(NetworkConnection conn, EconomyProfile p, byte slot)
        {
            ItemStack item = p.Inventory[slot];
            PlayerMotor motor = MotorOf(conn.ClientId);
            EconomyRefusal why = EconomyRefusal.None;
            if (motor == null || CookingFire.Near(motor.transform.position, FireReach.Value) == null) why = EconomyRefusal.NoFire;
            else if (item.Kind != ItemKind.Prey) why = EconomyRefusal.NotFood;
            else if (item.Captured) why = EconomyRefusal.StillAlive;
            else if (item.Cooked) why = EconomyRefusal.AlreadyCooked;
            if (why != EconomyRefusal.None) { Refuse(conn, p, why, item.Content); return; }
            p.Inventory.SetSlot(slot, item.AsCooked());
            Send(conn, p, EconomyEvent.Cooked, content: item.Content, count: item.Count);
        }

        private static void Sell(NetworkConnection conn, EconomyProfile p)
        {
            if (!NearStation(conn, CampStationKind.Sell)) { Refuse(conn, p, EconomyRefusal.NotAtStation); return; }
            CatchReward total = p.InventoryValue(EconomyRules.Default, Scratch);
            // Per-area prices: the trader you sell to sets them (the forest pays more than the Plains).
            PlayerMotor seller = MotorOf(conn.ClientId);
            CampStation at = seller != null ? CampStation.Nearest(seller.transform.position, CampStationKind.Sell, StationReach.Value) : null;
            if (at != null && at.PriceMultiplier != 1f) total.Coins *= at.PriceMultiplier;
            int count = p.Inventory.PreyCount;
            if (count == 0) { Refuse(conn, p, EconomyRefusal.NothingToSell); return; }
            p.Inventory.TakeAllPrey();
            p.Coins += total.Coins;
            p.LifetimeCoins += total.Coins;
            p.Trophies += total.Trophies;
            Send(conn, p, EconomyEvent.Sold, coins: total.Coins, count: count);
            CountQuest(conn.ClientId, p, QuestObjective.Sell, 0, false, count);
            CountQuest(conn.ClientId, p, QuestObjective.EarnCoins, 0, false, (int)Math.Min(int.MaxValue, total.Coins.ToDouble()));
        }

        /// <summary>Host: a prey this client threw reached the trader. Sold, as if handed over. Tools aren't bought.</summary>
        public static bool HostSellThrown(int clientId, in ItemStack item)
        {
            if (item.Kind != ItemKind.Prey || !Ledger.TryGetValue(clientId, out EconomyProfile p)) return false;
            NetworkConnection conn = Connection(clientId);
            if (conn == null) return false;
            CatchReward each = p.ValueOf(item, EconomyRules.Default, Scratch);
            int count = Math.Max(1, (int)item.Count);
            BigDouble coins = BigDouble.Zero;
            double trophies = 0;
            for (int i = 0; i < count; i++) { coins += each.Coins; trophies += each.Trophies; }
            p.Coins += coins;
            p.LifetimeCoins += coins;
            p.Trophies += trophies;
            Send(conn, p, EconomyEvent.Sold, coins: coins, count: count);
            CountQuest(clientId, p, QuestObjective.Sell, 0, false, count);
            CountQuest(clientId, p, QuestObjective.EarnCoins, 0, false, (int)Math.Min(int.MaxValue, coins.ToDouble()));
            return true;
        }

        private static void Buy(NetworkConnection conn, EconomyProfile p, uint upgradeId)
        {
            UpgradeDefinition u = ContentRegistry.Get<UpgradeDefinition>(new ContentId(upgradeId));
            EconomyRefusal why = CanBuy(p, u);
            if (why == EconomyRefusal.None && !NearSeller(conn, u)) why = EconomyRefusal.NotAtStation;
            if (why != EconomyRefusal.None) { Refuse(conn, p, why, upgradeId); return; }
            if (u.IsBait)
            {
                // A bait is used up at once: the boss wakes in its den (for the whole party). Never owned.
                if (!PreyWorld.HostSummon(u.Summons)) { Refuse(conn, p, EconomyRefusal.NoBossHere, upgradeId); return; }
                p.Coins -= u.CostCoins;
                p.Trophies -= u.CostTrophies;
                Send(conn, p, EconomyEvent.Bought, content: upgradeId, coins: u.CostCoins);
                return;
            }
            p.Coins -= u.CostCoins;
            p.Trophies -= u.CostTrophies;
            p.Upgrades.Add(upgradeId);
            Loadouts.ForClient(conn.ClientId).AddUpgrade(upgradeId);
            foreach (ItemStack overflow in p.ApplyCapacity()) DropAtFeet(conn.ClientId, overflow);
            if (u.Effect == UpgradeEffect.UnlockTool && u.Tool != null && p.Inventory.Add(ItemStack.Tool(u.Tool.Id.Value), 1) > 0)
                DropAtFeet(conn.ClientId, ItemStack.Tool(u.Tool.Id.Value));
            Send(conn, p, EconomyEvent.Bought, content: upgradeId, coins: u.CostCoins);
            CountQuest(conn.ClientId, p, QuestObjective.BuyUpgrade, 0, false, 1);
        }

        // --- gunsmith (Phase 5) -------------------------------------------------------------------------------

        /// <summary>Why this profile can't buy that attachment (None = it can). Used by the host and the workshop screen.</summary>
        public static EconomyRefusal CanBuyAttachment(EconomyProfile p, AttachmentDefinition a)
        {
            if (a == null) return EconomyRefusal.Unknown;
            if (p.Attachments.Contains(a.Id.Value)) return EconomyRefusal.AlreadyOwned;
            if (p.Coins < a.CostCoins) return EconomyRefusal.TooPoor;
            return EconomyRefusal.None;
        }

        private static void BuyAttachment(NetworkConnection conn, EconomyProfile p, uint id, uint toolId)
        {
            AttachmentDefinition a = ContentRegistry.Get<AttachmentDefinition>(new ContentId(id));
            EconomyRefusal why = CanBuyAttachment(p, a);
            if (why == EconomyRefusal.None && !NearStation(conn, CampStationKind.Workshop)) why = EconomyRefusal.NotAtStation;
            if (why != EconomyRefusal.None) { Refuse(conn, p, why, id); return; }
            p.Coins -= a.CostCoins;
            p.Attachments.Add(id);
            // Bought at the workbench for the gun on it: fitted at once.
            ToolDefinition t = toolId != 0 ? ContentRegistry.Get<ToolDefinition>(new ContentId(toolId)) : null;
            if (t != null && a.Fits(t))
            {
                p.Fit(toolId, a);
                p.ApplyTo(Loadouts.ForClient(conn.ClientId));
            }
            Send(conn, p, EconomyEvent.AttachmentBought, content: id, coins: a.CostCoins);
            CountQuest(conn.ClientId, p, QuestObjective.BuyAttachment, 0, false, 1);
        }

        private static void FitAttachment(NetworkConnection conn, EconomyProfile p, uint toolId, uint id)
        {
            AttachmentDefinition a = ContentRegistry.Get<AttachmentDefinition>(new ContentId(id));
            ToolDefinition t = ContentRegistry.Get<ToolDefinition>(new ContentId(toolId));
            if (a == null || t == null || !a.Fits(t)) { Refuse(conn, p, EconomyRefusal.Unknown, id); return; }
            if (!p.Attachments.Contains(id)) { Refuse(conn, p, EconomyRefusal.Locked, id); return; }
            if (!NearStation(conn, CampStationKind.Workshop)) { Refuse(conn, p, EconomyRefusal.NotAtStation, id); return; }
            p.Fit(toolId, a);
            p.ApplyTo(Loadouts.ForClient(conn.ClientId));
            Send(conn, p, EconomyEvent.AttachmentFitted, content: id);
        }

        private static void UnfitAttachment(NetworkConnection conn, EconomyProfile p, uint toolId, AttachmentSlot slot)
        {
            if (!NearStation(conn, CampStationKind.Workshop)) { Refuse(conn, p, EconomyRefusal.NotAtStation); return; }
            if (!p.Unfit(toolId, slot)) return;
            p.ApplyTo(Loadouts.ForClient(conn.ClientId));
            Send(conn, p, EconomyEvent.AttachmentFitted);
        }

        /// <summary>Host: the outfitter replaces owned tools the player no longer carries (lost, dropped, taken).</summary>
        private static void Reclaim(NetworkConnection conn, EconomyProfile p)
        {
            if (!NearStation(conn, CampStationKind.Shop)) { Refuse(conn, p, EconomyRefusal.NotAtStation); return; }
            int missing = p.MissingTools().Count;
            if (missing == 0) { Refuse(conn, p, EconomyRefusal.AlreadyOwned); return; }
            foreach (ItemStack overflow in p.GiveMissingTools()) DropAtFeet(conn.ClientId, overflow);
            Send(conn, p, EconomyEvent.ToolsReturned, count: missing);
        }

        private static void PickUp(NetworkConnection conn, EconomyProfile p, ushort itemId, byte selected)
        {
            WorldItem w = WorldItems.Get(itemId);
            PlayerMotor motor = MotorOf(conn.ClientId);
            if (w == null || motor == null) return; // someone else was faster: nothing to say
            Vector3 eye = Eye(motor);
            if ((w.Body.Position.ToUnity() - eye).magnitude > WorldItems.PickupReach.Value + 0.8f) { Refuse(conn, p, EconomyRefusal.TooFar); return; }
            int stack = EconomyProfile.StackSize(w.Item.Content);
            if (!p.Inventory.CanAdd(w.Item, stack)) { Swap(conn, p, w, selected, stack); return; }
            ItemStack item = w.Item;
            int left = p.Inventory.Add(item, stack);
            Vector3 at = w.Body.Position.ToUnity();
            WorldItems.HostRemove(w);
            if (left > 0)
            {
                item.Count = (ushort)left;
                WorldItems.HostSpawn(item, at, Vector3.zero);
            }
            Send(conn, p, EconomyEvent.PickedUp, content: item.Content, flags: item.Flags);
        }


        /// <summary>
        /// Host: the bag is full, so the item on the ground takes the selected slot's place and what was there drops where
        /// it lay (owner, 2026-11-29: an exchange instead of an error). Tools you hold count like anything else.
        /// </summary>
        private static void Swap(NetworkConnection conn, EconomyProfile p, WorldItem w, byte selected, int stack)
        {
            if (selected >= p.Inventory.Capacity) { Refuse(conn, p, EconomyRefusal.InventoryFull, w.Item.Content); return; }
            ItemStack held = p.Inventory[selected];
            ItemStack item = w.Item;
            Vector3 at = w.Body.Position.ToUnity();
            WorldItems.HostRemove(w);
            ItemStack taken = item;
            if (taken.Count > stack) taken.Count = (ushort)stack;
            p.Inventory.SetSlot(selected, taken);
            if (!held.IsEmpty) WorldItems.HostSpawn(held, at, Vector3.up * 1.5f);
            if (item.Count > taken.Count)
            {
                item.Count = (ushort)(item.Count - taken.Count);
                WorldItems.HostSpawn(item, at, Vector3.zero);
            }
            Send(conn, p, EconomyEvent.PickedUp, content: taken.Content, flags: taken.Flags);
        }
        private static void Release(NetworkConnection conn, EconomyProfile p, EconomyRequestBroadcast req, bool thrown)
        {
            PlayerMotor motor = MotorOf(conn.ClientId);
            if (motor == null || !p.Inventory.TakeOne(req.Slot, out ItemStack item)) return;
            Vector3 eye = Eye(motor);
            Vector3 dir = req.Direction.sqrMagnitude > 0.5f && !float.IsNaN(req.Direction.x) ? req.Direction.normalized : motor.transform.forward;
            Vector3 origin = (req.Origin - eye).sqrMagnitude <= 2.5f * 2.5f ? req.Origin : eye;
            Vector3 playerVelocity = motor.State.Velocity.ToUnity();
            float speed = Mathf.Lerp(ThrowSpeedMin.Value, ThrowSpeed.Value, req.Power / 255f);
            Vector3 velocity = thrown
                ? dir * speed + Vector3.up * (0.8f + speed * 0.06f) + playerVelocity * 0.6f
                : dir * 1.5f + playerVelocity * 0.5f;
            Vector3 start = origin + dir * 0.45f + (thrown ? Vector3.zero : Vector3.down * 0.5f);
            // Don't start inside a wall: pull the start back toward the eye if the path is blocked.
            var tr = SimWorld.Current.TraceBox(eye.ToSim(), start.ToSim(), new System.Numerics.Vector3(0.1f, 0.1f, 0.1f));
            if (tr.Hit) start = tr.EndPosition.ToUnity();
            WorldItems.HostSpawn(item, start, velocity, thrown ? conn.ClientId : -1);
            Send(conn, p, EconomyEvent.Synced);
        }

        /// <summary>
        /// Host: a hunter bled out. A tenth of the catch they carried (at least one, if any) is left where they fell,
        /// for anyone to pick up (design: no permadeath, a small loss).
        /// </summary>
        private static void OnBledOut(PlayerHealth who, Vector3 where)
        {
            if (!IsHost || !Ledger.TryGetValue(who.OwnerId, out EconomyProfile p)) return;
            int carried = p.Inventory.PreyCount;
            if (carried <= 0) return;
            int drop = Mathf.Max(1, Mathf.RoundToInt(carried * BleedOutDrop));
            for (int slot = 0; slot < Inventory.MaxSlots && drop > 0; slot++)
            {
                while (drop > 0 && p.Inventory[slot].Kind == ItemKind.Prey && p.Inventory.TakeOne(slot, out ItemStack item))
                {
                    WorldItems.HostSpawn(item, where + new Vector3(UnityEngine.Random.Range(-0.4f, 0.4f), 0.3f, UnityEngine.Random.Range(-0.4f, 0.4f)), Vector3.up * 1.5f);
                    drop--;
                }
            }
            if (_manager.ServerManager.Clients.TryGetValue(who.OwnerId, out NetworkConnection conn)) Send(conn, p, EconomyEvent.Synced);
        }

        private const float BleedOutDrop = 0.1f;

        private static void DropAtFeet(int clientId, in ItemStack item)
        {
            PlayerMotor motor = MotorOf(clientId);
            if (motor != null) WorldItems.HostSpawn(item, motor.transform.position + motor.transform.forward * 0.6f, Vector3.up * 1.5f);
        }

        private static Vector3 Eye(PlayerMotor motor)
        {
            var s = motor.State;
            return s.Position.ToUnity() + new Vector3(0f, MovementCvars.Config.EyeOffset(s.Ducked), 0f);
        }

        /// <summary>Why this profile can't buy that upgrade (None = it can). Used by the host and the shop UI.</summary>
        public static EconomyRefusal CanBuy(EconomyProfile p, UpgradeDefinition u)
        {
            if (u == null) return EconomyRefusal.Unknown;
            if (u.Unlisted) return EconomyRefusal.Locked;
            if (u.IsBait && PreyWorld.IsOut(u.Summons)) return EconomyRefusal.BossAwake;
            if (!u.IsBait && p.Owns(u.Id.Value)) return EconomyRefusal.AlreadyOwned;
            if (u.Requires != null && !p.Owns(u.Requires.Id.Value)) return EconomyRefusal.Locked;
            if (p.Coins < u.CostCoins || p.Trophies < u.CostTrophies) return EconomyRefusal.TooPoor;
            return EconomyRefusal.None;
        }

        private static void Refuse(NetworkConnection conn, EconomyProfile p, EconomyRefusal why, uint content = 0)
            => Send(conn, p, EconomyEvent.Refused, content: content, refusal: why);

        /// <summary>Near the station that sells this: the Gunsmith (guns), a bait stall (baits) or an outfitter.</summary>
        private static bool NearSeller(NetworkConnection conn, UpgradeDefinition u)
        {
            PlayerMotor motor = MotorOf(conn.ClientId);
            if (u.SoldByGunsmith) return motor != null && CampStation.NearestSelling(motor.transform.position, u, StationReach.Value) != null;
            return motor != null && CampStation.NearestShop(motor.transform.position, u.IsBait, StationReach.Value) != null;
        }

        private static bool NearStation(NetworkConnection conn, CampStationKind kind)
        {
            PlayerMotor motor = MotorOf(conn.ClientId);
            if (motor == null) return false;
            return CampStation.Nearest(motor.transform.position, kind, StationReach.Value) != null;
        }

        private static PlayerMotor MotorOf(int clientId)
        {
            var all = PlayerMotor.All;
            for (int i = 0; i < all.Count; i++)
                if (all[i].Owner != null && all[i].Owner.ClientId == clientId) return all[i];
            return null;
        }

        private static NetworkConnection Connection(int clientId)
            => _manager != null && _manager.ServerManager.Clients.TryGetValue(clientId, out NetworkConnection c) ? c : null;

        private static void Send(NetworkConnection conn, EconomyProfile p, EconomyEvent evt, uint content = 0, byte flags = 0,
            BigDouble coins = default, int count = 0, EconomyRefusal refusal = EconomyRefusal.None)
        {
            EconomyStateBroadcast msg = Pack(p, evt);
            msg.EventContent = content;
            msg.EventFlags = flags;
            msg.EventCoins = coins.Serialize();
            msg.EventCount = count;
            msg.Refusal = (byte)refusal;
            _manager.ServerManager.Broadcast(conn, msg);
        }

        // --- packing ----------------------------------------------------------------------------------------

        public static EconomyStateBroadcast Pack(EconomyProfile p, EconomyEvent evt)
        {
            int slots = p.Inventory.Capacity;
            var msg = new EconomyStateBroadcast
            {
                Event = (byte)evt,
                Coins = p.Coins.Serialize(),
                Trophies = p.Trophies,
                Upgrades = p.Upgrades.ToArray(),
                Attachments = new List<uint>(p.Attachments).ToArray(),
                FittedTools = p.FittedTools.ToArray(),
                FittedAttachments = p.FittedAttachments.ToArray(),
                ResearchPrey = new uint[p.Research.Count],
                ResearchCount = new int[p.Research.Count],
                SlotKind = new byte[slots],
                SlotContent = new uint[slots],
                SlotFlags = new byte[slots],
                SlotCount = new ushort[slots],
                Captures = p.Captures,
                Kills = p.Kills,
                LifetimeCoins = p.LifetimeCoins.Serialize(),
                QuestIds = new List<uint>(p.Quests.Keys).ToArray(),
                QuestProgress = new List<int>(p.Quests.Values).ToArray(),
                QuestsDone = new List<uint>(p.QuestsDone).ToArray(),
                Discovered = new List<uint>(p.Discovered).ToArray(),
                EventCoins = string.Empty,
            };
            int i = 0;
            foreach (KeyValuePair<uint, int> kv in p.Research)
            {
                msg.ResearchPrey[i] = kv.Key;
                msg.ResearchCount[i] = kv.Value;
                i++;
            }
            for (int s = 0; s < slots; s++)
            {
                ItemStack item = p.Inventory[s];
                msg.SlotKind[s] = (byte)item.Kind;
                msg.SlotContent[s] = item.Content;
                msg.SlotFlags[s] = item.Flags;
                msg.SlotCount[s] = item.Count;
            }
            return msg;
        }

        /// <summary>
        /// exact: copy the slot layout as sent (host → client, so slot numbers match). Otherwise re-lay tools for this
        /// build and add the prey stacks in order (client → host on join).
        /// </summary>
        public static void Unpack(in EconomyStateBroadcast msg, EconomyProfile p, bool exact)
        {
            p.Clear();
            p.Coins = BigDouble.Deserialize(msg.Coins);
            p.Trophies = msg.Trophies;
            if (msg.Upgrades != null)
                foreach (uint u in msg.Upgrades)
                    if (exact || ContentRegistry.Get<UpgradeDefinition>(new ContentId(u)) != null) p.Upgrades.Add(u);
            if (msg.Attachments != null)
                foreach (uint a in msg.Attachments)
                    if (exact || ContentRegistry.Get<AttachmentDefinition>(new ContentId(a)) != null) p.Attachments.Add(a);
            if (msg.FittedTools != null && msg.FittedAttachments != null)
                for (int i = 0; i < msg.FittedTools.Length && i < msg.FittedAttachments.Length; i++)
                {
                    AttachmentDefinition a = ContentRegistry.Get<AttachmentDefinition>(new ContentId(msg.FittedAttachments[i]));
                    ToolDefinition t = ContentRegistry.Get<ToolDefinition>(new ContentId(msg.FittedTools[i]));
                    if (a != null && t != null && a.Fits(t) && p.Attachments.Contains(a.Id.Value)) p.Fit(t.Id.Value, a);
                }
            if (msg.ResearchPrey != null && msg.ResearchCount != null)
                for (int i = 0; i < msg.ResearchPrey.Length && i < msg.ResearchCount.Length; i++) p.Research[msg.ResearchPrey[i]] = msg.ResearchCount[i];
            p.Captures = msg.Captures;
            p.Kills = msg.Kills;
            p.LifetimeCoins = BigDouble.Deserialize(msg.LifetimeCoins);
            if (msg.QuestIds != null && msg.QuestProgress != null)
                for (int i = 0; i < msg.QuestIds.Length && i < msg.QuestProgress.Length; i++)
                    if (exact || ContentRegistry.Get<QuestDefinition>(new ContentId(msg.QuestIds[i])) != null) p.Quests[msg.QuestIds[i]] = msg.QuestProgress[i];
            if (msg.QuestsDone != null)
                foreach (uint q in msg.QuestsDone)
                    if (exact || ContentRegistry.Get<QuestDefinition>(new ContentId(q)) != null) p.QuestsDone.Add(q);
            if (msg.Discovered != null)
                foreach (uint r in msg.Discovered)
                    if (exact || ContentRegistry.Get<RegionDefinition>(new ContentId(r)) != null) p.Discovered.Add(r);

            int n = msg.SlotKind != null ? msg.SlotKind.Length : 0;
            if (msg.SlotContent == null || msg.SlotFlags == null || msg.SlotCount == null) n = 0;
            if (exact) p.Inventory.SetCapacity(Math.Max(1, n));
            else p.ApplyCapacity();
            for (int s = 0; s < n; s++)
            {
                var kind = (ItemKind)msg.SlotKind[s];
                if (kind == ItemKind.Empty || msg.SlotCount[s] == 0) continue;
                var item = new ItemStack { Kind = kind, Content = msg.SlotContent[s], Flags = msg.SlotFlags[s], Count = msg.SlotCount[s] };
                if (exact) { p.Inventory.SetSlot(s, item); continue; }
                bool known = kind == ItemKind.Tool
                    ? ContentRegistry.Get<ToolDefinition>(new ContentId(item.Content)) != null
                    : ContentRegistry.Get<PreyDefinition>(new ContentId(item.Content)) != null;
                if (known) p.Inventory.Add(item, EconomyProfile.StackSize(item.Content));
            }
        }

        /// <summary>Console/dev: the host's ledger for a client (null when not hosting).</summary>
        public static EconomyProfile LedgerOf(int clientId) => Ledger.TryGetValue(clientId, out EconomyProfile p) ? p : null;

        private const float WarmthSlack = 3.5f; // a fire warms you from a little further than you can cook on it

        /// <summary>Does this profile own any upgrade with this effect?</summary>
        public static bool Owns(EconomyProfile p, UpgradeEffect effect)
        {
            for (int i = 0; i < p.Upgrades.Count; i++)
            {
                UpgradeDefinition u = ContentRegistry.Get<UpgradeDefinition>(new Foundation.ContentId(p.Upgrades[i]));
                if (u != null && u.Effect == effect) return true;
            }
            return false;
        }

        /// <summary>Does this profile own snowshoes (any upgrade with the Snowshoes effect)?</summary>
        public static bool OwnsSnowshoes(EconomyProfile p)
        {
            for (int i = 0; i < p.Upgrades.Count; i++)
            {
                UpgradeDefinition u = ContentRegistry.Get<UpgradeDefinition>(new ContentId(p.Upgrades[i]));
                if (u != null && u.Effect == UpgradeEffect.Snowshoes) return true;
            }
            return false;
        }
        /// <summary>Host: has this hunter been to that section? (A totem only takes you where you have been.)</summary>
        public static bool HostHasDiscovered(int clientId, uint region) => Ledger.TryGetValue(clientId, out EconomyProfile p) && p.Discovered.Contains(region);

        /// <summary>Host: this hunter reached a section for the first time: remember it (saved with their profile) and tell them.</summary>
        public static void HostDiscover(int clientId, RegionDefinition region)
        {
            if (!IsHost || region == null || !Ledger.TryGetValue(clientId, out EconomyProfile p) || !p.Discovered.Add(region.Id.Value)) return;
            NetworkConnection conn = Connection(clientId);
            if (conn != null) Send(conn, p, EconomyEvent.Discovered, content: region.Id.Value);
        }

        /// <summary>
        /// Host: give this hunter an upgrade they didn't buy (the Yeti's fur, won by beating it; owner, 2026-12-01). Kept
        /// with their profile like a bought one. False when they already own it (or aren't here).
        /// </summary>
        public static bool HostGive(int clientId, UpgradeDefinition u)
        {
            if (!IsHost || u == null || !Ledger.TryGetValue(clientId, out EconomyProfile p) || p.Upgrades.Contains(u.Id.Value)) return false;
            p.Upgrades.Add(u.Id.Value);
            Loadouts.ForClient(clientId).AddUpgrade(u.Id.Value);
            NetworkConnection conn = Connection(clientId);
            if (conn != null) Send(conn, p, EconomyEvent.Gifted, content: u.Id.Value);
            return true;
        }

        /// <summary>Host: does this hunter own an upgrade with this effect? (false: unknown hunter.)</summary>
        public static bool HostOwns(int clientId, UpgradeEffect effect) => Ledger.TryGetValue(clientId, out EconomyProfile p) && Owns(p, effect);

        /// <summary>Host cheat: give coins to a client and send them the ledger.</summary>
        public static void HostGrant(int clientId, double coins)
        {
            if (!IsHost || !Ledger.TryGetValue(clientId, out EconomyProfile p)) return;
            NetworkConnection conn = Connection(clientId);
            if (conn == null) return;
            p.Coins += coins;
            Send(conn, p, EconomyEvent.Synced);
        }
    }
}
