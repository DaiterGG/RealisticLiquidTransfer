using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidTransferMinigame : Minigame
{
    private const float CollisionStep = ContainerShapeCollision.MovementStep;
    private const float ContainerSeparatedGap = 50f;
    private const float MaximumDragLeashDistance =
        ContainerMovementSystem.DefaultMaximumDragLeashDistance;
    private readonly ContainerRotationController rotationController =
        new ContainerRotationController();
    private ContainerVisual receivingContainer;
    private ContainerVisual sourceContainer;
    private ContainerVisual cerealParticleContainer;
    private ContainerVisual[] additionalGlowfruitContainers;
    private RectTransform heldContainer;
    private ContainerVisual heldVisual;
    private Vector2 heldOffset;
    private ContainerVisual activeRotationContainer;
    private bool rotatingWithRightMouse;

    private static float GetVisualContainerCapacity(
        WaterContainerItem gameContainer,
        float originalCapacity,
        float liquidAmount)
    {
        if (!gameContainer
            || !gameContainer.TryGetComponent<Item>(out var item)
            || !string.Equals(item.id, "craftingbottle", System.StringComparison.OrdinalIgnoreCase))
        {
            return originalCapacity;
        }

        return CraftingBottleCapacity.GetCapacity(liquidAmount);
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
        var pointerPosition = ScreenToLayoutPoint(Minigame.game.handPos);
        var priorityContainerIndex = liquidSimulation.GetContainerIndexAtPoint(pointerPosition);
        var priorityContainer = (uint)priorityContainerIndex < interactiveContainers.Length
            ? interactiveContainers[priorityContainerIndex]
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

        foreach (var container in interactiveContainers)
        {
            if (container.IsSyringe || !container.Transform.gameObject.activeInHierarchy)
            {
                continue;
            }

            foreach (var uiCast in uiCasts)
            {
                if (uiCast.gameObject == container.Transform.gameObject
                    && liquidSimulation.ContainsContainer(
                        System.Array.IndexOf(interactiveContainers, container),
                        pointerPosition))
                {
                    return container;
                }
            }
        }

        return null;
    }

    private static void PositionContainerBeside(
        ContainerVisual center,
        ContainerVisual side,
        bool placeLeft)
    {
        var direction = placeLeft ? -1f : 1f;
        var horizontalOffset = (
            center.Transform.rect.width * Mathf.Abs(center.Transform.localScale.x)
            + side.Transform.rect.width * Mathf.Abs(side.Transform.localScale.x)) * 0.5f
            + LiquidContainerLayout.ContainerGap;
        side.Transform.anchoredPosition = new Vector2(
            center.Transform.anchoredPosition.x + direction * horizontalOffset,
            center.Transform.anchoredPosition.y);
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
        var displaySprite = ModSprites.GetContainerDisplaySprite(sprite);
        Image displayImage = null;
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = sprite.rect.size;
        rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
        var containerScale = LiquidContainerLayout.ContainerScale
            * (isSyringe ? SyringeContainerScaleMultiplier : 1f);
        rect.localScale = Vector3.one * containerScale;

        image.sprite = sprite;
        image.preserveAspect = false;
        image.raycastTarget = true;
        if (displaySprite != sprite)
        {
            image.color = Color.clear;
            displayImage = new GameObject(
                $"{name}Display",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image)).GetComponent<Image>();
            var displayRect = displayImage.rectTransform;
            displayRect.SetParent(rect, false);
            displayRect.anchorMin = new Vector2(0.5f, 0.5f);
            displayRect.anchorMax = new Vector2(0.5f, 0.5f);
            displayRect.pivot = new Vector2(0.5f, 0.5f);
            displayRect.sizeDelta = displaySprite.rect.size;
            displayImage.sprite = displaySprite;
            displayImage.preserveAspect = false;
            displayImage.raycastTarget = false;
        }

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
            var generatedInteriorWalls = ModSprites.FindInteriorWalls(
                sprite,
                openingPosition,
                openingWidth);
            interiorWallPoints = generatedInteriorWalls.Length == 0
                ? boundary.InnerWallPoints
                : CombineInteriorWalls(generatedInteriorWalls, boundary.InnerWallPoints);
            if (centerWallPoints.Length < 2)
            {
                Plugin.LogWarning($"Could not trace the center wall of container sprite '{sprite.name}'.");
            }
        }

        return new ContainerVisual(
            rect,
            displayImage,
            sprite.name,
            openingPosition,
            openingLeft,
            openingRight,
            hasOpening,
            centerWallPoints,
            interiorWallPoints,
            isSyringe,
            syringeGeometry);
    }

    private static Vector2[][] CombineInteriorWalls(
        Vector2[][] generatedWalls,
        Vector2[][] authoredWalls)
    {
        if (authoredWalls == null || authoredWalls.Length == 0)
        {
            return generatedWalls;
        }

        if (generatedWalls == null || generatedWalls.Length == 0)
        {
            return authoredWalls;
        }

        var combined = new Vector2[generatedWalls.Length + authoredWalls.Length][];
        System.Array.Copy(generatedWalls, combined, generatedWalls.Length);
        System.Array.Copy(
            authoredWalls,
            0,
            combined,
            generatedWalls.Length,
            authoredWalls.Length);
        return combined;
    }

    private void StartDragging(ContainerVisual container, Vector2 handPosition)
    {
        heldVisual = container;
        heldContainer = container.Transform;
        heldOffset = container.Transform.anchoredPosition - ScreenToLayoutPoint(handPosition);
    }

    private void StartRotating(ContainerVisual container, Vector2 handPosition)
    {
        activeRotationContainer = container;
        rotationController.Begin(
            container.Transform,
            ScreenToLayoutPoint(handPosition),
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
        ContainerVisual overlappingContainer = null;
        var arcDistance = rotationController.Rotate(
            ScreenToLayoutPoint(handPosition),
            () =>
            {
                if (!WouldOverlap(visual))
                {
                    return false;
                }

                blockedByContainer = WouldOverlapOtherContainer(visual);
                if (blockedByContainer)
                {
                    overlappingContainer = GetOverlappingOtherContainer(visual);
                }

                blockedByFunnel = WouldOverlapFunnel(visual);
                return true;
            });
        if (blockedByContainer)
        {
            PlayContainerImpact(
                visual,
                overlappingContainer,
                arcDistance * EffectiveScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }
        if (blockedByFunnel)
        {
            liquidTransferAudio.PlayFunnelImpact(
                GetContainerMaterial(visual),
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
        if (glowfruitCraftCommit != null && IsPushableGlowfruitContainer(visual))
        {
            MoveGlowfruitContainerWithPush(visual, startPosition, targetPosition);
            liquidSimulation.RefreshContainerGeometry(transform);
            return;
        }

        var blockedByContainer = false;
        var blockedByFunnel = false;
        ContainerVisual overlappingContainer = null;
        var encounteredOverlap = ContainerMovementSystem.TryMove(
            transform,
            targetPosition,
            () => WouldOverlap(visual),
            MaximumDragLeashDistance,
            out var lastNonOverlappingPosition,
            out var firstOverlappingPosition);
        if (encounteredOverlap)
        {
            transform.anchoredPosition = firstOverlappingPosition;
            blockedByContainer = WouldOverlapOtherContainer(visual);
            if (blockedByContainer)
            {
                overlappingContainer = GetOverlappingOtherContainer(visual);
            }

            blockedByFunnel = WouldOverlapFunnel(visual);
            transform.anchoredPosition = lastNonOverlappingPosition;
        }

        liquidSimulation.RefreshContainerGeometry(transform);

        if (blockedByContainer)
        {
            PlayContainerImpact(
                visual,
                overlappingContainer,
                distance * EffectiveScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }
        if (blockedByFunnel)
        {
            liquidTransferAudio.PlayFunnelImpact(
                GetContainerMaterial(visual),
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

    private bool WouldOverlap(ContainerVisual moving)
    {
        return WouldOverlapOtherContainer(moving)
            || WouldOverlapFunnel(moving);
    }

    private bool WouldOverlapOtherContainer(ContainerVisual moving)
    {
        return GetOverlappingOtherContainer(moving) != null;
    }

    private ContainerVisual GetOverlappingOtherContainer(ContainerVisual moving)
    {
        var movingTransform = moving.Transform;
        foreach (var other in interactiveContainers)
        {
            if (other == moving)
            {
                continue;
            }

            var otherTransform = other.Transform;
            if (ContainerShapeCollision.ContainerWallsIntersect(
                    moving.CenterWallPoints,
                    movingTransform.anchoredPosition,
                    movingTransform.localScale.x,
                    movingTransform.localEulerAngles.z,
                    GetOpeningWidth(moving),
                    other.CenterWallPoints,
                    otherTransform.anchoredPosition,
                    otherTransform.localScale.x,
                    otherTransform.localEulerAngles.z,
                    GetOpeningWidth(other)))
            {
                return other;
            }
        }

        return null;
    }

    private ContainerMaterial GetContainerMaterial(ContainerVisual visual)
    {
        if (visual == receivingContainer && !HasCustomCraftCommit)
        {
            return ContainerMaterialCatalog.GetMaterial("bowlofcereal");
        }

        if (visual == sourceContainer && glowfruitCraftCommit == null)
        {
            return ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
        }

        if (visual == cerealParticleContainer)
        {
            return ContainerMaterialCatalog.GetMaterial("box");
        }

        return ContainerMaterialCatalog.GetMaterial(visual.SpriteName);
    }

    private bool IsPushableGlowfruitContainer(ContainerVisual visual)
    {
        return visual == sourceContainer
            || (additionalGlowfruitContainers != null
                && System.Array.Exists(additionalGlowfruitContainers, item => item == visual));
    }

    private void MoveGlowfruitContainerWithPush(
        ContainerVisual visual,
        Vector2 startPosition,
        Vector2 targetPosition)
    {
        var transform = visual.Transform;
        ContainerMovementSystem.TryMove(
            transform,
            targetPosition,
            () => WouldOverlapGlowfruitFixedObstacle(visual),
            MaximumDragLeashDistance,
            out _,
            out _);

        var pushDirection = transform.anchoredPosition - startPosition;
        if (pushDirection.sqrMagnitude <= Mathf.Epsilon)
        {
            return;
        }

        pushDirection.Normalize();
        var pushDistance = Vector2.Distance(startPosition, transform.anchoredPosition);
        var visited = new HashSet<ContainerVisual>();
        visited.Add(visual);

        foreach (var pushable in interactiveContainers)
        {
            if (!IsPushableGlowfruitContainer(pushable)
                || pushable == visual
                || visited.Contains(pushable))
            {
                continue;
            }

            if (ContainerVisualsOverlap(visual, pushable))
            {
                PushGlowfruitContainer(
                    pushable,
                    visual,
                    pushDirection,
                    pushDistance,
                    visited);
            }
        }
    }

    private bool WouldOverlapGlowfruitFixedObstacle(ContainerVisual moving)
    {
        if (ContainerVisualOverlaps(moving, receivingContainer))
        {
            return true;
        }

        return hasFunnel && WouldOverlapFunnel(moving);
    }

    private void PushGlowfruitContainer(
        ContainerVisual pushed,
        ContainerVisual pusher,
        Vector2 direction,
        float remainingDistance,
        HashSet<ContainerVisual> visited)
    {
        if (remainingDistance <= Mathf.Epsilon || visited.Contains(pushed))
        {
            return;
        }

        visited.Add(pushed);
        var transform = pushed.Transform;
        var startPosition = transform.anchoredPosition;
        var targetPosition = startPosition + direction * remainingDistance;
        var finalPosition = ContainerMovementSystem.TryAdvance(
            startPosition,
            targetPosition,
            CollisionStep,
            candidate =>
            {
                transform.anchoredPosition = candidate;
                if (WouldOverlapGlowfruitPushObstacle(pushed, pusher, visited))
                {
                    return false;
                }

                foreach (var pushable in interactiveContainers)
                {
                    if (!IsPushableGlowfruitContainer(pushable)
                        || pushable == pushed
                        || pushable == pusher
                        || visited.Contains(pushable))
                    {
                        continue;
                    }

                    if (ContainerVisualsOverlap(pushed, pushable))
                    {
                        PushGlowfruitContainer(
                            pushable,
                            pusher,
                            direction,
                            CollisionStep,
                            visited);

                        if (ContainerVisualsOverlap(pushed, pushable))
                        {
                            return false;
                        }
                        break;
                    }
                }

                return true;
            });
        transform.anchoredPosition = finalPosition;
        liquidSimulation.RefreshContainerGeometry(transform);
    }

    private bool WouldOverlapGlowfruitPushObstacle(
        ContainerVisual pushed,
        ContainerVisual pusher,
        HashSet<ContainerVisual> visited)
    {
        if (ContainerVisualOverlaps(pushed, receivingContainer))
        {
            return true;
        }

        if (hasFunnel && WouldOverlapFunnel(pushed))
        {
            return true;
        }

        foreach (var pushable in interactiveContainers)
        {
            if (pushable == pushed
                || pushable == pusher
                || !IsPushableGlowfruitContainer(pushable)
                || !visited.Contains(pushable))
            {
                continue;
            }

            if (ContainerVisualsOverlap(pushed, pushable))
            {
                return true;
            }
        }

        return false;
    }

    private bool ContainerVisualOverlaps(ContainerVisual first, ContainerVisual second)
    {
        if (first == null || second == null || first == second)
        {
            return false;
        }

        var firstTransform = first.Transform;
        var secondTransform = second.Transform;
        return ContainerShapeCollision.ContainerWallsIntersect(
            first.CenterWallPoints,
            firstTransform.anchoredPosition,
            firstTransform.localScale.x,
            firstTransform.localEulerAngles.z,
            GetOpeningWidth(first),
            second.CenterWallPoints,
            secondTransform.anchoredPosition,
            secondTransform.localScale.x,
            secondTransform.localEulerAngles.z,
            GetOpeningWidth(second));
    }

    private bool ContainerVisualsOverlap(ContainerVisual first, ContainerVisual second)
    {
        return ContainerVisualOverlaps(first, second);
    }

    private void PlayContainerImpact(
        ContainerVisual moving,
        ContainerVisual other,
        float speed)
    {
        if (other == null)
        {
            return;
        }

        liquidTransferAudio.PlayContainerImpact(
            GetContainerMaterial(moving),
            GetContainerMaterial(other),
            moving.IsSyringe,
            other.IsSyringe,
            speed);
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
        var movingTransform = moving.Transform;
        foreach (var other in interactiveContainers)
        {
            if (other == moving)
            {
                continue;
            }

            var otherTransform = other.Transform;
            var movingIsSub = IsSubContainer(moving, other);
            if (ContainerShapeCollision.CenterWallsAreNear(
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
                    ContainerSeparatedGap))
            {
                return false;
            }
        }

        return true;
    }
    private sealed class ContainerVisual
    {
        internal ContainerVisual(
            RectTransform transform,
            Image displayImage,
            string spriteName,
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
            DisplayImage = displayImage;
            SpriteName = spriteName;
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
        internal Image DisplayImage { get; }
        internal string SpriteName { get; }
        internal Vector2 OpeningCenterPoint { get; }
        internal Vector2 LeftOpeningPoint { get; }
        internal Vector2 RightOpeningPoint { get; }
        internal bool HasOpening { get; }
        internal Vector2[] CenterWallPoints { get; }
        internal Vector2[][] InteriorWallPoints { get; }
        internal bool IsSyringe { get; }
        internal SyringeGeometry Geometry { get; }
        internal ContainerRotationState RotationState { get; } = new ContainerRotationState();

        internal void SetDisplaySprite(Sprite sprite)
        {
            if (DisplayImage)
            {
                var displaySprite = ModSprites.GetContainerDisplaySprite(sprite);
                DisplayImage.sprite = displaySprite;
                DisplayImage.rectTransform.sizeDelta = displaySprite.rect.size;
                return;
            }

            Transform.GetComponent<Image>().sprite = sprite;
        }
    }
}
