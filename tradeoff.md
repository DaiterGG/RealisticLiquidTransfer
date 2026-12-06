# Liquid Simulation Optimization Trade-offs

**History reviewed:** 2026-12-05 to 2026-12-06
**Current branch state:** `master` at `c978093`

This document summarizes the performance-related changes and experiments in the reviewed history. Deep Profile timings are useful for comparing hotspots, but are not representative of ordinary runtime performance.

## Retained optimizations

### Spatial grid for drop collisions — `33b6f2c`

Replaced a broad pairwise collision scan with a uniform grid. Drops are grouped by container membership, and each drop searches only nearby cells for candidate pairs. Exact radius and distance checks still decide whether drops overlap.

**Trade-off:** The grid and candidate collection add bookkeeping and memory, and correctness depends on finding every potentially overlapping pair. Pair corrections can move drops between cells, so the grid needs to stay current during a pass. The original implementation updated both drops' grid cells after resolving a pair; those calls were later commented out in `4dd0275` and remain disabled at the current revision. That makes the index stale after corrections and can miss later collision candidates. Liquid accounting passing does not establish collision correctness.

### Cached drop radii and grid sizing — `a254569`, `825b5ea`, `bb012a1`

Cached each drop's radius alongside its volume, routed volume changes through `SetDropVolume`, and used direct cached-radius reads in hot loops. The simulation also tracks the largest seeded drop radius to size the collision grid conservatively.

**Trade-off:** This avoids repeated square-root and radius derivation work, but adds memory and a cache invariant: every volume change must update the corresponding radius. A runtime change to the base radius must refresh active cached radii. Conservative sizing from the largest seeded radius can also make grid cells larger than necessary for smaller drops.

### Wall-crossing proximity grid — `c730df8`, refined by `a6006cf`

Added a wall-to-grid lookup so wall-crossing resolution visits drops in cells near container and funnel walls rather than scanning every drop. The wall grid reuses collision-grid dimensions and is cached until the grid changes or a container moves. The follow-up removed extra proximity padding.

**Trade-off:** This reduces unnecessary wall checks but adds cache invalidation and spatial-index complexity. Removing padding reduces candidate work, but makes boundary coverage more dependent on the segment-to-cell traversal being correct. The full-scan implementation was retained as a fallback when the collision grid is unavailable.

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

## Profiling evidence and interpretation

The one-second stationary 200-drop Deep Profile run passed its accounting check (200 drops / 400 ml). `ResolveDropCollisions()` was the top reported self-time hotspot at 80.533 ms (38.79% of mod self time). Deep Profile adds substantial overhead, so use this to locate hotspots, not as a gameplay timing estimate.

Report: `obj\liquid-simulation-profiling\water-bottle-200-drops-idle-20261206-073623-report.md`

## Current follow-up risk

The collision-grid cell-update calls remain disabled. Before treating collision timings as a gameplay optimization, restore or replace those updates and verify that collisions remain correct when a correction moves drops across cells.
