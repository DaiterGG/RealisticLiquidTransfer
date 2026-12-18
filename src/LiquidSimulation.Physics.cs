using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
    private const int DropCollisionInsertionSortThreshold = 16;
    private const int MinimumDropCollisionGridDimension = 3;
    private const int WallConstraintSubcellsPerAxis = 3;
    private const float DropVelocityContactMargin = 0.5f;
    private readonly byte[] frameStartContainerMemberships = new byte[MaximumDrops];
    private readonly Vector2[] frameStartPositions = new Vector2[MaximumDrops];
    private readonly int[] wallSegmentStartIndices;
    // Keep carried positions separate because previousPositions starts ordinary physics motion afterward.
    private readonly Vector2[] containerMovementStartPositions = new Vector2[MaximumDrops];
    private readonly byte[] containerMovementAssignments = new byte[MaximumDrops];
    private readonly byte[] dropCollisionGroupByMembership;
    private readonly byte[] dropCollisionGroupByDrop = new byte[MaximumDrops];
    private readonly int[] dropCollisionIndices = new int[MaximumDrops];
    private readonly int[] dropCollisionGroupCounts;
    private readonly int[] dropCollisionGroupOffsets;
    private readonly int[] dropCollisionGroupCursors;
    private int[] dropCollisionGridHeads = Array.Empty<int>();
    private readonly int[] dropCollisionGridNext = new int[MaximumDrops];
    private readonly int[] dropCollisionGridCellByDrop = new int[MaximumDrops];
    private readonly int[] dropCollisionCandidates = new int[MaximumDrops];
    private int cerealParticleTypeIndex = int.MinValue;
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
    private bool wallProximityGridCacheValid;
    private bool wallConstraintGridCacheValid;
    private bool sweptOpeningChecked;
    private bool geometryCorrectionNeeded;
    private int DropCollisionGroupCount => containers.Length + 1;

    internal void Tick(float deltaTime)
    {
        deltaTime = Mathf.Clamp(deltaTime, 0f, 0.1f);
        var shouldReturn = false;
        HandleDebugFrozenTick(ref shouldReturn);
        if (shouldReturn)
        {
            return;
        }

        elapsedSimulationSeconds += deltaTime;
        containerAmountState.DecayInflow(deltaTime);

        for (var drop = 0; drop < count; drop++)
        {
            frameStartPositions[drop] = positions[drop];
            frameStartContainerMemberships[drop] = containerMemberships[drop];
        }
        ReleaseExpiredDropAssignments();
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
        foreach (var container in containers)
        {
            container.RefreshBoundaries();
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
            if (ShouldIgnoreContainerWalls(drop, containerIndex))
            {
                continue;
            }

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
                cellRadius: 2,
                allowOpeningCrossAssignment: true);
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

            var containerIndex = assignment - 1;
            if (ShouldIgnoreContainerWalls(drop, containerIndex))
            {
                continue;
            }

            var container = containers[containerIndex];
            if (!container.HasUnappliedPhysicsPose)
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

            UpdateMembershipForOpeningCrossing(
                drop,
                otherContainerIndex,
                end - start,
                insideDirection);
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
                        previousSecond,
                        allowOpeningCrossAssignment: true);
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
                        if (reportSplashCollisions
                            && approachSpeed < 0f
                            && !IsFakeCerealDrop(first)
                            && !IsFakeCerealDrop(second))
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

    }

    private int CollectDropCollisionCandidates(
        int first,
        int group,
        int previousSecond,
        int cellRadius = 1,
        bool allowOpeningCrossAssignment = false)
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
                    if (candidate <= previousSecond
                        || (dropCollisionGroupByDrop[candidate] != group
                            && (!allowOpeningCrossAssignment
                                || !CanDropsCollideAcrossAssignments(first, candidate)))
                        || HaveDifferentCerealParticleCollisionTypes(first, candidate))
                    {
                        continue;
                    }

                    dropCollisionCandidates[candidateCount++] = candidate;
                }
            }
        }

        return candidateCount;
    }

    private bool HaveDifferentCerealParticleCollisionTypes(int first, int second)
    {
        return dropIsCerealParticle[first] != dropIsCerealParticle[second];
    }

    private bool IsFakeCerealDrop(int drop)
    {
        var typeIndex = GetCerealParticleTypeIndex();
        return typeIndex >= 0 && DropContainsLiquidType(drop, typeIndex);
    }

    private bool CanDropsCollideAcrossAssignments(int first, int second)
    {
        var firstAssignment = dropCollisionGroupByDrop[first];
        var secondAssignment = dropCollisionGroupByDrop[second];
        if (firstAssignment == secondAssignment)
        {
            return false;
        }

        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            var container = containers[containerIndex];
            if (!container.HasOpening)
            {
                continue;
            }

            var opening = container.OpeningEnd - container.OpeningStart;
            var openingLengthSquared = opening.sqrMagnitude;
            if (openingLengthSquared <= Mathf.Epsilon)
            {
                continue;
            }

            var midpoint = (container.OpeningStart + container.OpeningEnd) * 0.5f;
            var inward = new Vector2(-opening.y, opening.x).normalized;
            if (Vector2.Dot(container.Center - midpoint, inward) < 0f)
            {
                inward = -inward;
            }

            var firstSide = Vector2.Dot(positions[first] - midpoint, inward);
            var secondSide = Vector2.Dot(positions[second] - midpoint, inward);
            if (firstSide * secondSide >= 0f
                || !IsDropWithinOpeningRadius(
                    positions[first],
                    dropRadii[first],
                    container.OpeningStart,
                    opening,
                    openingLengthSquared)
                || !IsDropWithinOpeningRadius(
                    positions[second],
                    dropRadii[second],
                    container.OpeningStart,
                    opening,
                    openingLengthSquared))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static bool IsDropWithinOpeningRadius(
        Vector2 position,
        float radius,
        Vector2 openingStart,
        Vector2 opening,
        float openingLengthSquared)
    {
        var amount = Mathf.Clamp01(
            Vector2.Dot(position - openingStart, opening) / openingLengthSquared);
        var nearestPoint = openingStart + opening * amount;
        return (position - nearestPoint).sqrMagnitude <= radius * radius;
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
        dropCollisionGridNext[drop] = previousHead;
        dropCollisionGridHeads[cell] = drop + 1;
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

        Array.Clear(wallProximityCellFlags, 0, cellCount);
        wallProximityCellCount = 0;
        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            var wall = containers[containerIndex].TransformedCenterWall;
            for (var point = 0; point + 1 < wall.Length; point++)
            {
                AddWallSegmentToProximityGrid(wall[point], wall[point + 1]);
            }

            foreach (var interiorWall in containers[containerIndex].TransformedInteriorWalls)
            {
                for (var point = 0; point < interiorWall.Length; point++)
                {
                    AddWallSegmentToProximityGrid(
                        interiorWall[point],
                        interiorWall[(point + 1) % interiorWall.Length]);
                }
            }
        }

        if (funnelWallPoints != null)
        {
            for (var point = 0; point + 1 < funnelWallPoints.Length; point++)
            {
                AddWallSegmentToProximityGrid(
                    funnelWallPoints[point],
                    funnelWallPoints[point + 1]);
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

    private void AddWallSegmentToProximityGrid(Vector2 start, Vector2 end)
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
            if (ShouldIgnoreContainerWalls(drop, containerIndex))
            {
                continue;
            }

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
                if (LiquidGeometry.TrySegmentIntersection(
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

                UpdateMembershipForOpeningCrossing(
                    drop,
                    containerIndex,
                    movement,
                    insideDirection);
                RefreshDebugDropColor(drop);
            }
        }
    }

    private void UpdateMembershipForOpeningCrossing(
        int drop,
        int containerIndex,
        Vector2 movement,
        Vector2 insideDirection)
    {
        SetDropContainerMembership(
            drop,
            containerIndex,
            Vector2.Dot(movement, insideDirection) > 0f);
    }

    private bool TryUpdateMembershipForSweptOpening(
        int drop,
        int containerIndex,
        Vector2 start,
        Vector2 end)
    {
        var container = containers[containerIndex];
        if (!container.HasPreviousOpening || !container.HasOpening)
        {
            return false;
        }

        var swept = new[]
        {
            container.PreviousOpeningStart,
            container.PreviousOpeningEnd,
            container.OpeningEnd,
            container.OpeningStart
        };
        if (!ContainerShape.IsInsidePolygon(start, swept))
        {
            return false;
        }

        var midpoint = (container.OpeningStart + container.OpeningEnd) * 0.5f;
        var opening = container.OpeningEnd - container.OpeningStart;
        var inward = new Vector2(-opening.y, opening.x).normalized;
        var containerSide = (container.Center - midpoint).normalized;
        if (Vector2.Dot(containerSide, inward) < 0f)
        {
            inward = -inward;
        }

        SetDropContainerMembership(
            drop,
            containerIndex,
            Vector2.Dot(end - midpoint, inward) > 0f);
        return true;
    }

    private void SetDropContainerMembership(int drop, int containerIndex, bool isInside)
    {
        var membership = (byte)(1 << containerIndex);
        if (isInside)
        {
            containerMemberships[drop] |= membership;
        }
        else
        {
            containerMemberships[drop] &= (byte)~membership;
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
                    || !TryUpdateMembershipForSweptOpening(
                        drop,
                        containerIndex,
                        previous,
                        positions[drop]))
                {
                    continue;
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

        BuildDropCollisionGrid();
        BuildWallConstraintGridIfNeeded();
        var subContainerIndex = GetSubContainerIndex();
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
                        ConstrainDropToContainerWalls(drop, subContainerIndex);
                    }
                }
            }
        }
    }

    private void ConstrainDropToContainerWalls(int drop, int subContainerIndex)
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
            if (ShouldIgnoreContainerWalls(drop, containerIndex))
            {
                continue;
            }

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

        for (var containerIndex = firstContainerIndex;
            containerIndex < containerEndIndex;
            containerIndex++)
        {
            if (ShouldIgnoreContainerWalls(drop, containerIndex))
            {
                continue;
            }

            var container = containers[containerIndex];
            var position = positions[drop];
            var hasMembership = (memberships & (1 << containerIndex)) != 0;
            var isInside = container.Contains(position);
            if (hasMembership != isInside)
            {
                continue;
            }

            var wall = container.TransformedCenterWall;
            var wallSegmentCount = wall.Length - 1;
            if (wallSegmentCount <= 0)
            {
                continue;
            }

            var wallCacheIndex = drop * containers.Length + containerIndex;
            var startSegment = wallSegmentStartIndices[wallCacheIndex];
            if ((uint)startSegment >= (uint)wallSegmentCount)
            {
                startSegment = 0;
            }

            var nearestDistanceSquared = float.PositiveInfinity;
            var nearestPoint = Vector2.zero;
            var nearestSegment = Vector2.zero;
            var nearestSegmentIndex = -1;
            var foundIntersection = false;
            var radiusSquared = radius * radius;
            for (var offset = 0; offset < wallSegmentCount; offset++)
            {
                var point = startSegment + offset;
                if (point >= wallSegmentCount)
                {
                    point -= wallSegmentCount;
                }

                var followingIntersection = foundIntersection;
                var start = wall[point];
                var segment = wall[point + 1] - start;
                var lengthSquared = segment.sqrMagnitude;
                var distanceSquared = float.PositiveInfinity;
                if (lengthSquared > Mathf.Epsilon)
                {
                    var amount = Mathf.Clamp01(
                        Vector2.Dot(position - start, segment) / lengthSquared);
                    var candidate = start + segment * amount;
                    distanceSquared = (position - candidate).sqrMagnitude;
                    if (distanceSquared < nearestDistanceSquared)
                    {
                        nearestDistanceSquared = distanceSquared;
                        nearestPoint = candidate;
                        nearestSegment = segment;
                        nearestSegmentIndex = point;
                    }
                }

                if (followingIntersection)
                {
                    break;
                }

                if (!foundIntersection && distanceSquared < radiusSquared)
                {
                    foundIntersection = true;
                    wallSegmentStartIndices[wallCacheIndex] =
                        point > 0 ? point - 1 : wallSegmentCount - 1;
                }
            }

            if (nearestDistanceSquared >= radiusSquared)
            {
                continue;
            }

            // Only the two wall segments attached to the opening reject corrections from its outer side.
            if (IsOpeningAdjacentCenterWallSegment(container, wall, nearestSegmentIndex)
                && IsOnOuterSideOfOpening(container, position))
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

    private static bool IsOpeningAdjacentCenterWallSegment(
        ContainerShape container,
        Vector2[] wall,
        int segmentIndex)
    {
        if (!container.HasOpening || segmentIndex < 0)
        {
            return false;
        }

        const float endpointToleranceSquared = 0.0001f;
        var start = wall[segmentIndex];
        var end = wall[segmentIndex + 1];
        return (start - container.OpeningStart).sqrMagnitude <= endpointToleranceSquared
            || (start - container.OpeningEnd).sqrMagnitude <= endpointToleranceSquared
            || (end - container.OpeningStart).sqrMagnitude <= endpointToleranceSquared
            || (end - container.OpeningEnd).sqrMagnitude <= endpointToleranceSquared;
    }

    private static bool IsOnOuterSideOfOpening(ContainerShape container, Vector2 position)
    {
        var opening = container.OpeningEnd - container.OpeningStart;
        if (opening.sqrMagnitude <= Mathf.Epsilon)
        {
            return false;
        }

        var midpoint = (container.OpeningStart + container.OpeningEnd) * 0.5f;
        var insideDirection = (container.Center - midpoint).normalized;
        if (insideDirection.sqrMagnitude <= Mathf.Epsilon)
        {
            return false;
        }

        var normal = new Vector2(-opening.y, opening.x).normalized;
        if (Vector2.Dot(insideDirection, normal) < 0f)
        {
            normal = -normal;
        }

        return Vector2.Dot(position - midpoint, normal) < 0f;
    }

    private void ResetWallSegmentStartIndices(int drop)
    {
        var firstIndex = drop * containers.Length;
        Array.Clear(wallSegmentStartIndices, firstIndex, containers.Length);
    }

    private bool ShouldIgnoreContainerWalls(int drop, int containerIndex)
    {
        return (uint)containerIndex < containers.Length
            && dropIgnoredContainerIndices[drop] == containerIndex
            && elapsedSimulationSeconds >= dropIgnoreContainerAfterSeconds[drop];
    }

    private int GetIgnoredContainerIndex(int drop)
    {
        var containerIndex = dropIgnoredContainerIndices[drop];
        return ShouldIgnoreContainerWalls(drop, containerIndex) ? containerIndex : -1;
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

                if (LiquidGeometry.TrySegmentIntersection(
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
                    drop,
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
            if (IsValidPositionForAssignment(
                    positions[drop],
                    assignment,
                    subContainerIndex,
                    drop))
            {
                continue;
            }

            var original = positions[drop];
            var found = TryGetNearestValidPosition(
                original,
                assignment,
                subContainerIndex,
                drop,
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
                    UpdateMembershipForOpeningCrossing(
                        drop,
                        containerIndex,
                        candidate - original,
                        insideDirection);
                }

                TryUpdateMembershipForSweptOpening(
                    drop,
                    containerIndex,
                    original,
                    positions[drop]);
            }

            RefreshDebugDropColor(drop);
        }
    }

    private bool IsValidPositionForAssignment(
        Vector2 position,
        int assignment,
        int subContainerIndex,
        int drop)
    {
        var ignoredContainerIndex = GetIgnoredContainerIndex(drop);
        if (IsInsideAnyInteriorWall(position, ignoredContainerIndex))
        {
            return false;
        }

        if (assignment == 0)
        {
            for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
            {
                if (containerIndex != ignoredContainerIndex
                    && containers[containerIndex].Contains(position))
                {
                    return false;
                }
            }

            return true;
        }

        var assignedContainerIndex = assignment - 1;
        if (assignedContainerIndex == ignoredContainerIndex)
        {
            for (var otherContainerIndex = 0;
                otherContainerIndex < containers.Length;
                otherContainerIndex++)
            {
                if (otherContainerIndex != ignoredContainerIndex
                    && containers[otherContainerIndex].Contains(position))
                {
                    return false;
                }
            }

            return true;
        }

        if ((uint)assignedContainerIndex >= containers.Length
            || !containers[assignedContainerIndex].Contains(position))
        {
            return false;
        }

        var nonSubContainerIndex = subContainerIndex >= 0
            ? 1 - subContainerIndex
            : -1;
        // Outer-only membership must stay outside the nested container or it is misassigned.
        return assignedContainerIndex != nonSubContainerIndex
            || !containers[subContainerIndex].Contains(position);
    }

    private bool IsInsideAnyInteriorWall(Vector2 position, int ignoredContainerIndex)
    {
        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            if (containerIndex != ignoredContainerIndex
                && containers[containerIndex].IsInsideInteriorWall(position))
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
        int drop,
        float radius,
        out Vector2 candidate,
        out Vector2 direction)
    {
        candidate = point;
        direction = Vector2.zero;
        var ignoredContainerIndex = GetIgnoredContainerIndex(drop);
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
                if (containerIndex == ignoredContainerIndex)
                {
                    continue;
                }

                var container = containers[containerIndex];
                ConsiderNearestValidPositionOutline(
                    container.TransformedCenterWall,
                    point,
                    assignment,
                    subContainerIndex,
                    drop,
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
                        drop,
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
        int drop,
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
                        subContainerIndex,
                        drop))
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
            ReconcileDropAssignment(drop, frameStartContainerMemberships[drop]);
        }
    }

    private void ReleaseExpiredDropAssignments()
    {
        for (var drop = 0; drop < count; drop++)
        {
            var ignoredContainerIndex = dropIgnoredContainerIndices[drop];
            if (dropIgnoredContainerAssignmentReleased[drop]
                || (uint)ignoredContainerIndex >= containers.Length
                || elapsedSimulationSeconds < dropIgnoreContainerAfterSeconds[drop])
            {
                continue;
            }

            dropIgnoredContainerAssignmentReleased[drop] = true;
            var ignoredMembership = (byte)(1 << ignoredContainerIndex);
            if ((containerMemberships[drop] & ignoredMembership) == 0)
            {
                continue;
            }

            containerMemberships[drop] &= (byte)~ignoredMembership;
            RefreshDebugDropColor(drop);
        }
    }

    private void ReconcileDropAssignment(int drop, byte startingMemberships)
    {
        var startingAssignment = GetContainerAssignment(startingMemberships);
        var assignment = GetContainerAssignment(containerMemberships[drop]);

        if (startingAssignment == assignment)
        {
            return;
        }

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

#if LIQUID_TRANSFER_PREVIEW
            LogPreviewDropRemoval(drop);
#endif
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
                dropIsCerealParticle[drop] = dropIsCerealParticle[count];
                dropIds[drop] = dropIds[count];
                dropIgnoredContainerIndices[drop] = dropIgnoredContainerIndices[count];
                dropIgnoreContainerAfterSeconds[drop] =
                    dropIgnoreContainerAfterSeconds[count];
                dropIgnoredContainerAssignmentReleased[drop] =
                    dropIgnoredContainerAssignmentReleased[count];
                var destinationWallCacheIndex = drop * containers.Length;
                var sourceWallCacheIndex = count * containers.Length;
                Array.Copy(
                    wallSegmentStartIndices,
                    sourceWallCacheIndex,
                    wallSegmentStartIndices,
                    destinationWallCacheIndex,
                    containers.Length);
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

            ResetWallSegmentStartIndices(count);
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
        for (var index = 0; index < containers.Length; index++)
        {
            if (containers[index].Contains(position))
            {
                memberships |= (byte)(1 << index);
            }
        }

        return memberships;
    }

    private byte GetContainerAssignment(byte memberships)
    {
        if (containers.Length == 2 && memberships == BothContainerMemberships)
        {
            var subContainerIndex = GetSubContainerIndex();
            return (byte)((subContainerIndex >= 0 ? subContainerIndex : 0) + 1);
        }

        for (var index = 0; index < containers.Length; index++)
        {
            if ((memberships & (1 << index)) != 0)
            {
                return (byte)(index + 1);
            }
        }

        return 0;
    }

    private int GetSubContainerIndex()
    {
        if (containers.Length != 2)
        {
            return -1;
        }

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

}
