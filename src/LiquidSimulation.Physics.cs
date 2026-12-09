using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
    private readonly struct CachedWallSegment
    {
        internal CachedWallSegment(
            Vector2 start,
            Vector2 delta,
            float lengthSquared,
            int containerIndex)
        {
            Start = start;
            Delta = delta;
            LengthSquared = lengthSquared;
            ContainerIndex = containerIndex;
        }

        internal Vector2 Start { get; }
        internal Vector2 Delta { get; }
        internal float LengthSquared { get; }
        internal int ContainerIndex { get; }
    }

    private const int DropCollisionGroupCount = 3;
    private const int DropCollisionInsertionSortThreshold = 16;
    private const int MinimumDropCollisionGridDimension = 3;
    private const int WallConstraintSubcellsPerAxis = 3;
    private const float DropVelocityContactMargin = 0.5f;
    private readonly byte[] frameStartContainerMemberships = new byte[MaximumDrops];
    private readonly Vector2[] frameStartPositions = new Vector2[MaximumDrops];
    // Keep carried positions separate because previousPositions starts ordinary physics motion afterward.
    private readonly Vector2[] containerMovementStartPositions = new Vector2[MaximumDrops];
    private readonly byte[] containerMovementAssignments = new byte[MaximumDrops];
    private readonly byte[] dropCollisionGroupByMembership = new byte[4];
    private readonly byte[] dropCollisionGroupByDrop = new byte[MaximumDrops];
    private readonly int[] dropCollisionIndices = new int[MaximumDrops];
    private readonly int[] dropCollisionGroupCounts = new int[DropCollisionGroupCount];
    private readonly int[] dropCollisionGroupOffsets = new int[DropCollisionGroupCount + 1];
    private readonly int[] dropCollisionGroupCursors = new int[DropCollisionGroupCount];
    private int[] dropCollisionGridHeads = Array.Empty<int>();
    private readonly int[] dropCollisionGridNext = new int[MaximumDrops];
    private readonly int[] dropCollisionGridPrevious = new int[MaximumDrops];
    private readonly int[] dropCollisionGridCellByDrop = new int[MaximumDrops];
    private readonly int[] dropCollisionCandidates = new int[MaximumDrops];
    private int[] wallSegmentCellHeads = Array.Empty<int>();
    private int[] wallSegmentCellEntrySegmentIndices = Array.Empty<int>();
    private int[] wallSegmentCellEntryNext = Array.Empty<int>();
    private CachedWallSegment[] cachedWallSegments = Array.Empty<CachedWallSegment>();
    private int[] wallSegmentVisitStamps = Array.Empty<int>();
    private int wallSegmentCount;
    private int wallSegmentCellEntryCount;
    private int wallSegmentVisitStamp;
    private long wallSegmentIntersectionCheckCount;
    private bool[] wallProximityCellFlags = Array.Empty<bool>();
    private int[] wallProximityCellIndices = Array.Empty<int>();
    private int wallProximityCellCount;
    private bool[] wallConstraintCellFlags = Array.Empty<bool>();
    private int[] wallConstraintCellIndices = Array.Empty<int>();
    private int wallConstraintCellCount;
    private float dropCollisionGridCellSize;
    private float dropCollisionGridOriginX;
    private float dropCollisionGridOriginY;
    private int dropCollisionGridColumns;
    private int dropCollisionGridRows;
    private float wallProximityGridCellSize;
    private float wallProximityGridOriginX;
    private float wallProximityGridOriginY;
    private int wallProximityGridColumns;
    private int wallProximityGridRows;
    private float wallConstraintGridCellSize;
    private float wallConstraintGridOriginX;
    private float wallConstraintGridOriginY;
    private int wallConstraintGridColumns;
    private int wallConstraintGridRows;
    private bool dropCollisionGridBuilt;
    private bool wallProximityGridCacheValid;
    private bool wallConstraintGridCacheValid;
    private bool sweptOpeningChecked;
    private bool geometryCorrectionNeeded;
    internal long WallSegmentIntersectionCheckCount => wallSegmentIntersectionCheckCount;

    internal void Tick(float deltaTime)
    {
        deltaTime = Mathf.Clamp(deltaTime, 0f, 0.1f);
        var shouldReturn = false;
        HandleDebugFrozenTick(ref shouldReturn);
        if (shouldReturn)
        {
            return;
        }

        containerAmountState.DecayInflow(deltaTime);

        for (var drop = 0; drop < count; drop++)
        {
            frameStartPositions[drop] = positions[drop];
            frameStartContainerMemberships[drop] = containerMemberships[drop];
        }
        foreach (var container in containers)
        {
            container.BeginFrame();
        }
        sweptOpeningChecked = false;
        geometryCorrectionNeeded = false;

        velocityRampElapsed = Mathf.Min(
            VelocityRampDuration,
            velocityRampElapsed + deltaTime);
        var stepped = false;
        simulationTime = Mathf.Min(simulationTime + deltaTime, FixedStep * 3f);
        if (simulationTime >= FixedStep)
        {
            Step(FixedStep);
            simulationTime -= FixedStep;
            stepped = true;
        }

        if (geometryCorrectionNeeded)
        {
            CorrectDropMembershipPositions();
        }

        ReconcileDropAssignments();
        RemoveOffscreenDrops();
        if (stepped)
        {
            foreach (var container in containers)
            {
                container.CommitOpeningMotion();
            }
        }

        ReportDebugSimulation(deltaTime);

        if (graphicsDirty && !headless)
        {
            UpdateGraphics();
        }

        if (!headless)
        {
            UpdateBubbleGraphics();
        }
    }

    private void Step(float deltaTime)
    {
        AdvanceDensitySwaps(deltaTime);
        dropCollisionGridBuilt = false;
        foreach (var container in containers)
        {
            container.RefreshBoundaries();
            // if (container.HasMovedThisFrame || container.FirstStoppedFrame)
            geometryCorrectionNeeded = true;
        }

        BuildDropCollisionGroups();
        ApplyContainerPoseChanges();
        // Check the saved carry segment before previousPositions is set to the post-carry position below.
        ResolveContainerMovementOpeningCrossings();
        CancelUnsupportedDensitySwaps();

        // These groups remain based on pre-movement memberships for this pass and rebuild next
        // physics frame. This one-frame staleness may affect cosmetic cases where drop collisions
        // push a drop slightly through a wall, but it does not affect membership or accounting.
        var velocityRampRatio = Mathf.Lerp(
            0f,
            1f,
            Mathf.Clamp01(velocityRampElapsed / VelocityRampDuration));
        for (var i = 0; i < count; i++)
        {
            previousPositions[i] = positions[i];
            if (IsDensitySwapActive(i))
            {
                velocities[i] = Vector2.zero;
                continue;
            }

            velocities[i].y -= Gravity * GravityMultiplier * deltaTime;
            velocities[i] *= velocityRampRatio;
            velocities[i] *= DropDamping;
            positions[i] += velocities[i] * deltaTime;
        }

        for (var pass = 0; pass < dropCollisionPasses; pass++)
        {
            ResolveDropCollisions(pass == 0);
            if (pass == 0 || pass == dropCollisionPasses - 1)
            {
                ConstrainDropPositionsToContainerWalls();
                ConstrainDropPositionsToFunnelWalls();
                ConstrainDropPositionsBelowSyringePistons();
            }
        }

        ResolveFunnelWallCrossings();

        for (var drop = 0; drop < count; drop++)
        {
            if (IsDensitySwapActive(drop))
            {
                velocities[drop] = Vector2.zero;
                continue;
            }

            velocities[drop] = (positions[drop] - previousPositions[drop]) / deltaTime;
        }

        ResolveDropContactVelocities();
        ResolveOpeningCrossings();
        ResolveSweptOpeningCrossings();
        TryStartDensitySwaps();
    }

    private void ConstrainDropPositionsBelowSyringePistons()
    {
        for (var drop = 0; drop < count; drop++)
        {
            var assignment = GetContainerAssignment(containerMemberships[drop]);
            if (assignment == 0)
            {
                continue;
            }

            var containerIndex = assignment - 1;
            var pistonLocalY = syringePistonLocalY[containerIndex];
            if (float.IsNaN(pistonLocalY)
                || !containers[containerIndex].TryConstrainBelowPiston(
                    positions[drop],
                    pistonLocalY,
                    dropRadii[drop],
                    out var correctedPosition))
            {
                continue;
            }

            positions[drop] = correctedPosition;
        }
    }

    private void ResolveDropContactVelocities()
    {
        if (count < 2)
        {
            return;
        }

        BuildDropCollisionGrid();
        for (var first = 0; first < count - 1; first++)
        {
            var group = dropCollisionGroupByDrop[first];
            var candidateCount = CollectDropCollisionCandidates(
                first,
                group,
                first,
                cellRadius: 2);
            if (candidateCount > 1)
            {
                SortDropCollisionCandidates(candidateCount);
            }
            for (var candidateIndex = 0;
                candidateIndex < candidateCount;
                candidateIndex++)
            {
                var second = dropCollisionCandidates[candidateIndex];
                var difference = positions[second] - positions[first];
                var minimumDistance = dropRadii[first]
                    + dropRadii[second]
                    + DropVelocityContactMargin;
                var distanceSquared = difference.sqrMagnitude;
                if (distanceSquared > minimumDistance * minimumDistance)
                {
                    continue;
                }

                var distance = Mathf.Sqrt(distanceSquared);
                var normal = distance > 0.0001f
                    ? difference / distance
                    : Vector2.right;
                var relativeVelocity = velocities[second] - velocities[first];
                var approachSpeed = Vector2.Dot(relativeVelocity, normal);
                if (approachSpeed >= 0f)
                {
                    continue;
                }

                var inverseMassFirst = IsDensitySwapActive(first)
                    ? 0f
                    : GetDropInverseDensity(first);
                var inverseMassSecond = IsDensitySwapActive(second)
                    ? 0f
                    : GetDropInverseDensity(second);
                var inverseMassSum = inverseMassFirst + inverseMassSecond;
                if (inverseMassSum <= 0f)
                {
                    continue;
                }

                var impulse = -approachSpeed / inverseMassSum;
                velocities[first] -= normal * impulse * inverseMassFirst;
                velocities[second] += normal * impulse * inverseMassSecond;
            }
        }
    }

    private void ApplyContainerPoseChanges()
    {
        var firstContainerMoved = containers[0].HasUnappliedPhysicsPose;
        var secondContainerMoved = containers[1].HasUnappliedPhysicsPose;
        for (var drop = 0; drop < count; drop++)
        {
            containerMovementAssignments[drop] = 0;
            var memberships = containerMemberships[drop];
            var assignment = memberships < dropCollisionGroupByMembership.Length
                ? dropCollisionGroupByMembership[memberships]
                : (byte)0;
            if (assignment == 0)
            {
                continue;
            }

            var container = containers[assignment - 1];
            var containerMoved = assignment == 1
                ? firstContainerMoved
                : secondContainerMoved;
            if (!containerMoved)
            {
                continue;
            }

            var previousPosition = positions[drop];
            var currentPosition =
                container.TransformPointFromPreviousPhysicsPose(previousPosition);
            containerMovementStartPositions[drop] = previousPosition;
            containerMovementAssignments[drop] = assignment;
            positions[drop] = currentPosition;
            frameStartPositions[drop] = currentPosition;
        }

        foreach (var container in containers)
        {
            container.CommitPhysicsPose();
        }
    }

    private void ResolveContainerMovementOpeningCrossings()
    {
        // Container-carried motion can cross the other nested container's opening before the
        // normal physics segment starts, so preserve and test that path separately.
        var subContainerIndex = GetSubContainerIndex();
        if (subContainerIndex < 0)
        {
            // Non-nested minigames keep their existing movement and opening-crossing behavior.
            return;
        }

        var dominantContainerIndex = 1 - subContainerIndex;
        for (var drop = 0; drop < count; drop++)
        {
            if (containerMovementAssignments[drop] == 0)
            {
                continue;
            }

            var sourceContainerIndex = containerMovementAssignments[drop] - 1;
            // Dual membership resolves to the sub-container as the carrier, so only the
            // dominant opening is tested; a dominant-only drop tests only the sub opening.
            var otherContainerIndex = sourceContainerIndex == subContainerIndex
                ? dominantContainerIndex
                : sourceContainerIndex == dominantContainerIndex
                    ? subContainerIndex
                    : -1;
            if (otherContainerIndex < 0)
            {
                continue;
            }

            var start = containerMovementStartPositions[drop];
            var end = positions[drop];
            // This intentionally checks the carry segment once against the other container's
            // current opening, without swept-opening or wall-collision handling.
            if (!containers[otherContainerIndex].TryGetOpeningCrossing(
                start,
                end,
                out _,
                out var insideDirection))
            {
                continue;
            }

            var membership = (byte)(1 << otherContainerIndex);
            if (Vector2.Dot(end - start, insideDirection) > 0f)
            {
                containerMemberships[drop] |= membership;
            }
            else
            {
                containerMemberships[drop] &= (byte)~membership;
            }

            RefreshDebugDropColor(drop);
        }
    }

    private void BuildDropCollisionGroups()
    {
        Array.Clear(dropCollisionGroupCounts, 0, dropCollisionGroupCounts.Length);
        for (var membership = 0; membership < dropCollisionGroupByMembership.Length; membership++)
        {
            dropCollisionGroupByMembership[membership] =
                GetContainerAssignment((byte)membership);
        }

        for (var drop = 0; drop < count; drop++)
        {
            var memberships = containerMemberships[drop];
            var group = memberships < dropCollisionGroupByMembership.Length
                ? dropCollisionGroupByMembership[memberships]
                : (byte)0;
            dropCollisionGroupByDrop[drop] = group;
            dropCollisionGroupCounts[group]++;
        }

        dropCollisionGroupOffsets[0] = 0;
        for (var group = 0; group < DropCollisionGroupCount; group++)
        {
            dropCollisionGroupOffsets[group + 1] =
                dropCollisionGroupOffsets[group] + dropCollisionGroupCounts[group];
            dropCollisionGroupCursors[group] = dropCollisionGroupOffsets[group];
        }

        for (var drop = 0; drop < count; drop++)
        {
            var memberships = containerMemberships[drop];
            var group = memberships < dropCollisionGroupByMembership.Length
                ? dropCollisionGroupByMembership[memberships]
                : (byte)0;
            dropCollisionIndices[dropCollisionGroupCursors[group]++] = drop;
        }
    }

    private void ResolveDropCollisions(bool reportSplashCollisions)
    {
        BuildDropCollisionGrid();

        // Assignment buckets can suppress collisions between drops touching opposite sides of a rim.
        for (var group = 0; group < DropCollisionGroupCount; group++)
        {
            var groupStart = dropCollisionGroupOffsets[group];
            var groupEnd = dropCollisionGroupOffsets[group + 1];
            for (var firstIndex = groupStart; firstIndex < groupEnd - 1; firstIndex++)
            {
                var first = dropCollisionIndices[firstIndex];
                var firstRadius = dropRadii[first];
                var previousSecond = first;
                while (true)
                {
                    // Corrections can move either drop into new cells, so refresh later
                    // candidates after each resolved pair while keeping pair order stable.
                    var candidateCount = CollectDropCollisionCandidates(
                        first,
                        group,
                        previousSecond);
                    if (candidateCount == 0)
                    {
                        break;
                    }

                    if (candidateCount > 1)
                    {
                        SortDropCollisionCandidates(candidateCount);
                    }
                    var resolvedCollision = false;
                    for (var candidateIndex = 0;
                        candidateIndex < candidateCount;
                        candidateIndex++)
                    {
                        var second = dropCollisionCandidates[candidateIndex];
                        var delta = positions[second] - positions[first];
                        var minimumDistance = firstRadius + dropRadii[second];
                        var distanceSquared = delta.sqrMagnitude;
                        if (distanceSquared >= minimumDistance * minimumDistance)
                        {
                            continue;
                        }

                        var distance = Mathf.Sqrt(distanceSquared);
                        Vector2 normal;
                        if (distanceSquared < 0.0001f)
                        {
                            normal = Vector2.right;
                        }
                        else
                        {
                            normal = delta / distance;
                        }

                        var firstIsSwapActive = IsDensitySwapActive(first);
                        var secondIsSwapActive = IsDensitySwapActive(second);
                        var inverseMassFirst = firstIsSwapActive
                            ? 0f
                            : GetDropInverseDensity(first);
                        var inverseMassSecond = secondIsSwapActive
                            ? 0f
                            : GetDropInverseDensity(second);
                        var inverseMassSum = inverseMassFirst + inverseMassSecond;
                        if (inverseMassSum <= 0f)
                        {
                            previousSecond = second;
                            continue;
                        }

                        if (firstIsSwapActive || secondIsSwapActive)
                        {
                            densitySwapCollisionCount++;
                        }

                        var relativeVelocity = velocities[second] - velocities[first];
                        var approachSpeed = Vector2.Dot(relativeVelocity, normal);
                        if (reportSplashCollisions && approachSpeed < 0f)
                        {
                            HighSpeedDropCollisionDetected?.Invoke(-approachSpeed);
                        }

                        var overlap = minimumDistance - distance;
                        var correction = overlap / inverseMassSum;
                        positions[first] -= normal * correction * inverseMassFirst;
                        positions[second] += normal * correction * inverseMassSecond;

                        if (approachSpeed < 0f)
                        {
                            var impulse = -(1f + DropRestitution) * approachSpeed
                                / inverseMassSum;
                            velocities[first] -= normal * impulse * inverseMassFirst;
                            velocities[second] += normal * impulse * inverseMassSecond;
                        }

                        // UpdateDropCollisionGridCell(first);
                        // UpdateDropCollisionGridCell(second);
                        previousSecond = second;
                        resolvedCollision = true;
                        break;
                    }

                    if (!resolvedCollision)
                    {
                        break;
                    }
                }
            }
        }
    }

    private void BuildDropCollisionGrid()
    {
        var maximumRadius = Mathf.Max(biggestDropSize, dropRadius);
        for (var drop = 0; drop < count; drop++)
        {
            maximumRadius = Mathf.Max(maximumRadius, dropRadii[drop]);
        }

        // A cell spans the largest possible pair distance; colliding centers must be
        // in the same or an adjacent cell on each axis.
        dropCollisionGridCellSize = Mathf.Max(maximumRadius * 2f, 0.01f);
        dropCollisionGridOriginX = minimumScreenX - dropCollisionGridCellSize;
        dropCollisionGridOriginY = minimumScreenY - dropCollisionGridCellSize;
        dropCollisionGridColumns = Mathf.Max(
            MinimumDropCollisionGridDimension,
            Mathf.CeilToInt((maximumScreenX - minimumScreenX) / dropCollisionGridCellSize) + 2);
        dropCollisionGridRows = Mathf.Max(
            MinimumDropCollisionGridDimension,
            Mathf.CeilToInt((maximumScreenY - minimumScreenY) / dropCollisionGridCellSize) + 2);
        var cellCount = dropCollisionGridColumns * dropCollisionGridRows;
        if (dropCollisionGridHeads.Length < cellCount)
        {
            Array.Resize(ref dropCollisionGridHeads, cellCount);
        }

        Array.Clear(dropCollisionGridHeads, 0, cellCount);
        for (var drop = 0; drop < count; drop++)
        {
            var cell = GetDropCollisionGridCell(positions[drop]);
            InsertDropIntoCollisionGrid(drop, cell);
        }

        dropCollisionGridBuilt = true;
    }

    private int CollectDropCollisionCandidates(
        int first,
        int group,
        int previousSecond,
        int cellRadius = 1)
    {
        var firstCell = dropCollisionGridCellByDrop[first];
        var firstCellX = firstCell % dropCollisionGridColumns;
        var firstCellY = firstCell / dropCollisionGridColumns;
        var minimumCellX = Mathf.Max(0, firstCellX - cellRadius);
        var maximumCellX = Mathf.Min(dropCollisionGridColumns - 1, firstCellX + cellRadius);
        var minimumCellY = Mathf.Max(0, firstCellY - cellRadius);
        var maximumCellY = Mathf.Min(dropCollisionGridRows - 1, firstCellY + cellRadius);
        var candidateCount = 0;
        for (var cellY = minimumCellY; cellY <= maximumCellY; cellY++)
        {
            for (var cellX = minimumCellX; cellX <= maximumCellX; cellX++)
            {
                var cell = cellY * dropCollisionGridColumns + cellX;
                for (var candidate = dropCollisionGridHeads[cell] - 1;
                    candidate >= 0;
                    candidate = dropCollisionGridNext[candidate])
                {
                    if (candidate > previousSecond
                        && dropCollisionGroupByDrop[candidate] == group)
                    {
                        dropCollisionCandidates[candidateCount++] = candidate;
                    }
                }
            }
        }

        return candidateCount;
    }

    private void SortDropCollisionCandidates(int candidateCount)
    {
        if (candidateCount <= DropCollisionInsertionSortThreshold)
        {
            for (var index = 1; index < candidateCount; index++)
            {
                var candidate = dropCollisionCandidates[index];
                var previousIndex = index - 1;
                while (previousIndex >= 0
                    && dropCollisionCandidates[previousIndex] > candidate)
                {
                    dropCollisionCandidates[previousIndex + 1] =
                        dropCollisionCandidates[previousIndex];
                    previousIndex--;
                }

                dropCollisionCandidates[previousIndex + 1] = candidate;
            }

            return;
        }

        for (var root = candidateCount / 2 - 1; root >= 0; root--)
        {
            SiftDownDropCollisionCandidates(root, candidateCount);
        }

        for (var end = candidateCount - 1; end > 0; end--)
        {
            var candidate = dropCollisionCandidates[end];
            dropCollisionCandidates[end] = dropCollisionCandidates[0];
            dropCollisionCandidates[0] = candidate;
            SiftDownDropCollisionCandidates(0, end);
        }
    }

    private void SiftDownDropCollisionCandidates(int root, int length)
    {
        while (root < length / 2)
        {
            var child = root * 2 + 1;
            if (child + 1 < length
                && dropCollisionCandidates[child + 1] > dropCollisionCandidates[child])
            {
                child++;
            }

            if (dropCollisionCandidates[root] >= dropCollisionCandidates[child])
            {
                return;
            }

            var candidate = dropCollisionCandidates[root];
            dropCollisionCandidates[root] = dropCollisionCandidates[child];
            dropCollisionCandidates[child] = candidate;
            root = child;
        }
    }

    private void UpdateDropCollisionGridCell(int drop)
    {
        var newCell = GetDropCollisionGridCell(positions[drop]);
        var previousCell = dropCollisionGridCellByDrop[drop];
        if (newCell == previousCell)
        {
            return;
        }

        RemoveDropFromCollisionGrid(drop, previousCell);
        InsertDropIntoCollisionGrid(drop, newCell);
    }

    private int GetDropCollisionGridCell(Vector2 position)
    {
        var cellX = Mathf.Clamp(
            Mathf.FloorToInt((position.x - dropCollisionGridOriginX) / dropCollisionGridCellSize),
            0,
            dropCollisionGridColumns - 1);
        var cellY = Mathf.Clamp(
            Mathf.FloorToInt((position.y - dropCollisionGridOriginY) / dropCollisionGridCellSize),
            0,
            dropCollisionGridRows - 1);
        return cellY * dropCollisionGridColumns + cellX;
    }

    private void InsertDropIntoCollisionGrid(int drop, int cell)
    {
        var previousHead = dropCollisionGridHeads[cell] - 1;
        dropCollisionGridCellByDrop[drop] = cell;
        dropCollisionGridPrevious[drop] = -1;
        dropCollisionGridNext[drop] = previousHead;
        if (previousHead >= 0)
        {
            dropCollisionGridPrevious[previousHead] = drop;
        }

        dropCollisionGridHeads[cell] = drop + 1;
    }

    private void RemoveDropFromCollisionGrid(int drop, int cell)
    {
        var previous = dropCollisionGridPrevious[drop];
        var next = dropCollisionGridNext[drop];
        if (previous < 0)
        {
            dropCollisionGridHeads[cell] = next + 1;
        }
        else
        {
            dropCollisionGridNext[previous] = next;
        }

        if (next >= 0)
        {
            dropCollisionGridPrevious[next] = previous;
        }
    }

    private float GetDropDensity(int drop)
    {
        if (dropDensityCacheValid[drop])
        {
            return dropDensityCache[drop];
        }

        var amount = 0f;
        var weightedDensity = 0f;
        var unit = dropUnitHeads[drop];
        for (var member = 0; member < dropVolumes[drop] && unit >= 0; member++)
        {
            for (var component = unitComponentHeads[unit];
                component >= 0;
                component = componentNext[component])
            {
                var type = componentTypeIndices[component];
                var componentAmount = Mathf.Max(0f, componentAmounts[component]);
                amount += componentAmount;
                weightedDensity += componentAmount
                    * liquidTypeDensities[Mathf.Clamp(type, 0, liquidTypeDensities.Length - 1)];
            }

            unit = unitNext[unit];
        }

        var density = amount > 0f
            ? weightedDensity / amount
            : LiquidDensityCatalog.DefaultDensity;
        dropDensityCache[drop] = density;
        dropInverseDensityCache[drop] = 1f / Mathf.Max(0.01f, density);
        dropDensityCacheValid[drop] = true;
        return density;
    }

    private float GetDropInverseDensity(int drop)
    {
        if (!dropDensityCacheValid[drop])
        {
            GetDropDensity(drop);
        }

        return dropInverseDensityCache[drop];
    }

    private void ResolveContainerWallCrossings()
    {
        if (count == 0)
        {
            return;
        }

        if (!dropCollisionGridBuilt)
        {
            for (var drop = 0; drop < count; drop++)
            {
                ResolveDropWallCrossing(drop);
            }

            return;
        }

        BuildWallProximityGridIfNeeded();
        for (var cellIndex = 0; cellIndex < wallProximityCellCount; cellIndex++)
        {
            var cell = wallProximityCellIndices[cellIndex];
            for (var drop = dropCollisionGridHeads[cell] - 1;
                drop >= 0;
                drop = dropCollisionGridNext[drop])
            {
                ResolveDropWallCrossing(drop);
            }
        }
    }

    // Retained as the previous full-scan implementation; intentionally unused.
    private void ResolveContainerWallCrossingsLegacy()
    {
        for (var drop = 0; drop < count; drop++)
        {
            ResolveDropWallCrossing(drop);
        }
    }

    private bool BuildWallProximityGridIfNeeded()
    {
        var rebuild = !wallProximityGridCacheValid
            || wallProximityGridCellSize != dropCollisionGridCellSize
            || wallProximityGridOriginX != dropCollisionGridOriginX
            || wallProximityGridOriginY != dropCollisionGridOriginY
            || wallProximityGridColumns != dropCollisionGridColumns
            || wallProximityGridRows != dropCollisionGridRows;
        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            if (containers[containerIndex].HasMovedThisFrame)
            {
                rebuild = true;
                break;
            }
        }

        if (!rebuild)
        {
            return false;
        }

        var cellCount = dropCollisionGridColumns * dropCollisionGridRows;
        if (wallProximityCellFlags.Length < cellCount)
        {
            Array.Resize(ref wallProximityCellFlags, cellCount);
            Array.Resize(ref wallProximityCellIndices, cellCount);
        }
        if (wallSegmentCellHeads.Length < cellCount)
        {
            Array.Resize(ref wallSegmentCellHeads, cellCount);
        }

        Array.Clear(wallProximityCellFlags, 0, cellCount);
        Array.Clear(wallSegmentCellHeads, 0, cellCount);
        wallProximityCellCount = 0;
        wallSegmentCount = 0;
        wallSegmentCellEntryCount = 0;
        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            var wall = containers[containerIndex].TransformedCenterWall;
            for (var point = 0; point + 1 < wall.Length; point++)
            {
                var start = wall[point];
                var end = wall[point + 1];
                var segmentIndex = CacheWallSegment(start, end, containerIndex);
                if (segmentIndex >= 0)
                {
                    AddWallSegmentToProximityGrid(start, end, segmentIndex);
                }
            }
        }

        wallProximityGridCellSize = dropCollisionGridCellSize;
        wallProximityGridOriginX = dropCollisionGridOriginX;
        wallProximityGridOriginY = dropCollisionGridOriginY;
        wallProximityGridColumns = dropCollisionGridColumns;
        wallProximityGridRows = dropCollisionGridRows;
        wallProximityGridCacheValid = true;
        return true;
    }

    private int CacheWallSegment(Vector2 start, Vector2 end, int containerIndex)
    {
        var delta = end - start;
        var lengthSquared = delta.sqrMagnitude;
        if (lengthSquared <= Mathf.Epsilon)
        {
            return -1;
        }

        if (wallSegmentCount == cachedWallSegments.Length)
        {
            Array.Resize(
                ref cachedWallSegments,
                Math.Max(16, cachedWallSegments.Length * 2));
            Array.Resize(
                ref wallSegmentVisitStamps,
                cachedWallSegments.Length);
        }

        var segmentIndex = wallSegmentCount++;
        cachedWallSegments[segmentIndex] = new CachedWallSegment(
            start,
            delta,
            lengthSquared,
            containerIndex);
        return segmentIndex;
    }

    private void AddWallSegmentCellEntry(int cell, int segmentIndex)
    {
        if (wallSegmentCellEntryCount == wallSegmentCellEntrySegmentIndices.Length)
        {
            var capacity = Math.Max(64, wallSegmentCellEntrySegmentIndices.Length * 2);
            Array.Resize(ref wallSegmentCellEntrySegmentIndices, capacity);
            Array.Resize(ref wallSegmentCellEntryNext, capacity);
        }

        var entry = wallSegmentCellEntryCount++;
        wallSegmentCellEntrySegmentIndices[entry] = segmentIndex;
        wallSegmentCellEntryNext[entry] = wallSegmentCellHeads[cell] - 1;
        wallSegmentCellHeads[cell] = entry + 1;
    }

    private void BuildWallConstraintGridIfNeeded()
    {
        var wallGridRebuilt = BuildWallProximityGridIfNeeded();
        var cellSize = dropCollisionGridCellSize * WallConstraintSubcellsPerAxis;
        var columns = (dropCollisionGridColumns + WallConstraintSubcellsPerAxis - 1)
            / WallConstraintSubcellsPerAxis;
        var rows = (dropCollisionGridRows + WallConstraintSubcellsPerAxis - 1)
            / WallConstraintSubcellsPerAxis;
        var rebuild = wallGridRebuilt
            || !wallConstraintGridCacheValid
            || wallConstraintGridCellSize != cellSize
            || wallConstraintGridOriginX != dropCollisionGridOriginX
            || wallConstraintGridOriginY != dropCollisionGridOriginY
            || wallConstraintGridColumns != columns
            || wallConstraintGridRows != rows;
        if (!rebuild)
        {
            return;
        }

        var cellCount = columns * rows;
        if (wallConstraintCellFlags.Length < cellCount)
        {
            Array.Resize(ref wallConstraintCellFlags, cellCount);
            Array.Resize(ref wallConstraintCellIndices, cellCount);
        }

        Array.Clear(wallConstraintCellFlags, 0, cellCount);
        wallConstraintCellCount = 0;
        for (var proximityIndex = 0;
            proximityIndex < wallProximityCellCount;
            proximityIndex++)
        {
            var fineCell = wallProximityCellIndices[proximityIndex];
            var fineX = fineCell % dropCollisionGridColumns;
            var fineY = fineCell / dropCollisionGridColumns;
            var minimumFineX = Mathf.Max(0, fineX - 1);
            var maximumFineX = Mathf.Min(dropCollisionGridColumns - 1, fineX + 1);
            var minimumFineY = Mathf.Max(0, fineY - 1);
            var maximumFineY = Mathf.Min(dropCollisionGridRows - 1, fineY + 1);
            for (var candidateFineY = minimumFineY;
                candidateFineY <= maximumFineY;
                candidateFineY++)
            {
                for (var candidateFineX = minimumFineX;
                    candidateFineX <= maximumFineX;
                    candidateFineX++)
                {
                    AddWallConstraintCell(
                        candidateFineX / WallConstraintSubcellsPerAxis,
                        candidateFineY / WallConstraintSubcellsPerAxis,
                        columns);
                }
            }
        }

        wallConstraintGridCellSize = cellSize;
        wallConstraintGridOriginX = dropCollisionGridOriginX;
        wallConstraintGridOriginY = dropCollisionGridOriginY;
        wallConstraintGridColumns = columns;
        wallConstraintGridRows = rows;
        wallConstraintGridCacheValid = true;
    }

    private void AddWallConstraintCell(int cellX, int cellY, int columns)
    {
        var cell = cellY * columns + cellX;
        if (wallConstraintCellFlags[cell])
        {
            return;
        }

        wallConstraintCellFlags[cell] = true;
        wallConstraintCellIndices[wallConstraintCellCount++] = cell;
    }

    private void AddWallSegmentToProximityGrid(
        Vector2 start,
        Vector2 end,
        int wallSegmentIndex)
    {
        if (!TryClipWallSegmentToCollisionGrid(
                start,
                end,
                out var clippedStart,
                out var clippedEnd))
        {
            return;
        }

        var startGridX =
            (clippedStart.x - dropCollisionGridOriginX) / dropCollisionGridCellSize;
        var startGridY =
            (clippedStart.y - dropCollisionGridOriginY) / dropCollisionGridCellSize;
        var endGridX =
            (clippedEnd.x - dropCollisionGridOriginX) / dropCollisionGridCellSize;
        var endGridY =
            (clippedEnd.y - dropCollisionGridOriginY) / dropCollisionGridCellSize;
        var deltaX = endGridX - startGridX;
        var deltaY = endGridY - startGridY;
        var cellX = Mathf.Clamp(
            Mathf.FloorToInt(startGridX),
            0,
            dropCollisionGridColumns - 1);
        var cellY = Mathf.Clamp(
            Mathf.FloorToInt(startGridY),
            0,
            dropCollisionGridRows - 1);
        var endCellX = Mathf.Clamp(
            Mathf.FloorToInt(endGridX),
            0,
            dropCollisionGridColumns - 1);
        var endCellY = Mathf.Clamp(
            Mathf.FloorToInt(endGridY),
            0,
            dropCollisionGridRows - 1);
        var stepX = deltaX > 0f ? 1 : deltaX < 0f ? -1 : 0;
        var stepY = deltaY > 0f ? 1 : deltaY < 0f ? -1 : 0;
        var nextBoundaryX = stepX > 0 ? cellX + 1f : cellX;
        var nextBoundaryY = stepY > 0 ? cellY + 1f : cellY;
        var maximumFractionX = stepX == 0
            ? float.PositiveInfinity
            : (nextBoundaryX - startGridX) / deltaX;
        var maximumFractionY = stepY == 0
            ? float.PositiveInfinity
            : (nextBoundaryY - startGridY) / deltaY;
        var fractionStepX = stepX == 0
            ? float.PositiveInfinity
            : 1f / Mathf.Abs(deltaX);
        var fractionStepY = stepY == 0
            ? float.PositiveInfinity
            : 1f / Mathf.Abs(deltaY);
        var maximumSteps = dropCollisionGridColumns + dropCollisionGridRows + 2;

        for (var step = 0; step < maximumSteps; step++)
        {
            AddWallProximityCell(cellX, cellY);
            AddWallSegmentCellEntry(
                cellY * dropCollisionGridColumns + cellX,
                wallSegmentIndex);
            if (cellX == endCellX && cellY == endCellY)
            {
                break;
            }

            if (maximumFractionX < maximumFractionY)
            {
                cellX += stepX;
                maximumFractionX += fractionStepX;
            }
            else if (maximumFractionY < maximumFractionX)
            {
                cellY += stepY;
                maximumFractionY += fractionStepY;
            }
            else
            {
                cellX += stepX;
                cellY += stepY;
                maximumFractionX += fractionStepX;
                maximumFractionY += fractionStepY;
            }

            if ((uint)cellX >= dropCollisionGridColumns
                || (uint)cellY >= dropCollisionGridRows)
            {
                break;
            }
        }
    }

    private bool TryClipWallSegmentToCollisionGrid(
        Vector2 start,
        Vector2 end,
        out Vector2 clippedStart,
        out Vector2 clippedEnd)
    {
        var delta = end - start;
        var firstFraction = 0f;
        var lastFraction = 1f;
        var maximumX = dropCollisionGridOriginX
            + dropCollisionGridColumns * dropCollisionGridCellSize;
        var maximumY = dropCollisionGridOriginY
            + dropCollisionGridRows * dropCollisionGridCellSize;
        if (!ClipWallSegmentAxis(
                start.x,
                delta.x,
                dropCollisionGridOriginX,
                maximumX,
                ref firstFraction,
                ref lastFraction)
            || !ClipWallSegmentAxis(
                start.y,
                delta.y,
                dropCollisionGridOriginY,
                maximumY,
                ref firstFraction,
                ref lastFraction))
        {
            clippedStart = Vector2.zero;
            clippedEnd = Vector2.zero;
            return false;
        }

        clippedStart = start + delta * firstFraction;
        clippedEnd = start + delta * lastFraction;
        return true;
    }

    private static bool ClipWallSegmentAxis(
        float start,
        float delta,
        float minimum,
        float maximum,
        ref float firstFraction,
        ref float lastFraction)
    {
        if (Mathf.Abs(delta) <= Mathf.Epsilon)
        {
            return start >= minimum && start <= maximum;
        }

        var first = (minimum - start) / delta;
        var last = (maximum - start) / delta;
        if (first > last)
        {
            (first, last) = (last, first);
        }

        firstFraction = Mathf.Max(firstFraction, first);
        lastFraction = Mathf.Min(lastFraction, last);
        return firstFraction <= lastFraction;
    }

    private void AddWallProximityCell(int cellX, int cellY)
    {
        var cell = cellY * dropCollisionGridColumns + cellX;
        if (wallProximityCellFlags[cell])
        {
            return;
        }

        wallProximityCellFlags[cell] = true;
        wallProximityCellIndices[wallProximityCellCount++] = cell;
    }

    private void ResolveDropWallCrossing(int drop)
    {
        var start = previousPositions[drop];
        var end = positions[drop];
        var firstFraction = float.PositiveInfinity;
        var firstWallStart = Vector2.zero;
        var firstWallEnd = Vector2.zero;
        var firstWallContainerIndex = -1;
        var firstWallShouldBeInside = false;
        var found = false;

        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            var container = containers[containerIndex];
            if (!container.TryGetWallCrossing(
                    start,
                    end,
                    out var fraction,
                    out var wallStart,
                    out var wallEnd))
            {
                continue;
            }

            var shouldBeInside = (containerMemberships[drop] & (1 << containerIndex)) != 0;
            if (container.Contains(start) != shouldBeInside
                && container.Contains(end) == shouldBeInside)
            {
                continue;
            }

            if (fraction < firstFraction)
            {
                firstFraction = fraction;
                firstWallStart = wallStart;
                firstWallEnd = wallEnd;
                firstWallContainerIndex = containerIndex;
                firstWallShouldBeInside = shouldBeInside;
                found = true;
            }
        }

        if (funnelWallPoints != null)
        {
            for (var i = 0; i + 1 < funnelWallPoints.Length; i++)
            {
                if (TrySegmentIntersection(
                    start,
                    end,
                    funnelWallPoints[i],
                    funnelWallPoints[i + 1],
                    out var fraction)
                    && fraction < firstFraction)
                {
                    firstFraction = fraction;
                    firstWallStart = funnelWallPoints[i];
                    firstWallEnd = funnelWallPoints[i + 1];
                    firstWallContainerIndex = -1;
                    found = true;
                }
            }
        }

        if (!found)
        {
            return;
        }

        var movement = end - start;
        var movementLength = movement.magnitude;
        if (movementLength <= Mathf.Epsilon)
        {
            return;
        }

        var wall = firstWallEnd - firstWallStart;
        if (wall.sqrMagnitude <= Mathf.Epsilon)
        {
            return;
        }

        var recoveryNormal = new Vector2(-wall.y, wall.x).normalized;
        var sideReference = start;
        if (firstWallContainerIndex >= 0)
        {
            var container = containers[firstWallContainerIndex];
            if (container.Contains(sideReference) != firstWallShouldBeInside
                && container.Contains(end) == firstWallShouldBeInside)
            {
                sideReference = end;
            }
        }

        var side = Vector2.Dot(sideReference - firstWallStart, recoveryNormal);
        if (Mathf.Abs(side) <= 0.000001f)
        {
            side = -Vector2.Dot(end - firstWallStart, recoveryNormal);
        }

        if (side < 0f)
        {
            recoveryNormal = -recoveryNormal;
        }

        var crossingPosition = start + movement * firstFraction;
        var correctedPosition = crossingPosition + recoveryNormal * wallContactOffset;
        if (firstWallContainerIndex >= 0
            && containers[firstWallContainerIndex].Contains(correctedPosition)
                != firstWallShouldBeInside)
        {
            var oppositeNormal = -recoveryNormal;
            var oppositePosition = crossingPosition + oppositeNormal * wallContactOffset;
            if (containers[firstWallContainerIndex].Contains(oppositePosition)
                == firstWallShouldBeInside)
            {
                recoveryNormal = oppositeNormal;
                correctedPosition = oppositePosition;
            }
        }

        positions[drop] = correctedPosition;
        var velocityIntoWall = Vector2.Dot(velocities[drop], recoveryNormal);
        if (velocityIntoWall < 0f)
        {
            velocities[drop] -= recoveryNormal * velocityIntoWall;
        }

        velocities[drop] += recoveryNormal * wallRecoveryPushSpeed;
    }

    private void ResolveContainerWallCrossingsOriginal()
    {
        for (var drop = 0; drop < count; drop++)
        {
            var start = previousPositions[drop];
            var end = positions[drop];
            var firstFraction = float.PositiveInfinity;
            var firstWallStart = Vector2.zero;
            var firstWallEnd = Vector2.zero;
            var firstWallContainerIndex = -1;
            var firstWallShouldBeInside = false;
            var found = false;

            for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
            {
                var container = containers[containerIndex];
                if (!container.TryGetWallCrossing(
                        start,
                        end,
                        out var fraction,
                        out var wallStart,
                        out var wallEnd))
                {
                    continue;
                }

                var shouldBeInside = (containerMemberships[drop] & (1 << containerIndex)) != 0;
                if (container.Contains(start) != shouldBeInside
                    && container.Contains(end) == shouldBeInside)
                {
                    continue;
                }

                if (fraction < firstFraction)
                {
                    firstFraction = fraction;
                    firstWallStart = wallStart;
                    firstWallEnd = wallEnd;
                    firstWallContainerIndex = containerIndex;
                    firstWallShouldBeInside = shouldBeInside;
                    found = true;
                }
            }

            if (funnelWallPoints != null)
            {
                for (var i = 0; i + 1 < funnelWallPoints.Length; i++)
                {
                    if (TrySegmentIntersection(
                        start,
                        end,
                        funnelWallPoints[i],
                        funnelWallPoints[i + 1],
                        out var fraction)
                        && fraction < firstFraction)
                    {
                        firstFraction = fraction;
                        firstWallStart = funnelWallPoints[i];
                        firstWallEnd = funnelWallPoints[i + 1];
                        firstWallContainerIndex = -1;
                        found = true;
                    }
                }
            }

            if (!found)
            {
                continue;
            }

            var movement = end - start;
            var movementLength = movement.magnitude;
            if (movementLength <= Mathf.Epsilon)
            {
                continue;
            }

            var wall = firstWallEnd - firstWallStart;
            if (wall.sqrMagnitude <= Mathf.Epsilon)
            {
                continue;
            }

            var recoveryNormal = new Vector2(-wall.y, wall.x).normalized;
            var sideReference = start;
            if (firstWallContainerIndex >= 0)
            {
                var container = containers[firstWallContainerIndex];
                if (container.Contains(sideReference) != firstWallShouldBeInside
                    && container.Contains(end) == firstWallShouldBeInside)
                {
                    sideReference = end;
                }
            }

            var side = Vector2.Dot(sideReference - firstWallStart, recoveryNormal);
            if (Mathf.Abs(side) <= 0.000001f)
            {
                side = -Vector2.Dot(end - firstWallStart, recoveryNormal);
            }

            if (side < 0f)
            {
                recoveryNormal = -recoveryNormal;
            }

            var crossingPosition = start + movement * firstFraction;
            var correctedPosition = crossingPosition + recoveryNormal * wallContactOffset;
            if (firstWallContainerIndex >= 0
                && containers[firstWallContainerIndex].Contains(correctedPosition)
                    != firstWallShouldBeInside)
            {
                var oppositeNormal = -recoveryNormal;
                var oppositePosition = crossingPosition + oppositeNormal * wallContactOffset;
                if (containers[firstWallContainerIndex].Contains(oppositePosition)
                    == firstWallShouldBeInside)
                {
                    recoveryNormal = oppositeNormal;
                    correctedPosition = oppositePosition;
                }
            }

            positions[drop] = correctedPosition;
            var velocityIntoWall = Vector2.Dot(velocities[drop], recoveryNormal);
            if (velocityIntoWall < 0f)
            {
                velocities[drop] -= recoveryNormal * velocityIntoWall;
            }

            velocities[drop] += recoveryNormal * wallRecoveryPushSpeed;
        }
    }

    private void ResolveOpeningCrossings()
    {
        for (var drop = 0; drop < count; drop++)
        {
            var start = previousPositions[drop];
            var end = positions[drop];
            var movement = end - start;
            for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
            {
                if (!containers[containerIndex].TryGetOpeningCrossing(
                    start,
                    end,
                    out _,
                    out var insideDirection))
                {
                    continue;
                }

                var membership = (byte)(1 << containerIndex);
                if (Vector2.Dot(movement, insideDirection) > 0f)
                {
                    containerMemberships[drop] |= membership;
                }
                else
                {
                    containerMemberships[drop] &= (byte)~membership;
                }
                RefreshDebugDropColor(drop);
            }
        }
    }

    private void ResolveSweptOpeningCrossings()
    {
        if (sweptOpeningChecked)
        {
            return;
        }

        var moved = false;
        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            if (containers[containerIndex].HasMovedThisFrame)
            {
                moved = true;
                break;
            }
        }
        if (!moved)
        {
            sweptOpeningChecked = true;
            return;
        }

        for (var drop = 0; drop < count; drop++)
        {
            var previous = frameStartPositions[drop];
            for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
            {
                var container = containers[containerIndex];
                if (!container.HasMovedThisFrame
                    || !container.HasPreviousOpening
                    || !container.HasOpening)
                {
                    continue;
                }

                var swept = new[]
                {
                    container.PreviousOpeningStart,
                    container.PreviousOpeningEnd,
                    container.OpeningEnd,
                    container.OpeningStart
                };
                if (!ContainerShape.IsInsidePolygon(previous, swept))
                {
                    continue;
                }

                var midpoint = (container.OpeningStart + container.OpeningEnd) * 0.5f;
                var opening = container.OpeningEnd - container.OpeningStart;
                var inward = new Vector2(-opening.y, opening.x).normalized;
                var containerSide = (container.Center - midpoint).normalized;
                if (Vector2.Dot(containerSide, inward) < 0f)
                {
                    inward = -inward;
                }

                var side = Vector2.Dot(positions[drop] - midpoint, inward);
                var membership = (byte)(1 << containerIndex);
                if (side > 0f)
                {
                    containerMemberships[drop] |= membership;
                }
                else
                {
                    containerMemberships[drop] &= (byte)~membership;
                }
                RefreshDebugDropColor(drop);
            }
        }
        sweptOpeningChecked = true;
    }

    private void ConstrainDropPositionsToContainerWalls()
    {
        if (count == 0)
        {
            return;
        }

        var subContainerIndex = GetSubContainerIndex();
        for (var drop = 0; drop < count; drop++)
        {
            var radius = dropRadii[drop];
            var memberships = containerMemberships[drop];
            var assignment = GetContainerAssignment(memberships);
            var firstContainerIndex = assignment > 0 ? assignment - 1 : 0;
            var containerEndIndex = assignment > 0 ? assignment : containers.Length;
            for (var containerIndex = firstContainerIndex;
                containerIndex < containerEndIndex;
                containerIndex++)
            {
                var container = containers[containerIndex];
                if ((memberships & (1 << containerIndex)) == 0
                    && !container.Contains(positions[drop]))
                {
                    continue;
                }

                ConstrainDropAgainstInteriorWalls(
                    drop,
                    containerIndex,
                    assignment > 0 ? assignment : containerIndex + 1,
                    subContainerIndex,
                    radius);
            }
        }

        BuildDropCollisionGrid();
        BuildWallConstraintGridIfNeeded();
        for (var candidateCellIndex = 0;
            candidateCellIndex < wallConstraintCellCount;
            candidateCellIndex++)
        {
            var candidateCell = wallConstraintCellIndices[candidateCellIndex];
            var coarseX = candidateCell % wallConstraintGridColumns;
            var coarseY = candidateCell / wallConstraintGridColumns;
            var firstFineX = coarseX * WallConstraintSubcellsPerAxis;
            var firstFineY = coarseY * WallConstraintSubcellsPerAxis;
            for (var subY = 0; subY < WallConstraintSubcellsPerAxis; subY++)
            {
                var fineY = firstFineY + subY;
                if (fineY >= dropCollisionGridRows)
                {
                    break;
                }

                for (var subX = 0; subX < WallConstraintSubcellsPerAxis; subX++)
                {
                    var fineX = firstFineX + subX;
                    if (fineX >= dropCollisionGridColumns)
                    {
                        break;
                    }

                    var fineCell = fineY * dropCollisionGridColumns + fineX;
                    for (var drop = dropCollisionGridHeads[fineCell] - 1;
                        drop >= 0;
                        drop = dropCollisionGridNext[drop])
                    {
                        ConstrainDropAgainstContainerCenterWalls(drop);
                    }
                }
            }
        }
    }

    private void ConstrainDropAgainstContainerCenterWalls(int drop)
    {
        var radius = dropRadii[drop];
        var memberships = containerMemberships[drop];
        var assignment = GetContainerAssignment(memberships);
        var firstContainerIndex = assignment > 0 ? assignment - 1 : 0;
        var containerEndIndex = assignment > 0 ? assignment : containers.Length;

        for (var containerIndex = firstContainerIndex;
            containerIndex < containerEndIndex;
            containerIndex++)
        {
            var container = containers[containerIndex];
            var position = positions[drop];
            var hasMembership = (memberships & (1 << containerIndex)) != 0;
            var isInside = container.Contains(position);
            if (hasMembership != isInside)
            {
                continue;
            }

            var nearestDistanceSquared = float.PositiveInfinity;
            var nearestPoint = Vector2.zero;
            var nearestSegment = Vector2.zero;
            var radiusSquared = radius * radius;
            var fineCell = GetDropCollisionGridCell(position);
            var fineX = fineCell % dropCollisionGridColumns;
            var fineY = fineCell / dropCollisionGridColumns;
            var visitStamp = NextWallSegmentVisitStamp();
            var minimumFineX = Mathf.Max(0, fineX - 1);
            var maximumFineX = Mathf.Min(dropCollisionGridColumns - 1, fineX + 1);
            var minimumFineY = Mathf.Max(0, fineY - 1);
            var maximumFineY = Mathf.Min(dropCollisionGridRows - 1, fineY + 1);
            for (var candidateFineY = minimumFineY;
                candidateFineY <= maximumFineY;
                candidateFineY++)
            {
                for (var candidateFineX = minimumFineX;
                    candidateFineX <= maximumFineX;
                    candidateFineX++)
                {
                    var cell = candidateFineY * dropCollisionGridColumns + candidateFineX;
                    for (var entry = wallSegmentCellHeads[cell] - 1;
                        entry >= 0;
                        entry = wallSegmentCellEntryNext[entry])
                    {
                        var segmentIndex = wallSegmentCellEntrySegmentIndices[entry];
                        if (wallSegmentVisitStamps[segmentIndex] == visitStamp)
                        {
                            continue;
                        }

                        wallSegmentVisitStamps[segmentIndex] = visitStamp;
                        var wallSegment = cachedWallSegments[segmentIndex];
                        if (wallSegment.ContainerIndex != containerIndex)
                        {
                            continue;
                        }

#if LIQUID_TRANSFER_DIAGNOSTICS
                        wallSegmentIntersectionCheckCount++;
#endif
                        var amount = Mathf.Clamp01(
                            Vector2.Dot(position - wallSegment.Start, wallSegment.Delta)
                            / wallSegment.LengthSquared);
                        var candidate = wallSegment.Start + wallSegment.Delta * amount;
                        var distanceSquared = (position - candidate).sqrMagnitude;
                        if (distanceSquared < nearestDistanceSquared)
                        {
                            nearestDistanceSquared = distanceSquared;
                            nearestPoint = candidate;
                            nearestSegment = wallSegment.Delta;
                        }
                    }
                }
            }

            if (nearestDistanceSquared >= radiusSquared)
            {
                continue;
            }

            if (container.HasOpening
                && ((nearestPoint - container.OpeningStart).sqrMagnitude <= radius * radius
                    || (nearestPoint - container.OpeningEnd).sqrMagnitude <= radius * radius))
            {
                continue;
            }

            var normal = new Vector2(-nearestSegment.y, nearestSegment.x).normalized;
            if (!container.Contains(nearestPoint + normal * 0.1f))
            {
                normal = -normal;
            }
            if (!isInside)
            {
                normal = -normal;
            }

            var correctedPosition = nearestPoint + normal * (radius + wallContactOffset);
            if (isInside && !container.Contains(correctedPosition))
            {
                continue;
            }

            positions[drop] = correctedPosition;
            var velocityIntoWall = Vector2.Dot(velocities[drop], normal);
            if (velocityIntoWall < 0f)
            {
                velocities[drop] -= normal * velocityIntoWall;
                velocities[drop] *= 0.995f;
            }
        }
    }

    private int NextWallSegmentVisitStamp()
    {
        if (wallSegmentVisitStamp == int.MaxValue)
        {
            Array.Clear(wallSegmentVisitStamps, 0, wallSegmentCount);
            wallSegmentVisitStamp = 1;
        }
        else
        {
            wallSegmentVisitStamp++;
        }

        return wallSegmentVisitStamp;
    }

    private void ConstrainDropAgainstInteriorWalls(
        int drop,
        int containerIndex,
        int assignment,
        int subContainerIndex,
        float radius)
    {
        var container = containers[containerIndex];
        foreach (var wall in container.TransformedInteriorWalls)
        {
            if (wall.Length < 3)
            {
                continue;
            }

            var position = positions[drop];
            var insideWall = ContainerShape.IsInsidePolygon(position, wall);
            var movementStart = previousPositions[drop];
            var movement = position - movementStart;
            var movementLength = movement.magnitude;
            var crossingFraction = float.PositiveInfinity;
            var nearestDistanceSquared = float.PositiveInfinity;
            for (var point = 0; point < wall.Length; point++)
            {
                var start = wall[point];
                var end = wall[(point + 1) % wall.Length];
                var segment = end - start;
                var lengthSquared = segment.sqrMagnitude;
                if (lengthSquared <= Mathf.Epsilon)
                {
                    continue;
                }

                if (TrySegmentIntersection(
                        movementStart,
                        position,
                        start,
                        end,
                        out var intersectionFraction))
                {
                    crossingFraction = Mathf.Min(crossingFraction, intersectionFraction);
                }

                var amount = Mathf.Clamp01(
                    Vector2.Dot(position - start, segment) / lengthSquared);
                var nearestPoint = start + segment * amount;
                nearestDistanceSquared = Mathf.Min(
                    nearestDistanceSquared,
                    (position - nearestPoint).sqrMagnitude);
            }

            if (!insideWall
                && nearestDistanceSquared >= radius * radius
                && float.IsPositiveInfinity(crossingFraction))
            {
                continue;
            }

            var correctionOrigin = float.IsPositiveInfinity(crossingFraction)
                || movementLength <= Mathf.Epsilon
                ? position
                : movementStart + movement.normalized
                    * Mathf.Max(
                        0f,
                        crossingFraction * movementLength - radius - wallContactOffset);
            if (!TryGetNearestValidPosition(
                    correctionOrigin,
                    assignment,
                    subContainerIndex,
                    radius,
                    out var correctedPosition,
                    out var correctionDirection))
            {
                continue;
            }

            positions[drop] = correctedPosition;
            var collisionDirection = (correctedPosition - position).normalized;
            if (collisionDirection.sqrMagnitude <= Mathf.Epsilon)
            {
                collisionDirection = correctionDirection;
            }

            var velocityIntoWall = Vector2.Dot(velocities[drop], collisionDirection);
            if (velocityIntoWall < 0f)
            {
                velocities[drop] -= collisionDirection * velocityIntoWall;
                velocities[drop] *= 0.995f;
            }
        }
    }

    private void CorrectDropMembershipPositions()
    {
        for (var drop = 0; drop < count; drop++)
        {
            var assignment = GetContainerAssignment(containerMemberships[drop]);
            var subContainerIndex = GetSubContainerIndex();
            if (IsValidPositionForAssignment(positions[drop], assignment, subContainerIndex))
            {
                continue;
            }

            var original = positions[drop];
            var found = TryGetNearestValidPosition(
                original,
                assignment,
                subContainerIndex,
                dropRadii[drop],
                out var candidate,
                out var direction);
            if (!found)
            {
                continue;
            }

            positions[drop] = candidate;
            velocities[drop] = direction.normalized * wallRecoveryPushSpeed;

            for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
            {
                if (containers[containerIndex].TryGetOpeningCrossing(
                    original,
                    candidate,
                    out _,
                    out var insideDirection))
                {
                    var membership = (byte)(1 << containerIndex);
                    if (Vector2.Dot(candidate - original, insideDirection) > 0f)
                    {
                        containerMemberships[drop] |= membership;
                    }
                    else
                    {
                        containerMemberships[drop] &= (byte)~membership;
                    }
                }

                var container = containers[containerIndex];
                // if (container.HasMovedThisFrame && container.HasPreviousOpening && container.HasOpening)
                if (container.HasPreviousOpening
                    && container.HasOpening)
                {
                    var swept = new[]
                    {
                        container.PreviousOpeningStart,
                        container.PreviousOpeningEnd,
                        container.OpeningEnd,
                        container.OpeningStart
                    };
                    if (ContainerShape.IsInsidePolygon(
                        original,
                        swept))
                    {
                        var midpoint = (container.OpeningStart + container.OpeningEnd) * 0.5f;
                        var opening = container.OpeningEnd - container.OpeningStart;
                        var inward = new Vector2(-opening.y, opening.x).normalized;
                        var containerSide = (container.Center - midpoint).normalized;
                        if (Vector2.Dot(containerSide, inward) < 0f)
                        {
                            inward = -inward;
                        }

                        var membership = (byte)(1 << containerIndex);
                        if (Vector2.Dot(positions[drop] - midpoint, inward) > 0f)
                        {
                            containerMemberships[drop] |= membership;
                        }
                        else
                        {
                            containerMemberships[drop] &= (byte)~membership;
                        }
                    }
                }
            }

            RefreshDebugDropColor(drop);
        }
    }

    private bool IsValidPositionForAssignment(
        Vector2 position,
        int assignment,
        int subContainerIndex)
    {
        if (IsInsideAnyInteriorWall(position))
        {
            return false;
        }

        if (assignment == 0)
        {
            return !containers[0].Contains(position)
                && !containers[1].Contains(position);
        }

        var containerIndex = assignment - 1;
        if ((uint)containerIndex >= containers.Length
            || !containers[containerIndex].Contains(position))
        {
            return false;
        }

        var nonSubContainerIndex = subContainerIndex >= 0
            ? 1 - subContainerIndex
            : -1;
        // Outer-only membership must stay outside the nested container or it is misassigned.
        return containerIndex != nonSubContainerIndex
            || !containers[subContainerIndex].Contains(position);
    }

    private bool IsInsideAnyInteriorWall(Vector2 position)
    {
        foreach (var container in containers)
        {
            if (container.IsInsideInteriorWall(position))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryGetNearestValidPosition(
        Vector2 point,
        int assignment,
        int subContainerIndex,
        float radius,
        out Vector2 candidate,
        out Vector2 direction)
    {
        candidate = point;
        direction = Vector2.zero;
        for (var offsetPass = 0; offsetPass < 4; offsetPass++)
        {
            var bestDistanceSquared = float.PositiveInfinity;
            var bestCandidate = point;
            var offset = offsetPass == 0
                ? radius + 0.02f
                : offsetPass == 1
                    ? radius * 0.75f
                    : offsetPass == 2
                        ? radius * 0.5f
                        : 0.1f;
            for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
            {
                var container = containers[containerIndex];
                ConsiderNearestValidPositionOutline(
                    container.TransformedCenterWall,
                    point,
                    assignment,
                    subContainerIndex,
                    offset,
                    ref bestDistanceSquared,
                    ref bestCandidate);
                foreach (var interiorWall in container.TransformedInteriorWalls)
                {
                    ConsiderNearestValidPositionOutline(
                        interiorWall,
                        point,
                        assignment,
                        subContainerIndex,
                        offset,
                        ref bestDistanceSquared,
                        ref bestCandidate);
                }
            }

            if (bestDistanceSquared < float.PositiveInfinity)
            {
                candidate = bestCandidate;
                direction = (bestCandidate - point).normalized;
                return true;
            }
        }

        return false;
    }

    private void ConsiderNearestValidPositionOutline(
        Vector2[] outline,
        Vector2 point,
        int assignment,
        int subContainerIndex,
        float offset,
        ref float bestDistanceSquared,
        ref Vector2 bestCandidate)
    {
        if (outline.Length < 3)
        {
            return;
        }

        for (var i = 0; i < outline.Length; i++)
        {
            var start = outline[i];
            var segment = outline[(i + 1) % outline.Length] - start;
            var lengthSquared = segment.sqrMagnitude;
            if (lengthSquared <= Mathf.Epsilon)
            {
                continue;
            }

            var amount = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
            var closest = start + segment * amount;
            var normal = new Vector2(-segment.y, segment.x).normalized;
            for (var side = 0; side < 2; side++)
            {
                var candidateDirection = side == 0 ? normal : -normal;
                var candidatePosition = closest + candidateDirection * offset;
                if (!IsValidPositionForAssignment(
                        candidatePosition,
                        assignment,
                        subContainerIndex))
                {
                    continue;
                }

                var distanceSquared = (candidatePosition - point).sqrMagnitude;
                if (distanceSquared < bestDistanceSquared)
                {
                    bestCandidate = candidatePosition;
                    bestDistanceSquared = distanceSquared;
                }
            }
        }
    }

    private void ReconcileDropAssignments()
    {
        for (var drop = 0; drop < count; drop++)
        {
            var startingMemberships = frameStartContainerMemberships[drop];
            var startingAssignment = GetContainerAssignment(startingMemberships);
            var assignment = GetContainerAssignment(containerMemberships[drop]);

            if (startingAssignment != assignment)
            {
                Array.Clear(liquidTypeDeltaBuffer, 0, liquidTypeDeltaBuffer.Length);
                var liquidAmount = AccumulateLiquidTypeAmounts(
                    dropUnitHeads[drop],
                    dropVolumes[drop],
                    liquidTypeDeltaBuffer,
                    0);

                if (startingAssignment > 0)
                {
                    containerAmountState.Update(
                        startingAssignment - 1,
                        -dropVolumes[drop],
                        -liquidAmount,
                        liquidTypeDeltaBuffer,
                        -1f);
                }

                if (assignment > 0)
                {
                    containerAmountState.Update(
                        assignment - 1,
                        dropVolumes[drop],
                        liquidAmount,
                        liquidTypeDeltaBuffer,
                        1f);
                    containerAmountState.RecordInflow(assignment - 1, liquidAmount);
                }
            }
        }
    }

    private void RemoveOffscreenDrops()
    {
        var removedAny = false;
        for (var drop = 0; drop < count;)
        {
            if (!IsOutsideScreen(positions[drop], dropRadii[drop]))
            {
                drop++;
                continue;
            }

            var memberships = GetContainerMemberships(positions[drop]);
            if (memberships != 0)
            {
                drop++;
                continue;
            }

            var containerIndex = GetContainingContainerIndex(drop);
            if (containerIndex >= 0)
            {
                Array.Clear(liquidTypeDeltaBuffer, 0, liquidTypeDeltaBuffer.Length);
                var dropAmount = AccumulateLiquidTypeAmounts(
                    dropUnitHeads[drop],
                    dropVolumes[drop],
                    liquidTypeDeltaBuffer,
                    0);
                containerAmountState.Update(
                    containerIndex,
                    -dropVolumes[drop],
                    -dropAmount,
                    liquidTypeDeltaBuffer,
                    -1f);
            }

            RecordDebugOffscreenRemoval(
                dropIds[drop],
                positions[drop],
                velocities[drop],
                memberships,
                GetContainerAssignment(containerMemberships[drop]));
            totalLiquidUnits -= dropVolumes[drop];
            ReleaseDropLiquidUnits(drop);
            count--;
            ResetDensitySwapState(drop);
            if (drop != count)
            {
                positions[drop] = positions[count];
                previousPositions[drop] = previousPositions[count];
                velocities[drop] = velocities[count];
                dropIds[drop] = dropIds[count];
                SetDropVolume(drop, dropVolumes[count]);
                containerMemberships[drop] = containerMemberships[count];
                dropColors[drop] = dropColors[count];
                dropUnitHeads[drop] = dropUnitHeads[count];
                dropUnitTails[drop] = dropUnitTails[count];
                dropDensityCache[drop] = dropDensityCache[count];
                dropInverseDensityCache[drop] = dropInverseDensityCache[count];
                dropDensityCacheValid[drop] = dropDensityCacheValid[count];
                frameStartContainerMemberships[drop] =
                    frameStartContainerMemberships[count];
                CopyDensitySwapState(count, drop);
                ResetDensitySwapState(count);
                dropDensityCacheValid[count] = false;
            }

            removedAny = true;
        }

        if (removedAny)
        {
            graphicsDirty = true;
        }
    }

    private bool IsOutsideScreen(Vector2 position, float radius)
    {
        return position.x < minimumScreenX - radius
            || position.x > maximumScreenX + radius
            || position.y < minimumScreenY - radius
            || position.y > maximumScreenY + radius;
    }

    private static float Cross(Vector2 first, Vector2 second)
    {
        return first.x * second.y - first.y * second.x;
    }

    private static bool TrySegmentIntersection(
        Vector2 firstStart,
        Vector2 firstEnd,
        Vector2 secondStart,
        Vector2 secondEnd,
        out float fraction)
    {
        fraction = 0f;
        var first = firstEnd - firstStart;
        var second = secondEnd - secondStart;
        var denominator = Cross(first, second);
        if (Mathf.Abs(denominator) < 0.00000001f)
        {
            return false;
        }

        var offset = secondStart - firstStart;
        fraction = Cross(offset, second) / denominator;
        var openingFraction = Cross(offset, first) / denominator;
        return fraction >= 0f
            && fraction <= 1f
            && openingFraction >= 0f
            && openingFraction <= 1f;
    }

    private static bool Approximately(Vector2 first, Vector2 second)
    {
        return Mathf.Approximately(first.x, second.x)
            && Mathf.Approximately(first.y, second.y);
    }

    private static bool Approximately(Vector3 first, Vector3 second)
    {
        return Approximately(new Vector2(first.x, first.y),
            new Vector2(second.x, second.y))
            && Mathf.Approximately(first.z, second.z);
    }

    private static bool Approximately(Matrix4x4 first, Matrix4x4 second)
    {
        for (var element = 0; element < 16; element++)
        {
            if (!Mathf.Approximately(first[element], second[element]))
            {
                return false;
            }
        }

        return true;
    }

    private void SetDropVolume(int index, int volume)
    {
        dropVolumes[index] = (byte)volume;
        dropRadii[index] = GetDropRadiusForVolume(volume);
    }

    private float GetDropRadiusForVolume(int volume)
    {
        return dropRadius
            * Mathf.Sqrt(Mathf.Max(1, volume));
    }

    private byte GetContainerMemberships(Vector2 position)
    {
        var memberships = (byte)0;
        if (containers[0].Contains(position))
        {
            memberships |= FirstContainerMembership;
        }

        if (containers[1].Contains(position))
        {
            memberships |= SecondContainerMembership;
        }

        return memberships;
    }

    private byte GetContainerAssignment(byte memberships)
    {
        if (memberships == BothContainerMemberships)
        {
            var subContainerIndex = GetSubContainerIndex();
            return (byte)((subContainerIndex >= 0 ? subContainerIndex : 0) + 1);
        }

        return memberships == FirstContainerMembership
            ? (byte)1
            : memberships == SecondContainerMembership
                ? (byte)2
                : (byte)0;
    }

    private int GetSubContainerIndex()
    {
        if (containers[0].IsSubContainerOf(containers[1]))
        {
            return 0;
        }

        return containers[1].IsSubContainerOf(containers[0]) ? 1 : -1;
    }

    private void UpdateDropContainerMembership(int drop)
    {
        var memberships = GetContainerMemberships(positions[drop]);
        containerMemberships[drop] = memberships;
        RefreshDebugDropColor(drop);
    }

    private sealed class ContainerShape
    {
        private readonly RectTransform root;
        private readonly RectTransform transform;
        private readonly Vector2[] transformedCenterWall;
        private readonly Vector2[][] transformedInteriorWalls;
        private readonly float openingWidth;
        private readonly Vector2 localOpeningLeft;
        private readonly Vector2 localOpeningRight;
        private Rect paddedInteriorRectangle;
        private float maximumDropRadius;
        private Vector2 previousAnchoredPosition;
        private float previousRotation;
        private Vector3 previousScale;
        private Matrix4x4 previousBoundaryLocalToRootMatrix;
        private Matrix4x4 currentLocalToRootMatrix;
        private Matrix4x4 previousPhysicsLocalToRootMatrix;
        private Matrix4x4 previousPhysicsRootToLocalMatrix;
        private bool poseInitialized;
        private bool physicsPoseInitialized;
        private bool movedLastFrame;
        private bool movedPending;
        private bool suppressStopFrame;
        private Vector2 previousOpeningStart;
        private Vector2 previousOpeningEnd;
        private bool previousOpeningInitialized;
        private bool openingMotionPending;

        internal ContainerShape(
            RectTransform root,
            RectTransform transform,
            Vector2[] centerWall,
            float openingWidth,
            Vector2 openingLeft = default,
            Vector2 openingRight = default,
            Vector2[][] interiorWalls = null)
        {
            this.root = root;
            this.transform = transform;
            this.openingWidth = openingWidth;
            CenterWall = centerWall ?? Array.Empty<Vector2>();
            transformedCenterWall = new Vector2[CenterWall.Length];
            InteriorWalls = interiorWalls ?? Array.Empty<Vector2[]>();
            transformedInteriorWalls = new Vector2[InteriorWalls.Length][];
            for (var wallIndex = 0; wallIndex < InteriorWalls.Length; wallIndex++)
            {
                var wall = InteriorWalls[wallIndex] ?? Array.Empty<Vector2>();
                transformedInteriorWalls[wallIndex] = new Vector2[wall.Length];
            }
            localOpeningLeft = openingLeft;
            localOpeningRight = openingRight;
            RefreshBoundaries();
        }

        internal Vector2[] CenterWall { get; }
        internal Vector2[][] InteriorWalls { get; }
        internal RectTransform Transform => transform;
        internal Vector2 Minimum { get; private set; }
        internal Vector2 Maximum { get; private set; }
        internal Vector2 Center { get; private set; }
        internal bool HasMovedThisFrame { get; private set; }
        internal bool FirstStoppedFrame { get; private set; }
        internal bool HasUnappliedPhysicsPose =>
            !currentLocalToRootMatrix.Equals(previousPhysicsLocalToRootMatrix);
        internal bool HasOpening { get; private set; }
        internal Vector2 OpeningStart { get; private set; }
        internal Vector2 OpeningEnd { get; private set; }
        internal Vector2 PreviousOpeningStart => previousOpeningStart;
        internal Vector2 PreviousOpeningEnd => previousOpeningEnd;
        internal bool HasPreviousOpening => previousOpeningInitialized;
        internal Vector2[] TransformedCenterWall => transformedCenterWall;
        internal Vector2[][] TransformedInteriorWalls => transformedInteriorWalls;

        internal Vector2 TransformPointFromPreviousPhysicsPose(Vector2 point)
        {
            var localPoint = previousPhysicsRootToLocalMatrix.MultiplyPoint3x4(
                new Vector3(point.x, point.y, 0f));
            var transformedPoint =
                currentLocalToRootMatrix.MultiplyPoint3x4(localPoint);
            return new Vector2(transformedPoint.x, transformedPoint.y);
        }

        internal void CommitPhysicsPose()
        {
            previousPhysicsLocalToRootMatrix = currentLocalToRootMatrix;
            previousPhysicsRootToLocalMatrix =
                previousPhysicsLocalToRootMatrix.inverse;
            physicsPoseInitialized = true;
        }

        internal void CommitOpeningMotion()
        {
            openingMotionPending = false;
        }

        internal Vector2 ToRootPoint(Vector2 localPoint)
        {
            return root.InverseTransformPoint(transform.TransformPoint(localPoint));
        }

        internal bool TryConstrainBelowPiston(
            Vector2 rootPoint,
            float pistonLocalY,
            float radius,
            out Vector2 correctedPoint)
        {
            var localPoint3D = transform.InverseTransformPoint(root.TransformPoint(rootPoint));
            var localPoint = new Vector2(localPoint3D.x, localPoint3D.y);
            var rootUnitsPerLocalUnit = Vector2.Distance(
                ToRootPoint(Vector2.zero),
                ToRootPoint(Vector2.up));
            if (rootUnitsPerLocalUnit <= Mathf.Epsilon
                || float.IsNaN(rootUnitsPerLocalUnit)
                || float.IsInfinity(rootUnitsPerLocalUnit))
            {
                correctedPoint = rootPoint;
                return false;
            }

            var maximumCenterY = pistonLocalY - radius / rootUnitsPerLocalUnit;
            if (localPoint.y <= maximumCenterY)
            {
                correctedPoint = rootPoint;
                return false;
            }

            localPoint.y = maximumCenterY;
            correctedPoint = ToRootPoint(localPoint);
            return true;
        }

        internal void SetMaximumDropRadius(float radius)
        {
            maximumDropRadius = radius;
        }

        internal void BeginFrame()
        {
            HasMovedThisFrame = movedPending;
            suppressStopFrame = movedPending;
            movedPending = false;
            FirstStoppedFrame = false;
        }

        internal void RefreshBoundaries()
        {
            var position = transform.anchoredPosition;
            var rotation = transform.localEulerAngles.z;
            var scale = transform.localScale;
            var localToRootMatrix =
                root.worldToLocalMatrix * transform.localToWorldMatrix;
            var movedAtFrameStart = HasMovedThisFrame;
            var poseChanged = false;
            var openingStopped = false;
            HasMovedThisFrame = false;
            FirstStoppedFrame = false;
            if (poseInitialized)
            {
                poseChanged = !Approximately(position, previousAnchoredPosition)
                    || !Mathf.Approximately(rotation, previousRotation)
                    || !Approximately(scale, previousScale)
                    || !Approximately(
                        localToRootMatrix,
                        previousBoundaryLocalToRootMatrix);
                if (poseChanged)
                {
                    HasMovedThisFrame = true;
                    movedLastFrame = true;
                    movedPending = true;
                }
                else if (movedLastFrame && !suppressStopFrame)
                {
                    FirstStoppedFrame = true;
                    movedLastFrame = false;
                    openingStopped = true;
                }
                else if (suppressStopFrame)
                {
                    suppressStopFrame = false;
                    HasMovedThisFrame = movedAtFrameStart;
                }
            }
            poseInitialized = true;
            previousAnchoredPosition = position;
            previousRotation = rotation;
            previousScale = scale;
            previousBoundaryLocalToRootMatrix = localToRootMatrix;
            currentLocalToRootMatrix = localToRootMatrix;
            if (!physicsPoseInitialized)
            {
                CommitPhysicsPose();
            }

            Center = ToRootPoint(Vector2.zero);
            Minimum = Vector2.zero;
            Maximum = Vector2.zero;
            for (var i = 0; i < transformedCenterWall.Length; i++)
            {
                transformedCenterWall[i] = ToRootPoint(CenterWall[i]);
                if (i == 0)
                {
                    Minimum = transformedCenterWall[i];
                    Maximum = transformedCenterWall[i];
                }
                else
                {
                    Minimum = Vector2.Min(Minimum, transformedCenterWall[i]);
                    Maximum = Vector2.Max(Maximum, transformedCenterWall[i]);
                }
            }

            for (var wallIndex = 0; wallIndex < InteriorWalls.Length; wallIndex++)
            {
                var localWall = InteriorWalls[wallIndex];
                var transformedWall = transformedInteriorWalls[wallIndex];
                for (var pointIndex = 0; pointIndex < transformedWall.Length; pointIndex++)
                {
                    transformedWall[pointIndex] = ToRootPoint(localWall[pointIndex]);
                }
            }

            var currentOpeningStart = Vector2.zero;
            var currentOpeningEnd = Vector2.zero;
            HasOpening = openingWidth > 0f;
            if (HasOpening)
            {
                if (localOpeningLeft != Vector2.zero || localOpeningRight != Vector2.zero)
                {
                    currentOpeningStart = root.InverseTransformPoint(
                        transform.TransformPoint(localOpeningLeft));
                    currentOpeningEnd = root.InverseTransformPoint(
                        transform.TransformPoint(localOpeningRight));
                }
                else if (transformedCenterWall.Length >= 2)
                {
                    currentOpeningStart = root.InverseTransformPoint(
                        transform.TransformPoint(new Vector2(-openingWidth * 0.5f, Maximum.y)));
                    currentOpeningEnd = root.InverseTransformPoint(
                        transform.TransformPoint(new Vector2(openingWidth * 0.5f, Maximum.y)));
                }
            }

            if (poseChanged && HasOpening && !openingMotionPending)
            {
                previousOpeningStart = OpeningStart;
                previousOpeningEnd = OpeningEnd;
                previousOpeningInitialized = true;
                openingMotionPending = true;
            }
            else if (openingStopped && HasOpening && !openingMotionPending)
            {
                previousOpeningStart = currentOpeningStart;
                previousOpeningEnd = currentOpeningEnd;
                previousOpeningInitialized = true;
            }

            OpeningStart = currentOpeningStart;
            OpeningEnd = currentOpeningEnd;
            if (!previousOpeningInitialized)
            {
                previousOpeningStart = OpeningStart;
                previousOpeningEnd = OpeningEnd;
                previousOpeningInitialized = HasOpening;
            }

            paddedInteriorRectangle = Rect.MinMaxRect(
                Minimum.x + maximumDropRadius,
                Minimum.y + maximumDropRadius,
                Maximum.x - maximumDropRadius,
                Maximum.y - maximumDropRadius);
        }

        internal bool IsInsidePaddedRectangle(Vector2 rootPoint)
        {
            return paddedInteriorRectangle.Contains(rootPoint);
        }

        internal bool TryGetOpeningCrossing(
            Vector2 start,
            Vector2 end,
            out float crossingFraction,
            out Vector2 insideDirection)
        {
            crossingFraction = 0f;
            insideDirection = Vector2.zero;
            if (!HasOpening)
            {
                return false;
            }

            var opening = OpeningEnd - OpeningStart;
            var openingLengthSquared = opening.sqrMagnitude;
            if (openingLengthSquared <= Mathf.Epsilon)
            {
                return false;
            }

            if (TrySegmentIntersection(
                start,
                end,
                OpeningStart,
                OpeningEnd,
                out crossingFraction))
            {
                var openingNormal = new Vector2(-opening.y, opening.x)
                    .normalized;
                var openingMidpoint = (OpeningStart + OpeningEnd) * 0.5f;
                var containerSide = (Center - openingMidpoint).normalized;
                insideDirection = Vector2.Dot(containerSide, openingNormal) >= 0f
                    ? openingNormal
                    : -openingNormal;
                return true;
            }

            return false;
        }

        internal bool TryGetWallCrossing(
            Vector2 start,
            Vector2 end,
            out float crossingFraction,
            out Vector2 crossingWallStart,
            out Vector2 crossingWallEnd)
        {
            crossingFraction = float.PositiveInfinity;
            crossingWallStart = Vector2.zero;
            crossingWallEnd = Vector2.zero;
            if (transformedCenterWall.Length < 2)
            {
                return false;
            }

            var found = false;
            for (var i = 0; i + 1 < transformedCenterWall.Length; i++)
            {
                if (TrySegmentIntersection(
                    start,
                    end,
                    transformedCenterWall[i],
                    transformedCenterWall[i + 1],
                    out var segmentFraction))
                {
                    if (segmentFraction < crossingFraction)
                    {
                        crossingFraction = segmentFraction;
                        crossingWallStart = transformedCenterWall[i];
                        crossingWallEnd = transformedCenterWall[i + 1];
                        found = true;
                    }
                }
            }

            return found;
        }

        internal bool IsSubContainerOf(ContainerShape other)
        {
            return ContainerShapeCollision.IsSubContainer(
                CenterWall,
                transform.anchoredPosition,
                transform.localScale.x,
                transform.localEulerAngles.z,
                openingWidth * Mathf.Abs(transform.localScale.x),
                other.openingWidth * Mathf.Abs(other.transform.localScale.x));
        }

        internal PointClassification Classify(Vector2 point)
        {
            var inside = Contains(point) && !IsInsideInteriorWall(point);
            var nearestDistanceSquared = GetNearestDistanceSquared(
                point,
                transformedCenterWall);
            foreach (var wall in transformedInteriorWalls)
            {
                nearestDistanceSquared = Mathf.Min(
                    nearestDistanceSquared,
                    GetNearestDistanceSquared(point, wall, closePath: true));
            }

            return new PointClassification(
                inside,
                nearestDistanceSquared);
        }

        private float GetNearestDistanceSquared(
            Vector2 point,
            Vector2[] points,
            bool closePath = false)
        {
            if (points.Length < 2)
            {
                return float.PositiveInfinity;
            }

            var nearest = float.PositiveInfinity;
            var segmentCount = closePath ? points.Length : points.Length - 1;
            for (var i = 0; i < segmentCount; i++)
            {
                var start = points[i];
                var end = points[(i + 1) % points.Length];
                var segment = end - start;
                var lengthSquared = segment.sqrMagnitude;
                if (lengthSquared <= Mathf.Epsilon)
                {
                    continue;
                }

                var amount = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
                var nearestPoint = start + segment * amount;
                nearest = Mathf.Min(nearest, (point - nearestPoint).sqrMagnitude);
            }

            return nearest;
        }

        internal bool Contains(Vector2 rootPoint)
        {
            return transformedCenterWall.Length >= 3
                && rootPoint.x >= Minimum.x
                && rootPoint.x <= Maximum.x
                && rootPoint.y >= Minimum.y
                && rootPoint.y <= Maximum.y
                && IsInsidePolygon(rootPoint, transformedCenterWall);
        }

        internal bool IsInsideInteriorWall(Vector2 rootPoint)
        {
            foreach (var wall in transformedInteriorWalls)
            {
                if (wall.Length >= 3 && IsInsidePolygon(rootPoint, wall))
                {
                    return true;
                }
            }

            return false;
        }

        internal static bool IsInsidePolygon(Vector2 point, Vector2[] outline)
        {
            var inside = false;
            for (int i = 0, previous = outline.Length - 1;
                i < outline.Length;
                previous = i++)
            {
                var current = outline[i];
                var previousPoint = outline[previous];
                if ((current.y > point.y) != (previousPoint.y > point.y)
                    && point.x < (previousPoint.x - current.x)
                        * (point.y - current.y)
                        / (previousPoint.y - current.y) + current.x)
                {
                    inside = !inside;
                }
            }

            return inside;
        }
    }

    private readonly struct PointClassification
    {
        internal PointClassification(bool isInside, float distanceSquared)
        {
            IsInside = isInside;
            DistanceSquared = distanceSquared;
        }

        internal bool IsInside { get; }
        internal float DistanceSquared { get; }
    }
}
