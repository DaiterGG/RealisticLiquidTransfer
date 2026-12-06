using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal static class FunnelGeometry
{
    internal const float RimFitRatio = 0.95f;
    internal const float OutletGapRatio = 0.84f;
    internal const float RimInsertionMargin = LiquidSimulation.DefaultDropRadius;
    internal const float WallCollisionHalfWidth = 0.75f;
    internal const int WallPointCount = 8;

    private const float ReferenceSpriteWidth = 59f;
    private const float ReferenceSpriteHeight = 88f;
    private const float FittedOutletGapPixels = 12f;

    private static readonly Vector2 TopPoint = new Vector2(27f, 43f);
    private static readonly Vector2 BendPoint = new Vector2(-27f, -12.5f);
    private static readonly Vector2 OutletPoint = new Vector2(-27f, -43f);

    internal static float PositionSides(
        RectTransform leftSide,
        RectTransform rightSide,
        Vector2 spriteSize,
        Vector2 openingCenter,
        float targetTopWidth,
        float outletGap)
    {
        if (!leftSide || !rightSide)
        {
            throw new ArgumentNullException(!leftSide ? nameof(leftSide) : nameof(rightSide));
        }

        if (spriteSize.x <= 0f || spriteSize.y <= 0f || targetTopWidth <= 0f || outletGap < 0f)
        {
            throw new ArgumentOutOfRangeException(
                outletGap < 0f ? nameof(outletGap) : nameof(targetTopWidth));
        }

        var topPoint = ToSpriteLocalPoint(TopPoint, spriteSize);
        var outletPoint = ToSpriteLocalPoint(OutletPoint, spriteSize);
        var fittedOutletGap = FittedOutletGapPixels * spriteSize.x / ReferenceSpriteWidth;
        var scale = targetTopWidth * RimFitRatio
            / (2f * (topPoint.x - outletPoint.x) + fittedOutletGap);
        var sideOffset = -outletPoint.x * scale + outletGap * 0.5f;
        var verticalOffset = openingCenter.y - RimInsertionMargin - outletPoint.y * scale;

        leftSide.sizeDelta = spriteSize;
        leftSide.localRotation = Quaternion.identity;
        leftSide.localScale = new Vector3(-scale, scale, 1f);
        leftSide.anchoredPosition = new Vector2(openingCenter.x - sideOffset, verticalOffset);

        rightSide.sizeDelta = spriteSize;
        rightSide.localRotation = Quaternion.identity;
        rightSide.localScale = new Vector3(scale, scale, 1f);
        rightSide.anchoredPosition = new Vector2(openingCenter.x + sideOffset, verticalOffset);
        return scale;
    }

    internal static Vector2 GetInitialCenter(
        RectTransform root,
        RectTransform receiver,
        Vector2 spriteSize,
        float scale,
        float outletGap,
        float receiverGap)
    {
        if (!root || !receiver)
        {
            throw new ArgumentNullException(!root ? nameof(root) : nameof(receiver));
        }

        if (spriteSize.x <= 0f || spriteSize.y <= 0f || scale <= 0f
            || outletGap < 0f || receiverGap < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(scale));
        }

        var receiverCorners = new Vector3[4];
        receiver.GetWorldCorners(receiverCorners);
        var receiverLeft = float.PositiveInfinity;
        var receiverTop = float.NegativeInfinity;
        foreach (var corner in receiverCorners)
        {
            var point = root.InverseTransformPoint(corner);
            receiverLeft = Mathf.Min(receiverLeft, point.x);
            receiverTop = Mathf.Max(receiverTop, point.y);
        }

        var outletPoint = ToSpriteLocalPoint(OutletPoint, spriteSize);
        var spriteHalfWidth = spriteSize.x * 0.5f;
        var spriteHalfHeight = spriteSize.y * 0.5f;
        var rightExtent = (spriteHalfWidth - outletPoint.x) * scale + outletGap * 0.5f;
        var topExtent = (spriteHalfHeight - outletPoint.y) * scale;
        return new Vector2(
            receiverLeft - receiverGap - rightExtent,
            receiverTop + RimInsertionMargin - topExtent);
    }

    internal static void WriteWallPoints(
        RectTransform root,
        RectTransform leftSide,
        RectTransform rightSide,
        Vector2 spriteSize,
        Vector2[] wallPoints)
    {
        if (!root || !leftSide || !rightSide)
        {
            throw new ArgumentNullException(nameof(root));
        }

        ValidateWallPoints(wallPoints);

        var topPoint = ToSpriteLocalPoint(TopPoint, spriteSize);
        var bendPoint = ToSpriteLocalPoint(BendPoint, spriteSize);
        var outletPoint = ToSpriteLocalPoint(OutletPoint, spriteSize);

        WriteSideWallPoints(root, leftSide, topPoint, bendPoint, outletPoint, wallPoints, 0);
        WriteSideWallPoints(root, rightSide, topPoint, bendPoint, outletPoint, wallPoints, 4);
    }

    internal static Rect GetBoundingBox(Vector2[] wallPoints)
    {
        ValidateWallPoints(wallPoints);

        var minimumX = float.PositiveInfinity;
        var minimumY = float.PositiveInfinity;
        var maximumX = float.NegativeInfinity;
        var maximumY = float.NegativeInfinity;
        foreach (var point in wallPoints)
        {
            minimumX = Mathf.Min(minimumX, point.x);
            minimumY = Mathf.Min(minimumY, point.y);
            maximumX = Mathf.Max(maximumX, point.x);
            maximumY = Mathf.Max(maximumY, point.y);
        }

        return Rect.MinMaxRect(minimumX, minimumY, maximumX, maximumY);
    }

    internal static bool MovementIntersectsBoundingBox(
        Vector2 start,
        Vector2 end,
        Rect bounds,
        float padding)
    {
        if (padding < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(padding));
        }

        return Mathf.Min(start.x, end.x) <= bounds.xMax + padding
            && Mathf.Max(start.x, end.x) >= bounds.xMin - padding
            && Mathf.Min(start.y, end.y) <= bounds.yMax + padding
            && Mathf.Max(start.y, end.y) >= bounds.yMin - padding;
    }

    internal static bool CrossesWall(
        Vector2 start,
        Vector2 end,
        Vector2[] wallPoints)
    {
        ValidateWallPoints(wallPoints);
        for (var side = 0; side < WallPointCount; side += 4)
        {
            for (var point = side; point < side + 4; point += 2)
            {
                if (SegmentsIntersect(
                    start,
                    end,
                    wallPoints[point],
                    wallPoints[point + 1]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void WriteSideWallPoints(
        RectTransform root,
        RectTransform side,
        Vector2 topPoint,
        Vector2 bendPoint,
        Vector2 outletPoint,
        Vector2[] wallPoints,
        int index)
    {
        wallPoints[index] = ToRootPoint(root, side, topPoint);
        wallPoints[index + 1] = ToRootPoint(root, side, bendPoint);
        wallPoints[index + 2] = wallPoints[index + 1];
        wallPoints[index + 3] = ToRootPoint(root, side, outletPoint);
    }

    private static void ValidateWallPoints(Vector2[] wallPoints)
    {
        if (wallPoints == null || wallPoints.Length != WallPointCount)
        {
            throw new ArgumentException(
                $"Funnel wall points must contain exactly {WallPointCount} endpoints.",
                nameof(wallPoints));
        }
    }

    private static bool SegmentsIntersect(
        Vector2 firstStart,
        Vector2 firstEnd,
        Vector2 secondStart,
        Vector2 secondEnd)
    {
        var first = firstEnd - firstStart;
        var second = secondEnd - secondStart;
        var denominator = Cross(first, second);
        if (Mathf.Abs(denominator) < 0.00000001f)
        {
            return false;
        }

        var offset = secondStart - firstStart;
        var firstFraction = Cross(offset, second) / denominator;
        var secondFraction = Cross(offset, first) / denominator;
        return firstFraction >= 0f
            && firstFraction <= 1f
            && secondFraction >= 0f
            && secondFraction <= 1f;
    }

    private static float Cross(Vector2 first, Vector2 second)
    {
        return first.x * second.y - first.y * second.x;
    }

    private static Vector2 ToRootPoint(RectTransform root, RectTransform side, Vector2 point)
    {
        var worldPoint = side.TransformPoint(point);
        var rootPoint = root.InverseTransformPoint(worldPoint);
        return new Vector2(rootPoint.x, rootPoint.y);
    }

    private static Vector2 ToSpriteLocalPoint(Vector2 referencePoint, Vector2 spriteSize)
    {
        return new Vector2(
            referencePoint.x * spriteSize.x / ReferenceSpriteWidth,
            referencePoint.y * spriteSize.y / ReferenceSpriteHeight);
    }
}

internal sealed partial class LiquidSimulation
{
    private void ConstrainDropPositionsToFunnelWalls()
    {
        if (funnelWallPoints == null)
        {
            return;
        }

        for (var drop = 0; drop < count; drop++)
        {
            var radius = dropRadii[drop];
            var nearestDistanceSquared = float.PositiveInfinity;
            var nearestPoint = Vector2.zero;
            var nearestSegment = Vector2.zero;
            for (var side = 0; side < funnelWallPoints.Length; side += 4)
            {
                for (var point = side; point < side + 4; point += 2)
                {
                    var start = funnelWallPoints[point];
                    var segment = funnelWallPoints[point + 1] - start;
                    var lengthSquared = segment.sqrMagnitude;
                    if (lengthSquared <= Mathf.Epsilon)
                    {
                        continue;
                    }

                    var amount = Mathf.Clamp01(
                        Vector2.Dot(positions[drop] - start, segment) / lengthSquared);
                    var candidate = start + segment * amount;
                    var distanceSquared = (positions[drop] - candidate).sqrMagnitude;
                    if (distanceSquared >= nearestDistanceSquared)
                    {
                        continue;
                    }

                    nearestDistanceSquared = distanceSquared;
                    nearestPoint = candidate;
                    nearestSegment = segment;
                }
            }

            var clearance = radius + wallContactOffset + funnelWallHalfWidth;
            if (nearestDistanceSquared >= clearance * clearance)
            {
                continue;
            }

            var normal = positions[drop] - nearestPoint;
            if (normal.sqrMagnitude <= Mathf.Epsilon)
            {
                normal = new Vector2(-nearestSegment.y, nearestSegment.x);
            }
            normal.Normalize();

            positions[drop] = nearestPoint + normal * clearance;
            var velocityIntoWall = Vector2.Dot(velocities[drop], normal);
            if (velocityIntoWall < 0f)
            {
                velocities[drop] -= normal * velocityIntoWall;
                velocities[drop] *= 0.995f;
            }
        }
    }

    private void ResolveFunnelWallCrossings()
    {
        if (funnelWallPoints == null)
        {
            return;
        }

        var funnelBounds = FunnelGeometry.GetBoundingBox(funnelWallPoints);
        for (var drop = 0; drop < count; drop++)
        {
            var start = previousPositions[drop];
            var end = positions[drop];
            var padding = dropRadii[drop] + funnelWallHalfWidth + wallContactOffset;
            if (!FunnelGeometry.MovementIntersectsBoundingBox(
                    start,
                    end,
                    funnelBounds,
                    padding)
                || !FunnelGeometry.CrossesWall(start, end, funnelWallPoints))
            {
                continue;
            }

            positions[drop] = start;
        }
    }
}
