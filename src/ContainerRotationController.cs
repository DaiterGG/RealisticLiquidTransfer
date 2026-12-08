using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed class ContainerRotationState
{
    internal bool HasPivot { get; set; }
    internal bool PivotIsRight { get; set; }
}

internal sealed class ContainerRotationController
{
    private const float PivotSwitchHysteresis = 2f;

    private RectTransform transform;
    private Vector2[] centerWallPoints;
    private Vector2 leftOpeningPoint;
    private Vector2 rightOpeningPoint;
    private Vector2? fixedPivotPoint;
    private ContainerRotationState state;
    private float rotationAngle;
    private Vector2 rotationStartPointer;
    private Vector2 rotationStartCenter;
    private Vector2 rotationPivotPosition;
    private float rotationLastPointerAngle;
    private int rotationVerticalSector;
    private bool rotationTrackingStarted;

    internal void Begin(
        RectTransform containerTransform,
        Vector2 startPointer,
        Vector2[] wallPoints,
        Vector2 leftOpening,
        Vector2 rightOpening,
        ContainerRotationState rotationState,
        Vector2? fixedPivot = null)
    {
        if (!containerTransform)
        {
            throw new ArgumentNullException(nameof(containerTransform));
        }

        if (rotationState == null)
        {
            throw new ArgumentNullException(nameof(rotationState));
        }

        transform = containerTransform;
        centerWallPoints = wallPoints ?? Array.Empty<Vector2>();
        leftOpeningPoint = leftOpening;
        rightOpeningPoint = rightOpening;
        fixedPivotPoint = fixedPivot;
        state = rotationState;
        rotationAngle = transform.localEulerAngles.z;
        rotationStartPointer = startPointer;
        rotationStartCenter = transform.anchoredPosition;
        rotationTrackingStarted = false;
        rotationVerticalSector = Mathf.FloorToInt(rotationAngle / 180f);

        if (fixedPivotPoint.HasValue)
        {
            StartPivotTracking(rotationStartPointer);
        }
        else if (state.HasPivot && !IsAtVerticalPosition(rotationAngle))
        {
            StartPivotTracking(rotationStartPointer);
        }
    }

    internal float Rotate(Vector2 pointer, Func<bool> wouldOverlap)
    {
        if (!transform)
        {
            throw new InvalidOperationException("Begin a container rotation before updating it.");
        }

        if (wouldOverlap == null)
        {
            throw new ArgumentNullException(nameof(wouldOverlap));
        }

        if (!rotationTrackingStarted)
        {
            var startVector = rotationStartPointer - rotationStartCenter;
            var currentVector = pointer - rotationStartCenter;
            var initialDirection = Vector2.SignedAngle(startVector, currentVector);
            if (Mathf.Abs(initialDirection) < 0.1f)
            {
                return 0f;
            }

            state.PivotIsRight = initialDirection < 0f;
            state.HasPivot = true;
            if (IsAtVerticalPosition(rotationAngle))
            {
                var verticalIndex = Mathf.RoundToInt(rotationAngle / 180f);
                rotationVerticalSector = initialDirection < 0f
                    ? verticalIndex - 1
                    : verticalIndex;
            }

            StartPivotTracking(rotationStartPointer);
        }

        var pointerVector = pointer - rotationPivotPosition;
        if (pointerVector.sqrMagnitude < 0.01f)
        {
            return 0f;
        }

        var pointerAngle = Mathf.Atan2(pointerVector.y, pointerVector.x) * Mathf.Rad2Deg;
        var deltaAngle = Mathf.DeltaAngle(rotationLastPointerAngle, pointerAngle);
        rotationLastPointerAngle = pointerAngle;
        if (Mathf.Abs(deltaAngle) < 0.01f)
        {
            return 0f;
        }

        var pivotPoint = GetRotationPivotPoint();
        var maxPivotDistance = 0f;
        foreach (var point in centerWallPoints)
        {
            maxPivotDistance = Mathf.Max(
                maxPivotDistance,
                Vector2.Distance(point, pivotPoint) * transform.localScale.x);
        }

        var arcDistance = maxPivotDistance * Mathf.Abs(deltaAngle) * Mathf.Deg2Rad;
        var steps = Mathf.Max(
            Mathf.CeilToInt(Mathf.Abs(deltaAngle) / 2f),
            Mathf.CeilToInt(arcDistance / ContainerShapeCollision.MovementStep));
        var angleStep = deltaAngle / Mathf.Max(1, steps);
        for (var step = 0; step < steps; step++)
        {
            var previousAngle = rotationAngle;
            var candidateAngle = previousAngle + angleStep;
            ApplyRotationPose(candidateAngle);
            if (wouldOverlap())
            {
                ApplyRotationPose(previousAngle);
                break;
            }

            rotationAngle = candidateAngle;
            if (TrySwitchRotationPivot(previousAngle, rotationAngle, pointer))
            {
                break;
            }
        }

        return arcDistance;
    }

    private void ApplyRotationPose(float angle)
    {
        var pivotPoint = GetRotationPivotPoint();
        transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        transform.anchoredPosition = rotationPivotPosition
            - LiquidContainerLayout.TransformOpeningPoint(transform, pivotPoint);
    }

    private Vector2 GetRotationPivotPoint()
    {
        if (fixedPivotPoint.HasValue)
        {
            return fixedPivotPoint.Value;
        }

        return state.PivotIsRight ? rightOpeningPoint : leftOpeningPoint;
    }

    private void StartPivotTracking(Vector2 pointer)
    {
        var pivotPoint = GetRotationPivotPoint();
        rotationPivotPosition = transform.anchoredPosition
            + LiquidContainerLayout.TransformOpeningPoint(transform, pivotPoint);
        var pointerVector = pointer - rotationPivotPosition;
        rotationLastPointerAngle = Mathf.Atan2(pointerVector.y, pointerVector.x) * Mathf.Rad2Deg;
        rotationTrackingStarted = true;
    }

    private bool TrySwitchRotationPivot(float previousAngle, float currentAngle, Vector2 pointer)
    {
        if (fixedPivotPoint.HasValue)
        {
            return false;
        }

        var crossed = false;
        if (currentAngle > previousAngle)
        {
            var boundary = (rotationVerticalSector + 1) * 180f;
            if (currentAngle >= boundary + PivotSwitchHysteresis)
            {
                rotationVerticalSector++;
                crossed = true;
            }
        }
        else if (currentAngle < previousAngle)
        {
            var boundary = rotationVerticalSector * 180f;
            if (currentAngle <= boundary - PivotSwitchHysteresis)
            {
                rotationVerticalSector--;
                crossed = true;
            }
        }

        if (!crossed)
        {
            return false;
        }

        state.PivotIsRight = !state.PivotIsRight;
        var pivotPoint = GetRotationPivotPoint();
        rotationPivotPosition = transform.anchoredPosition
            + LiquidContainerLayout.TransformOpeningPoint(transform, pivotPoint);
        var rebasedPointer = pointer - rotationPivotPosition;
        rotationLastPointerAngle = Mathf.Atan2(rebasedPointer.y, rebasedPointer.x) * Mathf.Rad2Deg;
        return true;
    }

    private static bool IsAtVerticalPosition(float angle)
    {
        var nearestVerticalAngle = Mathf.Round(angle / 180f) * 180f;
        return Mathf.Abs(Mathf.DeltaAngle(angle, nearestVerticalAngle)) <= PivotSwitchHysteresis;
    }
}
