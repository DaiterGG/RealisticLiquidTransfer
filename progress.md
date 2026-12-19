# Clean-baseline branch progress

## Velocity reconstruction

- On branch `clean-baseline-96b8df4`, added velocity reconstruction after all drop-pair collision passes and before wall/opening crossing resolution.
- The loop uses the existing active-drop arrays: `previousPositions`, `positions`, and `velocities`, over indices `[0, count)`.
- Formula: `(positions[drop] - previousPositions[drop]) / deltaTime`.
- This captures net displacement from integration and positional collision corrections in each drop's velocity before later boundary handlers.
- Headless scenario not run.

## Contact-velocity resolution

- Added `ResolveDropContactVelocities()` immediately after velocity reconstruction and before wall/opening crossing checks.
- It rebuilds the collision grid from corrected positions, checks each same-group candidate pair once within the radii sum plus `0.5 px`, and applies a density-weighted, zero-restitution impulse only when the pair is approaching.
- Uses the baseline's existing `GetDropDensity()` and collision-grid candidate helper.
- Headless scenario not run.

## Wall projection

- Added `ConstrainDropPositionsToContainerWalls()` on `clean-baseline-96b8df4`, after the first and last drop-pair collision passes.
- The projection keeps assigned drops at least their radius plus `wallContactOffset` inside the nearest non-opening wall.
- Headless scenario not run.

## Wall-crossing handling

- Removed the active `ResolveContainerWallCrossings()` call from `Step()`. Wall projection and opening-crossing checks remain active; the wall-crossing helper definitions are retained but are no longer called by the step flow.
- Headless scenario not run.

## Nested-container movement

- Fixed container drag/rotation collision checks so a dominant container's opening remains passable when it moves around a nested sub-container.
- The collision check now closes the moving container's opening only when that moving container is itself the sub-container. This allows the sub-container to enter the dominant container regardless of which one is being dragged.
- Applied the same opening treatment to separation detection, keeping impact-contact tracking consistent with the movement collision rule.
- Headless liquid diagnostics not run.

## Syringe diagnostic

- Enabled `syringe-center-bottle-intake` in the diagnostic runner's `ValidateSet`, then unblocked its existing runner implementation and dispatch after the first invocation showed it was behind `#if false`.
- Ran `syringe-center-bottle-intake` for 30 simulated seconds: **PASS**. It transferred 100 ml, reached 100 ml in the syringe, retained 400 ml in the bottle, and reported zero unaccounted liquid and zero syringe-owned drops outside the syringe.

## Default collision passes

- Changed `DefaultDropCollisionPasses` from 2 to 6. This is used both by newly created simulations and as the default value for the gameplay setting.

## Syringe piston constraint

- Restored the historical piston position constraint: syringe-assigned drops are clamped below the current piston plane, with one drop-radius clearance.
- Applied it alongside wall projection on the first and final collision passes, matching the prior pass placement. It corrects positions only; no piston-specific impulse was added.
- Headless diagnostic not run.

## Outside-drop wall projection

- Updated `ConstrainDropPositionsToContainerWalls()` to proceed when a drop's membership flag and geometric containment check agree, whether both are true or both are false; mismatches are ignored.
- Drops inside a container retain the inward wall projection and corrected-position containment guard. Drops outside are projected outward from the nearest wall by the same radius-plus-offset distance, without checking whether the corrected position remains outside.
- Opening-endpoint exclusion and velocity correction remain in place. No tests were run.

## Funnel-wall projection

- Extended `ConstrainDropPositionsToContainerWalls()` to project drops away from the nearest funnel wall segment regardless of their container memberships.
- Uses the drop radius, `wallContactOffset`, and the funnel wall's configured collision half-width as the clearance; removes velocity directed into the funnel wall.
- Iterates only the four actual side segments, leaving the outlet gap unconnected.
- No liquid diagnostics were run. Unity CLI reported no connected Editor, so Unity compilation/runtime verification was unavailable.

## Funnel-wall single-drop diagnostic

- Re-enabled `funnel-wall-single-drop` in the `Run.sh` scenario choices; the existing Runner scenario traces the tracked drop every frame for 30 seconds.
- Passed the scaled funnel collision half-width into `LiquidSimulation`, so wall projection uses the same thickness as container/funnel overlap checks. The first diagnostic attempt exposed a compile error from referencing the minigame-only scale in the simulation; passing the computed width fixed compilation.
- The full 30-second run completed but **failed**: the drop remained in the source (owner 2), never reached the receiver, and had zero funnel-wall contact frames. It was not removed; escaped, ownership-mismatch, and unit-mismatch frame counts were all zero.
- Observed maxima: frame movement `9.520 px/frame`, source-relative drift `2.266 px`, speed `103.506 px/s`; minimum centerline clearance was `173.652 px` for a `9.5 px` radius. Since the scenario did not reach the funnel, no movement thresholds were added; the behavioral failure remains recorded.

## Runtime funnel-wall crossing

- Every active drop's swept path is checked against the funnel's padded bounding box when funnel wall points are present; the box is rebuilt each physics step from the current wall points, so funnel movement is reflected.
- Paths overlapping the box are checked against the four funnel wall segments. A crossing restores the drop to its position from the start of the physics step.
- Moved the funnel projection and crossing methods into the existing `FunnelGeometry.cs` file; `LiquidSimulation.Physics.cs` retains only their step call sites. No diagnostic code was changed.
- Reran `funnel-wall-single-drop` on request; Unity compiled the implementation and ran 30 simulated seconds, but the diagnostic failed as before: the drop remained in the source, with zero funnel-wall contact frames and `173.652 px` minimum centerline clearance.

## Funnel diagnostic gameplay parity

- Updated `funnel-wall-single-drop` to pass the receiver/source opening widths and endpoints, matching the gameplay constructor. Without these, `HasOpening` was false and the inverted bottle behaved as closed at its opening.
- Reran the single-drop scenario for 30 seconds: **PASS**. The drop crossed from source to receiver at 1.8 seconds and remained there; no units were lost.
- Observed maxima were `25.711 px/frame`, `111.043 px` source-relative drift, and `771.326 px/s`; minimum wall clearance was `163.316 px` for a `9.5 px` drop radius. Provisional bounds from that no-contact run were removed when the fixture was changed to test wall impact.
- There were zero funnel-wall contact frames, so this run validates opening/transfer behavior, not a direct wall impact.

## Funnel-side source placement follow-up

- Moved the single-drop source path outside the coffee receiver and targeted the upper end of the left funnel wall, using the observed bottle-local seed offset and live wall points. The path now makes real funnel-wall contact instead of falling directly into the receiver.
- The 30-second diagnostic still fails the intended transfer: contact occurred for `34` frames at `2.006 px` minimum centerline clearance (`2.026 px` contact threshold), but the drop escaped and was removed; it never became receiver-owned. `228` frames reported escaped units.
- Observed maxima in this failing run were `46.036 px/frame`, `344.549 px` source-relative drift, and `1381.078 px/s`. No movement/drift/speed bounds were added because the scenario revealed abnormal behavior.
- Earlier right-wall placements also contacted the wall but escaped instead of entering the receiver. At that stage, source positioning alone had not yet demonstrated the requested wall-directed transfer.

## Funnel outlet aligned with receiver

- Corrected initial funnel placement so its outlet gap is centered on the receiver opening, with the outlet inserted by `RimInsertionMargin`, instead of positioning the whole funnel beside the receiver.
- Repositioned the source so its vertical drop path misses the receiver and approaches the inside face of the left funnel wall. The diagnostic now verifies outlet/opening alignment and uses the physical wall clearance to count contact frames.
- Ran `funnel-wall-single-drop` for 30 seconds: **PASS**. The drop contacted the wall for `96` frames, entered the receiver by about `2.2s`, remained receiver-owned, was not removed, and had `unitMismatchFrames=0`.
- The funnel outlet now centers at `(-2, 212)` over the opening. The seed begins at `(-125.74, 332)`, `1.742 px` left of the opening; after wall contact it moves right and enters the receiver.
- Observed maxima were `28.767 px/frame`, `126.666 px` source-relative drift, and `863.012 px/s`; minimum wall clearance was `2.006 px` against a `2.026 px` contact threshold. Added bounds of `35 px/frame`, `140 px` drift, and `950 px/s`, plus a minimum clearance derived from the configured wall offset and thickness.
