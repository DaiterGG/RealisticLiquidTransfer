using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidSimulation
{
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
                poseChanged = !LiquidGeometry.Approximately(position, previousAnchoredPosition)
                    || !Mathf.Approximately(rotation, previousRotation)
                    || !LiquidGeometry.Approximately(scale, previousScale)
                    || !LiquidGeometry.Approximately(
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

            if (LiquidGeometry.TrySegmentIntersection(
                start,
                end,
                OpeningStart,
                OpeningEnd,
                out crossingFraction))
            {
                var openingNormal = new Vector2(-opening.y, opening.x).normalized;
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
                if (LiquidGeometry.TrySegmentIntersection(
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
