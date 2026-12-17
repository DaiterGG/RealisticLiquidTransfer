using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal static class ContainerMovementSystem
{
    internal const float DefaultMaximumDragLeashDistance = 100f;
    private const int MaximumSlideContacts = 3;
    private const int ContactNormalSamples = 16;
    private const float ContactNormalProbeDistance = ContainerShapeCollision.MovementStep * 2f;

    internal static Vector2 TryAdvance(
        Vector2 startPosition,
        Vector2 targetPosition,
        float maximumStep,
        Func<Vector2, bool> canPlace)
    {
        if (maximumStep <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumStep));
        }
        if (canPlace == null)
        {
            throw new ArgumentNullException(nameof(canPlace));
        }

        var movement = targetPosition - startPosition;
        var distance = movement.magnitude;
        if (distance <= Mathf.Epsilon)
        {
            return startPosition;
        }

        var direction = movement / distance;
        var position = startPosition;
        var remaining = distance;
        while (remaining > Mathf.Epsilon)
        {
            var step = Mathf.Min(maximumStep, remaining);
            var candidate = position + direction * step;
            if (!canPlace(candidate))
            {
                break;
            }

            position = candidate;
            remaining -= step;
        }

        return position;
    }

    internal static bool TryMove(
        RectTransform transform,
        Vector2 targetPosition,
        Func<bool> wouldOverlap,
        out Vector2 lastNonOverlappingPosition,
        out Vector2 firstOverlappingPosition)
    {
        return TryMove(
            transform,
            targetPosition,
            wouldOverlap,
            DefaultMaximumDragLeashDistance,
            out lastNonOverlappingPosition,
            out firstOverlappingPosition);
    }

    internal static bool TryMove(
        RectTransform transform,
        Vector2 targetPosition,
        Func<bool> wouldOverlap,
        float maximumDragLeashDistance,
        out Vector2 lastNonOverlappingPosition,
        out Vector2 firstOverlappingPosition)
    {
        if (!transform)
        {
            throw new ArgumentNullException(nameof(transform));
        }

        if (wouldOverlap == null)
        {
            throw new ArgumentNullException(nameof(wouldOverlap));
        }

        if (maximumDragLeashDistance < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumDragLeashDistance));
        }

        var currentPosition = transform.anchoredPosition;
        var requestedPosition = targetPosition;
        var encounteredOverlap = false;
        firstOverlappingPosition = currentPosition;

        for (var contact = 0; contact < MaximumSlideContacts; contact++)
        {
            var movement = requestedPosition - currentPosition;
            if (movement.sqrMagnitude <= Mathf.Epsilon)
            {
                break;
            }

            var foundContact = ContainerShapeCollision.TryGetLastNonOverlappingPosition(
                currentPosition,
                requestedPosition,
                ContainerShapeCollision.MovementStep,
                candidatePosition =>
                {
                    transform.anchoredPosition = candidatePosition;
                    return wouldOverlap();
                },
                out lastNonOverlappingPosition,
                out var overlappingPosition);
            if (!foundContact)
            {
                currentPosition = requestedPosition;
                break;
            }

            if (!encounteredOverlap)
            {
                firstOverlappingPosition = overlappingPosition;
            }

            encounteredOverlap = true;
            var contactNormal = FindContactNormal(
                transform,
                overlappingPosition,
                movement,
                wouldOverlap);
            currentPosition = lastNonOverlappingPosition;

            var remainingMovement = targetPosition - currentPosition;
            var movementIntoSurface = Vector2.Dot(remainingMovement, contactNormal);
            if (movementIntoSurface < 0f)
            {
                remainingMovement -= contactNormal * movementIntoSurface;
            }

            var slidePosition = currentPosition + remainingMovement;
            if (Vector2.Distance(targetPosition, slidePosition) > maximumDragLeashDistance
                || (slidePosition - currentPosition).sqrMagnitude <= Mathf.Epsilon)
            {
                break;
            }

            requestedPosition = slidePosition;
        }

        transform.anchoredPosition = currentPosition;
        lastNonOverlappingPosition = currentPosition;
        return encounteredOverlap;
    }

    private static Vector2 FindContactNormal(
        RectTransform transform,
        Vector2 contactPosition,
        Vector2 movement,
        Func<bool> wouldOverlap)
    {
        var opposingMovement = -movement.normalized;
        var contactNormal = opposingMovement;
        var bestAlignment = float.NegativeInfinity;
        for (var sample = 0; sample < ContactNormalSamples; sample++)
        {
            var angle = sample * (Mathf.PI * 2f / ContactNormalSamples);
            var candidateNormal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            transform.anchoredPosition = contactPosition
                + candidateNormal * ContactNormalProbeDistance;
            if (wouldOverlap())
            {
                continue;
            }

            var alignment = Vector2.Dot(candidateNormal, opposingMovement);
            if (alignment > bestAlignment)
            {
                bestAlignment = alignment;
                contactNormal = candidateNormal;
            }
        }

        transform.anchoredPosition = contactPosition;
        return contactNormal;
    }
}

internal sealed partial class LiquidSimulation
{
    private const int MillilitersPerDropTier = 500;
    private const int MaximumDropVolume = (MaximumDrops + MillilitersPerDropTier - 1)
        / MillilitersPerDropTier;

    internal int DropCollisionPasses
    {
        get => dropCollisionPasses;
        set => dropCollisionPasses = Mathf.Clamp(
            value,
            MinimumDropCollisionPasses,
            MaximumDropCollisionPasses);
    }

    internal float WallContactOffset
    {
        get => wallContactOffset;
        set => wallContactOffset = Mathf.Clamp(
            float.IsNaN(value) || float.IsInfinity(value)
                ? DefaultWallContactOffset
                : value,
            MinimumWallContactOffset,
            MaximumWallContactOffset);
    }

    internal float WallRecoveryPushSpeed
    {
        get => wallRecoveryPushSpeed;
        set => wallRecoveryPushSpeed = Mathf.Clamp(
            float.IsNaN(value) || float.IsInfinity(value)
                ? DefaultWallRecoveryPushSpeed
                : value,
            0f,
            MaximumWallRecoveryPushSpeed);
    }

    private void SeedContainer(ContainerShape container, int amount)
    {
        var containerIndex = Array.IndexOf(containers, container);
        if (containerIndex < 0)
        {
            throw new InvalidOperationException("Cannot seed liquid into an unknown container.");
        }

        var targetVolume = GetContainerDropSize(containerIndex + 1);
        var targetDropRadius = GetDropRadiusForVolume(targetVolume);
        biggestDropSize = Mathf.Max(biggestDropSize, targetDropRadius);

        if (amount <= 0)
        {
            return;
        }

        if (container.CenterWall.Length < 3)
        {
            Plugin.LogWarning("Initial liquid seeding skipped: container center wall is unavailable.");
            return;
        }

        var firstPoint = container.ToRootPoint(container.CenterWall[0]);
        var minimum = firstPoint;
        var maximum = firstPoint;
        foreach (var centerWallPoint in container.CenterWall)
        {
            var point = container.ToRootPoint(centerWallPoint);
            minimum = Vector2.Min(minimum, point);
            maximum = Vector2.Max(maximum, point);
        }

        var seeded = 0;
        var remaining = amount;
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
                var layerAmount = Mathf.Min(
                    GetRemainingDensityLayerAmount(containerIndex),
                    remainingSimulatedAmounts[containerIndex]);
                if (layerAmount <= 0.00001f)
                {
                    break;
                }

                var candidate = new Vector2(x, y);
                var layerVolume = Mathf.CeilToInt(layerAmount - 0.00001f);
                var volume = Mathf.Min(targetVolume, Mathf.Min(remaining, layerVolume));
                var candidateRadius = GetDropRadiusForVolume(volume);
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

    private static int GetDropSizeForCapacity(float capacity)
    {
        if (float.IsNaN(capacity) || float.IsInfinity(capacity))
        {
            capacity = 0f;
        }

        return Mathf.Clamp(
            Mathf.FloorToInt(Mathf.Max(0f, capacity) / MillilitersPerDropTier) + 1,
            1,
            MaximumDropVolume);
    }

    internal void RefreshContainerGeometry(RectTransform transform = null)
    {
        foreach (var container in containers)
        {
            if (transform == null || container.Transform == transform)
            {
                container.RefreshBoundaries();
            }
        }

    }

    internal bool TryGetContainerOpeningPositions(
        int containerIndex,
        out Vector2 currentStart,
        out Vector2 currentEnd,
        out Vector2 previousStart,
        out Vector2 previousEnd)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        var container = containers[containerIndex];
        currentStart = container.OpeningStart;
        currentEnd = container.OpeningEnd;
        previousStart = container.PreviousOpeningStart;
        previousEnd = container.PreviousOpeningEnd;
        return container.HasOpening && container.HasPreviousOpening;
    }

    private byte GetContainerAssignment(Vector2 position, float radius)
    {
        for (var i = 0; i < containers.Length; i++)
        {
            var container = containers[i];
            if ((radius <= dropRadius && container.IsInsidePaddedRectangle(position))
                || container.Contains(position))
            {
                return (byte)(i + 1);
            }
        }

        return 0;
    }

    internal int GetContainerIndexAtPoint(Vector2 point)
    {
        var memberships = GetContainerMemberships(point);
        if (containers.Length == 2 && memberships == BothContainerMemberships)
        {
            return GetSubContainerIndex();
        }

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

        return containerAmountState.GetDropCount(containerIndex);
    }

    internal int[] GetFinalContainerDropCounts()
    {
        var finalCounts = new int[containers.Length];
        containerAmountState.CopyDropCounts(finalCounts);
        return finalCounts;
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
            if (GetContainerAssignment(containerMemberships[drop]) != assignment)
            {
                continue;
            }

            var contactDistance = maximumDistance + dropRadii[drop];
            if ((positions[drop] - point).sqrMagnitude <= contactDistance * contactDistance)
            {
                return true;
            }
        }

        return false;
    }

}
