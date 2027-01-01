# In-game Test Recorder

## Test mod description

The Linux scripts use the mounted Windows game install at `/run/media/user1/CCC46898C4688714/SteamLibrary/steamapps/common/Casualties Unknown` and launch it through Steam Proton Experimental. By default Proton creates/uses the Steam app prefix at `~/.local/share/Steam/steamapps/compatdata/4576490`. Override the game path with `RLT_GAME_PATH`, the Proton executable with `PROTON`, the app ID with `RLT_STEAM_APP_ID`, or the prefix directory with `STEAM_COMPAT_DATA_PATH`.

In-game Test Recorder is a standalone BepInEx test/automation plugin for Casualties Unknown. It records and replays player input, and its CSV scenarios can also perform selected semantic actions and wait for game-state milestones. It can keep the game running in the background for unattended runs, log playback progress and results, and optionally capture a screenshot when a scenario requests one.

The recorder is test tooling, not gameplay content: it does not implement liquid simulation or transfer results. The recorder itself does not require Realistic Liquid Transfer, though the included liquid-transfer scenarios exercise that mod. Those scenarios use a debug-enabled Realistic Liquid Transfer build to start Basic Training with a reproducible test inventory; the game and Realistic Liquid Transfer remain responsible for the actual minigame and liquid-transfer behavior.

## Build and install

Build from the repository root:

```bash
dotnet build ./InGameTestRecorder/InGameTestRecorder.csproj -c Release
```

If the game is installed elsewhere, pass its path:

```bash
dotnet build ./InGameTestRecorder/InGameTestRecorder.csproj -c Release -p:GamePath="/run/media/user1/CCC46898C4688714/SteamLibrary/steamapps/common/Casualties Unknown"
```

Copy `InGameTestRecorder/bin/Release/net48/InGameTestRecorder.dll` into the game's `BepInEx/plugins` folder.

## Launch with selected mods

`RunGame.sh` launches the installed game with both QoL Unknown and Together enabled by default. Disable either plugin for one run with `--disable-qol` or `--disable-together`; use both switches to disable both:

```bash
./InGameTestRecorder/RunGame.sh
./InGameTestRecorder/RunGame.sh --disable-qol
./InGameTestRecorder/RunGame.sh --disable-together
./InGameTestRecorder/RunGame.sh --disable-qol --disable-together
```

The script temporarily renames `QoL Unknown.dll` and/or `Together/CasualtiesMP.dll` before launch. It waits for BepInEx's `Chainloader startup complete` log entry, then restores the DLL names for later runs; the already-running game keeps the selected mod combination. Existing `.disabled` files are preserved, using a unique temporary suffix if needed. Together's supporting libraries are left untouched. If startup cannot be confirmed, it waits for the game to exit before restoring the names. Override the default installation path with `--game-path`.

## Run the Glowfruit crafting comparison

Use the dedicated scripts to run the same Glowfruit Biochem scenario with QoL enabled or disabled (Together remains enabled in both). Both entry points share `RunCraftScenario.sh`, which builds and temporarily installs the debug mod and recorder, enables the scenario, captures the relevant logs, closes the game at replay completion, and waits for the process to exit before restoring files. Local scenarios temporarily disable Together, run windowed at 1024x640, and restore the saved game settings afterward; multiplayer scenarios keep Together enabled. Cleanup removes `InGameTestRecorder.dll` so a later direct launch does not load the test mod. If the game cannot be stopped, the runner does not replace mapped DLLs and keeps the backup path in its error:

```bash
./InGameTestRecorder/TestCraftWithQoL.sh
./InGameTestRecorder/TestCraftWithoutQoL.sh
```

To start a non-Steam Together host directly into Basic Training and run the minimal Glowfruit craft scenario, use:

```bash
./InGameTestRecorder/RunNonSteamHostCraftScenario.sh
```

The shared runner launches Together with `--mp-starthost --mp-immidiate-start --mp-setstarttutorial --mp-nosteam`, waits for an active non-Steam host world, equips one Glowplant fruit and a waterbottle containing 10 mL of Biochem, then performs and commits the craft. The mod also skips the game's Steam API initialization whenever `--mp-nosteam` is present. The scenario starts the selected Glowfruit source and invokes the game's minigame commit path directly so it works when the game is running unfocused. It supports the same `--game-path`, `--disable-qol`, and `--scenario-update-budget` options.

Pass `--game-path` to use another game installation, or `--scenario-update-budget` to adjust the replay's maximum Unity `Time.frameCount` updates. Budgets are independent of rendered FPS: the default is 14,400 updates, and cereal scenarios use 60,000. A 15-minute wall-clock watchdog is only used if the update counter stops advancing; process startup and shutdown retain their own safeguards. The old `--scenario-timeout-seconds` option remains as a compatibility alias, converted at 60 updates per second.

To test cereal crafting directly with QoL Unknown disabled, then through QoL's powdered-milk-and-water intermediate recipe:

```bash
./InGameTestRecorder/RunTutorialCerealCraftWithoutQoLScenario.sh
./InGameTestRecorder/RunTutorialCerealCraftWithPowderedMilkAndWaterScenario.sh
```

Both runs open the game's cereal recipe and complete the cereal liquid-transfer minigame. The direct run starts with cereal and 500 mL of milk. The QoL run starts with cereal, 30 mL of powdered milk, and 470 mL of water; QoL must craft the 500 mL milk intermediate before the cereal minigame. Each scenario transfers the simulated milk and cereal particles, then verifies that the recipe inputs were consumed and three cereal bowls contain at least 1,470 mL total cereal.

To run both cereal workflows with a non-Steam Together host and client:

```bash
./InGameTestRecorder/RunNonSteamHostClientCerealCraftWithoutQoLScenario.sh
./InGameTestRecorder/RunNonSteamHostClientCerealCraftWithPowderedMilkAndWaterScenario.sh
```

In each run, the host prepares cereal ingredients for both players and performs one cereal craft. The client skips the local minigame, waits for the host's synchronized bowls and consumed inputs, and independently verifies the same result. The runner reports success only after both peers pass; the direct workflow disables QoL, while the intermediate workflow requires it. These scenarios use update-count budgets rather than elapsed-time deadlines, so slow frame rates do not consume the available budget.

To test several fruits in one host-only run, with no pre-existing Biochem bottle:

```bash
./InGameTestRecorder/RunNonSteamHostMultiGlowfruitCraftScenario.sh
```

This scenario equips three Glowplant fruits, sets INT to the recipe threshold, starts every fruit source, and exits the minigame after all three 10 mL sequences finish. It verifies all three fruits are consumed, some liquid both spills and reaches the cup, and one newly created `craftingbottle` contains exactly the retained Biochem. The same post-exit fruit-count and liquid-accounting assertions run in the existing local-host and host/client Glowfruit scenarios.

Run the same host-only, three-fruit scenario with QoL Unknown disabled:

```bash
./InGameTestRecorder/RunNonSteamHostMultiGlowfruitCraftWithoutQoLScenario.sh
```

To open and capture the Glowfruit minigame layouts in fullscreen without third-party mods:

```bash
./InGameTestRecorder/RunTutorialGlowfruitMinigameFullscreenTest.sh
```

The single fullscreen game launch captures the no-existing-Biochem craft layout, the craft layout with a
490 mL bottle (98% of its 500 mL capacity), and a regular container transfer with a nearly-full
source. It closes each minigame without finishing or committing it, then closes the game. Only the
test recorder and Realistic Liquid Transfer remain enabled. The last capture is the one-container
liquid-draining minigame, also using a 490 mL source, and the cereal crafting minigame. The cereal
minigame is only opened and captured; it is closed without transferring liquid or finishing the craft.
The same run also captures a minibarrel-source transfer, a transfer with a funnel, and a transfer
between two soda cans; those are closed without committing liquid as well. The PNG captures are saved
under `Application.persistentDataPath/InGameTestRecorder/Captures`, and the runner restores the
game's saved display settings and plugin filenames after the game exits.

To exercise an actual right-click on a Glowfruit in the crafting minigame, trace its UI position
each frame, and verify the committed Biochem output:

```bash
./InGameTestRecorder/RunTutorialGlowfruitClickPositionScenario.sh
```

This Debian/Proton scenario builds and temporarily installs the debug-enabled mod and recorder,
opens the Basic Training Glowfruit recipe, starts the real crafting minigame, moves the mouse to the
center source, waits for the in-game hand to reach it, then sends a right-click. It verifies that
the source's real minigame sequence starts before committing; a missed click fails the run. The
per-process run log records each source's anchored and screen position with its Unity frame/time,
plus hand-position convergence and spawned/retained liquid and final inventory Biochem. The runner
prints the log path, sample count, first/last positions, and craft result. It requires the mounted
Casualties: Unknown game install, BepInEx, .NET SDK, Steam Proton, and the configured Steam
compatibility prefix; pass `--game-path` if the game is installed elsewhere.

For the equivalent single-player Basic Training run, without starting a multiplayer host:

```bash
./InGameTestRecorder/RunTutorialMultiGlowfruitCraftScenario.sh
```

The local tutorial scenario prepares the same three-fruit, no-Biochem loadout, runs the same minigame actions, and checks all fruits and the newly created Biochem container after exit.

To verify that deleting a ground Glowplant fruit after the minigame opens prevents the simulated liquid from becoming game inventory:

```bash
./InGameTestRecorder/RunTutorialGroundGlowfruitDeletionScenario.sh
```

This single-player scenario starts with one ground fruit and a waterbottle containing 1 mL of Biochem, deletes the fruit after opening the minigame, then runs the full source sequence. It requires some liquid to be retained by the minigame simulation while verifying that the bottle stays at 1 mL and no new crafting container appears.

To verify that the actual liquid-transfer minigame transfers liquid between inventory bottles:

```bash
./InGameTestRecorder/RunTutorialLiquidDrainScenario.sh
```

The test starts the real minigame with the debug Basic Training loadout's 10 mL Biochem source bottle and an empty receiver. Its only simulation intervention is to teleport existing drops through the source and receiver opening segments; physics, liquid accounting, and inventory commit run normally. It asserts the receiver gets at least 8 mL Biochem, the source retains at most 2 mL, and the total does not exceed the initial 10 mL; this allows one 2 mL drop to be lost.

To verify that Bottles Now With Caps blocks transfers through sealed containers and permits transfers after the caps are removed:

```bash
./InGameTestRecorder/RunTutorialBottleCapsLiquidTransferScenario.sh
```

The runner temporarily copies `BepInEx/BottlesNowWithCaps.dll` into `BepInEx/plugins`, enables the mod with auto-sealing for the scenario, and restores the previous plugin/config state afterward. The test removes and reapplies caps through the game's container interactions, checks that a sealed source and then a sealed receiver each block transfer without changing liquid, and completes two actual liquid-transfer minigames. It verifies both source bottles are empty within the 2 mL-per-pour loss allowance, the receiver contains the remaining Biochem, and its cap is reinstalled.

To run the same cap and liquid-transfer lifecycle on both a local Together host and client:

```bash
./InGameTestRecorder/RunNonSteamHostClientBottleCapsLiquidTransferScenario.sh
```

The host prepares separate sealed test containers for both players. Both peers first check that multiplayer support is active, then verify synchronized cap and inventory state, check that either sealed endpoint blocks a transfer, and complete two real minigame transfers. The runner temporarily installs the Caps DLL and test config in both game roots, then restores the host installation and removes the temporary client root. Bottles Now With Caps only enables multiplayer synchronization with Together 5.5.4–5.5.6; unsupported versions fail the explicit prerequisite instead of treating single-player fallback as a passing multiplayer test.

To observe deleting the source item after the simulated pour while the minigame is still open:

```bash
./InGameTestRecorder/RunTutorialLiquidSourceDeletionScenario.sh
```

The scenario opens the real minigame, moves nearly all simulated liquid into the receiver (allowing up to 2 mL of drop loss), destroys the source waterbottle item, and invokes the minigame's normal finish handler if it remains open. It asserts the source item was destroyed, the minigame closes, and no liquid is committed to the surviving receiver; it also records whether the minigame stayed open after deletion.

To run the reciprocal test that destroys the receiver instead:

```bash
./InGameTestRecorder/RunTutorialLiquidReceiverDeletionScenario.sh
```

This is a separate scenario: it completes the same simulated pour with up to 2 mL of drop loss, destroys the empty receiver item, and invokes the normal finish handler if the minigame remains open. It asserts the receiver item was destroyed, the minigame closes, and the original source bottle remains unchanged; it also records whether the minigame stayed open after deletion.

Run the same deletion scenario for both a non-Steam host and client:

```bash
./InGameTestRecorder/RunNonSteamHostClientGroundGlowfruitDeletionScenario.sh
```

Both players open the minigame for the same synchronized ground fruit and each has a 1 mL Biochem bottle. The host deletes the shared fruit through Together's authoritative item-sync destroy operation; the client waits for that deletion to arrive. Both finish their minigame source and verify their bottles remain unchanged with no new output container.

To launch a local host and client together and have each craft with the same test loadout, use:

```bash
./InGameTestRecorder/RunNonSteamHostClientCraftScenario.sh
```

The runner starts a non-Steam host and a client connecting to `127.0.0.1:7790`, with independent BepInEx directories so each process has its own plugin logs and cache. The client confirms its character at Together's late-join screen; the host equips both players and each waits for its local loadout to synchronize before crafting. Both game processes stay open until both scenarios report results. Only then does the runner signal the client to quit through Unity; after the client exits, it signals the host, with forced termination only as a fallback. It saves role-separated scenario, liquid-simulation, and Unity logs under `obj/liquid-multiplayer-scenarios/host-client-*`; each scenario also writes a per-process log under `Application.persistentDataPath/InGameTestRecorder/Runs`. The runner accepts `--game-path`, `--disable-qol`, and `--scenario-update-budget`.

## Use

Open the recorder panel in game. Enter a scenario name and select **Record**. Perform the game actions to capture, including button clicks, drags, mouse movement, and supported keyboard keys. Press **Ctrl+F9** to stop and save.

Use the previous/next buttons to select saved scenarios, then select **Replay**. The recorder hides its panel while recording and replaying so it won't intercept the test inputs. Keyboard shortcuts are **Ctrl+F8** to record, **Ctrl+F9** to stop/save, and **Ctrl+F10** to replay or cancel.

Scenarios are compact, editable CSV files under `BepInEx/config/InGameTestRecorder/Scenarios`. Each file starts with format/version, scenario name, and recorded resolution rows, followed by timestamped events. In addition to input events, scenarios may wait for `wait-basic-tutorial`, `wait-nonsteam-host-gameplay`, `wait-nonsteam-multiplayer-pair`, `wait-nonsteam-client-late-join`, `wait-glowfruit-craft-loadout`, `wait-inventory-open`, `wait-crafting-open`, `wait-liquid-transfer-minigame`, `wait-liquid-transfer-minigame-closed`, or `wait-glowfruit-craft-verified`; confirm a client late join with `join-nonsteam-client-late-join`; invoke `prepare-glowfruit-craft-loadout`, `prepare-multi-glowfruit-craft-loadout`, or `arm-glowfruit-craft-verification`; open inventory or crafting with `open-inventory` or `open-crafting`; select the Glowfruit Biochem recipe with `select-glowfruit-biochem`; invoke its native craft-button action with `click-craft-button`; target the horizontally centered fruit with `move-to-middle-glowfruit`, start it with `click-middle-glowfruit`, or start all sources with `click-all-glowfruit-sources`; finish the craft with `finish-liquid-transfer-minigame`; use `minimize-window` to continue unattended; request an optional `capture-screen`; and end with `exit`. For example:

```csv
recording,1,,,,
name,liquid-transfer-smoke,,,,
resolution,1920,1080,,,
time_ms,action,x,y,button,key
0,move,0.5,0.5,,
250,mouse-down,,,left,
420,move,0.68,0.44,,
500,mouse-up,,,left,
```

Times are milliseconds from recording start; mouse coordinates are normalized to the game client area. Older JSON recordings are still loadable, but new recordings are saved as CSV. Mouse coordinates adjust to the current resolution on replay.

The recorder runs the game in the background without requiring foreground focus. Replayed keyboard and mouse events are posted directly to the game window; semantic actions and checks operate on game state directly. Playback logs each wait, inventory state, and result. The `capture-screen` event is opt-in and writes PNGs to `Application.persistentDataPath/InGameTestRecorder/Captures`.

The included `Scenarios/tutorial-open-inventory.csv` expects Realistic Liquid Transfer to be built with `EnableDebugLogging=true`, which starts Basic Training on game launch. It waits until the tutorial world is ready, minimizes the game, opens the inventory, verifies it is open, waits two seconds, then exits. To run it automatically, set `Auto Run Scenario` under `[Playback]` in the recorder's BepInEx config to `tutorial-open-inventory`. The test build also starts in a 1024x576 window.

The included `Scenarios/tutorial-craft-glowfruit-biochem.csv` uses the debug Basic Training loadout. It opens crafting, selects the exact 10 mL Biochem recipe that consumes Glowplant fruit, snapshots inventory/liquid state, invokes the game's craft-button action, then uses `click-middle-glowfruit` to start the source nearest the horizontal center. The scenario waits for the minigame to close and verifies fruit consumption and Biochem accounting. It runs in a compact 640x360 window.

The `Scenarios/nonsteam-host-craft-glowfruit-biochem.csv` scenario is run by `RunNonSteamHostCraftScenario.sh`; Together's supported launch flags start a non-Steam host and Basic Training before the scenario equips its focused crafting loadout.

The `Scenarios/nonsteam-host-craft-multiple-glowfruit-craftingbottle-biochem.csv` scenario is run by `RunNonSteamHostMultiGlowfruitCraftScenario.sh`; it runs a host without a client, equips three fruits with no existing Biochem container, starts every source, and verifies all fruit and output-liquid state after minigame exit.

The `Scenarios/nonsteam-host-client-craft-glowfruit-biochem.csv` scenario is run by `RunNonSteamHostClientCraftScenario.sh`; both instances wait for two connected players and the host-provisioned test loadout, then commit the Glowfruit craft. It does not exit either game from the scenario; the runner closes both only after both per-process result logs report success.

The `Scenarios/nonsteam-host-client-cereal-craft-without-qol.csv` and `Scenarios/nonsteam-host-client-cereal-craft-qol-intermediate.csv` scenarios are run by their matching `RunNonSteamHostClientCerealCraft*Scenario.sh` wrappers. The host crafts once after provisioning both inventories; both host and client verify the resulting synchronized bowls and input accounting.
