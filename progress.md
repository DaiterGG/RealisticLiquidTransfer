# Clean-baseline branch progress

## Velocity reconstruction

- On branch `clean-baseline-96b8df4`, added velocity reconstruction after all drop-pair collision passes and before wall/opening crossing resolution.
- The loop uses the existing active-drop arrays: `previousPositions`, `positions`, and `velocities`, over indices `[0, count)`.
- Formula: `(positions[drop] - previousPositions[drop]) / deltaTime`.
- This captures net displacement from integration and positional collision corrections in each drop's velocity before later boundary handlers.
- Headless scenario not run.

## Wall-crossing velocity response

- In the active `ResolveDropWallCrossing()` path, set the crossed drop's full velocity vector to zero after correcting its position to the wall.
- Removed the previous normal-component clipping and recovery-speed push.
- Headless scenario not run.
