using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidTransferMinigame : Minigame
{
    private const float CollisionStep = ContainerShapeCollision.MovementStep;
    private const float ContainerSeparatedGap = 50f;
    private const float MaximumDragLeash = 48f;
    private const int MaximumDragSlideContacts = 4;
    private const float MinimumDisplayContainerCapacity = 100f;
    private const float MaximumDisplayContainerCapacity = 1000f;
    private const float DisplayContainerCapacityPadding = 100f;
    private readonly ContainerRotationController rotationController =
        new ContainerRotationController();
    private ContainerVisual receivingContainer;
    private ContainerVisual sourceContainer;
    private RectTransform heldContainer;
    private ContainerVisual heldVisual;
    private Vector2 heldOffset;
    private ContainerVisual activeRotationContainer;
    private bool rotatingWithRightMouse;

    private static float GetDisplayContainerCapacity(float liquidAmount)
    {
        if (float.IsNaN(liquidAmount))
        {
            return MinimumDisplayContainerCapacity;
        }

        return Mathf.Clamp(
            liquidAmount + DisplayContainerCapacityPadding,
            MinimumDisplayContainerCapacity,
            MaximumDisplayContainerCapacity);
    }

    private static void ApplyAreaScale(
        ContainerVisual container,
        float targetCapacity,
        double referenceArea,
        string originalSpriteName)
    {
        var spriteArea = EstimateCenterWallArea(container.CenterWallPoints);
        if (!LiquidContainerLayout.TryGetAreaScaledScale(
                targetCapacity,
                ReferenceCapacity,
                referenceArea,
                spriteArea,
                out var scale))
        {
            if (targetCapacity <= 0f || ReferenceCapacity <= 0f || referenceArea <= 0d || spriteArea <= 0d)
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
        var pointerPosition = Minigame.game.handPos / EffectiveScale;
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
        heldOffset = container.Transform.anchoredPosition - handPosition / EffectiveScale;
    }

    private void StartRotating(ContainerVisual container, Vector2 handPosition)
    {
        activeRotationContainer = container;
        rotationController.Begin(
            container.Transform,
            handPosition / EffectiveScale,
            container.CenterWallPoints,
            container.LeftOpeningPoint,
            container.RightOpeningPoint,
            container.RotationState,
            container.IsSyringe ? container.Geometry.NeedlePoint : (Vector2?)null);
    }

    private void RotateContainer(Vector2 handPosition)
    {
        var visual = activeRotationContainer;
        var blockedByContainer = false;
        var blockedByFunnel = false;
        var arcDistance = rotationController.Rotate(
            handPosition / EffectiveScale,
            () =>
            {
                if (!WouldOverlap(visual))
                {
                    return false;
                }

                blockedByContainer = WouldOverlapOtherContainer(visual);
                blockedByFunnel = WouldOverlapFunnel(visual);
                return true;
            });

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
                arcDistance * EffectiveScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }
        if (blockedByFunnel)
        {
            var movingMaterial = visual == receivingContainer
                ? ContainerMaterialCatalog.GetMaterial(receivingGameContainer)
                : ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
            liquidTransferAudio.PlayFunnelImpact(
                movingMaterial,
                arcDistance * EffectiveScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f),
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
        var movementTarget = targetPosition;
        var encounteredOverlap = false;
        for (var contact = 0; contact <= MaximumDragSlideContacts; contact++)
        {
            if (!ContainerMovementSystem.TryMove(
                    transform,
                    movementTarget,
                    () => WouldOverlap(visual),
                    out var lastNonOverlappingPosition,
                    out var firstOverlappingPosition))
            {
                break;
            }

            encounteredOverlap = true;
            transform.anchoredPosition = firstOverlappingPosition;
            var hitContainer = WouldOverlapOtherContainer(visual);
            var hitFunnel = WouldOverlapFunnel(visual);
            blockedByContainer |= hitContainer;
            blockedByFunnel |= hitFunnel;
            transform.anchoredPosition = lastNonOverlappingPosition;
            if (contact == MaximumDragSlideContacts)
            {
                break;
            }

            transform.anchoredPosition = firstOverlappingPosition;
            var collisionNormal = GetDragCollisionNormal(
                visual,
                movementTarget - lastNonOverlappingPosition,
                hitContainer,
                hitFunnel);
            transform.anchoredPosition = lastNonOverlappingPosition;

            if (collisionNormal.sqrMagnitude <= 0.001f)
            {
                break;
            }

            var remaining = targetPosition - lastNonOverlappingPosition;
            var normalOffset = Vector2.Dot(remaining, collisionNormal);
            if (Mathf.Abs(normalOffset) > MaximumDragLeash)
            {
                break;
            }

            var slide = remaining - collisionNormal * normalOffset;
            if (slide.sqrMagnitude <= 0.001f)
            {
                break;
            }

            movementTarget = lastNonOverlappingPosition + slide;
        }

        if (!encounteredOverlap)
        {
            transform.anchoredPosition = targetPosition;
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
                distance * EffectiveScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }
        if (blockedByFunnel)
        {
            var movingMaterial = visual == receivingContainer
                ? ContainerMaterialCatalog.GetMaterial(receivingGameContainer)
                : ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
            liquidTransferAudio.PlayFunnelImpact(
                movingMaterial,
                distance * EffectiveScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f),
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

    private Vector2 GetDragCollisionNormal(
        ContainerVisual moving,
        Vector2 movement,
        bool hitContainer,
        bool hitFunnel)
    {
        var transform = moving.Transform;
        var normal = Vector2.zero;
        if (hitContainer)
        {
            var other = moving == receivingContainer ? sourceContainer : receivingContainer;
            var otherTransform = other.Transform;
            var movingIsSub = IsSubContainer(moving, other);
            normal = ContainerShapeCollision.GetContainerCollisionNormal(
                moving.CenterWallPoints,
                transform.anchoredPosition,
                transform.localScale.x,
                transform.localEulerAngles.z,
                movingIsSub,
                other.CenterWallPoints,
                otherTransform.anchoredPosition,
                otherTransform.localScale.x,
                otherTransform.localEulerAngles.z,
                !movingIsSub,
                movement);
        }

        if (hitFunnel)
        {
            var funnelNormal = ContainerShapeCollision.GetPolylineCollisionNormal(
                moving.CenterWallPoints,
                transform.anchoredPosition,
                transform.localScale.x,
                transform.localEulerAngles.z,
                funnelWallPoints,
                movement);
            if (normal.sqrMagnitude <= 0.001f
                || Vector2.Dot(funnelNormal, movement) < Vector2.Dot(normal, movement))
            {
                normal = funnelNormal;
            }
        }

        return normal;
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
        return ContainerShapeCollision.ContainerWallsIntersect(
            moving.CenterWallPoints,
            movingTransform.anchoredPosition,
            movingTransform.localScale.x,
            movingTransform.localEulerAngles.z,
            GetOpeningWidth(moving),
            other.CenterWallPoints,
            otherTransform.anchoredPosition,
            otherTransform.localScale.x,
            otherTransform.localEulerAngles.z,
            GetOpeningWidth(other));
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
        internal ContainerRotationState RotationState { get; } = new ContainerRotationState();
    }
}
