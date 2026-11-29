using System;
using System.Collections.Generic;
using HowToHunt.Core;
using HowToHunt.Hunting;
using HowToHunt.Sim.Economy;
using HowToHunt.Sim.Hunting;
using UnityEngine;

namespace HowToHunt.Economy
{
    /// <summary>
    /// A player's economy: wallet, inventory (tools + prey stacks), research per species (Bestiary), upgrades bought,
    /// lifetime stats. Personal and persistent (the profile), but during a party the host owns the live copy (the
    /// ledger) and sends it back after every change.
    /// </summary>
    public sealed class EconomyProfile
    {
        public const int BaseSlots = 3; // Phase 3.5: three to start (net, knife, one catch); more slots come later in the game

        public BigDouble Coins = BigDouble.Zero;
        public double Trophies;
        public readonly Dictionary<uint, int> Research = new Dictionary<uint, int>();
        public readonly List<uint> Upgrades = new List<uint>();
        public readonly Inventory Inventory = new Inventory();
        public int Captures;
        public int Kills;
        public BigDouble LifetimeCoins = BigDouble.Zero;
        /// <summary>Quests accepted and their progress, and quests turned in (Phase 6).</summary>
        public readonly Dictionary<uint, int> Quests = new Dictionary<uint, int>();
        public readonly HashSet<uint> QuestsDone = new HashSet<uint>();
        /// <summary>Sections of the world this hunter has been to (RegionDefinition ids): where a totem can take them.</summary>
        public readonly HashSet<uint> Discovered = new HashSet<uint>();

        public int ResearchOf(uint prey) => Research.TryGetValue(prey, out int r) ? r : 0;
        public bool Owns(uint upgrade) => Upgrades.Contains(upgrade);

        // --- gun attachments (Phase 5) ------------------------------------------------------------------------

        /// <summary>Attachments bought at the Gunsmith (ids).</summary>
        public readonly HashSet<uint> Attachments = new HashSet<uint>();
        /// <summary>What is fitted, as parallel lists: tool id, attachment id (one per slot per tool).</summary>
        public readonly List<uint> FittedTools = new List<uint>();
        public readonly List<uint> FittedAttachments = new List<uint>();

        /// <summary>The attachment fitted on this tool in that slot (null if none).</summary>
        public AttachmentDefinition FittedIn(uint tool, AttachmentSlot slot)
        {
            for (int i = 0; i < FittedTools.Count; i++)
            {
                if (FittedTools[i] != tool) continue;
                AttachmentDefinition a = ContentRegistry.Get<AttachmentDefinition>(new Foundation.ContentId(FittedAttachments[i]));
                if (a != null && a.Slot == slot) return a;
            }
            return null;
        }

        /// <summary>Fit an attachment (replacing whatever was in its slot on that tool).</summary>
        public void Fit(uint tool, AttachmentDefinition a)
        {
            Unfit(tool, a.Slot);
            FittedTools.Add(tool);
            FittedAttachments.Add(a.Id.Value);
        }

        public bool Unfit(uint tool, AttachmentSlot slot)
        {
            for (int i = FittedTools.Count - 1; i >= 0; i--)
            {
                if (FittedTools[i] != tool) continue;
                AttachmentDefinition a = ContentRegistry.Get<AttachmentDefinition>(new Foundation.ContentId(FittedAttachments[i]));
                if (a != null && a.Slot != slot) continue;
                FittedTools.RemoveAt(i);
                FittedAttachments.RemoveAt(i);
                return true;
            }
            return false;
        }

        /// <summary>Push this profile's upgrades and fitted attachments into a loadout (host ledger or the local hotbar).</summary>
        public void ApplyTo(Loadout loadout)
        {
            loadout.SetUpgrades(Upgrades);
            loadout.SetFitted(FittedTools, FittedAttachments);
        }

        /// <summary>Slots from the base plus every InventorySlots upgrade owned.</summary>
        public int SlotCapacity
        {
            get
            {
                int slots = BaseSlots;
                foreach (UpgradeDefinition u in Loadouts.AllUpgrades)
                    if (u.Effect == UpgradeEffect.InventorySlots && Owns(u.Id.Value)) slots += Mathf.RoundToInt(u.Value);
                return Mathf.Min(slots, Inventory.MaxSlots);
            }
        }

        /// <summary>Owned tools, in hotbar order.</summary>
        public List<uint> OwnedTools()
        {
            var loadout = new Loadout();
            loadout.SetUpgrades(Upgrades);
            var list = new List<uint>();
            foreach (ToolDefinition t in Loadouts.AllTools)
                if (loadout.Owns(t)) list.Add(t.Id.Value);
            return list;
        }

        /// <summary>Applies the slot count from upgrades; returns items that no longer fit.</summary>
        public List<ItemStack> ApplyCapacity() => Inventory.SetCapacity(SlotCapacity);

        /// <summary>Owned tools (start tools, unlocked ones) that aren't in the inventory: lost, dropped, never given.</summary>
        public List<uint> MissingTools()
        {
            var missing = new List<uint>();
            foreach (uint t in OwnedTools()) if (!Inventory.HasTool(t)) missing.Add(t);
            return missing;
        }

        /// <summary>Puts missing owned tools in the inventory; returns those that didn't fit.</summary>
        public List<ItemStack> GiveMissingTools()
        {
            var overflow = new List<ItemStack>();
            foreach (uint t in MissingTools())
            {
                ItemStack tool = ItemStack.Tool(t);
                if (Inventory.Add(tool, 1) > 0) overflow.Add(tool);
            }
            return overflow;
        }

        public void CopyFrom(EconomyProfile other)
        {
            Coins = other.Coins;
            Trophies = other.Trophies;
            Research.Clear();
            foreach (KeyValuePair<uint, int> kv in other.Research) Research[kv.Key] = kv.Value;
            Upgrades.Clear();
            Upgrades.AddRange(other.Upgrades);
            Inventory.CopyFrom(other.Inventory);
            Captures = other.Captures;
            Kills = other.Kills;
            LifetimeCoins = other.LifetimeCoins;
            Quests.Clear();
            foreach (KeyValuePair<uint, int> kv in other.Quests) Quests[kv.Key] = kv.Value;
            QuestsDone.Clear();
            QuestsDone.UnionWith(other.QuestsDone);
            Discovered.Clear();
            Discovered.UnionWith(other.Discovered);
        }

        public void Clear()
        {
            Coins = BigDouble.Zero;
            Trophies = 0;
            Research.Clear();
            Upgrades.Clear();
            Attachments.Clear();
            FittedTools.Clear();
            FittedAttachments.Clear();
            Inventory.Clear();
            Captures = 0;
            Kills = 0;
            LifetimeCoins = BigDouble.Zero;
            Quests.Clear();
            QuestsDone.Clear();
            Discovered.Clear();
        }

        /// <summary>What all prey in the inventory sell for right now (mastery counts research at the moment of sale).</summary>
        public CatchReward InventoryValue(in EconomyRules rules, ModifierStack scratch)
        {
            var total = new CatchReward { Coins = BigDouble.Zero };
            for (int i = 0; i < Inventory.MaxSlots; i++)
            {
                ItemStack s = Inventory[i];
                if (s.Kind != ItemKind.Prey || s.Count == 0) continue;
                CatchReward r = ValueOf(s, rules, scratch);
                total.Coins += r.Coins * s.Count;
                total.Trophies += r.Trophies * s.Count;
            }
            return total;
        }

        /// <summary>The value of one item of this stack.</summary>
        public CatchReward ValueOf(in ItemStack item, in EconomyRules rules, ModifierStack scratch)
        {
            PreyDefinition def = ContentRegistry.Get<PreyDefinition>(new Foundation.ContentId(item.Content));
            if (def == null) return new CatchReward { Coins = BigDouble.Zero };
            return Rewards.Compute(def.Economy, rules, item.Captured, item.Quality, ResearchOf(item.Content), scratch, item.Cooked);
        }

        public static int StackSize(uint prey)
        {
            PreyDefinition def = ContentRegistry.Get<PreyDefinition>(new Foundation.ContentId(prey));
            return def != null ? Mathf.Max(1, def.StackSize) : 1;
        }
    }

    /// <summary>
    /// The "economy" slice of the profile file. Content is saved by key (permanent) rather than by hash.
    /// v1 had an unordered "bag"; v2 stored prey stacks only; v3 stores every slot (tools are items you can drop).
    /// </summary>
    public sealed class EconomySaveSlice : ISaveSlice
    {
        [Serializable]
        private sealed class Data
        {
            public string coins = "0;0";
            public double trophies;
            public List<string> researchKeys = new List<string>();
            public List<int> researchCounts = new List<int>();
            public List<string> upgrades = new List<string>();
            public List<string> attachments = new List<string>();
            public List<string> fittedTools = new List<string>();
            public List<string> fittedAttachments = new List<string>();
            // v3: every slot (kind 1 = tool, 2 = prey).
            public List<int> slotIndex = new List<int>();
            public List<byte> slotKind = new List<byte>();
            public List<string> slotKey = new List<string>();
            public List<byte> slotFlags = new List<byte>();
            public List<int> slotCounts = new List<int>();
            // v2 (read only): prey stacks.
            public List<string> stackPrey = new List<string>();
            public List<byte> stackFlags = new List<byte>();
            public List<int> stackCounts = new List<int>();
            // v1 (read only): the bag.
            public List<string> bagPrey = new List<string>();
            public List<byte> bagFlags = new List<byte>();
            public int captures;
            public int kills;
            public string lifetimeCoins = "0;0";
            public List<string> questKeys = new List<string>();
            public List<int> questProgress = new List<int>();
            public List<string> questsDone = new List<string>();
            public List<string> discovered = new List<string>();
        }

        private readonly EconomyProfile _profile;
        private readonly Action _changed;

        public EconomySaveSlice(EconomyProfile profile, Action changed)
        {
            _profile = profile;
            _changed = changed;
        }

        public string Key => "economy";
        public int Version => 3;

        public string Save()
        {
            var d = new Data
            {
                coins = _profile.Coins.Serialize(),
                trophies = _profile.Trophies,
                captures = _profile.Captures,
                kills = _profile.Kills,
                lifetimeCoins = _profile.LifetimeCoins.Serialize(),
            };
            foreach (KeyValuePair<uint, int> kv in _profile.Research)
            {
                PreyDefinition p = ContentRegistry.Get<PreyDefinition>(new Foundation.ContentId(kv.Key));
                if (p == null) continue;
                d.researchKeys.Add(p.Key);
                d.researchCounts.Add(kv.Value);
            }
            foreach (KeyValuePair<uint, int> kv in _profile.Quests)
            {
                QuestDefinition q = ContentRegistry.Get<QuestDefinition>(new Foundation.ContentId(kv.Key));
                if (q == null) continue;
                d.questKeys.Add(q.Key);
                d.questProgress.Add(kv.Value);
            }
            foreach (uint done in _profile.QuestsDone)
            {
                QuestDefinition q = ContentRegistry.Get<QuestDefinition>(new Foundation.ContentId(done));
                if (q != null) d.questsDone.Add(q.Key);
            }
            foreach (uint region in _profile.Discovered)
            {
                RegionDefinition r = ContentRegistry.Get<RegionDefinition>(new Foundation.ContentId(region));
                if (r != null) d.discovered.Add(r.Key);
            }
            foreach (uint u in _profile.Upgrades)
            {
                UpgradeDefinition def = ContentRegistry.Get<UpgradeDefinition>(new Foundation.ContentId(u));
                if (def != null) d.upgrades.Add(def.Key);
            }
            foreach (uint a in _profile.Attachments)
            {
                AttachmentDefinition def = ContentRegistry.Get<AttachmentDefinition>(new Foundation.ContentId(a));
                if (def != null) d.attachments.Add(def.Key);
            }
            for (int i = 0; i < _profile.FittedTools.Count; i++)
            {
                ToolDefinition t = ContentRegistry.Get<ToolDefinition>(new Foundation.ContentId(_profile.FittedTools[i]));
                AttachmentDefinition a = ContentRegistry.Get<AttachmentDefinition>(new Foundation.ContentId(_profile.FittedAttachments[i]));
                if (t == null || a == null) continue;
                d.fittedTools.Add(t.Key);
                d.fittedAttachments.Add(a.Key);
            }
            for (int i = 0; i < Inventory.MaxSlots; i++)
            {
                ItemStack s = _profile.Inventory[i];
                if (s.IsEmpty) continue;
                ContentDefinition def = s.Kind == ItemKind.Tool
                    ? ContentRegistry.Get<ToolDefinition>(new Foundation.ContentId(s.Content))
                    : ContentRegistry.Get<PreyDefinition>(new Foundation.ContentId(s.Content));
                if (def == null) continue;
                d.slotIndex.Add(i);
                d.slotKind.Add((byte)s.Kind);
                d.slotKey.Add(def.Key);
                d.slotFlags.Add(s.Flags);
                d.slotCounts.Add(s.Count);
            }
            return JsonUtility.ToJson(d);
        }

        public void Load(string data, int savedVersion)
        {
            Data d = JsonUtility.FromJson<Data>(data) ?? new Data();
            _profile.Clear();
            _profile.Coins = BigDouble.Deserialize(d.coins);
            _profile.Trophies = d.trophies;
            _profile.Captures = d.captures;
            _profile.Kills = d.kills;
            _profile.LifetimeCoins = BigDouble.Deserialize(d.lifetimeCoins);
            for (int i = 0; i < d.researchKeys.Count && i < d.researchCounts.Count; i++)
            {
                PreyDefinition p = ContentRegistry.Get<PreyDefinition>(d.researchKeys[i]);
                if (p != null) _profile.Research[p.Id.Value] = d.researchCounts[i];
            }
            foreach (string key in d.upgrades)
            {
                UpgradeDefinition u = ContentRegistry.Get<UpgradeDefinition>(key);
                if (u != null && !_profile.Upgrades.Contains(u.Id.Value)) _profile.Upgrades.Add(u.Id.Value);
            }
            foreach (string key in d.attachments)
            {
                AttachmentDefinition a = ContentRegistry.Get<AttachmentDefinition>(key);
                if (a != null) _profile.Attachments.Add(a.Id.Value);
            }
            for (int i = 0; i < d.fittedTools.Count && i < d.fittedAttachments.Count; i++)
            {
                ToolDefinition t = ContentRegistry.Get<ToolDefinition>(d.fittedTools[i]);
                AttachmentDefinition a = ContentRegistry.Get<AttachmentDefinition>(d.fittedAttachments[i]);
                if (t != null && a != null && _profile.Attachments.Contains(a.Id.Value) && a.Fits(t)) _profile.Fit(t.Id.Value, a);
            }
            for (int i = 0; i < d.questKeys.Count && i < d.questProgress.Count; i++)
            {
                QuestDefinition q = ContentRegistry.Get<QuestDefinition>(d.questKeys[i]);
                if (q != null) _profile.Quests[q.Id.Value] = d.questProgress[i];
            }
            foreach (string key in d.questsDone)
            {
                QuestDefinition q = ContentRegistry.Get<QuestDefinition>(key);
                if (q != null) _profile.QuestsDone.Add(q.Id.Value);
            }
            foreach (string key in d.discovered)
            {
                RegionDefinition r = ContentRegistry.Get<RegionDefinition>(key);
                if (r != null) _profile.Discovered.Add(r.Id.Value);
            }
            _profile.ApplyCapacity();
            if (savedVersion >= 3)
            {
                int n = Math.Min(Math.Min(d.slotIndex.Count, d.slotKind.Count), Math.Min(d.slotKey.Count, Math.Min(d.slotFlags.Count, d.slotCounts.Count)));
                for (int i = 0; i < n; i++)
                {
                    var kind = (ItemKind)d.slotKind[i];
                    ContentDefinition def = kind == ItemKind.Tool
                        ? ContentRegistry.Get<ToolDefinition>(d.slotKey[i])
                        : ContentRegistry.Get<PreyDefinition>(d.slotKey[i]);
                    if (def == null || d.slotCounts[i] <= 0) continue;
                    var item = new ItemStack { Kind = kind, Content = def.Id.Value, Flags = d.slotFlags[i], Count = (ushort)d.slotCounts[i] };
                    int slot = d.slotIndex[i];
                    if (slot >= 0 && slot < _profile.Inventory.Capacity && _profile.Inventory[slot].IsEmpty) _profile.Inventory.SetSlot(slot, item);
                    else _profile.Inventory.Add(item, EconomyProfile.StackSize(item.Content));
                }
                _changed?.Invoke();
                return;
            }

            // Older saves had no tools in them: hand out the owned ones first.
            _profile.GiveMissingTools();
            if (savedVersion < 2)
            {
                // v1 bag -> stacks. Whatever doesn't fit in the starting slots is dropped from the save.
                for (int i = 0; i < d.bagPrey.Count && i < d.bagFlags.Count; i++)
                {
                    PreyDefinition p = ContentRegistry.Get<PreyDefinition>(d.bagPrey[i]);
                    if (p == null) continue;
                    var item = new ItemStack { Kind = ItemKind.Prey, Content = p.Id.Value, Flags = d.bagFlags[i], Count = 1 };
                    _profile.Inventory.Add(item, EconomyProfile.StackSize(item.Content));
                }
            }
            else
            {
                for (int i = 0; i < d.stackPrey.Count && i < d.stackFlags.Count && i < d.stackCounts.Count; i++)
                {
                    PreyDefinition p = ContentRegistry.Get<PreyDefinition>(d.stackPrey[i]);
                    if (p == null || d.stackCounts[i] <= 0) continue;
                    var item = new ItemStack { Kind = ItemKind.Prey, Content = p.Id.Value, Flags = d.stackFlags[i], Count = (ushort)d.stackCounts[i] };
                    _profile.Inventory.Add(item, EconomyProfile.StackSize(item.Content));
                }
            }
            _changed?.Invoke();
        }

        public void Reset()
        {
            _profile.Clear();
            _profile.ApplyCapacity();
            _profile.GiveMissingTools(); // a new hunter starts with the net and the knife
            _changed?.Invoke();
        }
    }
}
