using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidTransferMinigame
{
    partial void CreateDebugFunnelLines();
    partial void UpdateDebugFunnelLines();

    private Image funnelDragSurface;
    private Image leftFunnelSide;
    private Image rightFunnelSide;
    private bool draggingFunnel;
    private bool funnelPositionInitialized;
    private Vector2 funnelPositionOffset;
    private Vector2 funnelPointerOffset;
    private Vector2 funnelBaseCenter;
    private float funnelOpeningWidth;
    private float funnelFitWidth;
    private float funnelSpriteScale;
    private readonly bool hasFunnel;
    private Vector2[] funnelWallPoints;
    private bool warnedMissingFunnelOpening;

    private void CreateFunnelVisuals()
    {
        var sprite = FunnelItem.TransferSprite;
        funnelFitWidth = receivingContainer.Transform.rect.width
            * Mathf.Abs(receivingContainer.Transform.localScale.x);
        funnelDragSurface = CreateFunnelDragSurface();
        leftFunnelSide = CreateFunnelSide("FunnelLeftSide", sprite);
        rightFunnelSide = CreateFunnelSide("FunnelRightSide", sprite);
        funnelWallPoints = new Vector2[FunnelGeometry.WallPointCount];
        CreateDebugFunnelLines();
    }

    private Image CreateFunnelSide(string name, Sprite sprite)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image))
            .GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(screenRoot, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = sprite.rect.size;
        image.sprite = sprite;
        image.preserveAspect = false;
        image.raycastTarget = true;
        return image;
    }

    private Image CreateFunnelDragSurface()
    {
        var image = new GameObject(
                "FunnelDragSurface",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image))
            .GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(screenRoot, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        image.color = new Color(0f, 0f, 0f, 0.01f);
        image.raycastTarget = true;
        rect.SetAsFirstSibling();
        return image;
    }

    private void UpdateFunnelGeometry()
    {
        var initializePlacement = !funnelPositionInitialized;
        if (!receivingContainer.HasOpening && !warnedMissingFunnelOpening)
        {
            Plugin.LogWarning(
                "The receiving container has no detected opening; fitting the funnel to its upper rim.");
            warnedMissingFunnelOpening = true;
        }

        if (!funnelPositionInitialized)
        {
            var localCenter = receivingContainer.HasOpening
                ? receivingContainer.OpeningCenterPoint
                : new Vector2(0f, receivingContainer.Transform.rect.height * 0.5f);
            var localLeft = receivingContainer.HasOpening
                ? receivingContainer.LeftOpeningPoint
                : localCenter - new Vector2(receivingContainer.Transform.rect.width * 0.375f, 0f);
            var localRight = receivingContainer.HasOpening
                ? receivingContainer.RightOpeningPoint
                : localCenter + new Vector2(receivingContainer.Transform.rect.width * 0.375f, 0f);
            var openingCenterWorld = receivingContainer.Transform.TransformPoint(localCenter);
            var openingLeftWorld = receivingContainer.Transform.TransformPoint(localLeft);
            var openingRightWorld = receivingContainer.Transform.TransformPoint(localRight);
            funnelBaseCenter = (Vector2)screenRoot.InverseTransformPoint(openingCenterWorld);
            funnelOpeningWidth = Vector2.Distance(
                screenRoot.InverseTransformPoint(openingLeftWorld),
                screenRoot.InverseTransformPoint(openingRightWorld));
            funnelPositionOffset = Vector2.zero;
            funnelPositionInitialized = true;
        }

        var outletGap = funnelOpeningWidth * FunnelGeometry.OutletGapRatio;
        funnelSpriteScale = FunnelGeometry.PositionSides(
            leftFunnelSide.rectTransform,
            rightFunnelSide.rectTransform,
            FunnelItem.TransferSprite.rect.size,
            funnelBaseCenter + funnelPositionOffset,
            funnelFitWidth,
            outletGap);
        if (initializePlacement)
        {
            funnelBaseCenter = FunnelGeometry.GetInitialCenter(
                screenRoot,
                receivingContainer.Transform,
                FunnelItem.TransferSprite.rect.size,
                funnelSpriteScale,
                outletGap,
                LiquidContainerLayout.ContainerGap);
            funnelSpriteScale = FunnelGeometry.PositionSides(
                leftFunnelSide.rectTransform,
                rightFunnelSide.rectTransform,
                FunnelItem.TransferSprite.rect.size,
                funnelBaseCenter,
                funnelFitWidth,
                outletGap);
        }

        FunnelGeometry.WriteWallPoints(
            screenRoot,
            leftFunnelSide.rectTransform,
            rightFunnelSide.rectTransform,
            FunnelItem.TransferSprite.rect.size,
            funnelWallPoints);
        UpdateDebugFunnelLines();
        UpdateFunnelDragSurface();
    }

    private void UpdateFunnelDragSurface()
    {
        var left = leftFunnelSide.rectTransform.anchoredPosition;
        var right = rightFunnelSide.rectTransform.anchoredPosition;
        funnelDragSurface.rectTransform.anchoredPosition = (left + right) * 0.5f;
        funnelDragSurface.rectTransform.sizeDelta = new Vector2(
            Mathf.Abs(right.x - left.x) + FunnelItem.TransferSprite.rect.width * funnelSpriteScale,
            FunnelItem.TransferSprite.rect.height * funnelSpriteScale);
    }

    private bool GetFunnelUnderPointer(List<RaycastResult> uiCasts, Vector2 pointerPosition)
    {
        if (!hasFunnel)
        {
            return false;
        }

        foreach (var uiCast in uiCasts)
        {
            if (uiCast.gameObject == leftFunnelSide.gameObject
                || uiCast.gameObject == rightFunnelSide.gameObject
                || uiCast.gameObject == funnelDragSurface.gameObject)
            {
                return true;
            }
        }

        var localPointer = funnelDragSurface.rectTransform.InverseTransformPoint(
            screenRoot.TransformPoint(pointerPosition));
        return funnelDragSurface.rectTransform.rect.Contains(localPointer);
    }

    private void StartDraggingFunnel(Vector2 pointerPosition)
    {
        draggingFunnel = true;
        var funnelAnchor = funnelBaseCenter + funnelPositionOffset;
        funnelPointerOffset = funnelAnchor - pointerPosition;
    }

    private void MoveFunnel(Vector2 targetOffset)
    {
        var startOffset = funnelPositionOffset;
        var distance = Vector2.Distance(startOffset, targetOffset);
        var steps = Mathf.Max(1, Mathf.CeilToInt(distance / CollisionStep));
        for (var step = 1; step <= steps; step++)
        {
            funnelPositionOffset = Vector2.Lerp(startOffset, targetOffset, (float)step / steps);
            UpdateFunnelGeometry();
            if (WouldFunnelOverlapContainer(receivingContainer)
                || WouldFunnelOverlapContainer(sourceContainer))
            {
                funnelPositionOffset = Vector2.Lerp(startOffset, targetOffset, (float)(step - 1) / steps);
                UpdateFunnelGeometry();
                break;
            }
        }
    }

    private bool WouldFunnelOverlapContainer(ContainerVisual container)
    {
        var transform = container.Transform;
        return ContainerShapeCollision.OverlapsPolylineSegments(
            container.CenterWallPoints,
            transform.anchoredPosition,
            transform.localScale.x,
            transform.localEulerAngles.z,
            funnelWallPoints,
            FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale);
    }

    private bool WouldOverlapFunnel(ContainerVisual moving)
    {
        return hasFunnel && ContainerShapeCollision.OverlapsPolylineSegments(
            moving.CenterWallPoints,
            moving.Transform.anchoredPosition,
            moving.Transform.localScale.x,
            moving.Transform.localEulerAngles.z,
            funnelWallPoints,
            FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale);
    }

    private bool IsSeparatedFromFunnel(ContainerVisual moving)
    {
        return !hasFunnel || !ContainerShapeCollision.OverlapsPolylineSegments(
            moving.CenterWallPoints,
            moving.Transform.anchoredPosition,
            moving.Transform.localScale.x,
            moving.Transform.localEulerAngles.z,
            funnelWallPoints,
            FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale + ContainerSeparatedGap);
    }
}
