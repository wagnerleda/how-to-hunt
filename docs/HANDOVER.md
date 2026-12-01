# Handover: picking up How to Hunt

Written 2026-11-24 so a new developer (or a new AI session) can take over. Read this first, then `CLAUDE.md`
(conventions and commands, kept current), `ARCHITECTURE.md` (assemblies, tick path, budgets), `docs/DESIGN.md` (what
the game is, every number) and `docs/PLAN.md` (what was asked, phase by phase). Decisions with their reasons are in
`docs/adr`. The owner writes in French; code, commits and docs are in English.

## The game in one paragraph
A co-op (1-8 players, Steam P2P) first-person hunting game with Source-style movement (bunny hop, surf). You catch
prey alive with a net or kill it with a knife or guns, carry it (limited slots), sell it at camp, buy upgrades, guns and
attachments, do quests for camp characters, and reach new biomes through movement courses. Three maps so far: the
**Plains** (start, camp, lab gate), the **Pine Forest** (reached by surfing three ramps; the Old Bear boss) and the
**Red Desert** (reached by a much harder five-ramp surf route once the bear has fallen; snakes and scorpions with venom)
and the **Mountains** (always open: a long 23-ramp surf route without checkpoints from the desert's south rim; the cold
kills without a down jacket; a hard jump course spirals to the summit while snowballs and avalanches roll down; the Yeti
waits on the top by its pyramid, and its fight is a rite in phases; two hunters can rope up).
The **movement lab** next to the Plains is the test zone (courses, the full Armory, test pads to every map). A sacred **totem** by every camp takes players to any region they have discovered.

## Where things are
| What | Where |
|---|---|
| Project | Unity 6000.6.9f1, URP, `Assets/HowToHunt` |
| The one scene | `Assets/HowToHunt/Scenes/Graybox.unity`, **generated**: never edit it by hand |
| Scene generation | `Code/Editor/GrayboxSceneBuilder*.cs` (one partial per map: `.cs` lab, `.Plains`, `.Forest`, `.Desert`, `.DesertRoute`, `.Mountains`, `.MountainRoute`, `.SummitCourse`, `.Menu`) |
| Content (prey, tools, upgrades, attachments, NPCs, quests) | ScriptableObjects in `Resources/Content`, **generated** by `Code/Editor/GeneratedContent*.cs` (`.cs`, `.Forest`, `.Desert`, `.Quests`) |
| Procedural models | `Code/Editor/CreatureModels.cs` (animals, cacti), `AvatarBuilder.cs` (the stick figure), `GeneratedAssets.cs` (prefabs, materials, font) |
| Runtime code | `Code/Foundation`, `Sim` (no UnityEngine: console, ids, movement, collision, prey brains, economy math), `Core`, `Net`, `Platform`, `Features/*` (Player, Hunting, Economy, Npcs, Avatar, Bosses), `UI`, `DevTools` |
| Tests | `Assets/HowToHunt/Tests/EditMode` (+ `Tests/Data/Demos` movement demos, `Tests/Data/Worlds/Graybox.brushes` exported collision) |
| Tools | `tools/` (builds, installer, network tests, `fonts/complete_wildeast.py`) |

## Daily loop
1. Open the editor: `unity open "$PWD"`, wait with `unity status --until-ready --project-path "$PWD"`.
2. Change code, then `unity recompile --project-path "$PWD" --format json` (errors as JSON).
3. Changed content or a map? Run `HowToHunt.Editor.GrayboxSceneBuilder.Build()` (menu: How to Hunt > Rebuild Graybox
   Scene). It rebuilds generated assets, content and the scene, and exports the collision for the tests. Takes ~2 min.
   Afterwards revert the noise it leaves in unrelated files (`git checkout -- Assets/HowToHunt/Art/Models/Butterfly/Butterfly.controller Assets/HowToHunt/Prefabs/Ambient/Butterfly.prefab Assets/HowToHunt/Settings/PP_SunnyDiorama.asset`
   and palette materials whose only change is `_Color`).
4. Changed movement, ramps or brushes? `HowToHunt.Editor.MovementLabTools.GenerateScriptedDemos()`; the replay tests
   compare every demo's end state.
5. Tests: `unity command test run --mode editor --filter HowToHunt --filter-type Assembly --project-path "$PWD" --caller plugin --skill unity-cli` (112+ tests, all must pass).
6. Play: Play mode runs offline (Steam off in the editor); Play solo or `host local` in the console (`` ` `` or F1).
   Leave Play mode when done. Editor play writes `profiles/<id>-editor.json` and the shared `config.cfg` in
   `%USERPROFILE%\AppData\LocalLow\How to Hunt\How to Hunt`: restore any archived cvar you changed.
7. Build: `tools/build-windows.ps1` (dev, Mono) or `tools/build-installer.ps1` (release IL2CPP + Inno Setup installer,
   smoke-tested). Never `-TestInstall` while the owner has the game installed.
8. Commit small, on the work branch, then fast-forward `dev`. Never push.

Running C# in the editor: `unity command script eval --project-path "$PWD" --file Temp/x.cs` (the file holds a method
body that returns a string). That is how most verification here is done (teleport with `setpos`, frame a camera,
`unity command capture game_view --output-path x.png`, read state).

## Systems, and where to start reading
- **Movement** (`Sim/Movement/PlayerMove.cs`): Source-like, 64 Hz, deterministic, predicted by the owner and replayed
  by the host (ADR 0001/0004/0007). Surf = brushes flagged `SurfaceFlags.Surf`. Tests replay recorded demos.
- **Collision** (`Sim/Collision`): convex brushes (`SimBrush` boxes and convex meshes) plus terrain heightfields
  (`SimTerrain`). Only `SimBrush` collides; renderers are decoration. Boundaries are visible rock ridges
  (`RockWall`), never invisible walls (owner rule).
- **Zones** (`Core/World/Zone.cs`): axis-aligned triggers: Teleport, Checkpoint, Hazard (back to the last checkpoint).
- **Area streaming** (`Core/World/StreamedArea.cs`, owner's rule 2026-11-25): the world is a chain, `Movement Lab`,
  Plains, Surf Route East, Pine Forest, Surf Route South (hard), Red Desert (`GrayboxSceneBuilder.Chain`; the lab's loose
  pieces are gathered under a `Movement Lab` root). The map nearest the camera is drawn in full, the previous and next
  maps show only their bare terrain (plus the lab's floor and walls), the surf routes between the current map and those
  two are drawn in full, everything else is not drawn. Visual only (`forceRenderingOff`, scatter `Hidden`, lights):
  collision, prey and zones stay for players elsewhere. `r_area_streaming 0` draws everything. New maps or routes: add
  them to `Chain` in order. Standing inside a surf route's bounds makes the route the current zone: the route and both
  maps it joins are drawn in full (2026-11-25).
- **Fog and draw distance** (`Core/World/RenderDistance.cs`): fog fully thick at `r_fog_distance` (350 m), starting at
  `r_fog_start` of it; the camera's far plane sits just past it, so nothing past the fog is drawn. A map can bring it
  closer (`StreamedArea` `_fogDistance`, via `Configure(..., fogDistance)` in `StreamAreas`) and gameplay too
  (`RenderDistance.CaseFog`); the nearest wins and changes glide. `r_drawdistance` is gone.
- **Totem travel** (`Features/Travel`, 2026-11-25): `RegionDefinition` content (`Core/World`, `GeneratedContent.Regions`),
  a `Totem` per region (`GrayboxSceneBuilder.Totems.cs`: model, arrival point, discovery area = its map's bounds).
  Discovery is host-side (`TravelNet.HostTick` -> `EconomyNet.HostDiscover`) and saved in `EconomyProfile.Discovered`.
  Consulting: `EconomyHud` totem hooks -> `TotemMenu` -> `TravelTransition` (asks the host once the screen is white) ->
  host checks and calls `PlayerMotor.ServerTravel` (sets the checkpoint too). `totem_discover_all` (cheat) for tests.
- **Bosses go back to sleep** (`PreyWorld.HostSleepIfAlone`): no hunter on their feet within `sv_boss_sleep_range` for
  `sv_boss_sleep_after` and a woken boss returns to its den (no reward), so its bait can be bought again.
- **Statics and Play mode**: Play mode starts without a domain reload, so static timers carry over between sessions;
  reset them in a `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` (see `StreamedArea.ResetStatics`).
- **Food and cooking** (2026-11-29): `PreyDefinition.FoodHealth` (table in `GeneratedContent.Food.cs`), the cooked bit on
  `ItemStack` (`Cooked`, `AsCooked`), `EconomyNet.Eat` / `Cook` (host), hold-to-eat in `InventoryBar.UpdateEating`, the
  cook prompt in `EconomyHud` (before talking to whoever sits at the fire), `CookingFire` on every `Campfire`.
- **Ice and ropes** (`Sim/Movement/PlayerMove.cs`): `SurfaceFlags.Ice` brushes cut ground friction and grip
  (`sv_ice_friction`, `sv_ice_accelerate`); `SurfaceFlags.Climb` volumes are non-solid like water (`InVolume`) and
  `RopeMove` takes over inside one (not while crouched): movement along the view laid onto the rock face under you, jump lets
  go (`MoveState.RopeCooldown`). `Unstick` nudges a hull found inside geometry to the nearest free spot each tick.
  Gliding: on `SurfaceFlags.Snow` (the mountain terrain, `SimTerrain.Surface`) or Ice ground, crouching or a slope
  steeper than `sv_glide_steep` (unless `MoveButtons.Snowshoes`) cuts friction and adds gravity along the slope.
  Snowshoes: an `UpgradeEffect.Snowshoes` upgrade; `PlayerInputSampler.Snowshoes` sets the button, the host checks
  `PlayerMotor.HostOwnsSnowshoes`. Items slide on snowy slopes too (`ItemPhysics`).
  Tests: `IceAndRopeTests`. Ropes stay in the sim (and the lab's tests) but the Mountains no longer use them
  (2026-11-30: the summit course replaced them).
- **Mountain surf route** (`GrayboxSceneBuilder.MountainRoute.cs`, after surf_boreas; 23 ramps since 2026-12-01):
  `MtnCourse` lists the ramps (yaw, length, width, gap/offset/drop, joined bends, glass = ice-looking); `MtnSegments`
  derives their positions. Bends are joined ramps that start lower by `BendDrop`, measured numerically over the join on
  both faces (`RampSurfaceY`; never let it return NaN: the whole map's heights hang off it). The prisms are placed so
  their real ridge matches the description (pitching about the base moves it ~2 m). No checkpoints: every ramp and gap
  has a fall zone back to the start ledge. `MountainPilot` rides it in ~55 s (`scripted_mountain_surf`,
  `ReplayTests.MountainSurf_TheStormRouteCanBeDone`).
- **Summit course** (`GrayboxSceneBuilder.SummitCourse.cs`): `SummitSteps` spirals up the peak from the north foot:
  per stage a walk-up slab, a landing, then one technique in turn (gaps, pillars, crouch-jumps, an ice run, a beam, a
  hop chain), a rest ledge. Harder since 2026-12-01 (near a running jump's reach; pillars and pads are `StepHow.Hop`:
  too small to stop on). No checkpoints, no fall zones: a fall lands on the steep snow and glides you to the foot. Steps
  sit just off the face (`OnFace`). `SummitPilot` climbs it (`scripted_summit_course`, about 140 s; it settles at a
  ledge's back edge, takes a run-up, hops on from small pads, and corrects in the air by predicting where it lands).
- **Snowballs and avalanches** (`Features/Avalanche`, 2026-12-01): `Snowballs` (host + every client, like `WorldItems`)
  rolls `SnowballPhysics` bodies (Sim, deterministic, they grow as they roll) from a spawn broadcast; the host lobs one
  from up the hunter's fall line (`AvalancheSlope.PointUphill`, on the terrain's own slope) onto every hunter on the peak
  every `sv_snowball_interval` s (rolled from the slope, the course's ledges threw them 4-8 m wide), an avalanche (a row of big blocks, `HostAvalanche`)
  every `sv_avalanche_interval` s above the highest hunter, and one wherever an explosion goes off on the snow
  (`PlayerTools.HostExplosion`). Hits (host): knocked downhill (`PlayerMotor.HostKnock`) and hurt. `AvalancheSlope`
  (Core/World, on the Mountains root) says where the peak is and finds the slope above a point. Cheat: `avalanche`.
  `SnowballRenderer` draws pooled orbs (`FX/M_Cloud`) and puffs. Tests: `SnowballTests`.
  Since 2026-12-01: an avalanche is announced (`AvalancheWarningBroadcast`, `Snowballs.AvalancheWarned`): a deep rumble
  (`ProceduralSounds.Rumble`, 3D from where it lets go, heard ~400 m) and `PlayerCamera.Shake` (cl_shake, off with
  ui_reduce_motion) by distance, the blocks letting go `sv_avalanche_warning` s later (an explosion's: sooner). A bullet
  bursts the first snowball or block on its path (`PlayerTools.AddShotBlocker(Snowballs.HostShot)`; it stops the bullet,
  an explosive round goes off there) and a blast bursts all it reaches. `Snowballs.HostThrow` lobs one at a spot (the
  ice guardians' shards: half the knock-back, their own damage). The Yeti no longer throws (owner, 2026-12-01: melee only).
- **The Yeti** (`prey.yeti`, `GeneratedContent.Mountains.cs`, model `CreatureModels.Yeti`): the Mountains' boss, a
  non-summoned spawner on top of the summit's pyramid (`BuildRiteArena`, back 300 s after it falls). The bear's fighting
  brain (swipe, slam every third strike, pounce, enrage in its last third) with big pushes (18 swipe, 22 slam: off the
  top on the ice) and `PreyDefinition.ArenaRadius` (`PreyBrain.Move` keeps it within 29 m of home). 9,000 health.
- **The Yeti's rite** (`Features/Summit`, owner 2026-12-01: "like the Keeper fight of Der Eisendrache, adapted, without
  what is Black Ops 3's own"; all 16 design answers in PLAN Phase 6.15). The arena (`Core/World/RiteArena.cs`, built by
  `GrayboxSceneBuilder.BuildRiteArena`): a stepped stone pyramid (8 steps of 0.4 m: the Yeti and hunters walk up it) with
  glowing runes, six 7 m rune pillars at 17 m, four sacred braziers (inactive `CookingFire` + blue flames) at its corners.
  `YetiRite` (host) runs the phases (`RitePhase`, pure rules in `Sim/Hunting/RiteRules.cs`): Dormant (the Yeti
  `PreyInstance.Directed` beside the pyramid, no boss bar: `PreyInstance.Waiting`) until a hunter on the summit presses
  Interact at the pyramid (`RiteInteraction` through the new `EconomyHud.FeaturePrompt`) or hurts it; Waking (3 s);
  Hunt (its brain runs; `PreyInstance.Scripted`: no regen, no sleep). Its hide lets `sv_yeti_hide` of a hit through
  (`PreyWorld.HostHitRule`, applied in `PlayerTools.ResolvePrey`), divided by 1 + `sv_yeti_per_hunter` per extra hunter
  who woke it; the hit can't take it below its gate (2/3, then 1/3: `RiteRules.GateHealth`). Jaw traps: one each, taken
  at the pyramid, set at your feet on the ice, taken back with Interact; its feet within `sv_yeti_trap_radius` →
  Trapped (`sv_yeti_trap_time` s held, heart bared: `sv_yeti_heart` x damage, a glowing heart), then
  `sv_yeti_trap_kills` kills (a frost wolf 1, a guardian 2) before that hunter can take another. In Hunt, on timers:
  ice rain (`RiteHazards`: 3 blocks form above each hunter, fall, shadows grow; shot → burst; a hit chills:
  `MoveState.ChillTime`, `sv_chill_slow`, frosted view), frost zones (spread under each hunter, erupt after
  `sv_yeti_frost_telegraph`: frozen `MoveState.FrozenTime` + hurt, then bite), a pack of frost wolves over the edge
  (`prey.frost_wolf`, summoned slots: `PreyWorld.HostSpawnAt`), and every `sv_yeti_roar_every` s the Roar: it leaps
  onto the pyramid, draws the storm in for `sv_yeti_roar_charge` s, then freezes and hurts every hunter it can see
  (`RiteRules.Covered`: a pillar between its chest and yours shelters you). Stuck charging against a pillar while you
  hide, it leaps at you (landing: a slam). At a gate: Guardians (it perches on top, untouchable; 1 + hunters
  `prey.ice_guardian` rise at the pillars, `LeavesNothing`, lobbing shards; all down → the braziers burn
  `sv_yeti_fire_time` s: full heal once, warm), then back down. Nobody standing on the summit for `sv_yeti_reset_after`
  s → it heals and waits again. Its fall: `BossDefeated` → coins/trophies (2,000 / 100) and, the first time, the
  `upgrade.yeti_fur` (`UpgradeEffect.YetiFur`, unlisted, `EconomyNet.HostGive`): warm like the jacket, and `FurCapes`
  dresses wearers with a white cape everyone sees (`FurWearersBroadcast`). `RiteRenderer`: runes by phase, the heart,
  ice blocks, frost rings and spikes, traps, the storm rising (`Snowfall.Surge`, `RenderDistance.CaseFog`), procedural
  war drums and horns (`ProceduralSounds.RiteDrums/RiteHorns`, `cl_rite_music`). `RiteHud`: announcements, your trap,
  the frost on your view. Cheats: `yeti_wake`, `yeti_gate`, `yeti_trap`; `yeti_status`. Tests: `RiteTests`. Checked in
  Play mode with a scheduled scenario (trap, rain, frost, wolves, sheltered and open roar, guardians, fire, both gates,
  victory, fur and cape; a reset when the only hunter was thrown off), and with two instances (the editor hosting, an
  offline copy of the build as the guest, reading `yeti_status` off its log): the guest sees the phases, the host's
  trap and the bared heart, everyone's ice and frost, the guardians, the reset and the host's fur cape.
- **Climbing ropes** (`Features/Rope`, `Sim/Movement/Tether.cs`, 2026-12-01): the Climbing Rope upgrade
  (`UpgradeEffect.ClimbingRope`, 350 c, no slot). Look at a teammate within `sv_rope_reach` and press Interact
  (`RopeInteraction` through `EconomyHud.TeammatePrompt`/`TeammateInteract`) to rope up; again to untie (both standing).
  The host keeps the pairs and how much rope is out (`Ropes`, `RopePairBroadcast`); every machine applies the rope to
  every player after their move (`PlayerMotor.Tethers` → `Tether.Constrain`). Who is below decides (feet, not
  centres: a crouched partner's centre is lower): below with the rope taut, you are held (`Tether.IsHeld`: hanging in the
  air, no air steering, `MoveState.Hanging`, or sliding on the snow under the ledge); above on the ground, you hold only
  crouched (standing, `sv_tether_drag` pulls you to the edge). Taking rope in (host, `Ropes.TakeIn`): the one held pushes
  forward (`sv_rope_climb`); the one above, crouched, holds Interact (`MoveButtons.Interact`, `sv_rope_hoist`; the slack
  comes in at once). At `sv_tether_min_length` they are lifted over the edge, or, caught under an overhanging ledge, set
  down beside the partner (`Tether.TryBeside`). Level on the ground together, the rope is let out again. `RopeRenderer`
  draws it, `RopeHud` tells you what to do. Tests: `TetherTests` (hang, drag, climb onto a ledge, hauled out from under
  an overhang, no allocation). Checked with two instances (the editor hosting, a build as the second hunter, `cl_bot_duck`
  / `cl_bot_interact` on the host): the rope holds at its length over the network, hoisting sets the partner on the ledge.
- **Cold** (`Core/World/ColdArea.cs`, `PlayerHealth.HostColdTick`): inside a `ColdArea` (the whole Mountains map)
  without a `UpgradeEffect.ColdProtection` upgrade (the Down Jacket, 450 c) and away from a cooking fire, the chill
  rises over `sv_cold_freeze_time`, then `sv_cold_damage` per second until you are down; it thaws over
  `sv_cold_warmup_time`. `HealthHud` frosts the screen and counts down. Hooks set by `EconomyNet`
  (`HostWarmlyDressed`, `HostNearFire`).
- **Convex mesh brushes** (`Brush.FromConvexMesh`): face normals are oriented by the vertices (all behind each face),
  not by the bounds' centre, which used to turn long, low, rotated wedges into solid blocks (2026-11-30).
- **Snowstorm** (`Core/World/Snowfall.cs` on the Mountains root, `r_snow`, `cl_storm_wind`): blowing snow round the
  camera and wind inside its area. The short sight is the area's own fog (`StreamedArea` fog distance and colour;
  `RenderDistance.LevelFogColor` also turns the sky to the fog colour).
- **Thorns** (`Core/World/ThornField.cs`): cactus boxes baked by the desert builder; the host pricks players who touch
  them (`PlayerHealth.HostThorns`) and knocks them back (`PlayerMotor.HostKnock`: a hop plus `MoveState.KnockTime`, which
  turns air control off for a moment so the knock isn't steered straight back in).
- **Checkpoint respawns** land on the real ground under the checkpoint (`PlayerMotor.SpawnCenter`): a checkpoint box a
  few cm under bumpy terrain used to start the hull inside the ground (stuck until crouching).
- **Audio** (`Assets/Audio`, see docs/ASSETS.md "Audio layout"): `Sfx` plays clips by file name through the generated
  `Resources/SoundLibrary`. Hurt feedback: `PlayerHealth.LocalHurt` -> `PlayerCamera` tilt + `HurtSounds`.
- **Masks** (`Features/Avatar/MaskData.cs`): 48 x 56 colour indices (1-15 palette, 16-255 a colour cube for imported
  pictures), run-length packed; version 1 masks load doubled. Shell mesh and strap from `AvatarBuilder` (`MaskPlate`,
  `MaskStrap`, shape in `AvatarShape`). NPC masks: `Npcs/NpcMasks.cs` (trade emblems, no eyes). Import: `ImageFileDialog`
  (Windows open dialog) + `MaskData.PasteImage`.
- **Aim sway**: `ViewmodelController.UpdateAdsSway` (`cl_ads_sway`). Shots leave along the barrel, so it moves the aim too:
  about 0.2° drift, up to ~1° while turning fast.
- **Held models** are on the `Viewmodel` layer, drawn by a RenderObjects pass right after SSAO
  (`Editor/ViewmodelRenderSetup.cs`, run by `GeneratedAssets.RebuildAll`): the half-resolution AO's noise showed as
  grain on the gun in hand. Anything new parented to the viewmodel needs that layer (`ViewmodelController`).
- **Props** (`GrayboxSceneBuilder.Prop`): always rest on the lowest ground under their footprint; the y you pass is
  ignored (use `lift` to raise one on purpose).
- **Prey** (`Sim/Hunting/PreyBrain.cs`, `Features/Hunting/PreyWorld.cs`): host-run AI (senses, flee, stamina,
  aggression: None/WhenHurt/Always, strikes, slam, pounce, enrage), sent to clients compactly (ADR 0011, 0014).
  Venom: `PreyDefinition.PoisonDamagePerSecond/PoisonSeconds`, applied in `PreyWorld.HostStrike` through
  `PlayerHealth.HostPoison`.
- **Health** (`Features/Player/PlayerHealth.cs`): 100 HP, downed 30 s (3 s when nobody can revive you), revive,
  bleed out to camp, poison (ticks every `sv_poison_tick`, cured by going down or respawning). HUD: `HealthHud`.
- **Economy** (`Features/Economy`): host ledger per player (`EconomyProfile`, saved by `ProfileStore`), sell, buy,
  quests (`EconomyNet.Quests.cs`), stations (`CampStation`: trader, outfitter/bait stall, gunsmith/armory), shop UI
  (`ShopPanel` columns), gunsmith counter (`WorkshopPanel`, camera via `PlayerCamera.FrameShot`).
- **Guns** (`Features/Hunting`: `PlayerTools`, `ViewmodelController`, `GunRig`, `AttachmentVisuals`): owner models
  fitted by `Editor/DropInWeapons.cs`; ballistics and lag compensation in `Sim/Combat`.
- **NPCs** (`Features/Npcs`): `Npc` (who, stall), `NpcBody` (pose per `NpcActivity`: stall, campfire, chopping wood,
  whittling), `DialogueBox` (one-line quest talks), `SpeechBubble`, `NpcPresence` (markers, barks).
- **Bosses** (`Features/Bosses`, ADR 0014): aggressive prey with `IsBoss`, summoned by a bait.
- **UI** (`UI`, `Core/Hud`): uGUI + TextMeshPro, motion through `Ease`/`UiFeel`, keyboard/gamepad through `UiInput`;
  The Wildeast font is the default everywhere (`UiFonts`). Main menu background: `Features/Avatar/MenuVista`.

## Maps and coordinates
| Map | Where | Way in |
|---|---|---|
| Movement lab | around (0, 0, 0) | spawn plaza pads; north gate to the Plains; any totem |
| Plains | x -100..100, z 115..315, camp (-30, 0, 135) | start |
| Pine Forest | x 365..485, z 167..287, y -50, camp (392, -50, 203) | east trail (quest "Beyond the Trees") then three surf ramps |
| Red Desert | x 380..520, z -341..-201, y -178, camp (410, -178, -231) | forest south trail (Old Bear dead) then five hard surf ramps; lab test pad |
| Mountains | x 99..819, z -2153..-1433, floor y ~-678, peak centre (459, -1793), summit y ~-508, Storm Camp (419, -678, -1493) | desert south trail (always open) then the 23-ramp route down the ravine (no checkpoints); lab test pad; the summit by the hard jump course (rope up with a friend), under snowballs and avalanches; the Yeti's rite on the top (pyramid at the peak centre, six pillars at 17 m); the cold kills without a down jacket |

## Open issues and next steps (as of 2026-11-24)
- **Not yet played by the owner**: everything in PLAN Phases 6.2b-6.14 (bear, armory, shop, desert, routes, poison,
  ..., the long surf route, the hard summit course, the cold, snowballs and avalanches, the Yeti, climbing ropes, the
  Yeti's rite: its numbers (health, hide, trap time, timers) are a first guess, to tune after the owner's fight).
- **Editor Play mode without a domain reload** (Enter Play Mode Options): the last session's players stayed in
  `PlayerMotor.All` / `PlayerHealth.All` when it was left without its network stop, and every prey tick then threw
  (2026-12-01; hosting failed). Both lists are now cleared at `SubsystemRegistration`; do the same for any new static
  list of scene objects.
- **config.cfg holds every archived cvar**, defaults included (`ConsoleSystem.WriteArchive`, despite its old comment):
  a new default never reaches an existing install. To change how a setting sounds or feels for everyone, scale it in
  code (the storm wind's `WindGain`, 2026-12-01) or rename the cvar. Ask for their play test before building on it. The summit course
  was tuned with a pilot, not a person: its gaps may need easing (or hardening) after the owner tries it.
- **Performance (open)**: the owner still feels freezes. ADR 0013's follow-up has the latest `perf_bench` numbers:
  averages fine, 30-40 ms stalls on camera moves with the render thread waiting on the main thread (cause not found
  yet: take a Profiler capture of a development build), ~210 B/frame of allocations to hunt down, Plains draw calls over
  budget (GPU-driven instancing is the parked fix, IDEAS).
- **Licenses before a public release**: The Wildeast font (personal use only), the owner gun assets marked "to confirm"
  (docs/ASSETS.md), Steam app id (480 is the shared test app), code signing (docs/RELEASE.md).
- **Desert**: first version. A desert boss, flyers (vultures) and more quests are in docs/IDEAS.md.
- Placeholders that a real model can replace: all `CreatureModels` animals, the scout rifle stand-in parts.

## Rules that bite if you forget them
All in `CLAUDE.md`; the ones people trip on:
- Generated assets: change the generator, rebuild; never hand-edit the scene or content assets.
- No allocations per frame in gameplay code; `AllocationAssert.None` tests for hot paths.
- One MonoBehaviour per file, named like the class (player builds break otherwise).
- Every tunable is a cvar; content numbers live in the generators.
- Foundation and Sim never reference UnityEngine.
- Keys of content are permanent (saves refer to them).
