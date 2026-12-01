# CLAUDE.md — How to Hunt conventions

New to the project? Read docs/HANDOVER.md first (state of the game, where things are, daily loop, open issues).

## Commands (Git Bash, from the repo root)
- Open editor: `unity open "$PWD"`; wait: `unity status --until-ready --project-path "$PWD"`
- Recompile + diagnostics: `unity recompile --project-path "$PWD" --format json`
- EditMode tests: `unity command test run --mode editor --filter HowToHunt --filter-type Assembly --project-path "$PWD" --caller plugin --skill unity-cli`
- Run C# in the editor: `unity command script eval --project-path "$PWD" --file Temp/x.cs` (use `--file` for anything with quotes)
- Regenerate prefabs/materials/scene: `HowToHunt.Editor.GrayboxSceneBuilder.Build()` (menu: How to Hunt > Rebuild Graybox Scene)
- Build + smoke test: `powershell -ExecutionPolicy Bypass -File tools/build-windows.ps1` (uses the open editor if any)
- Console in game: `` ` `` / F1. Movement cvars need `sv_cheats 1`.
- Scripted test client: `HowToHunt.exe -screen-fullscreen 0 +cl_bot_forward 1 +cl_bot_yawspeed 60 +connect 127.0.0.1`
- Performance check (dev build): `HowToHunt.exe -screen-fullscreen 0 -nocfg +host local +delay 10 perf_bench 2 quit`, then read the `[perf]` lines in the log (budgets flagged OVER BUDGET; `perf_bench 3 surf-ledge` stays at one stop). See ADR 0013.

## Rules
- Branch `dev`; small commits; never push; tag checkpoints (`m0-setup`, `m1-movement-lab`, ...).
- Foundation and Sim must not reference UnityEngine. Use `System.Numerics`, convert with `VectorConvert`.
- No allocations in per-tick/per-frame gameplay code (no LINQ/closures in loops, pool everything). Add an allocation test for new hot paths with `AllocationAssert.None` (`GC.GetAllocatedBytesForCurrentThread` is always 0 on Unity's Mono: never measure with it).
- UI is uGUI + TextMeshPro. Every text uses The Wildeast (owner, 2026-11-24): it is TMP's default font (`GeneratedAssets.EnsureDisplayFont` sets TMP Settings, LiberationSans as fallback for accents and symbols) and IMGUI's (`ImGuiHost` sets `GUI.skin.font` from `UiFonts.ImGui`); don't assign another font. `UiFonts.Use` tunes headings (no faux bold). HUD sizes go through `Hud.TextScale`. After changing the .ttf: `python tools/fonts/complete_wildeast.py <src.ttf> "Assets/HowToHunt/Resources/Fonts & Materials/TheWildeast-HowToHunt.ttf"` (needs fonttools), then `GeneratedAssets.EnsureDisplayFont(true)` and rebuild the scene. Its license is personal use: buy it before any public release. Look-and-feel numbers live in `MenuTheme` / `DialogueTheme` (Resources/UI), motion uses `Ease` and respects `UiFeel.Calm` (ui_reduce_motion); menus and dialogue navigate through `UiInput` (keyboard + gamepad); every gameplay action also has a gamepad button in `KeyBindings`. IMGUI is left only in the console and the mask editor, always through `ImGuiHost` (an enabled `OnGUI` allocates every frame).
- One MonoBehaviour per file, file named after the class (player builds break otherwise).
- Every tunable is a cvar (Archive for settings, `Replicated|Cheat` for sv_*). No magic numbers in gameplay code.
- Content is ScriptableObjects deriving `ContentDefinition`; keys are permanent; `ContentValidationTests` must pass.
- New features: own asmdef + `[assembly: FeatureModule(...)]`. Core must not reference features.
- Generated assets are built by editor code (`GeneratedAssets`, `GrayboxSceneBuilder`): change the code, not the asset.
- Third-party: Fish-Net 4.7.3 (4.7.4 git release does not compile), Steamworks.NET 2025.165.0, FishySteamworks vendored in `Assets/ThirdParty` (no upstream asmdef).
- Blender: sources in `Art/Source`, exports in `Assets/HowToHunt/Art/Models/<Name>/` following docs/ASSETS.md. Commit before Blender MCP sessions.
- Ask before paid services or unclear licenses; log every asset in docs/ASSETS.md. New ideas go to docs/IDEAS.md.

## Movement lab
- The lab is the test zone: the full Armory (every gun) next to the spawn plaza and test pads (BHOP, GAPS, SURF, DESERT). Players travel between camps by the sacred totems (`Features/Travel`); new maps get a `RegionDefinition` and a `BuildTotem`.
- Maps: Plains (camp at (-30, 0, 135)), Pine Forest (y -50, camp (392, -50, 203)), Red Desert (y -178, camp (410, -178, -231)), Mountains (floor y ~-678, Storm Camp (419, -678, -1493), peak at (459, -1793), summit y ~-508; `GrayboxSceneBuilder.Mountains.cs` + `.MountainRoute.cs` (the always-open 23-ramp surf route, no checkpoints, `scripted_mountain_surf`) + `.SummitCourse.cs` (the hard jump course to the top, no checkpoints, `scripted_summit_course`); the whole map is a `ColdArea`: without a down jacket you freeze; snowballs and avalanches roll down the peak (`Features/Avalanche`, an `AvalancheSlope` on the map; an avalanche rumbles and shakes the view before it lets go; explosions on the snow set them off; a bullet bursts any of them); the Yeti boss always waits on the summit (`prey.yeti`, back 5 min after it falls) by its stepped pyramid in a ring of rune pillars: its fight is a rite in phases (`Features/Summit`, `YetiRite`: woken at the pyramid; jaw traps taken there bare its heart, its hide turns most of a bullet; ice rain, frost zones, frost wolves; a blizzard roar from the pyramid's top: hide behind a pillar; ice guardians at 2/3 and 1/3 of its health, then the sacred braziers heal; its fur, won the first time, is a white cape that keeps the cold out); climbing ropes tie two hunters (`Features/Rope` + `Sim/Movement/Tether.cs`)), the desert reached by the hard surf route from the forest's south rim (`GrayboxSceneBuilder.DesertRoute.cs`; `scripted_desert_surf` proves it can be done: regenerate it with the demos after changing the ramps); each biome is a `GrayboxSceneBuilder.<Biome>.cs` + `GeneratedContent.<Biome>.cs`. Boundaries are visible rock ridges (`RockWall`), never invisible walls.
- Rebuild the map: `HowToHunt.Editor.GrayboxSceneBuilder.Build()` (also exports collision to Tests/Data/Worlds).
- Regenerate scripted demos after an intended physics/map change: `HowToHunt.Editor.MovementLabTools.GenerateScriptedDemos()` (rebuild the scene first: the pilots run on the exported collision). Each route has a pilot there that must still finish (its report line says how far it got). ReplayTests replays every demo in Tests/Data/Demos (including ones recorded in the editor with `record`/`stop`).
- Editor Play mode runs offline (no Steam) unless How to Hunt > Use Steam in Play Mode is ticked: an Editor registered as app 480 is closed by Steam whenever another app-480 instance (test builds, bots-test) exits. Always leave Play mode when done testing.

## Network tests (M2)
- `tools/bots-test.ps1` (host + 7 bots + refused 9th, bandwidth vs budgets), `tools/lagcomp-test.ps1` (hit registration under fake latency), `tools/build-installer.ps1 -TestInstall`. Both network tests take `-Port <n>` (default 7770) when an installed game already holds 7770; `-TestInstall` shares the installed game's app id, so skip it while the owner has the game installed.
- Multi-instance runs use `-nocfg` so instances don't overwrite each other's config.cfg.
- A build run while Steam is up loads the owner's real Steam profile (and Cloud). For a guest instance, copy the build and delete `HowToHunt_Data/Plugins/x86_64/steam_api64.dll` from the copy: it runs offline with a throwaway profile; afterwards remove its `hth_local_id_h*` value under `HKCU\Software\How to Hunt\How to Hunt` and its profile json.
- Test hooks: `net_fakelag`, `net_fakeloss`, `wpn_autofire <dummy> <n>` + `wpn_stats` (cheat), `delay <s> <cmd>`, `cl_bot_*` (`cl_bot_duck` holds crouch: holding a roped partner), `avalanche` (cheat), `yeti_wake` / `yeti_gate` / `yeti_trap` (cheats) and `yeti_status`.
