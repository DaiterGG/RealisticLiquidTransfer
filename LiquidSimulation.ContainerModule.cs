using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
    private const int MillilitersPerDropTier = 500;
    private const int MaximumDropVolume = (MaximumDrops + MillilitersPerDropTier - 1)
        / MillilitersPerDropTier;

    private void SeedContainer(ContainerShape container, int amount)
    {
        if (amount <= 0)
        {
            return;
        }

        if (container.Outline.Length < 3)
        {
            Plugin.LogWarning("Initial liquid seeding skipped: container outline is unavailable.");
            return;
        }

        var firstPoint = container.ToRootPoint(container.Outline[0]);
        var minimum = firstPoint;
        var maximum = firstPoint;
        foreach (var outlinePoint in container.Outline)
        {
            var point = container.ToRootPoint(outlinePoint);
            minimum = Vector2.Min(minimum, point);
            maximum = Vector2.Max(maximum, point);
        }

        var containerIndex = Array.IndexOf(containers, container);
        if (containerIndex < 0)
        {
            throw new InvalidOperationException("Cannot seed liquid into an unknown container.");
        }

        var seeded = 0;
        var remaining = amount;
        var targetVolume = GetContainerDropSize(containerIndex + 1);
        var targetDropRadius = GetContainerDropRadius(containerIndex, targetVolume);
        var row = 0;
        var topSeededPosition = Vector2.zero;
        for (var y = minimum.y;
            y <= maximum.y && remaining > 0 && count < MaximumDrops;
            y += targetDropRadius * initialPacking * 0.8660254f, row++)
        {
            var xOffset = (row & 1) == 0 ? 0f : targetDropRadius;
            for (var x = minimum.x + targetDropRadius + xOffset;
                x <= maximum.x - targetDropRadius
                    && remaining > 0
                    && count < MaximumDrops;
                x += targetDropRadius * initialPacking)
            {
                var candidate = new Vector2(x, y);
                var volume = Mathf.Min(targetVolume, remaining);
                var candidateRadius = GetContainerDropRadius(containerIndex, volume);
                var classification = container.Classify(candidate);
                if (!classification.IsInside
                    || classification.DistanceSquared < candidateRadius * candidateRadius)
                {
                    continue;
                }

                AddDrop(
                    candidate,
                    Vector2.zero,
                    (byte)(containerIndex + 1),
                    volume,
                    seedFromProfile: true);
                topSeededPosition = candidate;
                seeded += volume;
                remaining -= volume;
            }
        }

#if LIQUID_TRANSFER_DEBUG_SUPPORT || LIQUID_TRANSFER_DIAGNOSTICS
        if (topSeededDropId == 0 && seeded > 0)
        {
            topSeededDropId = nextDropId - 1;
            DebugLog.Write(
                $"Top seeded drop spawned: id={topSeededDropId}, container={containerIndex + 1}, "
                + $"position=({topSeededPosition.x:F2},{topSeededPosition.y:F2}), "
                + $"radius={dropRadius:F2}.");
        }
#endif

        if (seeded < amount)
        {
            Plugin.LogWarning(
                $"Could only seed {seeded} of {amount} initial drops in container {containerIndex + 1}.");
        }
    }

    private int GetContainerDropSize(int assignment) => containerDropSizes[assignment - 1];

    private static int GetDropSizeForCapacity(float capacity) =>
        float.IsNaN(capacity) || float.IsInfinity(capacity) || capacity < 0f
            ? throw new ArgumentOutOfRangeException(nameof(capacity))
            : Mathf.Clamp(
                Mathf.FloorToInt(capacity / MillilitersPerDropTier) + 1,
                1,
                MaximumDropVolume);

    private void RefreshContainerGeometry(RectTransform transform = null)
    {
        foreach (var container in containers)
        {
            if (transform == null || container.Transform == transform)
            {
                container.RefreshBoundaries();
                if (transform != null)
                {
                    return;
                }
            }
        }
    }

    private byte GetContainerAssignment(Vector2 position, float radius)
    {
        for (var i = 0; i < containers.Length; i++)
        {
            if ((radius <= dropRadius && containers[i].IsInsidePaddedRectangle(position))
                || containers[i].Contains(position))
            {
                return (byte)(i + 1);
            }
        }

        return 0;
    }

    private int GetContainerIndexAtPoint(Vector2 point)
    {
        for (var i = 0; i < containers.Length; i++)
        {
            if (containers[i].Contains(point))
            {
                return i;
            }
        }

        return -1;
    }

    internal int GetContainerDropCount(int containerIndex)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        return GetContainerDropCount(containerIndex, true);
    }

    internal int[] GetFinalContainerDropCounts()
    {
        return GetContainerDropCounts(false);
    }

    private int[] GetContainerDropCounts(bool byAssignment)
    {
        var finalCounts = new int[containers.Length];
        for (var i = 0; i < count; i++)
        {
            var containerIndex = GetContainerIndexForDrop(i, byAssignment);
            if ((uint)containerIndex < finalCounts.Length)
            {
                finalCounts[containerIndex] += dropVolumes[i];
            }
        }

        return finalCounts;
    }

    private int GetContainerDropCount(int containerIndex, bool byAssignment)
    {
        var assignedCount = 0;
        for (var i = 0; i < count; i++)
        {
            if (GetContainerIndexForDrop(i, byAssignment) == containerIndex)
            {
                assignedCount += dropVolumes[i];
            }
        }

        return assignedCount;
    }

    private int GetContainerIndexForDrop(int drop, bool byAssignment)
    {
        return byAssignment
            ? containerAssignments[drop] > 0
                ? containerAssignments[drop] - 1
                : -1
            : GetContainingContainerIndex(positions[drop], drop);
    }

    internal bool IsInsideContainer(Vector2 point)
    {
        return GetContainerIndexAtPoint(point) >= 0;
    }

    internal bool ContainsContainer(int containerIndex, Vector2 point)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        return containers[containerIndex].Contains(point);
    }

    internal void SetSyringePistonPosition(int containerIndex, float localY)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        if (float.IsNaN(localY) || float.IsInfinity(localY))
        {
            throw new ArgumentOutOfRangeException(nameof(localY));
        }

        syringePistonLocalY[containerIndex] = localY;
    }

    internal bool HasContainerDropNear(int containerIndex, Vector2 point, float maximumDistance)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        if (maximumDistance < 0f || float.IsNaN(maximumDistance))
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDistance));
        }

        var assignment = (byte)(containerIndex + 1);
        for (var drop = 0; drop < count; drop++)
        {
            if (containerAssignments[drop] != assignment)
            {
                continue;
            }

            var contactDistance = maximumDistance + GetDropRadius(drop);
            if ((positions[drop] - point).sqrMagnitude <= contactDistance * contactDistance)
            {
                return true;
            }
        }

        return false;
    }

    internal void TranslateContainerDrops(
        RectTransform transform,
        Vector2 translation,
        Vector2 movementInfluence)
    {
        if (simulationFrozen)
        {
            RefreshContainerGeometry(transform);
            return;
        }

        translation = Vector2.Scale(
            translation,
            new Vector2(
                Mathf.Clamp01(movementInfluence.x),
                Mathf.Clamp01(movementInfluence.y)));
        if (translation.sqrMagnitude <= Mathf.Epsilon)
        {
            RefreshContainerGeometry(transform);
            return;
        }

        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            if (containers[containerIndex].Transform != transform)
            {
                continue;
            }

            var assignment = (byte)(containerIndex + 1);
            for (var i = 0; i < count; i++)
            {
                if (containerAssignments[i] != assignment)
                {
                    continue;
                }

                positions[i] += translation;
                previousPositions[i] += translation;
            }

            graphicsDirty = true;
            containers[containerIndex].RefreshBoundaries();
            return;
        }
    }

    internal void ApplyContainerPoseChange(
        RectTransform transform,
        Vector2 previousPosition,
        float previousAngle,
        Vector2 currentPosition,
        float currentAngle,
        Vector2 movementInfluence)
    {
        if (simulationFrozen)
        {
            RefreshContainerGeometry(transform);
            return;
        }

        var oldRadians = previousAngle * Mathf.Deg2Rad;
        var oldCos = Mathf.Cos(oldRadians);
        var oldSin = Mathf.Sin(oldRadians);
        var newRadians = currentAngle * Mathf.Deg2Rad;
        var newCos = Mathf.Cos(newRadians);
        var newSin = Mathf.Sin(newRadians);
        var influence = new Vector2(
            Mathf.Clamp01(movementInfluence.x),
            Mathf.Clamp01(movementInfluence.y));

        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            if (containers[containerIndex].Transform != transform)
            {
                continue;
            }

            var assignment = (byte)(containerIndex + 1);
            for (var i = 0; i < count; i++)
            {
                if (containerAssignments[i] != assignment)
                {
                    continue;
                }

                var previousOffset = positions[i] - previousPosition;
                var localOffset = new Vector2(
                    previousOffset.x * oldCos + previousOffset.y * oldSin,
                    -previousOffset.x * oldSin + previousOffset.y * oldCos);
                var currentOffset = new Vector2(
                    localOffset.x * newCos - localOffset.y * newSin,
                    localOffset.x * newSin + localOffset.y * newCos);
                var targetPosition = currentPosition + currentOffset;
                var appliedDelta = Vector2.Scale(targetPosition - positions[i], influence);
                positions[i] += appliedDelta;
                previousPositions[i] += appliedDelta;
            }

            graphicsDirty = true;
            containers[containerIndex].RefreshBoundaries();
            return;
        }
    }
}
