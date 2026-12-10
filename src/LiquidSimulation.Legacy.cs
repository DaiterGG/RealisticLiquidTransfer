using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
    private void ResolveContainerWallCrossingsLegacy()
    {
        for (var drop = 0; drop < count; drop++)
        {
            ResolveDropWallCrossing(drop);
        }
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
}
