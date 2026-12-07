using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidTransferMinigame : Minigame
{
    private const float CollisionStep = ContainerShapeCollision.MovementStep;
    private const float PivotSwitchHysteresis = 2f;
    private const float ContainerSeparatedGap = 50f;
    private ContainerVisual receivingContainer;
    private ContainerVisual sourceContainer;
    private RectTransform heldContainer;
    private ContainerVisual heldVisual;
    private Vector2 heldOffset;
    private ContainerVisual activeRotationContainer;
    private bool rotatingWithRightMouse;
    private float rotationAngle;
    private Vector2 rotationStartPointer;
    private Vector2 rotationStartCenter;
    private Vector2 rotationPivotPosition;
    private float rotationLastPointerAngle;
    private int rotationVerticalSector;
    private bool rotationTrackingStarted;

    private static void ApplyAreaScale(
        ContainerVisual container,
        float targetCapacity,
        double referenceArea,
        string originalSpriteName)
    {
        var spriteArea = EstimateCenterWallArea(container.CenterWallPoints);
        if (!LiquidContainerLayout.TryGetAreaScaledScale(
                targetCapacity,
                referenceCapacity,
                referenceArea,
                spriteArea,
                out var scale))
        {
            if (targetCapacity <= 0f || referenceCapacity <= 0f || referenceArea <= 0d || spriteArea <= 0d)
            {
                Plugin.LogWarning(
                    $"Could not area-scale container '{originalSpriteName}': capacity={targetCapacity:F2}, "
                    + $"reference area={referenceArea:F2}, sprite area={spriteArea:F2}; using base scale.");
            }
            else
            {
                Plugin.LogWarning($"Could not calculate a valid area scale for container '{originalSpriteName}'.");
            }

            return;
        }

        container.Transform.localScale = Vector3.one * scale;
    }

    private static double EstimateSpriteArea(Sprite sprite)
    {
        if (!sprite
            || !ModSprites.TryGetPrecomputedBoundary(sprite, out var boundary)
            || !boundary.HasOpening
            || boundary.WallCenterlinePoints.Length < 2)
        {
            Plugin.LogWarning($"Could not calculate the reference area from sprite '{ReferenceSpriteName}.png'.");
            return 0d;
        }

        return EstimateCenterWallArea(boundary.WallCenterlinePoints);
    }

    private static double EstimateCenterWallArea(Vector2[] centerWall)
    {
        if (centerWall.Length < 3)
        {
            return 0d;
        }

        var twiceArea = 0d;
        for (var i = 0; i < centerWall.Length; i++)
        {
            var current = centerWall[i];
            var next = centerWall[(i + 1) % centerWall.Length];
            twiceArea += (double)current.x * next.y - (double)next.x * current.y;
        }

        return System.Math.Abs(twiceArea) * 0.5d;
    }

    private ContainerVisual GetContainerUnderPointer(List<RaycastResult> uiCasts)
    {
        var pointerPosition = Minigame.game.handPos / fitScale;
        var priorityContainerIndex = liquidSimulation.GetContainerIndexAtPoint(pointerPosition);
        var priorityContainer = priorityContainerIndex == 0
            ? receivingContainer
            : priorityContainerIndex == 1
                ? sourceContainer
                : null;

        if (priorityContainer != null
            && !priorityContainer.IsSyringe
            && priorityContainer.Transform.gameObject.activeInHierarchy)
        {
            foreach (var uiCast in uiCasts)
            {
                if (uiCast.gameObject == priorityContainer.Transform.gameObject)
                {
                    return priorityContainer;
                }
            }
        }

        foreach (var uiCast in uiCasts)
        {
            if (uiCast.gameObject == receivingContainer.Transform.gameObject
                && !receivingContainer.IsSyringe
                && liquidSimulation.ContainsContainer(0, pointerPosition))
            {
                return receivingContainer;
            }

            if (uiCast.gameObject == sourceContainer.Transform.gameObject
                && !sourceContainer.IsSyringe
                && liquidSimulation.ContainsContainer(1, pointerPosition))
            {
                return sourceContainer;
            }
        }

        return null;
    }

    private static ContainerVisual CreateContainer(
        RectTransform parent,
        string name,
        Sprite sprite,
        Vector2 position,
        float rotation,
        bool isSyringe)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
            .GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(sprite.rect.width, sprite.rect.height);
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
        var containerScale = LiquidContainerLayout.ContainerScale
            * (isSyringe ? SyringeContainerScaleMultiplier : 1f);
        rect.localScale = Vector3.one * containerScale;

        image.sprite = sprite;
        image.preserveAspect = false;
        image.raycastTarget = true;

        var hasBoundary = ModSprites.TryGetPrecomputedBoundary(sprite, out var boundary);
        var hasOpening = hasBoundary && boundary.HasOpening;
        var openingPosition = hasOpening ? boundary.OpeningPosition : Vector2.zero;
        var openingWidth = hasOpening ? boundary.OpeningWidth : 0f;
        var openingLeft = Vector2.zero;
        var openingRight = Vector2.zero;
        var centerWallPoints = System.Array.Empty<Vector2>();
        var interiorWallPoints = System.Array.Empty<Vector2[]>();
        var syringeGeometry = isSyringe ? CreateSyringeGeometry(sprite) : default;
        if (isSyringe)
        {
            openingPosition = syringeGeometry.OpeningCenter;
            openingLeft = syringeGeometry.OpeningLeft;
            openingRight = syringeGeometry.OpeningRight;
            openingWidth = Vector2.Distance(openingLeft, openingRight);
            hasOpening = true;
            centerWallPoints = syringeGeometry.CenterWall;
        }
        else if (!hasOpening)
        {
            Plugin.LogWarning($"Could not detect the open rim of container sprite '{sprite.name}'.");
        }
        else
        {
            openingLeft = openingPosition - new Vector2(openingWidth * 0.5f, 0f);
            openingRight = openingPosition + new Vector2(openingWidth * 0.5f, 0f);
            centerWallPoints = boundary.WallCenterlinePoints;
            interiorWallPoints = ModSprites.FindInteriorWalls(
                sprite,
                openingPosition,
                openingWidth);
            if (centerWallPoints.Length < 2)
            {
                Plugin.LogWarning($"Could not trace the center wall of container sprite '{sprite.name}'.");
            }
        }

        return new ContainerVisual(
            rect,
            openingPosition,
            openingLeft,
            openingRight,
            hasOpening,
            centerWallPoints,
            interiorWallPoints,
            isSyringe,
            syringeGeometry);
    }

    private void StartDragging(ContainerVisual container, Vector2 handPosition)
    {
        heldVisual = container;
        heldContainer = container.Transform;
        heldOffset = container.Transform.anchoredPosition - handPosition / fitScale;
    }

    private void StartRotating(ContainerVisual container, Vector2 handPosition)
    {
        activeRotationContainer = container;
        rotationAngle = container.Transform.localEulerAngles.z;
        rotationStartPointer = handPosition / fitScale;
        rotationStartCenter = container.Transform.anchoredPosition;
        rotationTrackingStarted = false;
        rotationVerticalSector = Mathf.FloorToInt(rotationAngle / 180f);

        if (container.IsSyringe)
        {
            rotationPivotPosition = container.Transform.anchoredPosition
                + LiquidContainerLayout.TransformOpeningPoint(
                    container.Transform,
                    container.Geometry.NeedlePoint);
            var pointerVector = rotationStartPointer - rotationPivotPosition;
            rotationLastPointerAngle = Mathf.Atan2(pointerVector.y, pointerVector.x) * Mathf.Rad2Deg;
            rotationTrackingStarted = true;
        }
        else if (container.HasRotationPivot && !IsAtVerticalPosition(rotationAngle))
        {
            StartPivotTracking(rotationStartPointer);
        }
    }

    private void RotateContainer(Vector2 handPosition)
    {
        var pointer = handPosition / fitScale;
        if (!rotationTrackingStarted)
        {
            var startVector = rotationStartPointer - rotationStartCenter;
            var currentVector = pointer - rotationStartCenter;
            var initialDirection = Vector2.SignedAngle(startVector, currentVector);
            if (Mathf.Abs(initialDirection) < 0.1f)
            {
                return;
            }

            activeRotationContainer.PivotIsRight = initialDirection < 0f;
            activeRotationContainer.HasRotationPivot = true;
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
            return;
        }

        var pointerAngle = Mathf.Atan2(pointerVector.y, pointerVector.x) * Mathf.Rad2Deg;
        var deltaAngle = Mathf.DeltaAngle(rotationLastPointerAngle, pointerAngle);
        rotationLastPointerAngle = pointerAngle;
        if (Mathf.Abs(deltaAngle) < 0.01f)
        {
            return;
        }

        var visual = activeRotationContainer;
        var pivotPoint = GetRotationPivotPoint(visual);
        var maxPivotDistance = 0f;
        foreach (var point in visual.CenterWallPoints)
        {
            maxPivotDistance = Mathf.Max(
                maxPivotDistance,
                Vector2.Distance(point, pivotPoint) * visual.Transform.localScale.x);
        }

        var arcDistance = maxPivotDistance * Mathf.Abs(deltaAngle) * Mathf.Deg2Rad;
        var steps = Mathf.Max(
            Mathf.CeilToInt(Mathf.Abs(deltaAngle) / 2f),
            Mathf.CeilToInt(arcDistance / CollisionStep));
        var angleStep = deltaAngle / Mathf.Max(1, steps);
        var blockedByContainer = false;
        var blockedByFunnel = false;
        for (var step = 0; step < steps; step++)
        {
            var previousAngle = rotationAngle;
            var candidateAngle = previousAngle + angleStep;
            ApplyRotationPose(visual, candidateAngle);
            if (WouldOverlap(visual))
            {
                blockedByContainer = WouldOverlapOtherContainer(visual);
                blockedByFunnel = WouldOverlapFunnel(visual);
                ApplyRotationPose(visual, previousAngle);
                break;
            }

            rotationAngle = candidateAngle;
            if (TrySwitchRotationPivot(visual, previousAngle, rotationAngle, pointer))
            {
                break;
            }
        }

        if (blockedByContainer)
        {
            var other = visual == receivingContainer ? sourceContainer : receivingContainer;
            var movingMaterial = visual == receivingContainer
                ? ContainerMaterialCatalog.GetMaterial(receivingGameContainer)
                : ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
            var otherMaterial = other == receivingContainer
                ? ContainerMaterialCatalog.GetMaterial(receivingGameContainer)
                : ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
            liquidTransferAudio.PlayContainerImpact(
                movingMaterial,
                otherMaterial,
                visual.IsSyringe,
                other.IsSyringe,
                arcDistance * fitScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }
        if (blockedByFunnel)
        {
            var movingMaterial = visual == receivingContainer
                ? ContainerMaterialCatalog.GetMaterial(receivingGameContainer)
                : ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
            liquidTransferAudio.PlayFunnelImpact(
                movingMaterial,
                arcDistance * fitScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f),
                visual.IsSyringe);
        }

        if (IsSeparated(visual))
        {
            liquidTransferAudio.ResetContainerImpactContact();
        }
        if (IsSeparatedFromFunnel(visual))
        {
            liquidTransferAudio.ResetFunnelImpactContact();
        }

        liquidSimulation.RefreshContainerGeometry(visual.Transform);
    }

    private void MoveContainer(ContainerVisual visual, Vector2 targetPosition)
    {
        var transform = visual.Transform;
        var startPosition = transform.anchoredPosition;
        var distance = Vector2.Distance(startPosition, targetPosition);
        var blockedByContainer = false;
        var blockedByFunnel = false;
        var encounteredOverlap = ContainerMovementSystem.TryMove(
            transform,
            targetPosition,
            () => WouldOverlap(visual),
            out var lastNonOverlappingPosition,
            out var firstOverlappingPosition);
        if (encounteredOverlap)
        {
            transform.anchoredPosition = firstOverlappingPosition;
            blockedByContainer = WouldOverlapOtherContainer(visual);
            blockedByFunnel = WouldOverlapFunnel(visual);
            transform.anchoredPosition = lastNonOverlappingPosition;
        }

        liquidSimulation.RefreshContainerGeometry(transform);

        if (blockedByContainer)
        {
            var other = visual == receivingContainer ? sourceContainer : receivingContainer;
            var movingMaterial = visual == receivingContainer
                ? ContainerMaterialCatalog.GetMaterial(receivingGameContainer)
                : ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
            var otherMaterial = other == receivingContainer
                ? ContainerMaterialCatalog.GetMaterial(receivingGameContainer)
                : ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
            liquidTransferAudio.PlayContainerImpact(
                movingMaterial,
                otherMaterial,
                visual.IsSyringe,
                other.IsSyringe,
                distance * fitScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }
        if (blockedByFunnel)
        {
            var movingMaterial = visual == receivingContainer
                ? ContainerMaterialCatalog.GetMaterial(receivingGameContainer)
                : ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
            liquidTransferAudio.PlayFunnelImpact(
                movingMaterial,
                distance * fitScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f),
                visual.IsSyringe);
        }

        if (IsSeparated(visual))
        {
            liquidTransferAudio.ResetContainerImpactContact();
        }
        if (IsSeparatedFromFunnel(visual))
        {
            liquidTransferAudio.ResetFunnelImpactContact();
        }
    }

    private void ApplyRotationPose(ContainerVisual visual, float angle)
    {
        var pivotPoint = GetRotationPivotPoint(visual);
        visual.Transform.localRotation = Quaternion.Euler(0f, 0f, angle);
        visual.Transform.anchoredPosition = rotationPivotPosition
            - LiquidContainerLayout.TransformOpeningPoint(visual.Transform, pivotPoint);
    }

    private static Vector2 GetRotationPivotPoint(ContainerVisual visual)
    {
        return visual.IsSyringe
            ? visual.Geometry.NeedlePoint
            : visual.PivotIsRight
                ? visual.RightOpeningPoint
                : visual.LeftOpeningPoint;
    }

    private bool WouldOverlap(ContainerVisual moving)
    {
        return WouldOverlapOtherContainer(moving)
            || WouldOverlapFunnel(moving);
    }

    private bool WouldOverlapOtherContainer(ContainerVisual moving)
    {
        var other = moving == receivingContainer ? sourceContainer : receivingContainer;
        var movingTransform = moving.Transform;
        var otherTransform = other.Transform;
        var movingIsSub = IsSubContainer(moving, other);

        return ContainerShapeCollision.CenterWallsIntersect(
            moving.CenterWallPoints,
            movingTransform.anchoredPosition,
            movingTransform.localScale.x,
            movingTransform.localEulerAngles.z,
            movingIsSub,
            other.CenterWallPoints,
            otherTransform.anchoredPosition,
            otherTransform.localScale.x,
            otherTransform.localEulerAngles.z,
            !movingIsSub);
    }

    private static float GetOpeningWidth(ContainerVisual container)
    {
        return Vector2.Distance(
            container.LeftOpeningPoint,
            container.RightOpeningPoint) * Mathf.Abs(container.Transform.localScale.x);
    }

    private static bool IsSubContainer(ContainerVisual moving, ContainerVisual other)
    {
        var transform = moving.Transform;
        return ContainerShapeCollision.IsSubContainer(
            moving.CenterWallPoints,
            transform.anchoredPosition,
            transform.localScale.x,
            transform.localEulerAngles.z,
            GetOpeningWidth(moving),
            GetOpeningWidth(other));
    }

    private bool IsSeparated(ContainerVisual moving)
    {
        var other = moving == receivingContainer ? sourceContainer : receivingContainer;
        var movingTransform = moving.Transform;
        var otherTransform = other.Transform;
        var movingIsSub = IsSubContainer(moving, other);
        return !ContainerShapeCollision.CenterWallsAreNear(
            moving.CenterWallPoints,
            movingTransform.anchoredPosition,
            movingTransform.localScale.x,
            movingTransform.localEulerAngles.z,
            movingIsSub,
            other.CenterWallPoints,
            otherTransform.anchoredPosition,
            otherTransform.localScale.x,
            otherTransform.localEulerAngles.z,
            !movingIsSub,
            ContainerSeparatedGap);
    }
    private void StartPivotTracking(Vector2 pointer)
    {
        var visual = activeRotationContainer;
        var pivotPoint = GetRotationPivotPoint(visual);
        rotationPivotPosition = visual.Transform.anchoredPosition
            + LiquidContainerLayout.TransformOpeningPoint(visual.Transform, pivotPoint);
        var pointerVector = pointer - rotationPivotPosition;
        rotationLastPointerAngle = Mathf.Atan2(pointerVector.y, pointerVector.x) * Mathf.Rad2Deg;
        rotationTrackingStarted = true;
    }

    private bool TrySwitchRotationPivot(
        ContainerVisual visual,
        float previousAngle,
        float currentAngle,
        Vector2 pointer)
    {
        if (visual.IsSyringe)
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

        visual.PivotIsRight = !visual.PivotIsRight;
        var pivotPoint = visual.PivotIsRight ? visual.RightOpeningPoint : visual.LeftOpeningPoint;
        rotationPivotPosition = visual.Transform.anchoredPosition
            + LiquidContainerLayout.TransformOpeningPoint(visual.Transform, pivotPoint);
        var rebasedPointer = pointer - rotationPivotPosition;
        rotationLastPointerAngle = Mathf.Atan2(rebasedPointer.y, rebasedPointer.x) * Mathf.Rad2Deg;
        return true;
    }

    private static bool IsAtVerticalPosition(float angle)
    {
        var nearestVerticalAngle = Mathf.Round(angle / 180f) * 180f;
        return Mathf.Abs(Mathf.DeltaAngle(angle, nearestVerticalAngle)) <= PivotSwitchHysteresis;
    }

    private sealed class ContainerVisual
    {
        internal ContainerVisual(
            RectTransform transform,
            Vector2 openingCenterPoint,
            Vector2 leftOpeningPoint,
            Vector2 rightOpeningPoint,
            bool hasOpening,
            Vector2[] centerWallPoints,
            Vector2[][] interiorWallPoints,
            bool isSyringe,
            SyringeGeometry geometry)
        {
            Transform = transform;
            OpeningCenterPoint = openingCenterPoint;
            LeftOpeningPoint = leftOpeningPoint;
            RightOpeningPoint = rightOpeningPoint;
            HasOpening = hasOpening;
            CenterWallPoints = centerWallPoints;
            InteriorWallPoints = interiorWallPoints;
            IsSyringe = isSyringe;
            Geometry = geometry;
        }

        internal RectTransform Transform { get; }
        internal Vector2 OpeningCenterPoint { get; }
        internal Vector2 LeftOpeningPoint { get; }
        internal Vector2 RightOpeningPoint { get; }
        internal bool HasOpening { get; }
        internal Vector2[] CenterWallPoints { get; }
        internal Vector2[][] InteriorWallPoints { get; }
        internal bool IsSyringe { get; }
        internal SyringeGeometry Geometry { get; }
        internal bool HasRotationPivot { get; set; }
        internal bool PivotIsRight { get; set; }
    }
}
