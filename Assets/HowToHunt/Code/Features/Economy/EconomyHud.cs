using HowToHunt.Core;
using HowToHunt.Hunting;
using HowToHunt.Player;
using HowToHunt.Sim.Economy;
using HowToHunt.Sim.Hunting;
using TMPro;
using UnityEngine;

namespace HowToHunt.Economy
{
    /// <summary>
    /// Wallet and bag (top right), the "[E] Sell 5 catches (~42 coins)" prompt near camp stations, the Interact key,
    /// and the feed lines for catches, sales and purchases. Text changes only when the numbers do.
    /// </summary>
    public sealed class EconomyHud : MonoBehaviour
    {
        private TextMeshProUGUI _wallet;
        private TextMeshProUGUI _prompt;
        private CampStation _promptStation;
        private int _promptBag = -1;
        private WorldItem _promptItem;
        private Component _promptWanderer;
        private bool _promptCook;
        private ItemStack _promptHand;
        private string _promptRope;
        private readonly ModifierStack _scratch = new ModifierStack();

        private void Awake()
        {
            var warm = new Color(1f, 0.93f, 0.7f);
            _wallet = Hud.Text("Wallet", new Vector2(1f, 1f), new Vector2(-30f, -84f), 30f, TextAlignmentOptions.TopRight, warm);
            _wallet.rectTransform.pivot = new Vector2(1f, 1f);
            _wallet.rectTransform.sizeDelta = new Vector2(600f, 40f);
            _wallet.fontStyle = FontStyles.Bold;
            _prompt = Hud.Text("Station Prompt", new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), 28f, TextAlignmentOptions.Center, Color.white);
            _prompt.rectTransform.sizeDelta = new Vector2(1000f, 44f);
            _prompt.gameObject.SetActive(false);
            EconomyNet.LocalChanged += OnChanged;
            Refresh();
        }

        private void OnDestroy() => EconomyNet.LocalChanged -= OnChanged;

        private void Refresh()
        {
            EconomyProfile p = EconomyNet.Local;
            _wallet.SetText(p.Trophies > 0 ? $"{p.Coins.ToShortString()} coins   {p.Trophies:0} trophies" : $"{p.Coins.ToShortString()} coins");
            _promptBag = -1; // force the prompt to recompute its estimate
        }

        private void OnChanged(EconomyStateBroadcast msg)
        {
            Refresh();
            switch ((EconomyEvent)msg.Event)
            {
                case EconomyEvent.Caught:
                case EconomyEvent.Killed:
                case EconomyEvent.PickedUp:
                case EconomyEvent.InventoryFull:
                {
                    PreyDefinition prey = ContentRegistry.Get<PreyDefinition>(new Foundation.ContentId(msg.EventContent));
                    var item = new ItemStack { Kind = ItemKind.Prey, Content = msg.EventContent, Flags = msg.EventFlags, Count = 1 };
                    string name = prey?.DisplayName ?? ContentRegistry.Get<ContentDefinition>(new Foundation.ContentId(msg.EventContent))?.DisplayName ?? "item";
                    string how = item.Captured ? "caught" : item.Quality == CarcassQuality.Ruined ? "ruined" : "killed";
                    var e = (EconomyEvent)msg.Event;
                    if (e == EconomyEvent.Caught)
                    {
                        HuntFeedback.Feed($"+ {name} · {BigDouble.Deserialize(msg.EventCoins).ToShortString()}c");
                        Sfx.Play2D("handleSmallLeather", 0.35f, Random.Range(0.95f, 1.05f));
                    }
                    else if (e == EconomyEvent.Killed)
                        HuntFeedback.Feed($"{name} down · pick it up", item.Quality != CarcassQuality.Ruined);
                    else if (e == EconomyEvent.PickedUp)
                    {
                        HuntFeedback.Feed($"+ {name}");
                        Sfx.Play2D("handleSmallLeather", 0.4f, Random.Range(0.9f, 1.05f));
                    }
                    else
                        HuntFeedback.Message("Inventory full", warning: true);
                    break;
                }
                case EconomyEvent.Sold:
                    HuntFeedback.Feed($"Sold {msg.EventCount} · {BigDouble.Deserialize(msg.EventCoins).ToShortString()}c");
                    HuntFeedback.Message($"+{BigDouble.Deserialize(msg.EventCoins).ToShortString()} coins");
                    Sfx.Play2D("handleCoins", 0.6f);
                    if (Camera.main != null) CashBurst.Play(Camera.main.transform.position, BigDouble.Deserialize(msg.EventCoins).ToDouble());
                    break;
                case EconomyEvent.QuestAccepted:
                {
                    QuestDefinition q = ContentRegistry.Get<QuestDefinition>(new Foundation.ContentId(msg.EventContent));
                    if (q != null) HuntFeedback.Message($"New quest: {q.DisplayName}");
                    Sfx.Play2D("confirmation_001", 0.5f);
                    break;
                }
                case EconomyEvent.QuestDone:
                {
                    QuestDefinition q = ContentRegistry.Get<QuestDefinition>(new Foundation.ContentId(msg.EventContent));
                    if (q != null) HuntFeedback.Message($"Quest done: {q.DisplayName}  +{BigDouble.Deserialize(msg.EventCoins).ToShortString()} coins");
                    Sfx.Play2D("handleCoins", 0.6f);
                    if (Camera.main != null) CashBurst.Play(Camera.main.transform.position, BigDouble.Deserialize(msg.EventCoins).ToDouble());
                    break;
                }
                case EconomyEvent.BossReward:
                {
                    PreyDefinition boss = ContentRegistry.Get<PreyDefinition>(new Foundation.ContentId(msg.EventContent));
                    string title = boss != null && !string.IsNullOrEmpty(boss.BossTitle) ? boss.BossTitle : "The boss";
                    HuntFeedback.Message($"{title} is down! Your share: +{BigDouble.Deserialize(msg.EventCoins).ToShortString()} coins, +{msg.EventCount} trophies");
                    Sfx.Play2D("handleCoins", 0.8f);
                    if (Camera.main != null) CashBurst.Play(Camera.main.transform.position, BigDouble.Deserialize(msg.EventCoins).ToDouble());
                    break;
                }
                case EconomyEvent.AttachmentBought:
                {
                    AttachmentDefinition a = ContentRegistry.Get<AttachmentDefinition>(new Foundation.ContentId(msg.EventContent));
                    if (a != null) HuntFeedback.Feed($"Bought {a.DisplayName}");
                    Sfx.Play2D("confirmation_001", 0.5f);
                    Sfx.Play2D("handleCoins", 0.4f, 0.9f);
                    break;
                }
                case EconomyEvent.Ate:
                {
                    PreyDefinition prey = ContentRegistry.Get<PreyDefinition>(new Foundation.ContentId(msg.EventContent));
                    string what = prey != null ? prey.DisplayName : "it";
                    HuntFeedback.Feed((msg.EventFlags & 1) != 0 ? $"Ate the cooked {what}: +{msg.EventCount} HP" : $"Ate the {what} raw: +{msg.EventCount} HP");
                    Sfx.Play2D("impactSoft_medium", 0.45f, Random.Range(1.2f, 1.35f));
                    Sfx.Play2D("cloth", 0.25f, 1.4f);
                    break;
                }
                case EconomyEvent.Cooked:
                {
                    PreyDefinition prey = ContentRegistry.Get<PreyDefinition>(new Foundation.ContentId(msg.EventContent));
                    string what = prey != null ? prey.DisplayName : "catch";
                    HuntFeedback.Feed(msg.EventCount > 1 ? $"Cooked {msg.EventCount} {what}: they heal more and sell for more" : $"Cooked the {what}: it heals more and sells for more");
                    Sfx.Play2D("chop", 0.35f, 0.7f);
                    Sfx.Play2D("handleSmallLeather", 0.3f, 0.6f);
                    break;
                }
                case EconomyEvent.Discovered:
                {
                    RegionDefinition r = ContentRegistry.Get<RegionDefinition>(new Foundation.ContentId(msg.EventContent));
                    if (r == null) break;
                    HuntFeedback.Message($"New land: {r.DisplayName}. Its totem can now bring you back here.");
                    Sfx.Play2D("bong_001", 0.5f, 0.8f);
                    break;
                }
                case EconomyEvent.AttachmentFitted:
                    Sfx.Play2D("click_001", 0.5f, 0.8f);
                    break;
                case EconomyEvent.Bought:
                {
                    UpgradeDefinition u = ContentRegistry.Get<UpgradeDefinition>(new Foundation.ContentId(msg.EventContent));
                    if (u == null) break;
                    HuntFeedback.Feed($"Bought {u.DisplayName}");
                    Sfx.Play2D("confirmation_001", 0.5f);
                    Sfx.Play2D("handleCoins", 0.4f, 0.9f);
                    if (u.Effect == UpgradeEffect.UnlockTool && u.Tool != null)
                        HuntFeedback.Message($"{u.Tool.DisplayName} unlocked: it's in your inventory bar.");
                    if (u.Effect == UpgradeEffect.InventorySlots) HuntFeedback.Message($"+{u.Value:0} inventory slots.");
                    if (u.Effect == UpgradeEffect.ColdProtection) HuntFeedback.Message("Down jacket on: the mountain's cold can't get to you now.");
                    if (u.Effect == UpgradeEffect.ClimbingRope) HuntFeedback.Message($"Climbing rope bought: look at a teammate and press {KeyBindings.DisplayName(GameAction.Interact)} to rope up.");
                    if (u.Effect == UpgradeEffect.Snowshoes) HuntFeedback.Message("Snowshoes on: no more sliding on ice or steep snow. Crouch to glide when you want to.");
                    if (u.IsBait && u.Summons != null) HuntFeedback.Message($"You set out the {u.DisplayName}. {u.Summons.BossTitle} is coming out of its den!", warning: true);
                    break;
                }
                case EconomyEvent.Gifted:
                {
                    UpgradeDefinition u = ContentRegistry.Get<UpgradeDefinition>(new Foundation.ContentId(msg.EventContent));
                    if (u == null) break;
                    HuntFeedback.Message($"You won the {u.DisplayName}! {u.Description}");
                    Sfx.Play2D("confirmation_001", 0.55f, 0.8f);
                    break;
                }
                case EconomyEvent.ToolsReturned:
                    HuntFeedback.Message(msg.EventCount == 1 ? "The outfitter hands you a replacement tool." : $"The outfitter hands you {msg.EventCount} replacement tools.");
                    Sfx.Play2D("handleSmallLeather", 0.4f);
                    break;
                case EconomyEvent.Refused:
                    HuntFeedback.Message(RefusalLine((EconomyRefusal)msg.Refusal), warning: true);
                    break;
            }
        }

        public static string RefusalLine(EconomyRefusal r)
        {
            switch (r)
            {
                case EconomyRefusal.NotAtStation: return "Get closer to the station.";
                case EconomyRefusal.NothingToSell: return "Nothing to sell. Go catch something!";
                case EconomyRefusal.TooFar: return "Too far away to pick that up.";
                case EconomyRefusal.InventoryFull: return "Your inventory is full. Sell at the trader, or drop something (Q).";
                case EconomyRefusal.TooPoor: return "Not enough coins.";
                case EconomyRefusal.AlreadyOwned: return "You already own that.";
                case EconomyRefusal.BossAwake: return "It's already awake. Go and fight it!";
                case EconomyRefusal.NoBossHere: return "Nothing would come for that bait here.";
                case EconomyRefusal.NotFood: return "That isn't food.";
                case EconomyRefusal.StillAlive: return "It's alive: sell it alive, it's worth more.";
                case EconomyRefusal.NotHungry: return "You're not hungry (full health).";
                case EconomyRefusal.NoFire: return "Stand by a camp fire to cook.";
                case EconomyRefusal.AlreadyCooked: return "It's already cooked.";
                case EconomyRefusal.Locked: return "Buy the previous upgrade first.";
                default: return "That can't be done.";
            }
        }

        private void Update()
        {
            PlayerMotor me = PlayerMotor.Local;
            CampStation station = null;
            WorldItem item = null;
            Camera cam = Camera.main;
            if (me != null && !Game.UiHasFocus)
            {
                if (cam != null) item = WorldItems.Targeted(cam.transform.position, cam.transform.forward, WorldItems.PickupReach.Value);
                Vector3 pos = me.transform.position;
                station = CampStation.Nearest(pos, CampStationKind.Sell) ?? CampStation.Nearest(pos, CampStationKind.Shop) ?? CampStation.Nearest(pos, CampStationKind.Workshop);
            }

            // Characters about camp without a stall (at the fire, chopping wood): talk to them where they are.
            Component wanderer = me != null && !Game.UiHasFocus && item == null && station == null && NearbyWanderer != null ? NearbyWanderer(me.transform.position) : null;
            // A sacred totem near camp (the Travel feature): consult it to go to another part of the world.
            if (wanderer == null && me != null && !Game.UiHasFocus && item == null && station == null && NearbyTotem != null) wanderer = NearbyTotem(me.transform.position);
            // A raw carcass in hand by a camp fire: cook it (owner, 2026-11-29). Before talking to whoever sits at the fire.
            int hand = InventoryBar.Selected;
            ItemStack inHand = EconomyNet.Local.Inventory[hand];
            bool cook = me != null && !Game.UiHasFocus && item == null && station == null && inHand.Kind == ItemKind.Prey && !inHand.Captured && !inHand.Cooked
                        && CookingFire.Near(me.transform.position) != null;
            if (cook) wanderer = null;
            // A teammate you look at (the Rope feature: rope up, untie), or the one hanging on your rope (hoist).
            string rope = me != null && !Game.UiHasFocus && item == null && station == null && !cook && TeammatePrompt != null ? TeammatePrompt() : null;
            // Something of a feature's where you stand (the Summit feature: the Yeti's pyramid, a jaw trap).
            if (rope == null && me != null && !Game.UiHasFocus && item == null && station == null && !cook && FeaturePrompt != null)
            {
                rope = FeaturePrompt();
                _feature = rope != null;
            }
            else _feature = false;
            if (rope != null) wanderer = null;
            int bag = EconomyNet.Local.Inventory.PreyCount;
            if (item != _promptItem || station != _promptStation || bag != _promptBag || wanderer != _promptWanderer || cook != _promptCook || !inHand.Equals(_promptHand) || !ReferenceEquals(rope, _promptRope))
            {
                _promptRope = rope;
                _promptCook = cook;
                _promptHand = inHand;
                _promptItem = item;
                _promptStation = station;
                _promptBag = bag;
                _promptWanderer = wanderer;
                string text = cook ? CookPrompt(inHand) : item != null ? PromptFor(item) : station != null ? PromptFor(station) : rope != null ? rope : wanderer != null ? (TotemPrompt != null && TotemPrompt(wanderer) is string t ? t : WandererPrompt?.Invoke(wanderer)) : null;
                if (text != null) _prompt.SetText(text);
                _prompt.gameObject.SetActive(text != null);
            }

            if (!KeyBindings.WasPressedThisFrame(GameAction.Interact)) return;
            if (cook) { EconomyNet.RequestCook(hand); return; }
            if (rope != null && _feature && FeatureInteract != null && FeatureInteract()) return;
            if (rope != null && !_feature && TeammateInteract != null && TeammateInteract()) return;
            if (wanderer != null && UseTotem != null && UseTotem(wanderer)) return;
            if (wanderer != null && TalkToWanderer != null && TalkToWanderer(wanderer)) return;
            if (item == null && station != null && TalkAt != null && TalkAt(station)) return; // the stall's NPC takes it from here
            if (item != null) EconomyNet.RequestPickUp(item.Id);
            else if (station != null)
            {
                if (station.Kind == CampStationKind.Sell) EconomyNet.RequestSell();
                else if (station.Kind == CampStationKind.Workshop) WorkshopPanel.Open(station);
                else ShopPanel.Open(station);
            }
        }


        private static string CookPrompt(in ItemStack s)
        {
            PreyDefinition p = ContentRegistry.Get<PreyDefinition>(new Foundation.ContentId(s.Content));
            string name = p != null ? p.DisplayName : "catch";
            string count = s.Count > 1 ? $" x{s.Count}" : string.Empty;
            return $"[{KeyBindings.DisplayName(GameAction.Interact)}] Cook the {name}{count} (heals more, sells for more)";
        }
        private static string PromptFor(WorldItem w)
        {
            string key = KeyBindings.DisplayName(GameAction.Interact);
            ContentDefinition def = ContentRegistry.Get<ContentDefinition>(new Foundation.ContentId(w.Item.Content));
            string name = def != null ? def.DisplayName : "item";
            // A full bag: picking up swaps it with what is in your hands (2026-11-29).
            EconomyProfile me = EconomyNet.Local;
            if (!me.Inventory.CanAdd(w.Item, EconomyProfile.StackSize(w.Item.Content)))
            {
                ItemStack held = me.Inventory[InventoryBar.Selected];
                ContentDefinition mine = held.IsEmpty ? null : ContentRegistry.Get<ContentDefinition>(new Foundation.ContentId(held.Content));
                return mine != null ? $"[{key}] Swap your {mine.DisplayName} for the {name}" : $"[{key}] Pick up {name}";
            }
            if (w.Item.Kind == ItemKind.Tool) return $"[{key}] Pick up {name}";
            string how = w.Item.Captured ? "caught" : w.Item.Quality == CarcassQuality.Ruined ? "ruined" : "killed";
            string count = w.Item.Count > 1 ? $" x{w.Item.Count}" : string.Empty;
            return $"[{key}] Pick up {name}{count} ({how})";
        }

        /// <summary>Set by the NPC feature: talk to whoever runs this stall (true: handled, the stall's own action waits).</summary>
        public static System.Func<CampStation, bool> TalkAt;
        /// <summary>The NPC feature: a stall-less character within talking range of a point (null: none).</summary>
        public static System.Func<Vector3, Component> NearbyWanderer;
        public static System.Func<Component, string> WandererPrompt;
        public static System.Func<Component, bool> TalkToWanderer;
        /// <summary>Set by the NPC feature: the prompt near a stall with someone at it ("[E] Talk to Tomas").</summary>
        public static System.Func<CampStation, string> TalkPrompt;
        /// <summary>
        /// Set by the Rope feature (2026-12-01): the prompt for the teammate you look at or the one hanging on your rope
        /// ("[E] Rope up with Kim", null: nothing; the same string while nothing changes), and acting on it (true: handled).
        /// </summary>
        public static System.Func<string> TeammatePrompt;
        public static System.Func<bool> TeammateInteract;
        /// <summary>
        /// Set by a feature (the Summit: wake the Yeti, take or set a jaw trap): the prompt where you stand (null: nothing;
        /// the same string while nothing changes) and acting on it (true: handled). Asked when no teammate prompt shows.
        /// </summary>
        public static System.Func<string> FeaturePrompt;
        public static System.Func<bool> FeatureInteract;
        private bool _feature;
        /// <summary>Set by the Travel feature: a totem within reach of a point (null: none), its prompt (null: not a totem) and consulting it.</summary>
        public static System.Func<Vector3, Component> NearbyTotem;
        public static System.Func<Component, string> TotemPrompt;
        public static System.Func<Component, bool> UseTotem;

        private string PromptFor(CampStation station)
        {
            string talk = TalkPrompt?.Invoke(station);
            if (talk != null) return talk;
            string key = KeyBindings.DisplayName(GameAction.Interact);
            if (station.Kind == CampStationKind.Shop) return station.BaitStall ? $"[{key}] {station.Label}: baits that wake a boss" : $"[{key}] {station.Label}: browse upgrades";
            if (station.Kind == CampStationKind.Workshop) return station.FullArmory ? $"[{key}] {station.Label}: every gun and attachment" : $"[{key}] {station.Label}: guns and attachments";
            EconomyProfile p = EconomyNet.Local;
            int n = p.Inventory.PreyCount;
            if (n == 0) return $"{station.Label}: nothing to sell yet";
            CatchReward value = p.InventoryValue(EconomyRules.Default, _scratch);
            return $"[{key}] Sell {n} {(n == 1 ? "catch" : "catches")} to the {station.Label} (~{value.Coins.ToShortString()} coins)";
        }
    }
}
