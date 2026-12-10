using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal static class ContainerShapeCollision
{
    private const float Epsilon = 0.001f;
    private const float SubOpeningEqualEpsilon = 0.01f;
    private const float SubOpeningFitRatio = 0.95f;
    internal const float MovementStep = 2f;
    private static Vector2[] firstPoints = Array.Empty<Vector2>();
    private static Vector2[] secondPoints = Array.Empty<Vector2>();

    internal static bool IsSubContainer(
        Vector2[] centerWallPoints,
        Vector2 position,
        float scale,
        float angle,
        float openingWidth,
        float otherOpeningWidth)
    {
        if (centerWallPoints == null || centerWallPoints.Length < 2
            || openingWidth <= 0f || otherOpeningWidth <= 0f
            || Mathf.Abs(openingWidth - otherOpeningWidth) <= SubOpeningEqualEpsilon)
        {
            return false;
        }

        EnsureBuffer(ref firstPoints, centerWallPoints.Length);
        TransformPoints(centerWallPoints, position, scale, angle, firstPoints);
        GetBounds(firstPoints, out var minimum, out var maximum);
        var minimumSide = Mathf.Min(maximum.x - minimum.x, maximum.y - minimum.y);
        return minimumSide <= otherOpeningWidth * SubOpeningFitRatio;
    }

    internal static bool TryGetLastNonOverlappingPosition(
        Vector2 startPosition,
        Vector2 targetPosition,
        float maximumStep,
        Func<Vector2, bool> wouldOverlap,
        out Vector2 lastNonOverlappingPosition,
        out Vector2 firstOverlappingPosition)
    {
        if (maximumStep <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(maximumStep));
        }

        if (wouldOverlap == null)
        {
            throw new ArgumentNullException(nameof(wouldOverlap));
        }

        var distance = Vector2.Distance(startPosition, targetPosition);
        var steps = Mathf.Max(1, Mathf.CeilToInt(distance / maximumStep));
        for (var step = 1; step <= steps; step++)
        {
            var candidatePosition = Vector2.Lerp(
                startPosition,
                targetPosition,
                (float)step / steps);
            if (!wouldOverlap(candidatePosition))
            {
                continue;
            }

            lastNonOverlappingPosition = Vector2.Lerp(
                startPosition,
                targetPosition,
                (float)(step - 1) / steps);
            firstOverlappingPosition = candidatePosition;
            return true;
        }

        lastNonOverlappingPosition = targetPosition;
        firstOverlappingPosition = targetPosition;
        return false;
    }

    internal static bool CenterWallsIntersect(
        Vector2[] firstCenterWall,
        Vector2 firstPosition,
        float firstScale,
        float firstAngle,
        bool closeFirstOpening,
        Vector2[] secondCenterWall,
        Vector2 secondPosition,
        float secondScale,
        float secondAngle,
        bool closeSecondOpening)
    {
        if (firstCenterWall == null || secondCenterWall == null
            || firstCenterWall.Length < 2 || secondCenterWall.Length < 2)
        {
            return false;
        }

        EnsureBuffer(ref firstPoints, firstCenterWall.Length);
        EnsureBuffer(ref secondPoints, secondCenterWall.Length);
        TransformPoints(firstCenterWall, firstPosition, firstScale, firstAngle, firstPoints);
        TransformPoints(secondCenterWall, secondPosition, secondScale, secondAngle, secondPoints);

        var firstSegmentCount = GetWallSegmentCount(firstPoints, closeFirstOpening);
        var secondSegmentCount = GetWallSegmentCount(secondPoints, closeSecondOpening);
        for (var firstIndex = 0; firstIndex < firstSegmentCount; firstIndex++)
        {
            var firstStart = firstPoints[firstIndex];
            var firstEnd = GetWallSegmentEnd(firstPoints, firstIndex, closeFirstOpening);
            for (var secondIndex = 0; secondIndex < secondSegmentCount; secondIndex++)
            {
                var secondStart = secondPoints[secondIndex];
                var secondEnd = GetWallSegmentEnd(secondPoints, secondIndex, closeSecondOpening);
                if (SegmentsIntersect(firstStart, firstEnd, secondStart, secondEnd))
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool ContainerWallsIntersect(
        Vector2[] firstCenterWall,
        Vector2 firstPosition,
        float firstScale,
        float firstAngle,
        float firstOpeningWidth,
        Vector2[] secondCenterWall,
        Vector2 secondPosition,
        float secondScale,
        float secondAngle,
        float secondOpeningWidth)
    {
        var firstIsSub = IsSubContainer(
            firstCenterWall,
            firstPosition,
            firstScale,
            firstAngle,
            firstOpeningWidth,
            secondOpeningWidth);
        return CenterWallsIntersect(
            firstCenterWall,
            firstPosition,
            firstScale,
            firstAngle,
            firstIsSub,
            secondCenterWall,
            secondPosition,
            secondScale,
            secondAngle,
            !firstIsSub);
    }

    internal static Vector2 GetContainerCollisionNormal(
        Vector2[] movingCenterWall,
        Vector2 movingPosition,
        float movingScale,
        float movingAngle,
        bool closeMovingOpening,
        Vector2[] obstacleCenterWall,
        Vector2 obstaclePosition,
        float obstacleScale,
        float obstacleAngle,
        bool closeObstacleOpening,
        Vector2 movement)
    {
        if (movingCenterWall == null || obstacleCenterWall == null
            || movingCenterWall.Length < 2 || obstacleCenterWall.Length < 2
            || movement.sqrMagnitude <= Epsilon * Epsilon)
        {
            return Vector2.zero;
        }

        EnsureBuffer(ref firstPoints, movingCenterWall.Length);
        EnsureBuffer(ref secondPoints, obstacleCenterWall.Length);
        TransformPoints(movingCenterWall, movingPosition, movingScale, movingAngle, firstPoints);
        TransformPoints(obstacleCenterWall, obstaclePosition, obstacleScale, obstacleAngle, secondPoints);

        var bestDistanceSquared = float.PositiveInfinity;
        var bestOpposition = float.NegativeInfinity;
        var bestNormal = Vector2.zero;
        var movementDirection = movement.normalized;
        var movingSegmentCount = GetWallSegmentCount(firstPoints, closeMovingOpening);
        var obstacleSegmentCount = GetWallSegmentCount(secondPoints, closeObstacleOpening);
        for (var obstacleIndex = 0; obstacleIndex < obstacleSegmentCount; obstacleIndex++)
        {
            var obstacleStart = secondPoints[obstacleIndex];
            var obstacleEnd = GetWallSegmentEnd(secondPoints, obstacleIndex, closeObstacleOpening);
            for (var movingIndex = 0; movingIndex < movingSegmentCount; movingIndex++)
            {
                var movingStart = firstPoints[movingIndex];
                var movingEnd = GetWallSegmentEnd(firstPoints, movingIndex, closeMovingOpening);
                var distanceSquared = SegmentDistanceSquared(
                    movingStart,
                    movingEnd,
                    obstacleStart,
                    obstacleEnd);
                ConsiderCollisionNormal(
                    obstacleStart,
                    obstacleEnd,
                    distanceSquared,
                    movementDirection,
                    ref bestDistanceSquared,
                    ref bestOpposition,
                    ref bestNormal);
            }
        }

        return bestNormal;
    }

    internal static Vector2 GetPolylineCollisionNormal(
        Vector2[] movingCenterWall,
        Vector2 movingPosition,
        float movingScale,
        float movingAngle,
        Vector2[] obstacleSegments,
        Vector2 movement)
    {
        if (movingCenterWall == null || movingCenterWall.Length < 2
            || obstacleSegments == null || obstacleSegments.Length < 2
            || movement.sqrMagnitude <= Epsilon * Epsilon)
        {
            return Vector2.zero;
        }

        EnsureBuffer(ref firstPoints, movingCenterWall.Length);
        TransformPoints(movingCenterWall, movingPosition, movingScale, movingAngle, firstPoints);

        var bestDistanceSquared = float.PositiveInfinity;
        var bestOpposition = float.NegativeInfinity;
        var bestNormal = Vector2.zero;
        var movementDirection = movement.normalized;
        for (var obstacleIndex = 0; obstacleIndex + 1 < obstacleSegments.Length; obstacleIndex += 2)
        {
            var obstacleStart = obstacleSegments[obstacleIndex];
            var obstacleEnd = obstacleSegments[obstacleIndex + 1];
            for (var movingIndex = 0; movingIndex + 1 < firstPoints.Length; movingIndex++)
            {
                var movingStart = firstPoints[movingIndex];
                var movingEnd = firstPoints[movingIndex + 1];
                var distanceSquared = SegmentDistanceSquared(
                    movingStart,
                    movingEnd,
                    obstacleStart,
                    obstacleEnd);
                ConsiderCollisionNormal(
                    obstacleStart,
                    obstacleEnd,
                    distanceSquared,
                    movementDirection,
                    ref bestDistanceSquared,
                    ref bestOpposition,
                    ref bestNormal);
            }
        }

        return bestNormal;
    }

    internal static bool CenterWallsAreNear(
        Vector2[] firstCenterWall,
        Vector2 firstPosition,
        float firstScale,
        float firstAngle,
        bool closeFirstOpening,
        Vector2[] secondCenterWall,
        Vector2 secondPosition,
        float secondScale,
        float secondAngle,
        bool closeSecondOpening,
        float maximumGap)
    {
        if (firstCenterWall == null || secondCenterWall == null
            || firstCenterWall.Length < 2 || secondCenterWall.Length < 2)
        {
            return false;
        }

        EnsureBuffer(ref firstPoints, firstCenterWall.Length);
        EnsureBuffer(ref secondPoints, secondCenterWall.Length);
        TransformPoints(firstCenterWall, firstPosition, firstScale, firstAngle, firstPoints);
        TransformPoints(secondCenterWall, secondPosition, secondScale, secondAngle, secondPoints);

        var gap = Mathf.Max(0f, maximumGap);
        var gapSquared = gap * gap;
        GetBounds(firstPoints, out var firstMin, out var firstMax);
        GetBounds(secondPoints, out var secondMin, out var secondMax);
        var boundsGapX = Mathf.Max(
            0f,
            Mathf.Max(firstMin.x - secondMax.x, secondMin.x - firstMax.x));
        var boundsGapY = Mathf.Max(
            0f,
            Mathf.Max(firstMin.y - secondMax.y, secondMin.y - firstMax.y));
        if (boundsGapX * boundsGapX + boundsGapY * boundsGapY > gapSquared)
        {
            return false;
        }

        var gapSquaredWithEpsilon = gapSquared + Epsilon;
        var firstSegmentCount = GetWallSegmentCount(firstPoints, closeFirstOpening);
        var secondSegmentCount = GetWallSegmentCount(secondPoints, closeSecondOpening);
        for (var firstIndex = 0; firstIndex < firstSegmentCount; firstIndex++)
        {
            var firstStart = firstPoints[firstIndex];
            var firstEnd = GetWallSegmentEnd(firstPoints, firstIndex, closeFirstOpening);
            for (var secondIndex = 0; secondIndex < secondSegmentCount; secondIndex++)
            {
                var secondStart = secondPoints[secondIndex];
                var secondEnd = GetWallSegmentEnd(secondPoints, secondIndex, closeSecondOpening);
                if (SegmentsIntersect(firstStart, firstEnd, secondStart, secondEnd)
                    || PointSegmentDistanceSquared(firstStart, secondStart, secondEnd)
                        <= gapSquaredWithEpsilon
                    || PointSegmentDistanceSquared(secondStart, firstStart, firstEnd)
                        <= gapSquaredWithEpsilon)
                {
                    return true;
                }
            }
        }

        return closeFirstOpening && closeSecondOpening
            && (IsPointInside(firstPoints[0], secondPoints)
                || IsPointInside(secondPoints[0], firstPoints));
    }

    internal static bool OverlapsPolylineSegments(
        Vector2[] centerWall,
        Vector2 position,
        float scale,
        float angle,
        Vector2[] segments,
        float collisionRadius)
    {
        if (centerWall == null || centerWall.Length < 2 || segments == null || segments.Length < 2)
        {
            return false;
        }

        EnsureBuffer(ref firstPoints, centerWall.Length);
        TransformPoints(centerWall, position, scale, angle, firstPoints);
        var collisionRadiusSquared = collisionRadius * collisionRadius;
        for (var segmentIndex = 0; segmentIndex + 1 < segments.Length; segmentIndex += 2)
        {
            var segmentStart = segments[segmentIndex];
            var segmentEnd = segments[segmentIndex + 1];
            for (var pointIndex = 0; pointIndex + 1 < firstPoints.Length; pointIndex++)
            {
                var edgeStart = firstPoints[pointIndex];
                var edgeEnd = firstPoints[pointIndex + 1];
                if (SegmentsIntersect(segmentStart, segmentEnd, edgeStart, edgeEnd)
                    || PointSegmentDistanceSquared(edgeStart, segmentStart, segmentEnd) <= collisionRadiusSquared
                    || PointSegmentDistanceSquared(edgeEnd, segmentStart, segmentEnd) <= collisionRadiusSquared
                    || PointSegmentDistanceSquared(segmentStart, edgeStart, edgeEnd) <= collisionRadiusSquared
                    || PointSegmentDistanceSquared(segmentEnd, edgeStart, edgeEnd) <= collisionRadiusSquared)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void EnsureBuffer(ref Vector2[] buffer, int length)
    {
        if (buffer.Length != length)
        {
            buffer = new Vector2[length];
        }
    }

    private static int GetWallSegmentCount(Vector2[] points, bool closeOpening)
    {
        return points.Length - 1 + (closeOpening ? 1 : 0);
    }

    private static Vector2 GetWallSegmentEnd(Vector2[] points, int segmentIndex, bool closeOpening)
    {
        return closeOpening && segmentIndex == points.Length - 1
            ? points[0]
            : points[segmentIndex + 1];
    }

    private static void TransformPoints(
        Vector2[] points,
        Vector2 position,
        float scale,
        float angle,
        Vector2[] transformed)
    {
        var rotation = Quaternion.Euler(0f, 0f, angle);
        for (var i = 0; i < points.Length; i++)
        {
            var point = rotation * (points[i] * scale);
            transformed[i] = position + new Vector2(point.x, point.y);
        }
    }

    private static void GetBounds(Vector2[] points, out Vector2 minimum, out Vector2 maximum)
    {
        minimum = points[0];
        maximum = points[0];
        for (var i = 1; i < points.Length; i++)
        {
            minimum = Vector2.Min(minimum, points[i]);
            maximum = Vector2.Max(maximum, points[i]);
        }
    }

    private static bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        var abC = Cross(b - a, c - a);
        var abD = Cross(b - a, d - a);
        var cdA = Cross(d - c, a - c);
        var cdB = Cross(d - c, b - c);
        if (((abC > Epsilon && abD < -Epsilon) || (abC < -Epsilon && abD > Epsilon))
            && ((cdA > Epsilon && cdB < -Epsilon) || (cdA < -Epsilon && cdB > Epsilon)))
        {
            return true;
        }

        return Mathf.Abs(abC) <= Epsilon && IsOnSegment(c, a, b)
            || Mathf.Abs(abD) <= Epsilon && IsOnSegment(d, a, b)
            || Mathf.Abs(cdA) <= Epsilon && IsOnSegment(a, c, d)
            || Mathf.Abs(cdB) <= Epsilon && IsOnSegment(b, c, d);
    }

    private static bool IsOnSegment(Vector2 point, Vector2 start, Vector2 end)
    {
        return point.x >= Mathf.Min(start.x, end.x) - Epsilon
            && point.x <= Mathf.Max(start.x, end.x) + Epsilon
            && point.y >= Mathf.Min(start.y, end.y) - Epsilon
            && point.y <= Mathf.Max(start.y, end.y) + Epsilon;
    }

    private static float PointSegmentDistanceSquared(Vector2 point, Vector2 start, Vector2 end)
    {
        var direction = end - start;
        var lengthSquared = direction.sqrMagnitude;
        if (lengthSquared <= Epsilon * Epsilon)
        {
            return (point - start).sqrMagnitude;
        }

        var projection = Mathf.Clamp01(Vector2.Dot(point - start, direction) / lengthSquared);
        return (point - (start + direction * projection)).sqrMagnitude;
    }

    private static float SegmentDistanceSquared(Vector2 firstStart, Vector2 firstEnd, Vector2 secondStart, Vector2 secondEnd)
    {
        if (SegmentsIntersect(firstStart, firstEnd, secondStart, secondEnd))
        {
            return 0f;
        }

        return Mathf.Min(
            Mathf.Min(
                PointSegmentDistanceSquared(firstStart, secondStart, secondEnd),
                PointSegmentDistanceSquared(firstEnd, secondStart, secondEnd)),
            Mathf.Min(
                PointSegmentDistanceSquared(secondStart, firstStart, firstEnd),
                PointSegmentDistanceSquared(secondEnd, firstStart, firstEnd)));
    }

    private static void ConsiderCollisionNormal(
        Vector2 obstacleStart,
        Vector2 obstacleEnd,
        float distanceSquared,
        Vector2 movementDirection,
        ref float bestDistanceSquared,
        ref float bestOpposition,
        ref Vector2 bestNormal)
    {
        var obstacleDirection = obstacleEnd - obstacleStart;
        if (obstacleDirection.sqrMagnitude <= Epsilon * Epsilon)
        {
            return;
        }

        var normal = new Vector2(-obstacleDirection.y, obstacleDirection.x).normalized;
        var opposition = -Vector2.Dot(normal, movementDirection);
        if (opposition < 0f)
        {
            normal = -normal;
            opposition = -opposition;
        }

        if (distanceSquared < bestDistanceSquared - Epsilon
            || (Mathf.Abs(distanceSquared - bestDistanceSquared) <= Epsilon
                && opposition > bestOpposition))
        {
            bestDistanceSquared = distanceSquared;
            bestOpposition = opposition;
            bestNormal = normal;
        }
    }

    private static bool IsPointInside(Vector2 point, Vector2[] polygon)
    {
        var inside = false;
        for (int i = 0, previous = polygon.Length - 1; i < polygon.Length; previous = i++)
        {
            var currentPoint = polygon[i];
            var previousPoint = polygon[previous];
            if ((currentPoint.y > point.y) != (previousPoint.y > point.y)
                && point.x < (previousPoint.x - currentPoint.x)
                * (point.y - currentPoint.y)
                / (previousPoint.y - currentPoint.y)
                + currentPoint.x)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static float Cross(Vector2 first, Vector2 second)
    {
        return first.x * second.y - first.y * second.x;
    }
}
