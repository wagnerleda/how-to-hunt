# Plan (owner feedback after M3, updated 2026-11-16)

Each phase ends with a playable build and a short checkpoint; the owner plays it before the next phase starts.
Phases can be reordered as the game grows. Done: Phase 1 (feel pass) and Phase 2 (inventory, carcasses to fetch,
hold/throw/drop, droppable tools, shape-fitted hitboxes) and Phase 3 (physical hunting, below).

## Phase 3: physical hunting (done 2026-11-16, awaiting the owner's play test)
The hunt itself gets more physical and the prey smarter. Grind goes up.

| # | Change | Owner rule |
|---|---|---|
| 1 | Knife swish quieter | |
| 2 | Short take-down messages (one compact line) | current ones take too much screen |
| 3 | Hit sounds differ per prey (squeak for a rabbit, papery flutter for a butterfly...) | |
| 4 | **Sprint** (Shift): a modest ground-speed boost for players who can't bunny hop; bhop stays far faster | |
| 5 | **Water**: the river sits in its bed (no longer raised), slows you down while wading, and splashes instead of footsteps | |
| 6 | **Prey senses**: each prey has a sight distance (with line of sight) and flees from as far as it can see you; rare prey are warier (see further, startle sooner); harmless prey hear gunshots and flee | |
| 7 | **Net sweep catches several**: everything the hoop passes through is scooped (net strength still applies to each) | approved |
| 8 | **Economy rebalance**: less coin per prey, pricier upgrades, a slight grind; the pacing test is retuned (first upgrade ~4-6 min, all Plains upgrades ~20-30 min) | "easy to get the revolver and backpack too fast" |
| 9 | **Hits move things**: shots and swings push prey (knockback) and world items (carcasses, dropped tools) | |
| 10 | **Severe gun recoil**: firing kicks your aim up and sideways; you pull it back down (attachments will reduce it, Phase 4) | |
| 11 | **Throw impacts slow, never stun**: a thrown item that hits a prey or a player slows it by 10 % for 0.75 s, no more. A stunned/slowed prey still needs a strong enough net | |
| 12 | **One throw key**: hold to charge (capped), release to throw; tap to drop. Works for prey and items; replaces "Fire throws" | |
| 13 | **Throw prey at the trader to sell it** (prey only; tools and guns bounce off, so a bad throw can't sell your gun) | |
| 14 | **Cash burst on sales**: bills fly out of the trader, scaled to the area's expected sale (a big Plains sale is a shower; the same amount in a late area does nothing) | |

## Phase 3.5: feedback on Phase 3 (done 2026-11-16, awaiting the owner's play test)
| # | Change | Owner rule |
|---|---|---|
| 1 | **Items rest in their real pose**: lying items keep the orientation their hitbox physics gives them (a net tips over onto its hoop, a revolver lies flat); no snapping back to a straight model pose, nothing levitates | net and revolver float in the screenshot |
| 2 | **Hitbox-driven rolling**: thrown items tumble and roll on their shape-fitted hitbox, a little but not much (friction tuned per shape) | |
| 3 | **Stronger throws**: raise the maximum throw power | |
| 4 | **Throw gauge at the centre**: a circle around the screen centre fills while charging; no crosshair (see Phase 4, physical aim) | |
| 5 | **Player stamina bar**: sprint drains it and it refills when you stop sprinting, so a sprinter can no longer run down a rabbit easily; rabbits keep their stamina; bhop stays the skilled way | rabbits too easy since sprint |
| 6 | **Economy pace ~15 min** for all Plains upgrades (first upgrade still a few minutes); pacing test retuned | 27 min is too much |
| 7 | **3 inventory slots to start**; slot upgrades leave the Plains shop and unlock later in the game (later areas, quests) | too many slots early |

## Phase 4: gun overhaul (done 2026-11-16 except real weapon models; awaiting the owner's play test)
- **Physical recoil** (replaces the instant camera kick): each shot kicks the gun in the hand first; the camera follows loosely with spring lag, so a fast-firing SMG climbs on screen and the view trails it.
- **Physical aim, like How to Fish**: bullets leave along the barrel, not the crosshair; no crosshair (the weapon itself aims). Hit registration and lag compensation use the barrel ray the client sends.
- **Inspect key** (F by default, rebindable): the hands bring the held weapon or tool up and turn it to show it off, like a CS-style inspect. Any action (fire, switch, throw) cancels it.
- Visible bullets: fast tracer rounds that fly (no laser lines); hits checked along the bullet's path with lag compensation.
- Every gun has a magazine and reloads (ammo is infinite).
- Damage falls off with range.
- Accuracy drops with speed (the faster you move, the less accurate), except a scout-style sniper that stays accurate.
- Aim down sights.
- Bullet impacts on the environment (dust, chips, decals by surface).
- Heavy weapons slow you down while held. Light prey, the knife, nets, traps and tools never slow you.
- Better weapon models: the owner provides them, or we fetch CC0 models from a repository after the owner approves the source. **Open**: the scout rifle is a stand-in built from boxes and cylinders.

## Phase 5: gun workshop and attachments (done 2026-11-17 with stand-in models; awaiting the owner's gun assets and play test)
- Workshop screen modelled on Battlefield 6's weapon customization (owner reference screenshot): the gun in the middle, slots around it joined by leader lines (muzzle, barrel, underbarrel, magazine, ammo, optic, top, stock), locked slots shown, stat bars (hip fire, precision, control, mobility) plus damage, fire rate and magazine size. Redone in our low-poly look.
- A gun workshop (unlocked later in the game) sells expensive attachments: muzzle brakes, suppressors, stocks, grips, lasers, sights and scopes, magazine sizes, ammo types. Each changes weapon stats (recoil, spread, range, damage falloff, noise, reload, magazine).
- Customization screen per weapon; each gun can become a killing machine of its own. Default recoil is high, which is what makes attachments worth it.

## Phase 6: camp life, quests, second map (done 2026-11-17, awaiting the owner's play test)
- NPCs at the stalls (trader, outfitter, gun workshop) with dialogue boxes, instead of empty counters.
- NPCs guide through quests; the first quest chain ends by opening the east clearing to the next zone.
- Done with it: player health, downed and revive, PvP (host toggle), the Pine Forest reached by a surf route, the Pine Deer, Ash's trading post with forest prices, a pad back to the Plains camp.

## Phase 6.1: fixes after the Phase 6 play test (done 2026-11-23, awaiting the owner's play test)
| # | Change | Owner report |
|---|---|---|
| 1 | **First quest reachable**: a camp character now finds their stall whenever asked, not only when enabled; Tomas (first quest) and Gus were left without a stall when the scene enabled them before it, so Interact sold directly and never opened the dialogue | "couldn't talk to the NPC to unlock the rest of the game" |
| 2 | **No more freezes at the surf ledge and ravine; fewer frame drops**: SSAO without a second geometry pass, no unused screen copies, bigger scatter chunks, grass and flowers thinning with distance, nothing drawn past `r_drawdistance`, closed menus no longer allocate every frame (ADR 0013) | "freezes and fps drops" |
| 3 | `fps_max` works again in a party (Fish-Net reset the frame cap) | |
| 4 | New settings: `r_ssao` (ambient occlusion), `r_scatter_fade` (where grass starts thinning) | |
| 6 | **Purchase quests count gear you already own**: "Kitted Out" (buy an upgrade from Wren) could never finish for a hunter who had bought everything before accepting it, which blocked the chain to the east clearing; owned upgrades (and attachments) now count on accept and when you join, so a stuck quest is ready to hand in | "can't do the quests, I already unlocked the purchases" |
| 7 | Cheat `quest_complete` (host, `sv_cheats 1`): fills the objectives of every hunter's quests in progress; hand them in to their giver as usual (reward, next quest, the way east) | "how can I get through the quests faster" |
| 5 | Build tools: installer toolchain installed (Inno Setup, IL2CPP), build scripts work from a folder with spaces in its path | "an .exe to install and test the game" |

## Phase 6.2: owner requests after the 6.1 play test (done 2026-11-24, awaiting the owner's play test)
| # | Change | Owner report |
|---|---|---|
| 1 | **fps_max works**: with vertical sync on (the default) Unity ignored the limit; a set limit now replaces vsync. Frame rate limit buttons in Settings (none, 30, 60, 120, 144, 165, 240) | "can't change the frame rate, even with the command" |
| 2 | **No invisible walls between the worlds**: the boundary rings are cut exactly at the trail and at the forest landing (pieces used to stick into both, one in the air where surfers arrive); rocks show where the trail narrows to the ledge | "watch out for the invisible wall between worlds" |
| 3 | **Surf ramps visible**: orange with cream bands and a dark ridge line, no longer the water's blue | "the ramps are all blue, hard to see" |
| 4 | **Downed body on the ground**, not in it: lifted by its thickness and tilted to follow the slope behind | "the body sinks into the ground while waiting to be revived" |
| 5 | **Forest animals and quests**: red squirrel, red fox, wild boar (charges when hurt); four new Ash quests | "more missions with other animals in the second biome" |
| 6 | **Boss system** (ADR 0014) and the forest boss, the Old Bear of the Pines: den, boss bar, telegraphed strikes, shared reward, Ash's last quest | "a boss for each biome from the forest on" |

### Phase 6.2b: the bear comes for its bait (done 2026-11-24, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | The Old Bear only comes out when someone buys a Honeycomb Bait (150 coins) at the new Bait Stall in Ash's camp; no more timed respawn | "the final boss must appear when you buy a bait" |
| 2 | Stronger: 3,000 health, harder swipes, quicker roar, wider aggro and leash; reward 650 coins and 35 trophies | "stronger" |
| 3 | Better attacks: a ground slam every third strike (jump or get out), a pounce at hunters kiting it, enraged below 40 % (red bar) | "attacks better" |

## Phase 6.3: juicier menus, speech bubbles, gamepad (done 2026-11-24, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | Speech bubbles over the speaker (five styles, always on screen, pop-in), typed with voices and inline effects, paged lines | "replace the basic dialogue box with speech bubbles" |
| 2 | Reply pills (keyboard, mouse, gamepad), approach markers, characters turn to you, barks | "choices as bubbles or styled buttons", "approach indicator", "barks" |
| 3 | Menus in uGUI: cascade, transitions, focus/hover/press, selector, animated title, living background, sounds, "Reduce animations" | "a menu that feels polished and responsive" |
| 4 | Gamepad for the whole game (move, look, every action, hotbar, shop, workshop, menus) | "whole game" (owner's choice) |

## Phase 6.4: gunsmith, inventory and comfort (done 2026-11-24, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | Settings > Progress > Reset progress (main menu, asked twice) | "an option to reset progress" |
| 2 | The gunsmith counter in 3D: the camera glides onto the counter, the gun lies on a felt mat with its attachments, glass panels around it (same slots, bars and buying) | "see the gun on the counter in 3D rather than on a black background" |
| 3 | The Plains gunsmith sells only the Old Revolver (moved from the Outfitter); the full Armory (every gun) is in the movement lab | "a gunsmith in the Plains camp with only the old revolver; the full one in the test zone" |
| 4 | No invisible walls: rocky ridges you can see all round both maps, along the lab corridor, the trail and the forest landing; the ledge is open | "remove the invisible walls, especially at the junctions" |
| 5 | Talking settles the quest in one short line; replies are only the stall and goodbye | "shorter NPC interactions, no scrolling or choices for a set quest" |
| 6 | Alone (nobody standing to revive you): back at camp 3 s after going down | "no 30 s wait when alone" |
| 7 | Main menu: the Plains at sunset behind a hunter sitting on a rock with a rifle, slowly animated | "the Plains at sunset, the character on a rock with a rifle" |

## Phase 6.5: clearer shop, characters about camp, the desert begins, the display font (done 2026-11-24, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | The Outfitter remade: a column per item (net, knife, bag), the item and its numbers on top, upgrades in order with one clear state each; slots are bought there (Satchel, Backpack); a new Ironwood Net | "redo where you buy slots, improve the net, much clearer and nicer" |
| 2 | Characters about camp: Hank at the Plains fire (and his quest), Mae chopping wood, Fern whittling in the forest, Dusty at the desert fire | "NPCs not only at stalls" |
| 3 | The Red Desert, first version: map, Dry Creek camp (Rosa x2 prices, Dusty), jackrabbit, lizard, scorpion, rattlesnake, coyote, four quests; opened by the Old Bear (lab test pad) | "start the third biome, the desert, with scorpions and snakes" |
| 4 | The Wildeast across the game where it stays readable (titles, buttons, names, signs), punctuation drawn from its own strokes; license to buy before release | "integrate the font everywhere, readability first" |

## Phase 6.6: the font everywhere, the hard way down to the desert (done 2026-11-24, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | The Wildeast is the default font of every text (TMP Settings, IMGUI console and mask editor); HUD text a little larger | "replace every text in the game with the font" |
| 2 | The desert moved under the forest; a hard surf route (five narrow zigzag ramps, 128 m down) from the forest's south rim replaces the pad; a pilot demo proves it can be done | "a much harder surf course to reach the desert" |

## Phase 6.7: fixes after the 6.6 build, venom, handover (done 2026-11-24, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | The desert's far mesas no longer stand across the surf route (they did, north of the desert) and stand on a far plain instead of hanging over the void | "big rocks in the middle of the surf ramp", "flying objects in the desert" |
| 2 | Fall zones under the hard route split per ramp and per gap (the gap's under the next ramp's base): no more checkpoint while you can still land; checked against the pilot run (never closer than 8.9 m) | "sent back to the checkpoint while not really fallen" |
| 3 | Ledges before the surf ramps lifted 5 cm off the trail (they were level with the terrain and flickered) | "graphics bugs on the platforms before the ramps" |
| 4 | Poison on health; the rattlesnake and the scorpion are venomous; a new venomous coral snake and its quest | "poisonous snakes, a poison system, poisonous scorpions" |
| 5 | Gunsmith counter: guns slide off and on the felt, the camera glides to the new framing | "smoother transition between guns" |
| 6 | Guns in hand no longer receive shadows (shadow acne made shimmering diagonal stripes) | "a noise effect on the guns" |
| 7 | Plains freezes: measured in a development build (ADR 0013 follow-up): smooth while standing (4.4 ms worst), 30-40 ms stalls on camera moves, the render thread waiting on the main thread for a cause the new hitch probe in `perf_bench` doesn't see yet. **Not fixed**: next step is a Profiler capture (ADR 0013) | "still freezes in the Plains" |
| 8 | docs/HANDOVER.md, README, ARCHITECTURE brought up to date for a new developer | "update the docs so someone can take over" |

## Phase 6.8: fixes, hurt feedback, audio, masks (done 2026-11-25, installer 0.1.0.102, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | Desert props on the ground, cacti prick and knock you back, venom cue stronger, held guns drawn after AO (no grain) | "floating models", "stingy cactuses", "verify venom", "TV snow on held models" |
| 2 | Checkpoint respawns land on the ground (two surf checkpoints started the hull inside the terrain) | "stuck after failing a surf course until I crouch" |
| 3 | Hurt tilt and cry, a rare cry 1 in 10,000 | "screen tilt and a sound when damaged, like Minecraft" |
| 4 | Every sound in `Assets/Audio` (Music, SFX by kind) through a generated sound library | "tidy all the sounds in one place" |
| 5 | Masks at 48 x 56 with a colour cube, image import, a shell over the face with a strap, NPC trade emblems without eyes | "bigger resolution, patterns on the 3D model, a strap, NPC designs, import an image" |
| 6 | Gun sway while aiming | "the gun stays static when aiming" |

## Phase 6.9: totems, fog, whole zones, the bear's bait, boars (done 2026-11-25, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | A sacred totem by every camp (lab, Plains, Pine Forest, Red Desert) replaces the camp pads: consult it for a menu of the regions you have discovered and travel there with a transition (golden glow, stretch and lean, white, arrival). Regions are content; discovery is saved with your profile | "a sacred totem near the camps... a menu of the sections you have discovered... teleport with a cool transition" |
| 2 | Fog: fully thick at `r_fog_distance` 350 m, starting at a third of it; nothing is drawn past it (replaces `r_drawdistance`). Maps can bring it closer (`StreamedArea` fog limit) and gameplay too (`RenderDistance.CaseFog`) | "fog about 350 m away, adjustable per level" |
| 3 | On a surf route you are in that route: the whole course and both maps it joins are drawn (the pit's trees appeared only halfway down) | "when you're in the zone you see everything in it" |
| 4 | The Old Bear goes back to sleep when nobody is within 90 m for 45 s, so its bait can be bought again (a bear woken and left stayed "Awake" for good) | "I couldn't buy baits for the bear" |
| 5 | Boars wind up in 0.35 s (was 0.45) and strike every 0.8 s (was 1.6) | "boars take too much time to load their attack" |

## Phase 6.10: food, cooking, the Mountains (done 2026-11-29, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | Eat a carcass: hold Fire with it in hand (1.2 s) for health (food value per animal; ruined carcasses half; not a live catch, not at full health) | "eat some prey to gain a bit of health back" |
| 2 | Cook at any camp fire (Interact with a raw carcass in hand): the stack heals 2.5x and sells 1.4x | "cook their catch: higher HP gain and a better sale price" (owner's choice: camp fires) |
| 3 | The Mountains: a ~920 m square map, one peak in the middle (300 m round at its foot, 380 m high, walkable at the foot, too steep above), wide snowy foothills, Storm Camp (Inga x3, Pema, a totem, a cooking fire), rock ridges all round | "a single, really wide and high mountain in the centre, a big area around it" |
| 4 | Ropes up the north face, ledge to ledge, to the top: climb by looking up the rope and pushing forward, crouch slides down, jump lets go (new `Climb` volumes in the movement sim) | "ropes running along the mountain to climb it" |
| 5 | The summit is a flat round arena of ice (you slide: new `Ice` surface) with a few scarce dark rock patches where you stand still, open all round (6.11); the boss comes later | "the top flattened, iced, slippery, scarce stable parts" |
| 6 | A snowstorm over the whole level: 150 m fog, grey storm sky, blowing snow, wind | "submerged by a snowstorm that affects the view distance" |
| 7 | Mountain animals: snow hare, ptarmigan, snow fox, mountain goat (lower slopes), grey wolf packs (attack on sight); five quests | "all the necessary mobs except the boss" |
| 8 | The way in: a surf route of four ramps down from the desert's south rim, opened by Dusty's "The Frozen Peak" (earn 2,000 coins); `scripted_mountain_surf` proves it | owner's choices: surf route, a desert quest |
| 9 | Movement unsticks a hull found inside geometry (Source's CheckStuck) | found while testing the ropes |

## Phase 6.11: gliding, snowshoes, swapping (done 2026-11-29, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | A full bag no longer refuses a pick-up: the item on the ground swaps with the one in the selected slot (the prompt says "Swap your X for the Y") | "exchange the item on the ground with the one selected" |
| 2 | The storm's wind is quieter (`cl_storm_wind`, 0.18) | "lower the sound of the wind" |
| 3 | Crouch on the mountain's snow (or ice) and you glide down the slope with almost no friction; crouching lets go of ropes, so you glide past them | "glide down the mountain when they crouch; it catches on the rope" |
| 4 | Snow steeper than ~35 degrees glides you down by itself (`sv_glide_steep`) | "when the slope is really harsh, glide down automatically" |
| 5 | Snowshoes (600 coins, any outfitter; a new outfitter stall at Storm Camp): no slipping on ice, no gliding down steep snow; crouching still glides | "rackets that negate gliding on ice and the mountain slope" |
| 6 | Carcasses (and anything dropped) slide down snowy slopes until the ground flattens: a goat killed high up ends at the foot | "killed mountain goats must glide down too" |
| 7 | No rock ring round the summit arena: glide off it from anywhere | "no walls on the top arena" |

## Phase 6.12: the Storm route, the summit course, the cold (done 2026-11-30, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | The surf route from the desert to the Mountains is rebuilt after a segment of surf_boreas: eleven ramps, a start offset, three joined bends, CP 1, a transfer, The Drop (30 m), CP 2, a tight bend and the Finish; every ramp and gap has its fall zone (back to the last checkpoint); about 25 s at up to 36 m/s; `scripted_mountain_surf` proves it | "totally improve the surf between the desert and the mountain, inspired by surf_boreas: take a segment, add difficulty" |
| 2 | The ropes are gone: a jump course spirals up the peak instead (182 steps in 32 stages: a walk-up slab, a landing, then gaps, pillars, crouch-jumps, an ice run, a beam or a hop chain in turn, a rest ledge; a checkpoint every third stage); `scripted_summit_course` climbs it in about 4 minutes | "a complicated course with technical jumps to reach the summit, rather than simple ropes" |
| 3 | The peak is 260 m high (was 380) and the whole map sits lower (floor y ~-401) | "make the mountain a little less high" |
| 4 | The Mountains are always open (no more gate or "The Frozen Peak" lock) but cold: without the Down Jacket (450 c, any outfitter) the chill rises for 25 s, then 8 health a second until you are down; a cooking fire warms you; frost on the screen and a countdown | "always reachable, but without a down jacket you freeze and die" |
| 5 | Fixed: long, low, rotated mesh brushes (the course's slabs) were exported as solid blocks (`Brush.FromConvexMesh` oriented faces by the bounds' centre) | found while testing the course |

## Phase 6.13: the long route, a harder summit, avalanches (done 2026-12-01, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | The surf route to the Mountains is twice as long, 23 ramps down a snowy ravine (surf_boreas's look: glass ramps, long falls): two ravine ramps, four joined glass bends, a switchback, a narrow ramp, The Long Fall (36 m), thin ice and an icicle bend, a side switch, a gap, three glass sweeps, The Last Drop, a 7 m needle and the finish; about 55 s | "take a very long segment, half of Boreas" |
| 2 | No checkpoints any more: a fall on the route starts you again at the desert rim; on the summit course you slide back down to the foot | "remove the checkpoint system" |
| 3 | The mountain is smaller: 210 m round at its foot (was 300), 170 m high (was 260), the map 720 m square (was 920) | "reduce the size of the mountain" |
| 4 | The summit course is harder: smaller ledges and longer gaps (near a running jump's reach), five 1 m pillars to hop, crouch-jumps up 1.75 m, a narrower ice run, a half-metre beam, six-pad hop chains | "increase the difficulty of the course" |
| 5 | Snowballs come down the peak at every hunter on it (one every ~6 s, lobbed from ~24 m up your fall line onto where you stand, then rolling and growing; keep moving and it misses; a hit throws you downhill and hurts), and an avalanche (a row of big blocks) every ~50 s above the highest climber | "an avalanche or falling snowballs to make it harder" |
| 6 | Any explosion on the peak's snow (grenade launcher, cluster, plasma) sets off an avalanche there | "trigger avalanches with the grenade launcher, or explosive things" |
| 7 | Fixed: a bend's join was measured on one side only (now numerically, both faces), and the pitched ramps sat ~2 m further down the course than described | found by the route pilot |

## Phase 6.14: the Yeti, climbing ropes, warned avalanches (done 2026-12-01, awaiting the owner's play test)
| # | Change | Owner request |
|---|---|---|
| 1 | The storm's wind is quieter again (its level x0.4; cl_storm_wind keeps its value: config.cfg already held it) | "lower the wind in the mountain biome" |
| 2 | An avalanche rumbles from where it lets go (heard far down the mountain) and shakes the view a little (the closer, the more; cl_shake), 1.5 s before the snow lets go | "a little shake and a little sound from the mountain to warn the player" |
| 3 | Shooting a snowball or an avalanche block bursts it (one bullet; a blast bursts all it reaches): it does no harm | "shoot a snowball and it bursts and can't hurt us" (owner's choice: one bullet for the blocks too) |
| 4 | Climbing ropes: bought once at an outfitter (no slot), Interact on a teammate to rope up; the one above holds a fall only crouched (standing, they are dragged); hanging, push forward to climb; crouched, hold Interact to hoist; lifted over the edge at the end | "hang on to another player so as not to fall, or to climb back up" (owner's choices: bought, no slot, Interact; mix of holding and bracing) |
| 5 | The Yeti, the Mountains' boss: always on the summit (back 5 min after it falls), charges whoever climbs up, swipes and slams that throw hunters off the top, a leap, snowballs at the ones further off | "the big boss at the end, a Yeti: it hurts and it can push us into the void" (owner's choice: always on the summit) |

## Phase 6.15: the Yeti's rite (done 2026-12-01, awaiting the owner's play test)
"Make the Yeti's fight like the Keeper boss of Black Ops 3's Der Eisendrache, adapted to our game, without the
anti-gravity traps and what is BO3's own; ask me lots of questions." The owner's 16 answers (all but two the proposed
default) are in the table.

| # | Change | Owner's answer |
|---|---|---|
| 1 | The arena: the open summit, a stepped stone pyramid in the middle (runes), six rune pillars, four braziers | summit + pillars + an altar |
| 2 | The fight starts when a hunter wakes the Yeti at the pyramid (shooting it wakes it too) | activate the monolith |
| 3 | Its hide turns most of a bullet (x0.2); its bared heart takes x4 | resistant, x4 when exposed |
| 4 | Two phase gates (2/3, 1/3): a 5-8 minute fight | 5 to 8 minutes |
| 5 | Ice rain (shootable), frost wolves, frost zones, the blizzard roar | all four attacks |
| 6 | The roar, not behind a pillar: frozen 3 s and 60 damage | frozen + heavy damage |
| 7 | Melee only: swipes, slam, leap; no more snowball throws | melee only |
| 8 | A block of ice: slowed and frosted view (5 damage) | slowed + blurred view |
| 9 | Jaw traps set on the ice; the Yeti held 8 s, heart bared | a trap set on the ground |
| 10 | Taken free at the pyramid, recharged by kills (wolf 1, guardian 2; 3 needed) | at the monolith, kills recharge |
| 11 | Ice guardians rise between phases (slow, armoured, shards of ice) | ice guardians |
| 12 | Their fall lights the sacred fire: full heal and warmth | heal + warmth |
| 13 | Health and adds scale with the hunters who woke it | scales with the group |
| 14 | Nobody standing up there: it heals and waits again | everything starts over |
| 15 | The storm rises, runes glow, war drums and horns, phase announcements | all four |
| 16 | The Yeti Fur: won the first time, a visible white cape, warm | visible + warm |
| 17 | Pillars stay; one trap per hunter; it perches on the pyramid during the guardians | solid; one each; on the monolith |

## Phase 7: traps and bigger prey
- Traps: place them to hold difficult prey for an easier kill or catch.
- Strong prey (wolves, bears...) can break out of traps.
- New prey per zone, including rare prey (wary, valuable).

## Still planned for M4 (from the original brief)
- ~~A second map~~: done in Phase 6 (the Pine Forest).
Player health, downed/revive, PvP damage, menus moved to uGUI, ambience sounds, death drop of unsold catch.
