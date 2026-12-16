# Glowfruit craft reconciliation plan

## Goal

Use the game's normal Glowfruit crafting behavior for each participating fruit, then reconcile that fruit's output against the liquid lost in the minigame. Preserve the game's skill reduction, eligible-container search, fallback bottle, and multiplayer ingredient validation.

## Per-fruit accounting

1. Keep each minigame source mapped to its unique simulated biochem liquid type.
2. Record how many 1 ml drops that fruit actually spawned and how much of its liquid finished in the receiving cup.
3. Treat the difference as that fruit's minigame loss, clamped to 0-10 ml. A source that spawned no drops is not a craft attempt.
4. For each source that spawned drops, perform one normal Glowfruit craft. Let the game consume the next eligible fruit and calculate its skill-based yield. If the game cannot find an ingredient, skip that attempt without creating output or applying a drain.
5. Measure the actual output added by that craft, including output added to an existing biochem-only container or a newly spawned crafting bottle. Drain at most `min(actual output, minigame loss)`, so the craft can never lose more than its 10 ml base result.

## Singleplayer

- Use the game's recipe operation once per participating source.
- Snapshot output liquid before each craft and identify the destination and actual amount afterward.
- Drain only the newly added amount, leaving pre-existing liquid in a matching container untouched.

## Multiplayer

- Let Together's native `CraftCommit` request validate and consume each fruit on the host; do not call `Recipe.TryMake` on a remote player's behalf because the game method uses `PlayerCamera.main`.
- Wait for the accepted craft and its synchronized output, then measure the host-produced amount and apply the per-fruit drain through the host-authoritative container drain path.
- Skip a rejected/missing-ingredient attempt. Never let the client create output or drain its local copy independently.

## Validation

- Build the release mod.
- Manually verify local and multiplayer cases: full yield, skill-reduced/failed yield, partial pour, all drops lost, unavailable next fruit, matching craftingbottle, and fallback crafting bottle.
- Do not run headless liquid diagnostics unless explicitly requested.
