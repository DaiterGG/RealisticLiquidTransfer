using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
    private const int DensitySwapCandidateBudget = 96;
    private const int MaximumDensitySwapPairsPerStep = 20;
    private const float DensitySwapReferenceRadius = DefaultDropRadius;
    private const float DensitySwapFullSpeedDifference = 0.5f;
    private const float DensitySwapComparisonTolerance = 0.005f;
    internal const float DefaultDensitySwapMinimumSpeed = 2f;
    internal const float MinimumDensitySwapMinimumSpeed = 0f;
    internal const float MaximumDensitySwapMinimumSpeed = 1000f;
    internal const float DefaultDensitySwapMaximumSpeed = 300f;
    internal const float MinimumDensitySwapMaximumSpeed = 0f;
    internal const float MaximumDensitySwapMaximumSpeed = 1000f;
    internal const float DefaultDensitySwapSupportContactTolerance = 0f;
    internal const float MinimumDensitySwapSupportContactTolerance = 0f;
    internal const float MaximumDensitySwapSupportContactTolerance = 1000f;
    internal const float DefaultDensitySwapActivationVelocityThreshold = 50f;
    internal const float MinimumDensitySwapActivationVelocityThreshold = 0f;
    internal const float MaximumDensitySwapActivationVelocityThreshold = 1000f;

    private readonly Vector4[] densitySwapPaths = new Vector4[MaximumDrops];
    private readonly float[] densitySwapProgress = new float[MaximumDrops];
    private readonly float[] densitySwapSpeeds = new float[MaximumDrops];
    private readonly bool[] densitySwapActive = new bool[MaximumDrops];
    private float densitySwapSupportContactTolerance =
        DefaultDensitySwapSupportContactTolerance;
    private float densitySwapActivationVelocityThreshold =
        DefaultDensitySwapActivationVelocityThreshold;
    private float densitySwapMinimumSpeed = DefaultDensitySwapMinimumSpeed;
    private float densitySwapMaximumSpeed = DefaultDensitySwapMaximumSpeed;
    private int densitySwapCancellationCount;
    private int densitySwapCollisionCount;
    private readonly int[] pendingDensitySwapFirstDrops =
        new int[MaximumDensitySwapPairsPerStep];
    private readonly int[] pendingDensitySwapSecondDrops =
        new int[MaximumDensitySwapPairsPerStep];
    private readonly Vector2[] densitySwapVisualPositions = new Vector2[MaximumDrops];
    private uint densitySwapSelectionRandomState = 0x9E3779B9u;

    internal float DensitySwapSupportContactTolerance
    {
        get => densitySwapSupportContactTolerance;
        set => densitySwapSupportContactTolerance = Mathf.Clamp(
            float.IsNaN(value) || float.IsInfinity(value)
                ? DefaultDensitySwapSupportContactTolerance
                : value,
            MinimumDensitySwapSupportContactTolerance,
            MaximumDensitySwapSupportContactTolerance);
    }

    internal float DensitySwapActivationVelocityThreshold
    {
        get => densitySwapActivationVelocityThreshold;
        set => densitySwapActivationVelocityThreshold = Mathf.Clamp(
            float.IsNaN(value) || float.IsInfinity(value)
                ? DefaultDensitySwapActivationVelocityThreshold
                : value,
            MinimumDensitySwapActivationVelocityThreshold,
            MaximumDensitySwapActivationVelocityThreshold);
    }

    internal float DensitySwapMinimumSpeed
    {
        get => densitySwapMinimumSpeed;
        set => densitySwapMinimumSpeed = Mathf.Clamp(
            float.IsNaN(value) || float.IsInfinity(value)
                ? DefaultDensitySwapMinimumSpeed
                : value,
            MinimumDensitySwapMinimumSpeed,
            MaximumDensitySwapMinimumSpeed);
    }

    internal float DensitySwapMaximumSpeed
    {
        get => densitySwapMaximumSpeed;
        set => densitySwapMaximumSpeed = Mathf.Clamp(
            float.IsNaN(value) || float.IsInfinity(value)
                ? DefaultDensitySwapMaximumSpeed
                : value,
            MinimumDensitySwapMaximumSpeed,
            MaximumDensitySwapMaximumSpeed);
    }

    private void AdvanceDensitySwaps(float deltaTime)
    {
        var updated = false;
        for (var drop = 0; drop < count; drop++)
        {
            if (!densitySwapActive[drop])
            {
                continue;
            }

            var path = densitySwapPaths[drop];
            var distance = Vector2.Distance(
                new Vector2(path.x, path.y),
                new Vector2(path.z, path.w));
            var progress = Mathf.Min(
                1f,
                densitySwapProgress[drop]
                    + deltaTime * densitySwapSpeeds[drop] / Mathf.Max(distance, 0.0001f));
            densitySwapProgress[drop] = progress;
            if (progress >= 1f)
            {
                densitySwapActive[drop] = false;
                densitySwapSpeeds[drop] = 0f;
            }

            updated = true;
        }

        if (updated)
        {
            graphicsDirty = true;
        }
    }

    internal void CancelDensitySwapsAtHalfway()
    {
        var updated = false;
        for (var drop = 0; drop < count; drop++)
        {
            if (!densitySwapActive[drop])
            {
                continue;
            }

            var partner = FindActiveDensitySwapPartner(drop);
            if (partner < 0)
            {
                CancelOrphanedDensitySwap(drop);
                updated = true;
                continue;
            }

            if (partner < drop)
            {
                continue;
            }

            CancelDensitySwapAtHalfway(drop, partner);
            updated = true;
        }

        if (updated)
        {
            graphicsDirty = true;
        }
    }

    private void CancelUnsupportedDensitySwaps()
    {
        if (count < 2)
        {
            return;
        }

        var hasActiveSwap = false;
        for (var drop = 0; drop < count; drop++)
        {
            if (densitySwapActive[drop])
            {
                hasActiveSwap = true;
                break;
            }
        }

        if (!hasActiveSwap)
        {
            return;
        }

        BuildDropCollisionGrid();
        for (var drop = 0; drop < count; drop++)
        {
            if (!densitySwapActive[drop])
            {
                continue;
            }

            var partner = FindActiveDensitySwapPartner(drop);
            if (partner < 0)
            {
                CancelOrphanedDensitySwap(drop);
                continue;
            }

            if (partner < drop)
            {
                continue;
            }

            var lowerDrop = positions[drop].y < positions[partner].y
                ? drop
                : partner;
            if (HasDropBelow(lowerDrop))
            {
                continue;
            }

            var assignment = GetContainerAssignment(containerMemberships[lowerDrop]);
            var hasWallBelow = assignment > 0
                && HasSupportingWallBelow(
                    containers[assignment - 1],
                    positions[lowerDrop],
                    dropRadii[lowerDrop] + densitySwapSupportContactTolerance);
            if (hasWallBelow)
            {
                continue;
            }

#if LIQUID_TRANSFER_DIAGNOSTICS
            DebugLog.Write(
                $"Density swap cancelled: lowerDropId={dropIds[lowerDrop]}, "
                + $"partnerId={dropIds[lowerDrop == drop ? partner : drop]}, "
                + $"progress={densitySwapProgress[drop]:F4}, "
                + $"reason=no drops or supporting wall below.");
#endif
            CancelDensitySwapAtHalfway(drop, partner);
        }
    }

    private bool HasDropBelow(int drop)
    {
        var group = dropCollisionGroupByDrop[drop];
        var candidateCount = CollectDropCollisionCandidates(
            drop,
            group,
            previousSecond: -1,
            cellRadius: 2);
        for (var candidateIndex = 0; candidateIndex < candidateCount; candidateIndex++)
        {
            var other = dropCollisionCandidates[candidateIndex];
            if (other == drop)
            {
                continue;
            }

            var difference = positions[other] - positions[drop];
            if (difference.y >= 0f)
            {
                continue;
            }

            var minimumContactDistance = dropRadii[drop]
                + dropRadii[other]
                + densitySwapSupportContactTolerance;
            if (difference.sqrMagnitude
                <= minimumContactDistance * minimumContactDistance)
            {
                return true;
            }
        }

        return false;
    }

    private bool HasSupportingWallBelow(
        ContainerShape container,
        Vector2 rootPoint,
        float supportDistance)
    {
        var supportDistanceSquared = supportDistance * supportDistance;
        var wall = container.TransformedCenterWall;
        for (var point = 0; point + 1 < wall.Length; point++)
        {
            var start = wall[point];
            var segment = wall[point + 1] - start;
            var lengthSquared = segment.sqrMagnitude;
            if (lengthSquared <= Mathf.Epsilon)
            {
                continue;
            }

            var amount = Mathf.Clamp01(
                Vector2.Dot(rootPoint - start, segment) / lengthSquared);
            var nearestPoint = start + segment * amount;
            if ((rootPoint - nearestPoint).sqrMagnitude > supportDistanceSquared)
            {
                continue;
            }

            if (nearestPoint.y >= rootPoint.y)
            {
                continue;
            }

            if (container.HasOpening
                && ((nearestPoint - container.OpeningStart).sqrMagnitude <= supportDistanceSquared
                    || (nearestPoint - container.OpeningEnd).sqrMagnitude <= supportDistanceSquared))
            {
                continue;
            }

            var normal = new Vector2(-segment.y, segment.x).normalized;
            if (!container.Contains(nearestPoint + normal * 0.1f))
            {
                normal = -normal;
            }

            if (normal.y > 0f)
            {
                return true;
            }
        }

        return false;
    }

    private int FindActiveDensitySwapPartner(int drop)
    {
        var path = densitySwapPaths[drop];
        for (var other = 0; other < count; other++)
        {
            if (other == drop || !densitySwapActive[other])
            {
                continue;
            }

            var otherPath = densitySwapPaths[other];
            if (otherPath.x == path.z
                && otherPath.y == path.w
                && otherPath.z == path.x
                && otherPath.w == path.y)
            {
                return other;
            }
        }

        return -1;
    }

    private void CancelDensitySwapAtHalfway(int firstDrop, int secondDrop)
    {
        if (densitySwapProgress[firstDrop] < 0.5f)
        {
            var currentPosition = positions[firstDrop];
            positions[firstDrop] = positions[secondDrop];
            positions[secondDrop] = currentPosition;
        }

        previousPositions[firstDrop] = positions[firstDrop];
        previousPositions[secondDrop] = positions[secondDrop];
        velocities[firstDrop] = Vector2.zero;
        velocities[secondDrop] = Vector2.zero;
        ResetDensitySwapState(firstDrop);
        ResetDensitySwapState(secondDrop);
        densitySwapCancellationCount++;
        graphicsDirty = true;
    }

    private void CancelOrphanedDensitySwap(int drop)
    {
        previousPositions[drop] = positions[drop];
        velocities[drop] = Vector2.zero;
        ResetDensitySwapState(drop);
        densitySwapCancellationCount++;
        graphicsDirty = true;
    }

    private void TryStartDensitySwaps()
    {
        if (count < 2)
        {
            return;
        }

        BuildDropCollisionGrid();
        var candidatesToCheck = Mathf.Min(count, DensitySwapCandidateBudget);
        var startDrop = NextDensitySwapStartIndex(count);
        var pendingCount = 0;
        for (var candidateIndex = 0;
            candidateIndex < candidatesToCheck
                && pendingCount < MaximumDensitySwapPairsPerStep;
            candidateIndex++)
        {
            var candidateDrop = (startDrop + candidateIndex) % count;
            var assignment = GetContainerAssignment(containerMemberships[candidateDrop]);
            if (densitySwapActive[candidateDrop]
                || dropVolumes[candidateDrop] == 0
                || assignment == 0)
            {
                continue;
            }

            var containerIndex = assignment - 1;
            var position = positions[candidateDrop];
            if (!containers[containerIndex].Contains(position))
            {
                continue;
            }

            var candidateDensity = GetDropDensity(candidateDrop);
            if (!TryFindHigherDensityDrop(
                    candidateDrop,
                    containerIndex,
                    candidateDensity,
                    out var higherDensityDrop))
            {
                continue;
            }

            if (!HasDropBelow(candidateDrop)
                && !HasSupportingWallBelow(
                    containers[containerIndex],
                    position,
                    dropRadii[candidateDrop] + densitySwapSupportContactTolerance))
            {
                continue;
            }

            var velocityThresholdSquared =
                densitySwapActivationVelocityThreshold * densitySwapActivationVelocityThreshold;
            if (velocities[candidateDrop].sqrMagnitude > velocityThresholdSquared
                || velocities[higherDensityDrop].sqrMagnitude > velocityThresholdSquared)
            {
                continue;
            }

            var higherPosition = positions[higherDensityDrop];
            var densityDifference = GetDropDensity(higherDensityDrop) - candidateDensity;
            var densityFactor = Mathf.Clamp01(
                densityDifference / DensitySwapFullSpeedDifference);
            var swapSpeed = Mathf.Lerp(
                densitySwapMinimumSpeed,
                densitySwapMaximumSpeed,
                densityFactor);
            swapSpeed *= dropRadii[candidateDrop] / DensitySwapReferenceRadius;

            densitySwapPaths[candidateDrop] = new Vector4(
                position.x,
                position.y,
                higherPosition.x,
                higherPosition.y);
            densitySwapPaths[higherDensityDrop] = new Vector4(
                higherPosition.x,
                higherPosition.y,
                position.x,
                position.y);
            densitySwapProgress[candidateDrop] = 0f;
            densitySwapProgress[higherDensityDrop] = 0f;
            densitySwapSpeeds[candidateDrop] = swapSpeed;
            densitySwapSpeeds[higherDensityDrop] = swapSpeed;
            densitySwapActive[candidateDrop] = true;
            densitySwapActive[higherDensityDrop] = true;
            pendingDensitySwapFirstDrops[pendingCount] = candidateDrop;
            pendingDensitySwapSecondDrops[pendingCount] = higherDensityDrop;
            pendingCount++;
#if LIQUID_TRANSFER_DIAGNOSTICS
            DebugLog.Write(
                $"Density swap started: lowDropId={dropIds[candidateDrop]}, "
                + $"lowDensity={candidateDensity:F4}, highDropId={dropIds[higherDensityDrop]}, "
                + $"highDensity={GetDropDensity(higherDensityDrop):F4}, "
                + $"densityDifference={densityDifference:F4}, densityFactor={densityFactor:F4}, "
                + $"radius={dropRadii[candidateDrop]:F3}, "
                + $"referenceRadius={DensitySwapReferenceRadius:F3}, swapSpeed={swapSpeed:F3}.");
#endif
        }

        for (var pair = 0; pair < pendingCount; pair++)
        {
            var firstDrop = pendingDensitySwapFirstDrops[pair];
            var secondDrop = pendingDensitySwapSecondDrops[pair];
            var firstPosition = positions[firstDrop];
            var secondPosition = positions[secondDrop];
            positions[firstDrop] = secondPosition;
            positions[secondDrop] = firstPosition;
            previousPositions[firstDrop] = secondPosition;
            previousPositions[secondDrop] = firstPosition;
            velocities[firstDrop] = Vector2.zero;
            velocities[secondDrop] = Vector2.zero;
        }

        if (pendingCount > 0)
        {
            graphicsDirty = true;
        }
    }

    private bool TryFindHigherDensityDrop(
        int drop,
        int containerIndex,
        float dropDensity,
        out int higherDensityDrop)
    {
        higherDensityDrop = -1;
        var radius = dropRadii[drop];
        var assignment = (byte)(containerIndex + 1);
        var higherDensity = dropDensity + DensitySwapComparisonTolerance;
        var maximumOffsetSquared = radius * radius * 0.85f * 0.85f;
        var above = new Vector2(0f, radius * 2f);
        var aboveLeft = new Vector2(-radius, radius * 1.7320508f);
        var aboveRight = new Vector2(radius, radius * 1.7320508f);
        const int cellRadius = 1;
        var centerCell = GetDropCollisionGridCell(positions[drop] + above);
        var centerCellX = centerCell % dropCollisionGridColumns;
        var centerCellY = centerCell / dropCollisionGridColumns;

        // Every accepted offset is within one cell of the directly-above target.
        for (var cellY = Mathf.Max(0, centerCellY - cellRadius);
            cellY <= Mathf.Min(dropCollisionGridRows - 1, centerCellY + cellRadius);
            cellY++)
        {
            for (var cellX = Mathf.Max(0, centerCellX - cellRadius);
                cellX <= Mathf.Min(dropCollisionGridColumns - 1, centerCellX + cellRadius);
                cellX++)
            {
                var cell = cellY * dropCollisionGridColumns + cellX;
                for (var neighbor = dropCollisionGridHeads[cell] - 1;
                    neighbor >= 0;
                    neighbor = dropCollisionGridNext[neighbor])
                {
                    if (neighbor == drop
                        || densitySwapActive[neighbor]
                        || containerMemberships[neighbor] == 0
                        || GetContainerAssignment(containerMemberships[neighbor]) != assignment
                        || dropVolumes[neighbor] != dropVolumes[drop])
                    {
                        continue;
                    }

                    if (HaveDifferentCerealParticleCollisionTypes(drop, neighbor))
                    {
                        continue;
                    }

                    var difference = positions[neighbor] - positions[drop];
                    if ((difference - above).sqrMagnitude > maximumOffsetSquared
                        && (difference - aboveLeft).sqrMagnitude > maximumOffsetSquared
                        && (difference - aboveRight).sqrMagnitude > maximumOffsetSquared)
                    {
                        continue;
                    }

                    if (!containers[containerIndex].Contains(positions[neighbor]))
                    {
                        continue;
                    }

                    var density = GetDropDensity(neighbor);
                    if (density <= higherDensity)
                    {
                        continue;
                    }

                    higherDensity = density;
                    higherDensityDrop = neighbor;
                }
            }
        }

        return higherDensityDrop >= 0;
    }

    private int NextDensitySwapStartIndex(int dropCount)
    {
        densitySwapSelectionRandomState ^= densitySwapSelectionRandomState << 13;
        densitySwapSelectionRandomState ^= densitySwapSelectionRandomState >> 17;
        densitySwapSelectionRandomState ^= densitySwapSelectionRandomState << 5;
        return (int)(densitySwapSelectionRandomState % (uint)dropCount);
    }

    private bool IsDensitySwapActive(int drop)
    {
        return densitySwapActive[drop];
    }

    private Vector2 GetDensitySwapVisualPosition(int drop)
    {
        var position = positions[drop];
        if (!densitySwapActive[drop])
        {
            return position;
        }

        var partner = FindActiveDensitySwapPartner(drop);
        if (partner < 0)
        {
            return position;
        }

        var progress = densitySwapProgress[drop];
        var easedProgress = progress * progress * (3f - 2f * progress);
        return Vector2.Lerp(positions[partner], position, easedProgress);
    }

    private void UpdateDensitySwapVisualPositions()
    {
        for (var drop = 0; drop < count; drop++)
        {
            if (!densitySwapActive[drop])
            {
                densitySwapVisualPositions[drop] = positions[drop];
                continue;
            }

            var partner = FindActiveDensitySwapPartner(drop);
            if (partner < 0)
            {
                densitySwapVisualPositions[drop] = positions[drop];
                continue;
            }

            if (partner < drop)
            {
                continue;
            }

            var progress = densitySwapProgress[drop];
            var easedProgress = progress * progress * (3f - 2f * progress);
            densitySwapVisualPositions[drop] = Vector2.Lerp(
                positions[partner],
                positions[drop],
                easedProgress);
            densitySwapVisualPositions[partner] = Vector2.Lerp(
                positions[drop],
                positions[partner],
                easedProgress);
        }
    }

    private void ResetDensitySwapState(int drop)
    {
        densitySwapActive[drop] = false;
        densitySwapProgress[drop] = 0f;
        densitySwapSpeeds[drop] = 0f;
        densitySwapPaths[drop] = Vector4.zero;
    }

    private void CopyDensitySwapState(int source, int destination)
    {
        densitySwapActive[destination] = densitySwapActive[source];
        densitySwapProgress[destination] = densitySwapProgress[source];
        densitySwapSpeeds[destination] = densitySwapSpeeds[source];
        densitySwapPaths[destination] = densitySwapPaths[source];
    }
}
