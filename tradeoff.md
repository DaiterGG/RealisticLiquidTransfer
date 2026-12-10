# Liquid Simulation Optimization Trade-offs

**History reviewed:** 2026-12-05 to 2026-12-10
**Source state summarized:** through `0c30436` (before the opening-adjacent correction guard below)

This document summarizes the performance-related changes and experiments in the reviewed history. Deep Profile timings are useful for comparing hotspots, but are not representative of ordinary runtime performance.

## Retained optimizations

### Spatial grid for drop collisions — `33b6f2c`

Replaced a broad pairwise collision scan with a uniform grid. Drops are grouped by container membership, and each drop searches only nearby cells for candidate pairs. Exact radius and distance checks still decide whether drops overlap.

**Trade-off:** The grid and candidate collection add bookkeeping and memory, and correctness depends on finding every potentially overlapping pair. Pair corrections can move drops between cells, so the grid needs to stay current during a pass. The original implementation updated both drops' grid cells after resolving a pair; those calls were later commented out in `4dd0275` and remain disabled at the current revision. That makes the index stale after corrections and can miss later collision candidates. Liquid accounting passing does not establish collision correctness.

### Hybrid in-place collision candidate sorting — `b1479d7`, optimized in `bba082b`

Replaced both `Array.Sort` calls with in-place sorting over the existing `dropCollisionCandidates` array: skip sorting for zero or one candidate, use insertion sort for lists of up to 16, and use heapsort for larger lists. All paths produce ascending candidate indices without allocating a temporary sort buffer.

**Measured in a five-second moving-bottle Deep Profile:** total exclusive mod self time fell from 5,826.710 ms with the all-heapsort version to 4,974.053 ms with the hybrid (**14.6% lower**). Sorting and sift-down self time fell from 752.795 ms to 110.277 ms (**85.4% lower**). All five captured frames were faster. The insertion threshold is a workload-dependent choice and should be reprofiled if candidate density changes significantly.

**Trade-off:** The hybrid keeps custom sorting code and an O(n log n) fallback. A no-sort experiment appeared faster in a shorter capture but performed fewer candidate-collection calls (126,861 vs. 133,305), so it was not equivalent work. The collision loop advances a `previousSecond` index and filters candidates against it; unsorted input can skip candidates. Keep ascending order for correctness.

### Cached drop radii and grid sizing — `a254569`, `825b5ea`, `bb012a1`

Cached each drop's radius alongside its volume, routed volume changes through `SetDropVolume`, and used direct cached-radius reads in hot loops. The simulation also tracks the largest seeded drop radius to size the collision grid conservatively.

**Trade-off:** This avoids repeated square-root and radius derivation work, but adds memory and a cache invariant: every volume change must update the corresponding radius. A runtime change to the base radius must refresh active cached radii. Conservative sizing from the largest seeded radius can also make grid cells larger than necessary for smaller drops.

### Cached drop density and inverse density — `c7edfb7`, `faf9fd5`

Lazily cache each drop's density and inverse density together. Content changes invalidate both values; collision mass calculations read the cached inverse directly.

**Measured in one-second Deep Profiles:** `GetDropDensity()` self time fell from about 104 ms to 26 ms in matched idle captures. The inverse-density change showed a smaller method-level reduction, while total-frame timings varied.

**Trade-off:** The cache adds per-drop storage and depends on every liquid-content mutation invalidating both values. It should not be invalidated for position-only changes.

### Narrowed density-swap neighbor search — `f6228c5`, `2c7a39f`

Apply spatial/AABB rejection before polygon containment, then search a 3x3 collision-grid neighborhood around the directly-above target instead of a window as large as 7x7. The existing three-position distance checks still decide whether a candidate can swap.

**Measured in a one-second moving-bottle Deep Profile:** `TryFindHigherDensityDrop()` self time fell from 129.9 ms to 41.7 ms for 2,880 calls. The `water-oil-inverted-layer-swap-velocity` diagnostic passed with the same selected drops and swap speed.

**Trade-off:** The bounded search is deliberately approximate: it can miss valid higher-density drops outside the 3x3 neighborhood. The swap diagnostic verifies its tested scenario, not all possible arrangements.

### Assigned-container wall checks — `80126db`

`ConstrainDropPositionsToContainerWalls()` now limits both container-wall passes to the drop's assigned container when its membership resolves to one. Drops without a container assignment still scan every container. The wall checks remain in their existing physics-step passes; funnel and syringe constraints are unchanged.

**Trade-off:** Avoids repeating polygon containment and nearest-wall segment checks against unrelated containers for assigned drops. It also means an assigned drop is no longer corrected against another container's walls; this relies on its membership/assignment identifying the container whose walls should constrain it. Unassigned or outside drops retain the all-container checks.

### Excluding wall depenetration travel from velocity — `0c30436`

Container-wall position corrections are accumulated separately from ordinary drop movement and subtracted when reconstructing velocity. The existing wall-normal velocity response is applied after reconstruction, so gravity and drop-collision movement remain represented without turning a wall snap into a large artificial speed.

**Trade-off:** Adds two per-drop vector buffers and bookkeeping on wall corrections. It intentionally excludes only container-wall correction travel; other position corrections remain part of displacement-derived velocity.

### Outer-side guard for opening-adjacent walls — current change

When the nearest correcting center-wall segment shares an endpoint with either opening endpoint, the drop's position is classified against the opening line using the inward direction toward the container center. If the drop is on the outer side, that segment's position correction and wall-normal response are skipped. Other center-wall segments and interior-wall constraints are unchanged.

**Trade-off:** Drops outside the opening are deliberately not pushed by those two lip-adjacent segments, so a drop there may remain outside rather than being pulled back across the opening line. Segment identification depends on the center-wall endpoint matching an opening endpoint within a small tolerance.

### Wall-crossing proximity grid — `c730df8`, refined by `a6006cf`

Added a wall-to-grid lookup so wall-crossing resolution visits drops in cells near container and funnel walls rather than scanning every drop. The wall grid reuses collision-grid dimensions and is cached until the grid changes or a container moves. The follow-up removed extra proximity padding.

**Trade-off:** This reduces unnecessary wall checks but adds cache invalidation and spatial-index complexity. Removing padding reduces candidate work, but makes boundary coverage more dependent on the segment-to-cell traversal being correct. The full-scan implementation was retained as a fallback when the collision grid is unavailable.

### Cached wall-scan start and coarse wall candidates — `3c6bb52`, `c1f21dd`

The center-wall constraint scan stores a start segment per drop and container. On the next pass it starts at the segment immediately before the previous hit, wraps around the wall if needed, and stops after the first segment within the drop radius plus one following segment. If no segment intersects, it scans the full outline. A separate coarse candidate grid groups 3x3 collision-grid cells, shares their origin, and marks coarse cells touched by wall-proximity cells and a one-fine-cell halo. Only drops in those coarse cells enter the container-wall constraint handler. The grid rebuilds when its dimensions change or a container moves.

**Trade-off:** The coarse grid reduces work for drops far from the walls, but checks all drops in a marked coarse cell and rebuilds the drop grid for each wall-constraint pass. The cached segment start is intentionally local rather than globally nearest: a closer non-neighboring wall can be missed near folds or narrow sections. The no-hit path still scans every segment.

**Measured in one-second moving-bottle Deep Profiles:** The wall-constraint subtree's inclusive time fell from 879.6 ms before the coarse filter to 634.5 ms after it in one capture. Single-frame Deep Profile results varied, so this is indicative rather than a stable runtime benchmark.

### Legacy-style position recovery — `e5ce954`

Changed the nearest-valid-position search to project onto each wall segment and test a small set of offsets on both sides, rather than densely sampling many points and directions.

**Trade-off:** Much less candidate validation, while still checking assignment and containment validity. It relies on the tested offsets being sufficient for the container shapes and drop radii encountered.

**Measured in a five-second moving-bottle Deep Profile:** position-search self time fell from about 22.96 s to 0.222 s; validity checks fell from about 17.9 million to about 199,756.

### Longer profiler captures — `66dd657`

Split long captures into per-second profiler segments and merged their analyzed results. This made five-second Deep Profile runs analyzable without loading one very large capture at once.

**Trade-off:** The report combines multiple captures, so totals are useful for method comparisons but are not a single-frame wall-clock measurement.

## Experiments and current caveats

### Collision-grid cell updates disabled — `4dd0275` (still present)

Commented out the two post-correction cell updates to measure their cost. This reduces update work but leaves the grid stale when collision corrections move drops. Treat this as an unresolved correctness/performance trade-off, not a proven optimization.

### Larger collision cells — `16c154b`, reverted by `c978093`

Tried doubling the cell width from `maximumRadius * 2` to `maximumRadius * 4`; the wall grid shared the collision grid's dimensions. The change was reverted, so the current cell width is back to `maximumRadius * 2`.

**Measured in the five-second profile:** total exclusive self time rose from about 1,761 ms to 2,341 ms (+33%). Collision resolution increased from about 669 ms to 1,053 ms, and wall-crossing calls roughly doubled. Fewer/larger cells reduced some grid work but increased candidate and wall checks.

### Geometry correction scheduling — `5cc10af`, `75cc245`

Geometry correction was gated on container movement, then changed to run each physics step.

**Trade-off:** Running geometry correction each step costs work when containers are stationary, but avoids relying on movement-only correction.

### Container-carry velocity experiment — `fbd422b`, `13a9011`, `3b241ca`, `60d2dd8`

Tried carrying drops with the container's motion by applying container velocity, then removed that behavior.

**Trade-off:** Carrying drops can look more physically responsive to container motion, but may inject unintended momentum. The experiment is not retained.

### Per-cell wall-segment cache — `56e8fe2`, reverted by `566d43b`

An experiment cached segment lists in the fine wall grid and checked all unique segments in neighboring cells, removing the cached-start/first-hit scan.

**Measured while active:** the profile diagnostic counted 8,130 outer-wall segment-distance checks in the one-second moving-bottle scenario. The wall-constraint subtree ranged from 134.0 ms to 179.5 ms across two captures, versus 634.5 ms in the pre-experiment capture. This work was reverted; the current code uses the cached-start scan described above.

## Profiling evidence and interpretation

An allocation-focused export of the original one-second moving-bottle capture attributed 11,145,856 bytes across 87,077 `System.Array.Sort` allocations inside `ResolveDropCollisions()` and 752,640 bytes across 5,880 sorts inside `ResolveDropContactVelocities()`. After replacing those calls, the in-place sort helpers had zero attributed GC allocations; the remaining 21,152 bytes in collision resolution came from the collision grid's initial `Array.Resize`.

`water-bottle-full-downward-impact` passed with the hybrid sort, as did the five-second moving-bottle accounting check and the separate one-second stationary profile. `drop-collision-assignment-groups` failed identically with the original `Array.Sort` and the in-place sort, so that existing failure does not distinguish the implementations.

Wall-check timings varied substantially between moving-bottle captures: a run reported 368.689 ms before the wall-check change, a later run reported 268.350 ms after it, and another run of the changed version reported 364.578 ms. The apparent 27.2% improvement was not reproduced reliably. The combined wall-check and in-place-sort run reported 284.283 ms for that method.

These captures each contain one Unity Profiler frame aggregating all 60 simulated updates. The numbers are cumulative Deep Profile timings, not normal gameplay frame latency. Deep Profile adds substantial overhead; use it to locate hotspots, not as a gameplay timing estimate.

Reports:
- Before wall-check change: `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-045417-report.md`
- After wall-check change: `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-051041-report.md`
- Allocation export before in-place sort: `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-052448-gc-alloc-report.md`
- In-place-sort profile and allocation export: `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-053533-report.md` and `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-053533-gc-alloc-report.md`
- No-sort experiment: `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-053726-report.md`
- Five-second all-heapsort baseline: `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-055230-report.md`
- Five-second hybrid-sort profile: `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-055540-report.md`
- Separate stationary hybrid-sort run: `obj\liquid-simulation-profiling\water-bottle-200-drops-idle-20261209-060028-report.md` (accounting passed; 200 drops / 400 ml)
- Coarse wall-grid profile: `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-090246-report.md`
- Per-cell wall-segment experiment profiles: `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-093810-report.md` and `obj\liquid-simulation-profiling\water-bottle-200-drops-drag-left-20261209-095443-report.md` (experiment later reverted)
- One-second idle profile with per-cell wall-segment experiment: `obj\liquid-simulation-profiling\water-bottle-200-drops-idle-20261209-094703-report.md` (accounting passed; experiment later reverted)

The outside-drop and square-container movement diagnostics passed. `container-pose-carries-drops` reports a 134.164 px/s velocity error; it reproduced with the original all-container checks, so it is a pre-existing failure. The idle profiling script also needed `LiquidSimulation.DensitySwaps.cs` added to its temporary Unity source list before it could compile and generate its report.

## Current follow-up risk

The collision-grid cell-update calls remain disabled. Before treating collision timings as a gameplay optimization, restore or replace those updates and verify that collisions remain correct when a correction moves drops across cells.
