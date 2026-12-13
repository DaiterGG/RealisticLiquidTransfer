this is a mod for game Casualties unknown to add realistic gaphical liquid transfer
when player tries to transfer luqids by dragging one container into another, instead of slider, a minigame window appear with 2 containers and simulated liquid in them
player then can drag one container to spill into another, transferred liquid get calculated into in game liqid transfer

After making changes commit all task changes on current branch.

## Headless liquid integration tests
only run or add tests if explicitly asked

- Add scenarios to `tools/LiquidSimulationDiagnostics/Runner.cs` and keep the
  scenario name in the `ValidateSet` in `tools/LiquidSimulationDiagnostics/Run.ps1`.
- Use fake simple container or real container boundary outlines from `GeneratedContainerBoundaryCatalog`
- For simple test, seed one drop and log its parameters throut the simulation
- Trace every frame for membership, accounting owner, position, velocity,
  source-local offset, and removal. Run the scenario for at least 16 simulated
  seconds so settling and later edge cases are visible.
- First run without guessed numeric limits. Record observed maximum frame
  movement, source-relative drift, and velocity from the diagnostic log.
  If test reveal some error, leave the test and report abnormal behaviour
  If test reveal nothing abnormal, set reasonable boundaries based on observed behaviour and complete the test
- Run only the affected scenario while developing:

  ```powershell
  & .\tools\LiquidSimulationDiagnostics\Run.ps1 -Scenario <scenario>
  ```

## Headless liquid profiling

- Rerun the separate one-second simulated Deep Profile scenario and generate its report with:
  `& .\tools\LiquidSimulationDiagnostics\Profile-HeadlessScenario.ps1`
- Profiling captures, Markdown reports, method/per-frame CSVs, diagnostics, and Unity logs are stored in `obj\liquid-simulation-profiling\`.

## Working on Love2D shaders
Be as quick as possible, only think on the actual shader math and approaches, don't touch git don't read other files
when possible make changes only to shader file so hot reload can pick changes up
when asked to make a slider, provide huge range for it
`./source code/` is a collection of source-code references, not the source tree for this repository's mod. It includes the game's source, multiplayer-mod source, large QoL and UI mods, example mods (including liquid-transfer and minigame examples), shaders, assets, and modding utilities/helpers.

Use these projects to understand game APIs, existing integration patterns, and compatibility behavior when relevant. The root mod's implementation is under `src/`, with its own `tools/` and `resources/`; do not assume projects under `source code/` are dependencies or part of the build. Keep changes scoped to the root mod unless the user specifically asks to modify one of those reference projects. If asked to change a project there, first check for instructions that apply within that project and preserve its existing structure and conventions.
