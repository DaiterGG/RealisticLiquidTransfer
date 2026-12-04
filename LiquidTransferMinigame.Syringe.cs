using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidTransferMinigame
{
    private const float SyringeFreePistonSpeed = 420f;
    private const float SyringeVolumeTransferRate = 24f;
    private const float SyringeIntakeVolumeTransferRate = SyringeVolumeTransferRate * 1.05f;
    private const float SyringeIntakePistonRate = SyringeIntakeVolumeTransferRate * 0.8f;
    private const float SyringeEjectionSpeed = 1000f;
    private const float SyringeIntakeSourceDistanceMultiplier = 4f;
    private const float SyringeContainerScaleMultiplier = 1.2f;

    private SyringeVisual receivingSyringe;
    private SyringeVisual sourceSyringe;
    private SyringeVisual activeSyringe;
    private float syringeHandlePointerOffset;

    private SyringeVisual CreateSyringeVisual(
        ContainerVisual container,
        int containerIndex,
        float capacity)
    {
        var sprite = ModSprites.GetContainer("syringehandle");
        var image = new GameObject(
            "SyringeHandle",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Image)).GetComponent<Image>();
        var handle = image.rectTransform;
        handle.SetParent(container.Transform, false);
        handle.anchorMin = new Vector2(0.5f, 0.5f);
        handle.anchorMax = new Vector2(0.5f, 0.5f);
        handle.pivot = new Vector2(0.5f, 0f);
        handle.anchoredPosition = new Vector2(0f, container.Geometry.FluidBottom.y);
        handle.sizeDelta = sprite.rect.size;
        image.sprite = sprite;
        image.preserveAspect = false;
        image.raycastTarget = false;
        handle.SetAsLastSibling();
        return new SyringeVisual(container, containerIndex, capacity, handle);
    }

    private void InitializeSyringeHandlePositions()
    {
        InitializeSyringeHandlePosition(receivingSyringe, firstOriginalContainerAmount);
        InitializeSyringeHandlePosition(sourceSyringe, secondOriginalContainerAmount);
    }

    private void InitializeSyringeHandlePosition(SyringeVisual syringe, float amount)
    {
        if (syringe == null)
        {
            return;
        }

        amount = Mathf.Clamp(amount, 0f, syringe.Capacity);
        syringe.LastRequestedAmount = amount;
        var fillRatio = syringe.Capacity > 0f
            ? Mathf.Clamp01(amount / syringe.Capacity)
            : 0f;
        syringe.HandleTransform.anchoredPosition = new Vector2(
            0f,
            Mathf.Lerp(
                syringe.Container.Geometry.FluidBottom.y,
                syringe.Container.Geometry.FluidTop.y,
                fillRatio));
        liquidSimulation.SetSyringePistonPosition(
            syringe.ContainerIndex,
            syringe.HandleTransform.anchoredPosition.y);
        DebugLog.Write(
            $"Syringe initialized index={syringe.ContainerIndex}: "
            + $"amount={amount:F1}/{syringe.Capacity:F1} mL, "
            + $"simulated={liquidSimulation.GetContainerLiquidAmount(syringe.ContainerIndex):F1} mL, "
            + $"handleY={syringe.HandleTransform.anchoredPosition.y:F1}.");
    }

    private SyringeVisual GetSyringeHandleUnderPointer(Vector2 pointerPosition)
    {
        if (IsPointerOnSyringeHandle(receivingSyringe, pointerPosition))
        {
            return receivingSyringe;
        }

        return IsPointerOnSyringeHandle(sourceSyringe, pointerPosition)
            ? sourceSyringe
            : null;
    }

    private bool IsPointerOnSyringeHandle(SyringeVisual syringe, Vector2 pointerPosition)
    {
        if (syringe == null)
        {
            return false;
        }

        var localPointer = ToContainerLocalPoint(syringe.Container, pointerPosition);
        if (localPointer.y <= syringe.Container.Geometry.BodyHitbox.yMax)
        {
            return false;
        }

        var handlePoint = localPointer - syringe.HandleTransform.anchoredPosition;
        var hitbox = syringe.HandleTransform.rect;
        hitbox.xMin -= 8f;
        hitbox.xMax += 8f;
        hitbox.yMin -= 8f;
        hitbox.yMax += 8f;
        return hitbox.Contains(handlePoint);
    }

    private Vector2 ToContainerLocalPoint(ContainerVisual container, Vector2 rootPoint)
    {
        var local = Quaternion.Inverse(container.Transform.localRotation)
            * (rootPoint - container.Transform.anchoredPosition);
        var scale = container.Transform.localScale;
        return new Vector2(local.x / scale.x, local.y / scale.y);
    }

    private Vector2 ToRootPoint(ContainerVisual container, Vector2 localPoint)
    {
        var transformed = container.Transform.localRotation
            * Vector3.Scale(localPoint, container.Transform.localScale);
        return container.Transform.anchoredPosition + new Vector2(transformed.x, transformed.y);
    }

    private void UpdateSyringePlunger(SyringeVisual syringe, Vector2 pointerPosition)
    {
        var geometry = syringe.Container.Geometry;
        var pointerLocal = ToContainerLocalPoint(syringe.Container, pointerPosition);
        var requestedHandleY = Mathf.Clamp(
            pointerLocal.y + syringeHandlePointerOffset,
            geometry.FluidBottom.y,
            geometry.FluidTop.y);
        var currentHandleY = syringe.HandleTransform.anchoredPosition.y;
        var otherContainerIndex = drainOnly ? -1 : 1 - syringe.ContainerIndex;
        var needlePoint = ToRootPoint(syringe.Container, geometry.NeedlePoint);
        var localDropRadius = LiquidSimulation.DefaultDropRadius
            / Mathf.Max(Mathf.Abs(syringe.Container.Transform.localScale.y), 0.0001f);
        var outletPoint = ToRootPoint(
            syringe.Container,
            new Vector2(0f, geometry.FluidBottom.y + localDropRadius));
        var hasLiquidAtOutlet = liquidSimulation.HasContainerDropNear(
            syringe.ContainerIndex,
            outletPoint,
            LiquidSimulation.DefaultDropRadius * 2f);
        var deltaTime = Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f);
        var movementDeltaTime = Mathf.Min(deltaTime, 1f / 30f);
        float handleY;
        if (requestedHandleY < currentHandleY)
        {
            var maximumDownwardSpeed = SyringeFreePistonSpeed;
            if (syringe.Capacity > 0f)
            {
                var strokeHeight = geometry.FluidTop.y - geometry.FluidBottom.y;
                maximumDownwardSpeed = Mathf.Min(
                    maximumDownwardSpeed,
                    strokeHeight * SyringeVolumeTransferRate / syringe.Capacity);
            }

            var maximumDownwardDistance = maximumDownwardSpeed * movementDeltaTime;
            handleY = Mathf.Max(requestedHandleY, currentHandleY - maximumDownwardDistance);
        }
        else if (requestedHandleY > currentHandleY)
        {
            var maximumUpwardSpeed = SyringeFreePistonSpeed;
            if (syringe.Capacity > 0f)
            {
                var strokeHeight = geometry.FluidTop.y - geometry.FluidBottom.y;
                maximumUpwardSpeed = Mathf.Min(
                    maximumUpwardSpeed,
                    strokeHeight * SyringeIntakePistonRate / syringe.Capacity);
            }

            handleY = Mathf.Min(
                requestedHandleY,
                currentHandleY + maximumUpwardSpeed * movementDeltaTime);
        }
        else
        {
            handleY = currentHandleY;
        }

        syringe.HandleTransform.anchoredPosition = new Vector2(0f, handleY);
        liquidSimulation.SetSyringePistonPosition(syringe.ContainerIndex, handleY);
        var fillRatio = Mathf.InverseLerp(
            geometry.FluidBottom.y,
            geometry.FluidTop.y,
            handleY);
        var requestedAmount = fillRatio * syringe.Capacity;
        var requestedAmountDelta = requestedAmount - syringe.LastRequestedAmount;
        syringe.LastRequestedAmount = requestedAmount;
        if (requestedAmountDelta > 0f)
        {
            syringe.IntakeRequests.Add(new SyringeIntakeRequest(requestedAmountDelta));
        }
        else if (requestedAmountDelta < 0f)
        {
            CancelSyringeIntakeRequests(syringe, -requestedAmountDelta);
        }

        var currentAmount = liquidSimulation.GetContainerLiquidAmount(syringe.ContainerIndex);
        var difference = requestedAmount - currentAmount;
        var transferUnits = Mathf.FloorToInt(Mathf.Abs(difference) + 0.001f);
        var needleDirection3D = syringe.Container.Transform.localRotation
            * Vector3.Scale(Vector2.down, syringe.Container.Transform.localScale);
        var needleDirection = new Vector2(needleDirection3D.x, needleDirection3D.y).normalized;
        if (handleY <= geometry.FluidBottom.y + 0.01f)
        {
            syringe.EjectionVolumeCredit = 0f;
            syringe.IntakeVolumeCredit = 0f;
            syringe.IntakeRequests.Clear();
            var destinationIndex = otherContainerIndex >= 0
                && liquidSimulation.ContainsContainer(otherContainerIndex, needlePoint)
                    ? otherContainerIndex
                    : -1;
            var remainingUnits = liquidSimulation.GetContainerDropCount(syringe.ContainerIndex);
            while (remainingUnits > 0)
            {
                var moved = liquidSimulation.TryTransferNearestDrop(
                    syringe.ContainerIndex,
                    destinationIndex,
                    outletPoint,
                    float.PositiveInfinity,
                    needlePoint,
                    int.MaxValue,
                    needleDirection * SyringeEjectionSpeed,
                    destinationIndex >= 0);
                if (moved <= 0)
                {
                    break;
                }

                remainingUnits -= moved;
            }

            return;
        }

        if (difference < 0f)
        {
            syringe.IntakeVolumeCredit = 0f;
            if (hasLiquidAtOutlet)
            {
                syringe.EjectionVolumeCredit = Mathf.Min(
                    syringe.EjectionVolumeCredit + SyringeVolumeTransferRate * movementDeltaTime,
                    syringe.Capacity);
            }

            var ejectionUnits = Mathf.Min(
                transferUnits,
                Mathf.FloorToInt(syringe.EjectionVolumeCredit + 0.001f));
            var remainingUnits = ejectionUnits;
            var destinationIndex = otherContainerIndex >= 0
                && liquidSimulation.ContainsContainer(otherContainerIndex, needlePoint)
                    ? otherContainerIndex
                    : -1;
            while (remainingUnits > 0)
            {
                var moved = liquidSimulation.TryTransferNearestDrop(
                    syringe.ContainerIndex,
                    destinationIndex,
                    outletPoint,
                    LiquidSimulation.DefaultDropRadius * 2f,
                    needlePoint,
                    remainingUnits,
                    needleDirection * SyringeEjectionSpeed,
                    destinationIndex >= 0);
                if (moved <= 0)
                {
                    break;
                }

                remainingUnits -= moved;
                syringe.EjectionVolumeCredit = Mathf.Max(
                    0f,
                    syringe.EjectionVolumeCredit - moved);
            }
        }
        else
        {
            syringe.EjectionVolumeCredit = 0f;
        }
    }

    private void UpdateSyringeIntakeQueues()
    {
        var movementDeltaTime = Mathf.Min(
            Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f),
            1f / 30f);
        UpdateSyringeIntakeQueue(receivingSyringe, movementDeltaTime);
        UpdateSyringeIntakeQueue(sourceSyringe, movementDeltaTime);
    }

    private void UpdateSyringeIntakeQueue(
        SyringeVisual syringe,
        float movementDeltaTime)
    {
        if (syringe == null)
        {
            return;
        }

        var requests = syringe.IntakeRequests;
        var pendingVolume = 0f;
        foreach (var request in requests)
        {
            pendingVolume += request.RemainingVolume;
        }

        var geometry = syringe.Container.Geometry;
        var otherContainerIndex = drainOnly ? -1 : 1 - syringe.ContainerIndex;
        var needlePoint = ToRootPoint(syringe.Container, geometry.NeedlePoint);
        var maximumSourceDistance =
            LiquidSimulation.DefaultDropRadius * SyringeIntakeSourceDistanceMultiplier;
        var sourceDropCount = -1;
        var sourceDropNearNeedle = false;
        if (DebugLog.IsFileEnabled && otherContainerIndex >= 0)
        {
            sourceDropCount = liquidSimulation.GetContainerDropCount(otherContainerIndex);
            sourceDropNearNeedle = liquidSimulation.HasContainerDropNear(
                otherContainerIndex,
                needlePoint,
                maximumSourceDistance);
        }

        var liquidAmount = liquidSimulation.GetContainerLiquidAmount(syringe.ContainerIndex);
        var remainingCapacity = Mathf.Max(0f, syringe.Capacity - liquidAmount);
        var allowedPendingVolume = Mathf.Min(pendingVolume, remainingCapacity);
        var liquidTaken = 0;
        if (pendingVolume <= 0f)
        {
            syringe.IntakeVolumeCredit = 0f;
        }
        else if (allowedPendingVolume <= 0f)
        {
            syringe.IntakeVolumeCredit = 0f;
        }
        else
        {
            syringe.IntakeVolumeCredit = Mathf.Min(
                syringe.IntakeVolumeCredit + SyringeIntakeVolumeTransferRate * movementDeltaTime,
                allowedPendingVolume);
            var remainingUnits = Mathf.Min(
                Mathf.FloorToInt(allowedPendingVolume + 0.001f),
                Mathf.FloorToInt(syringe.IntakeVolumeCredit + 0.001f));
            if (remainingUnits > 0)
            {
                var localDropRadius = LiquidSimulation.DefaultDropRadius
                    / Mathf.Max(Mathf.Abs(syringe.Container.Transform.localScale.y), 0.0001f);
                var fillRatio = syringe.Capacity > 0f
                    ? Mathf.Clamp01(liquidAmount / syringe.Capacity)
                    : 0f;
                var surfaceY = Mathf.Lerp(
                    geometry.FluidBottom.y,
                    geometry.FluidTop.y,
                    fillRatio);
                var maximumY = syringe.HandleTransform.anchoredPosition.y - localDropRadius;
                var destinationY = Mathf.Clamp(
                    Mathf.Min(surfaceY + localDropRadius, maximumY),
                    geometry.FluidBottom.y + localDropRadius,
                    geometry.FluidTop.y - localDropRadius);
                var destinationPoint = ToRootPoint(
                    syringe.Container,
                    new Vector2(0f, destinationY));
                while (remainingUnits > 0)
                {
                    var moved = liquidSimulation.TryTransferNearestDrop(
                        otherContainerIndex,
                        syringe.ContainerIndex,
                        needlePoint,
                        maximumSourceDistance,
                        destinationPoint,
                        remainingUnits,
                        Vector2.zero);
                    if (moved <= 0)
                    {
                        break;
                    }

                    remainingUnits -= moved;
                    liquidTaken += moved;
                    pendingVolume = Mathf.Max(0f, pendingVolume - moved);
                    ConsumeSyringeIntakeRequests(syringe, moved);
                    syringe.IntakeVolumeCredit = Mathf.Max(
                        0f,
                        syringe.IntakeVolumeCredit - moved);
                }
            }
        }

        syringe.DiagnosticLiquidTaken += liquidTaken;
        if (DebugLog.IsFileEnabled && Time.unscaledTime >= syringe.NextDiagnosticLogTime)
        {
            var currentAmount = liquidSimulation.GetContainerLiquidAmount(syringe.ContainerIndex);
            var unfilledVolume = Mathf.Max(
                0f,
                syringe.LastRequestedAmount - currentAmount - pendingVolume);
            DebugLog.Write(
                $"Syringe intake index={syringe.ContainerIndex}: capacity={syringe.Capacity:F1}, "
                + $"liquid={currentAmount:F1}, handleY={syringe.HandleTransform.anchoredPosition.y:F1}, "
                + $"requested={syringe.LastRequestedAmount:F1}, pending={pendingVolume:F1}, "
                + $"liquidTaken={syringe.DiagnosticLiquidTaken:F1}, "
                + $"unfilled={unfilledVolume:F1}, "
                + $"sourceDrops={sourceDropCount}, sourceNearNeedle={sourceDropNearNeedle}, "
                + $"intakeCredit={syringe.IntakeVolumeCredit:F1}.");
            syringe.DiagnosticLiquidTaken = 0f;
            syringe.NextDiagnosticLogTime = Time.unscaledTime + 0.25f;
        }
    }

    private static void CancelSyringeIntakeRequests(SyringeVisual syringe, float volume)
    {
        var requests = syringe.IntakeRequests;
        for (var index = requests.Count - 1; index >= 0 && volume > 0f; index--)
        {
            var request = requests[index];
            var cancelledVolume = Mathf.Min(request.RemainingVolume, volume);
            request.RemainingVolume -= cancelledVolume;
            volume -= cancelledVolume;
            if (request.RemainingVolume <= 0f)
            {
                requests.RemoveAt(index);
            }
        }
    }

    private static void ConsumeSyringeIntakeRequests(SyringeVisual syringe, int volume)
    {
        var requests = syringe.IntakeRequests;
        var remainingVolume = (float)volume;
        while (requests.Count > 0 && remainingVolume > 0f)
        {
            var request = requests[0];
            var consumedVolume = Mathf.Min(request.RemainingVolume, remainingVolume);
            request.RemainingVolume -= consumedVolume;
            remainingVolume -= consumedVolume;
            if (request.RemainingVolume <= 0.001f)
            {
                requests.RemoveAt(0);
            }
        }
    }

    private static bool IsSyringeSprite(string spriteName)
    {
        return string.Equals(spriteName, "syringe", System.StringComparison.OrdinalIgnoreCase);
    }

    private static SyringeGeometry CreateSyringeGeometry(Sprite sprite)
    {
        Vector2 FromTop(float x, float y)
        {
            return new Vector2(
                x - sprite.pivot.x,
                sprite.rect.height - y - sprite.pivot.y);
        }

        var fluidTopLeft = FromTop(6f, 12f);
        var fluidTopRight = FromTop(24f, 12f);
        var fluidBottomRight = FromTop(24f, 87f);
        var fluidBottomLeft = FromTop(6f, 87f);
        var fluidOutline = new[]
        {
            fluidTopLeft,
            fluidTopRight,
            fluidBottomRight,
            fluidBottomLeft,
            fluidTopLeft
        };
        var bodyTopLeft = FromTop(2f, 8f);
        var bodyTopRight = FromTop(28f, 8f);
        var bodyBottomRight = FromTop(26f, 87f);
        var bodyBottomLeft = FromTop(4f, 87f);
        var bodyHitbox = Rect.MinMaxRect(
            bodyTopLeft.x,
            bodyBottomLeft.y,
            bodyTopRight.x,
            bodyTopRight.y);
        return new SyringeGeometry(
            fluidOutline,
            FromTop(15f, 9f),
            FromTop(3f, 9f),
            FromTop(27f, 9f),
            fluidBottomLeft.y,
            fluidTopLeft.y,
            bodyHitbox,
            FromTop(15f, 140f));
    }

    private ContainerVisual GetSyringeBodyUnderPointer(Vector2 pointerPosition)
    {
        if (IsPointerOnSyringeBody(receivingContainer, pointerPosition))
        {
            return receivingContainer;
        }

        return IsPointerOnSyringeBody(sourceContainer, pointerPosition)
            ? sourceContainer
            : null;
    }

    private bool IsPointerOnSyringeBody(ContainerVisual container, Vector2 pointerPosition)
    {
        return container.IsSyringe
            && container.Geometry.BodyHitbox.Contains(
                ToContainerLocalPoint(container, pointerPosition));
    }

    private sealed class SyringeVisual
    {
        internal SyringeVisual(
            ContainerVisual container,
            int containerIndex,
            float capacity,
            RectTransform handleTransform)
        {
            Container = container;
            ContainerIndex = containerIndex;
            Capacity = capacity;
            HandleTransform = handleTransform;
            IntakeRequests = new List<SyringeIntakeRequest>();
        }

        internal ContainerVisual Container { get; }
        internal int ContainerIndex { get; }
        internal float Capacity { get; }
        internal RectTransform HandleTransform { get; }
        internal float EjectionVolumeCredit { get; set; }
        internal float IntakeVolumeCredit { get; set; }
        internal float LastRequestedAmount { get; set; }
        internal List<SyringeIntakeRequest> IntakeRequests { get; }
        internal float DiagnosticLiquidTaken { get; set; }
        internal float NextDiagnosticLogTime { get; set; }
    }

    private sealed class SyringeIntakeRequest
    {
        internal SyringeIntakeRequest(float remainingVolume)
        {
            RemainingVolume = remainingVolume;
        }

        internal float RemainingVolume { get; set; }
    }

    private readonly struct SyringeGeometry
    {
        internal SyringeGeometry(
            Vector2[] centerWall,
            Vector2 openingCenter,
            Vector2 openingLeft,
            Vector2 openingRight,
            float fluidBottomY,
            float fluidTopY,
            Rect bodyHitbox,
            Vector2 needlePoint)
        {
            CenterWall = centerWall;
            OpeningCenter = openingCenter;
            OpeningLeft = openingLeft;
            OpeningRight = openingRight;
            FluidBottom = new Vector2(0f, fluidBottomY);
            FluidTop = new Vector2(0f, fluidTopY);
            BodyHitbox = bodyHitbox;
            NeedlePoint = needlePoint;
        }

        internal Vector2[] CenterWall { get; }
        internal Vector2 OpeningCenter { get; }
        internal Vector2 OpeningLeft { get; }
        internal Vector2 OpeningRight { get; }
        internal Vector2 FluidBottom { get; }
        internal Vector2 FluidTop { get; }
        internal Rect BodyHitbox { get; }
        internal Vector2 NeedlePoint { get; }
    }
}
