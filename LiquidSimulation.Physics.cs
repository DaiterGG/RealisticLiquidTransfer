using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
    private readonly byte[] frameStartContainerAssignments = new byte[MaximumDrops];

    internal void Tick(float deltaTime)
    {
        deltaTime = Mathf.Clamp(deltaTime, 0f, 0.1f);
        var shouldReturn = false;
        HandleDebugFrozenTick(ref shouldReturn);
        if (shouldReturn)
        {
            return;
        }

        velocityRampElapsed = Mathf.Min(
            VelocityRampDuration,
            velocityRampElapsed + deltaTime);
        simulationTime = Mathf.Min(simulationTime + deltaTime, FixedStep * 3f);
        var steps = 0;
        while (simulationTime >= FixedStep && steps < 3)
        {
            Step(FixedStep);
            simulationTime -= FixedStep;
            steps++;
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
        for (var drop = 0; drop < count; drop++)
        {
            frameStartContainerAssignments[drop] = containerAssignments[drop];
        }

        foreach (var container in containers)
        {
            container.RefreshBoundaries();
        }

        var velocityRampRatio = Mathf.Lerp(
            0f,
            1f,
            Mathf.Clamp01(velocityRampElapsed / VelocityRampDuration));
        for (var i = 0; i < count; i++)
        {
            previousPositions[i] = positions[i];
            velocities[i].y -= Gravity * GravityMultiplier * deltaTime;
            velocities[i] *= velocityRampRatio;
            positions[i] += velocities[i] * deltaTime;
        }

        for (var i = 0; i < count; i++)
        {
            velocities[i] = (positions[i] - previousPositions[i]) / deltaTime;
        }

        RemoveOffscreenDrops();
        ReconcileDropAssignments();
    }

    private void ReconcileDropAssignments()
    {
        for (var drop = 0; drop < count; drop++)
        {
            var startingAssignment = frameStartContainerAssignments[drop];
            var startingMemberships = containerMemberships[drop];
            var memberships = GetContainerMemberships(positions[drop]);
            var assignment = GetContainerAssignment(memberships);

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
                }
            }

            if (startingMemberships != memberships
                || containerAssignments[drop] != assignment)
            {
                containerMemberships[drop] = memberships;
                containerAssignments[drop] = assignment;
                RefreshDebugDropColor(drop);
            }
        }
    }

    private void RemoveOffscreenDrops()
    {
        var removedAny = false;
        for (var drop = 0; drop < count;)
        {
            if (!IsOutsideScreen(positions[drop], GetDropRadius(drop)))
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
                containerAssignments[drop]);
            totalLiquidUnits -= dropVolumes[drop];
            ReleaseDropLiquidUnits(drop);
            count--;
            if (drop != count)
            {
                positions[drop] = positions[count];
                previousPositions[drop] = previousPositions[count];
                velocities[drop] = velocities[count];
                dropIds[drop] = dropIds[count];
                dropVolumes[drop] = dropVolumes[count];
                containerMemberships[drop] = containerMemberships[count];
                containerAssignments[drop] = containerAssignments[count];
                dropColors[drop] = dropColors[count];
                dropUnitHeads[drop] = dropUnitHeads[count];
                dropUnitTails[drop] = dropUnitTails[count];
                frameStartContainerAssignments[drop] =
                    frameStartContainerAssignments[count];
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

    private float GetDropRadius(int index)
    {
        var assignment = containerAssignments[index];
        return GetContainerDropRadius(
            assignment > 0 ? assignment - 1 : -1,
            dropVolumes[index]);
    }

    private float GetContainerDropRadius(int containerIndex, int volume)
    {
        var multiplier = (uint)containerIndex < containerDropRadiusMultipliers.Length
            ? containerDropRadiusMultipliers[containerIndex]
            : 1f;
        return dropRadius
            * Mathf.Sqrt(Mathf.Max(1, volume))
            * multiplier;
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
        containerAssignments[drop] = GetContainerAssignment(memberships);
        RefreshDebugDropColor(drop);
    }

    private sealed class ContainerShape
    {
        private readonly RectTransform root;
        private readonly RectTransform transform;
        private readonly Vector2[] transformedCenterWall;
        private readonly float openingWidth;
        private Rect paddedInteriorRectangle;
        private float maximumDropRadius;

        internal ContainerShape(
            RectTransform root,
            RectTransform transform,
            Vector2[] centerWall,
            float openingWidth)
        {
            this.root = root;
            this.transform = transform;
            this.openingWidth = openingWidth;
            CenterWall = centerWall ?? Array.Empty<Vector2>();
            transformedCenterWall = new Vector2[CenterWall.Length];
            RefreshBoundaries();
        }

        internal Vector2[] CenterWall { get; }
        internal RectTransform Transform => transform;
        internal Vector2 Minimum { get; private set; }
        internal Vector2 Maximum { get; private set; }
        internal Vector2 Center { get; private set; }

        internal Vector2 ToRootPoint(Vector2 localPoint)
        {
            return root.InverseTransformPoint(transform.TransformPoint(localPoint));
        }

        internal void SetMaximumDropRadius(float radius)
        {
            maximumDropRadius = radius;
        }

        internal void RefreshBoundaries()
        {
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
            var inside = Contains(point);
            return new PointClassification(
                inside,
                GetNearestDistanceSquared(point, transformedCenterWall));
        }

        private float GetNearestDistanceSquared(Vector2 point, Vector2[] points)
        {
            if (points.Length < 2)
            {
                return float.PositiveInfinity;
            }

            var nearest = float.PositiveInfinity;
            for (var i = 0; i < points.Length - 1; i++)
            {
                var start = points[i];
                var end = points[i + 1];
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
            if (transformedCenterWall.Length < 3)
            {
                return false;
            }

            return IsInsidePolygon(rootPoint, transformedCenterWall);
        }

        private static bool IsInsidePolygon(Vector2 point, Vector2[] outline)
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
