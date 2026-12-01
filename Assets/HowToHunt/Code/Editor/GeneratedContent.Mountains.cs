using System.Collections.Generic;
using HowToHunt.Economy;
using HowToHunt.Hunting;
using HowToHunt.Sim.Hunting;
using UnityEditor;
using UnityEngine;

namespace HowToHunt.Editor
{
    /// <summary>
    /// The fourth level, the Mountains (owner, 2026-11-29): one enormous peak in a snowstorm, reached by a surf route
    /// down from the Red Desert once Dusty's "The Frozen Peak" is done. Its animals (snow hare, ptarmigan, mountain
    /// goat, snow fox and the grey wolves that hunt in packs), its camp (Inga's trading post, prices x3; Pema the
    /// climber at the fire) and their quests. The summit boss comes later. The map is GrayboxSceneBuilder.Mountains.cs.
    /// </summary>
    public static partial class GeneratedContent
    {
        public const string MountainRouteFlag = "mountain_route";

        private static void BuildMountainFauna()
        {
            Asset<PreyDefinition>("Prey/Prey_SnowHare", "prey.snow_hare", "Snow Hare",
                "White on white: you see it when it runs. Quick and wary; a Sturdy Net holds it.", p =>
            {
                p.Allowed = TakedownMethods.Either;
                p.MaxHealth = 14f;
                p.CaptureDifficulty = 2f;
                p.MinKillTier = 1;
                p.OverkillRatio = 3f;
                p.Hitboxes = new List<HitboxShape>
                {
                    new HitboxShape { A = new Vector3(0f, 0.2f, -0.12f), B = new Vector3(0f, 0.22f, 0.1f), Radius = 0.15f },
                    new HitboxShape { A = new Vector3(0f, 0.33f, 0.16f), B = new Vector3(0f, 0.35f, 0.24f), Radius = 0.09f, WeakPoint = true },
                };
                p.BaseValue = 24;
                p.TrophiesOnKill = 1;
                p.Movement = PreyMovement.Ground;
                p.WalkSpeed = 1.1f;
                p.FleeSpeed = 8.6f;
                p.StaminaSeconds = 4.5f;
                p.TiredSpeed = 5.5f;
                p.FleeRadius = 9f;
                p.SightRange = 22f;
                p.HearingRange = 50f;
                p.Wariness = 1.1f;
                p.CalmDownSeconds = 3f;
                p.StunSeconds = 0.15f;
                p.HalfExtents = new Vector3(0.15f, 0.18f, 0.24f);
                p.Visual = AssetDatabase.LoadAssetAtPath<GameObject>(CreatureModels.PrefabPath("SnowHare"));
                p.VisualScale = 1f;
                p.Noun = "a snow hare";
                p.BloodColor = new Color(0.75f, 0.06f, 0.06f);
                p.GibColor = new Color(0.92f, 0.92f, 0.95f);
                p.GibCount = 5;
                p.StackSize = 2;
                p.Voice = PreyVoice.Squeak;
            });

            Asset<PreyDefinition>("Prey/Prey_Ptarmigan", "prey.ptarmigan", "Ptarmigan",
                "A round snow grouse that sits tight in the drifts, then bursts away in short dashes. Any net holds it; three fit in a slot.", p =>
            {
                p.Allowed = TakedownMethods.Either;
                p.MaxHealth = 6f;
                p.CaptureDifficulty = 1f;
                p.MinKillTier = 0;
                p.OverkillRatio = 2.5f;
                p.Hitboxes = new List<HitboxShape>
                {
                    new HitboxShape { A = new Vector3(0f, 0.14f, -0.08f), B = new Vector3(0f, 0.15f, 0.06f), Radius = 0.12f },
                    new HitboxShape { A = new Vector3(0f, 0.25f, 0.1f), B = new Vector3(0f, 0.26f, 0.13f), Radius = 0.07f, WeakPoint = true },
                };
                p.BaseValue = 14;
                p.TrophiesOnKill = 1;
                p.Movement = PreyMovement.Ground;
                p.WalkSpeed = 0.7f;
                p.FleeSpeed = 7.5f;
                p.StaminaSeconds = 2f;   // short dashes
                p.TiredSpeed = 3f;
                p.FleeRadius = 6f;
                p.SightRange = 14f;
                p.HearingRange = 30f;
                p.Wariness = 0.8f;
                p.CalmDownSeconds = 2f;
                p.StunSeconds = 0.2f;
                p.HalfExtents = new Vector3(0.13f, 0.14f, 0.16f);
                p.Visual = AssetDatabase.LoadAssetAtPath<GameObject>(CreatureModels.PrefabPath("Ptarmigan"));
                p.VisualScale = 1f;
                p.Noun = "a ptarmigan";
                p.BloodColor = new Color(0.72f, 0.07f, 0.06f);
                p.GibColor = new Color(0.95f, 0.95f, 0.93f);
                p.GibCount = 4;
                p.StackSize = 3;
                p.Voice = PreyVoice.Flutter;
            });

            Asset<PreyDefinition>("Prey/Prey_MountainGoat", "prey.mountain_goat", "Mountain Goat",
                "Lives on the high slopes, sure-footed where you slide. Very wary and very tough: only the Ironwood Net holds one alive.", p =>
            {
                p.Allowed = TakedownMethods.Either;
                p.MaxHealth = 70f;
                p.CaptureDifficulty = 5f;
                p.MinKillTier = 2;
                p.OverkillRatio = 4f;
                p.Hitboxes = new List<HitboxShape>
                {
                    new HitboxShape { A = new Vector3(0f, 0.6f, -0.36f), B = new Vector3(0f, 0.62f, 0.32f), Radius = 0.25f },
                    new HitboxShape { A = new Vector3(0f, 0.22f, -0.28f), B = new Vector3(0f, 0.22f, 0.28f), Radius = 0.09f },
                    new HitboxShape { A = new Vector3(0f, 0.82f, 0.46f), B = new Vector3(0f, 0.78f, 0.62f), Radius = 0.13f, WeakPoint = true },
                };
                p.BaseValue = 80;
                p.TrophiesOnKill = 6;
                p.Movement = PreyMovement.Ground;
                p.WalkSpeed = 1f;
                p.FleeSpeed = 8.4f;
                p.StaminaSeconds = 7f;
                p.TiredSpeed = 6f;
                p.FleeRadius = 18f;
                p.SightRange = 45f;
                p.HearingRange = 70f;
                p.Wariness = 1.5f;
                p.CalmDownSeconds = 5f;
                p.StunSeconds = 0.25f;
                p.HalfExtents = new Vector3(0.24f, 0.42f, 0.5f);
                p.Visual = AssetDatabase.LoadAssetAtPath<GameObject>(CreatureModels.PrefabPath("MountainGoat"));
                p.VisualScale = 1f;
                p.Noun = "a mountain goat";
                p.BloodColor = new Color(0.68f, 0.05f, 0.05f);
                p.GibColor = new Color(0.9f, 0.88f, 0.82f);
                p.GibCount = 10;
                p.StackSize = 1;
                p.Voice = PreyVoice.Grunt;
            });

            Asset<PreyDefinition>("Prey/Prey_SnowFox", "prey.snow_fox", "Snow Fox",
                "An arctic fox in its winter coat: sly, quick and worth a lot. Come at it slowly, crouched, out of the wind.", p =>
            {
                p.Allowed = TakedownMethods.Either;
                p.MaxHealth = 28f;
                p.CaptureDifficulty = 3f;
                p.MinKillTier = 1;
                p.OverkillRatio = 3.5f;
                p.Hitboxes = new List<HitboxShape>
                {
                    new HitboxShape { A = new Vector3(0f, 0.3f, -0.22f), B = new Vector3(0f, 0.31f, 0.2f), Radius = 0.13f },
                    new HitboxShape { A = new Vector3(0f, 0.4f, 0.3f), B = new Vector3(0f, 0.38f, 0.42f), Radius = 0.09f, WeakPoint = true },
                };
                p.BaseValue = 64;
                p.TrophiesOnKill = 4;
                p.Movement = PreyMovement.Ground;
                p.WalkSpeed = 1.2f;
                p.FleeSpeed = 8.8f;
                p.StaminaSeconds = 6f;
                p.TiredSpeed = 6.2f;
                p.FleeRadius = 14f;
                p.SightRange = 32f;
                p.HearingRange = 55f;
                p.Wariness = 1.4f;
                p.CalmDownSeconds = 4f;
                p.StunSeconds = 0.2f;
                p.HalfExtents = new Vector3(0.14f, 0.22f, 0.32f);
                p.Visual = AssetDatabase.LoadAssetAtPath<GameObject>(CreatureModels.PrefabPath("SnowFox"));
                p.VisualScale = 1f;
                p.Noun = "a snow fox";
                p.BloodColor = new Color(0.72f, 0.06f, 0.05f);
                p.GibColor = new Color(0.94f, 0.94f, 0.96f);
                p.GibCount = 6;
                p.StackSize = 1;
                p.Voice = PreyVoice.Squeak;
            });

            Asset<PreyDefinition>("Prey/Prey_GreyWolf", "prey.grey_wolf", "Grey Wolf",
                "Hunts in packs of three and comes for you on sight in the storm (12 damage a bite). Stand your ground together, or run.", p =>
            {
                p.Allowed = TakedownMethods.Kill;
                p.MaxHealth = 55f;
                p.CaptureDifficulty = 99f;
                p.MinKillTier = 2;
                p.OverkillRatio = 4f;
                p.Hitboxes = new List<HitboxShape>
                {
                    new HitboxShape { A = new Vector3(0f, 0.5f, -0.34f), B = new Vector3(0f, 0.52f, 0.34f), Radius = 0.18f },
                    new HitboxShape { A = new Vector3(0f, 0.19f, -0.25f), B = new Vector3(0f, 0.19f, 0.25f), Radius = 0.09f },
                    new HitboxShape { A = new Vector3(0f, 0.64f, 0.47f), B = new Vector3(0f, 0.6f, 0.66f), Radius = 0.12f, WeakPoint = true },
                };
                p.BaseValue = 70;
                p.TrophiesOnKill = 6;
                p.Movement = PreyMovement.Ground;
                p.WalkSpeed = 1.5f;
                p.FleeSpeed = 8.6f;
                p.StaminaSeconds = 8f;
                p.TiredSpeed = 6.8f;
                p.FleeRadius = 10f;
                p.SightRange = 30f;
                p.HearingRange = 60f;
                p.Wariness = 1f;
                p.CalmDownSeconds = 4f;
                p.StunSeconds = 0.2f;
                p.HalfExtents = new Vector3(0.19f, 0.33f, 0.46f);
                p.Aggression = PreyAggression.Always;
                p.AggroRange = 16f;
                p.ProvokeSeconds = 8f;
                p.LeashRadius = 50f;
                p.AttackRange = 1.5f;
                p.AttackWindup = 0.35f;
                p.AttackCooldown = 1.1f;
                p.AttackDamage = 12f;
                p.AttackPush = 6f;
                p.ChargeSpeed = 7.5f;   // like a run (6.35) plus a little: a sprint or a bunny hop gets away
                p.Visual = AssetDatabase.LoadAssetAtPath<GameObject>(CreatureModels.PrefabPath("GreyWolf"));
                p.VisualScale = 1f;
                p.Noun = "a grey wolf";
                p.BloodColor = new Color(0.7f, 0.05f, 0.05f);
                p.GibColor = new Color(0.55f, 0.55f, 0.56f);
                p.GibCount = 8;
                p.StackSize = 1;
                p.Voice = PreyVoice.Grunt;
            });

            // The Mountains' boss (owner, 2026-12-01): the Yeti, always on the summit, back a few minutes after it falls.
            // It hurts, and above all it throws you: swipes and slams on the ice send hunters off the top.
            Asset<PreyDefinition>("Prey/Prey_Yeti", "prey.yeti", "Yeti",
                "The summit's boss, always waiting in the ice arena on the top: it charges whoever climbs up. 30-damage swipes that throw you across the ice, a ground slam every third strike (35 damage, everyone near is hurled outward: off the top if you are near the lip), a leap at hunters who keep their distance, snowballs at the ones further off. 3,500 health; enraged below 40 %. Regains health if everyone leaves. Back five minutes after it falls. Every hunter who hurts it shares the reward.", p =>
            {
                p.Allowed = TakedownMethods.Kill;
                p.MaxHealth = 3500f;
                p.CaptureDifficulty = 999f;
                p.MinKillTier = 2;
                p.OverkillRatio = 100f;  // nothing ruins it
                p.Hitboxes = new List<HitboxShape>
                {
                    new HitboxShape { A = new Vector3(0f, 1.25f, 0f), B = new Vector3(0f, 2.15f, 0.05f), Radius = 0.7f },  // body
                    new HitboxShape { A = new Vector3(0f, 0.35f, 0f), B = new Vector3(0f, 0.95f, 0f), Radius = 0.5f },     // legs
                    new HitboxShape { A = new Vector3(0f, 2.5f, 0.2f), B = new Vector3(0f, 2.75f, 0.28f), Radius = 0.33f, WeakPoint = true },
                };
                p.BaseValue = 320;
                p.TrophiesOnKill = 14;
                p.Movement = PreyMovement.Ground;
                p.WalkSpeed = 1.4f;
                p.FleeSpeed = 7f;
                p.FleeRadius = 0f;
                p.SightRange = 0f;
                p.HearingRange = 0f;     // guns don't scare it
                p.CalmDownSeconds = 6f;
                p.StunSeconds = 0.08f;   // a flinch, never a stun-lock
                p.HalfExtents = new Vector3(0.75f, 1.45f, 0.65f);
                p.Aggression = PreyAggression.Always;
                p.AggroRange = 45f;      // the whole top
                p.LeashRadius = 36f;     // hunters on the summit (the course's last slab arrives at the lip)
                p.ArenaRadius = 29f;     // never runs off the top itself
                p.AttackRange = 3.1f;
                p.AttackWindup = 0.6f;   // it raises both arms: time to back off or jump
                p.AttackCooldown = 1.1f;
                p.AttackDamage = 30f;
                p.AttackPush = 18f;      // across the ice: near the lip, off the top
                p.ChargeSpeed = 7.4f;    // a little more than a run: bunny hop to kite it
                p.ProvokeSeconds = 12f;
                p.RegenPerSecond = 90f;
                p.SlamEvery = 3;         // every third strike: leaps and crashes down on the ice
                p.SlamRadius = 7f;
                p.SlamWindup = 1f;
                p.SlamDamage = 35f;
                p.SlamPush = 22f;        // everyone near is hurled outward
                p.SlamDodgeHeight = 0.5f;
                p.PounceRange = 15f;
                p.PounceSpeed = 17f;
                p.PounceWindup = 0.55f;
                p.PounceCooldown = 5f;
                p.EnrageBelow = 0.4f;
                p.EnrageTempo = 0.7f;
                p.EnrageSpeed = 1.15f;
                p.WanderRadius = 6f;     // paces the middle of the arena until someone comes up
                p.IsBoss = true;
                p.BossTitle = "The Yeti of the Summit";
                p.BossRewardCoins = 1200;
                p.BossRewardTrophies = 60;
                p.Visual = AssetDatabase.LoadAssetAtPath<GameObject>(CreatureModels.PrefabPath("Yeti"));
                p.VisualScale = 1f;
                p.Noun = "the Yeti";
                p.BloodColor = new Color(0.62f, 0.05f, 0.08f);
                p.GibColor = new Color(0.9f, 0.92f, 0.95f);
                p.GibCount = 18;
                p.StackSize = 1;
                p.Voice = PreyVoice.Roar;
            });
        }

        private static void BuildMountainNpcsAndQuests()
        {
            // Snowshoes (owner, 2026-11-29): bought once, worn for good; no slipping on ice, no gliding down steep snow unless
            // you crouch. Sold at any outfitter (Wren, and the stall at Storm Camp).
            Asset<UpgradeDefinition>("Upgrades/Upgrade_Snowshoes", "upgrade.snowshoes", "Snowshoes",
                "Wide woven frames: you stand firm on ice and steep snow. Crouch to glide when you want to.", u =>
            {
                u.Tool = null;
                u.Effect = UpgradeEffect.Snowshoes;
                u.Value = 0f;
                u.CostCoins = 600;
                u.SortOrder = 200;
                u.Requires = null;
                u.Unlisted = false;
                u.SoldByGunsmith = false;
            });

            // The down jacket (owner, 2026-11-30): without it the Mountains' cold freezes you to death. Any outfitter.
            Asset<UpgradeDefinition>("Upgrades/Upgrade_DownJacket", "upgrade.down_jacket", "Down Jacket",
                "Thick and warm: the mountain's cold can't get to you.", u =>
            {
                u.Tool = null;
                u.Effect = UpgradeEffect.ColdProtection;
                u.Value = 0f;
                u.CostCoins = 450;
                u.SortOrder = 190;
                u.Requires = null;
                u.Unlisted = false;
                u.SoldByGunsmith = false;
            });

            // The climbing rope (owner, 2026-12-01): bought once (it takes no slot), then rope up with a teammate by looking
            // at them and pressing Interact. Crouch to hold a partner who falls; they climb, or you hoist them. Any outfitter.
            Asset<UpgradeDefinition>("Upgrades/Upgrade_ClimbingRope", "upgrade.climbing_rope", "Climbing Rope",
                "Rope up with a teammate (look at them, Interact): crouch to hold them when they fall, hold Interact to hoist them; hanging, push forward to climb.", u =>
            {
                u.Tool = null;
                u.Effect = UpgradeEffect.ClimbingRope;
                u.Value = 0f;
                u.CostCoins = 350;
                u.SortOrder = 195;
                u.Requires = null;
                u.Unlisted = false;
                u.SoldByGunsmith = false;
            });

            NpcDefinition inga = Npc("mountain_trader", "Inga", "Mountain Trader", "Keeps the trading post at Storm Camp, at the foot of the peak. Pays three times the Plains price: almost nobody comes up here.", CampStationKind.Sell,
                "You came down that slide in this weather? Sit, warm up.",
                "Furs sell well up here. Bring white ones.",
                "Stay near the fire when the wind howls. That's the wolves.");
            inga.Idle = "Something big and white lives on the top. The ones it threw off came down faster than they went up.";
            Voice(inga, 1.05f, "[shout] Mountain prices! Three times the Plains!", "Keep your hands warm.", "[think] Storm's getting worse...");
            NpcDefinition pema = NpcAbout("climber", "Pema", "Climber", "Has climbed the peak more times than anyone. Sits by the fire at Storm Camp, mending gloves.", NpcActivity.Whittle,
                "Go up roped to a friend. When one falls, the other crouches and holds.",
                "Hanging? Push on and climb the rope, or let your partner hoist you.",
                "The top is ice, mostly. Find the dark rock if you want to stand still. And watch for the Yeti.");
            pema.Idle = "Stand up while your partner hangs off the rope and you both go down. Crouch!";
            Voice(pema, 0.95f, "[think] Another knot to tie...", "Wind's from the north again.", "[whisper] Something big lives up there.");

            PreyDefinition hare = AssetDatabase.LoadAssetAtPath<PreyDefinition>(ContentDir + "/Prey/Prey_SnowHare.asset");
            PreyDefinition bird = AssetDatabase.LoadAssetAtPath<PreyDefinition>(ContentDir + "/Prey/Prey_Ptarmigan.asset");
            PreyDefinition goat = AssetDatabase.LoadAssetAtPath<PreyDefinition>(ContentDir + "/Prey/Prey_MountainGoat.asset");
            PreyDefinition snowFox = AssetDatabase.LoadAssetAtPath<PreyDefinition>(ContentDir + "/Prey/Prey_SnowFox.asset");
            PreyDefinition wolf = AssetDatabase.LoadAssetAtPath<PreyDefinition>(ContentDir + "/Prey/Prey_GreyWolf.asset");
            QuestDefinition white = Quest("white_on_white", "White on White", 40, inga, null, QuestObjective.Capture, hare, 3, 520,
                "Catch 3 snow hares alive",
                "Snow hares, alive, three of them. You'll see them when they run.",
                "Watch for movement, not colour.",
                "Three! Good eyes in this storm.");
            QuestDefinition grouse = Quest("snow_grouse", "Snow Grouse", 41, inga, white, QuestObjective.Capture, bird, 4, 480,
                "Catch 4 ptarmigans alive",
                "Ptarmigans sit tight in the drifts. Four alive for my aviary.",
                "Step slowly, they burst out at the last moment.",
                "Four fat birds. They'll love the aviary.");
            Quest("pack_hunters", "Pack Hunters", 42, inga, white, QuestObjective.Kill, wolf, 3, 900,
                "Kill 3 grey wolves",
                "The wolves took two of my sled dogs. Three of them, dead. They come in packs: don't go alone.",
                "Back to a rock, and keep shooting.",
                "The howling's stopped. Thank you.");
            Quest("high_ground", "High Ground", 43, pema, null, QuestObjective.TakeDown, goat, 2, 1000,
                "Take down 2 mountain goats",
                "Goats live where the summit course starts. Two of them, and you'll know you can climb.",
                "They see far. Use the slope to hide.",
                "Two goats! Now try the ledges up the face.");
            Quest("silver_coat", "Silver Coat", 44, pema, null, QuestObjective.TakeDown, snowFox, 2, 760,
                "Take down 2 snow foxes",
                "Two snow foxes. Their coats make the best mittens.",
                "Crouch and come at them out of the wind.",
                "Warm hands at last.");

            // The way in (owner, 2026-11-29: "a desert quest"): Dusty, after the coyotes, sends you south to the peak.
            NpcDefinition dusty = AssetDatabase.LoadAssetAtPath<NpcDefinition>(ContentDir + "/Npcs/Npc_prospector.asset");
            QuestDefinition coyotes = AssetDatabase.LoadAssetAtPath<QuestDefinition>(ContentDir + "/Quests/Quest_coyote_trouble.asset");
            QuestDefinition peak = Quest("the_frozen_peak", "The Frozen Peak", 25, dusty, coyotes, QuestObjective.EarnCoins, null, 2000, 600,
                "Earn 2,000 coins selling your catch",
                "Past the south rocks there's a slide down to the mountain. Earn 2,000 coins first: you'll need a down jacket up there, or the cold kills you.",
                "Keep selling. Rosa pays double. And mind: no jacket, no mountain.",
                "Good. Buy a down jacket before you go, at any outfitter. The slide is hard: there are flags on the way down.");
            peak.Unlocks = MountainRouteFlag; // nothing is locked by it any more (2026-11-30: the trail is always open)
            EditorUtility.SetDirty(peak);
        }
    }
}
