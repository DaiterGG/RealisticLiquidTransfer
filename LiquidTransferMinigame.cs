using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidTransferMinigame : Minigame
{
    private const float HandScale = 0.85f;
    private const float CollisionStep = ContainerShapeCollision.MovementStep;
    private const float PivotSwitchHysteresis = 2f;
    private const float ContainerSeparatedGap = 50f;
    private const string ReferenceSpriteName = "coffee";
    private const float ReferenceCapacity = 250f;
    private static float referenceCapacity = ReferenceCapacity;

    private readonly WaterContainerItem receivingGameContainer;
    private readonly WaterContainerItem sourceGameContainer;
    private readonly string firstOriginalContainerSpriteName;
    private readonly string secondOriginalContainerSpriteName;
    private readonly float firstOriginalContainerCapacity;
    private readonly float secondOriginalContainerCapacity;
    private readonly float firstOriginalContainerAmount;
    private readonly float secondOriginalContainerAmount;
    private readonly LiquidProfileEntry[] firstOriginalLiquidComposition;
    private readonly LiquidProfileEntry[] secondOriginalLiquidComposition;
    private readonly List<float> receivingDrainPlan;
    private readonly List<float> sourceDrainPlan;
    private readonly bool drainOnly;
    private readonly ushort receivingSyncId;
    private readonly byte receivingSyncVersion;
    private readonly ushort sourceSyncId;
    private readonly byte sourceSyncVersion;
    private Image handImage;
    private Text controlsText;
    partial void InitializeDebugOptions();
    partial void UpdateDebugContainerLines();
    private RectTransform screenRoot;
    private RectTransform overlayRoot;
    private LiquidSimulation liquidSimulation;
    private HandAlphaGradient handAlphaGradient;
    private Vector2 originalHandSize;
    private bool originalPreserveAspect;
    private ContainerVisual receivingContainer;
    private ContainerVisual sourceContainer;
    private LiquidTransferAudioController liquidTransferAudio;
    private readonly float[] currentContainerInflowTotals = new float[2];
    private readonly float[] currentContainerLiquidAmounts = new float[2];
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
    private bool transferCommitted;
    private bool warnedMissingSimulation;
    private float fitScale;
    private float[] initialSimulatedLiquidAmounts;
    private float[] finalSimulatedLiquidAmounts;
    private float[] targetLiquidAmounts;
    private float[] unreturnedLiquidByType;

    internal LiquidTransferMinigame(
        WaterContainerItem receivingGameContainer,
        string firstOriginalContainerSpriteName,
        float firstOriginalContainerCapacity,
        float firstOriginalContainerAmount,
        LiquidProfileEntry[] firstOriginalLiquidComposition,
        WaterContainerItem sourceGameContainer,
        string secondOriginalContainerSpriteName,
        float secondOriginalContainerCapacity,
        float secondOriginalContainerAmount,
        LiquidProfileEntry[] secondOriginalLiquidComposition,
        bool hasFunnel = false)
    {
        this.receivingGameContainer = receivingGameContainer;
        this.sourceGameContainer = sourceGameContainer;
        this.hasFunnel = hasFunnel;
        receivingDrainPlan = CreateDrainPlan(receivingGameContainer);
        sourceDrainPlan = CreateDrainPlan(sourceGameContainer);
        this.firstOriginalContainerSpriteName = firstOriginalContainerSpriteName;
        this.firstOriginalContainerCapacity = firstOriginalContainerCapacity;
        this.firstOriginalContainerAmount = firstOriginalContainerAmount;
        this.firstOriginalLiquidComposition = firstOriginalLiquidComposition
            ?? System.Array.Empty<LiquidProfileEntry>();
        this.secondOriginalContainerSpriteName = secondOriginalContainerSpriteName;
        this.secondOriginalContainerCapacity = secondOriginalContainerCapacity;
        this.secondOriginalContainerAmount = secondOriginalContainerAmount;
        this.secondOriginalLiquidComposition = secondOriginalLiquidComposition
            ?? System.Array.Empty<LiquidProfileEntry>();
        if (MultiplayerTransferBridge.GetRoute() == TransferCommitRoute.Client)
        {
            if (MultiplayerTransferBridge.TryCaptureClientSyncIdentity(
                    receivingGameContainer,
                    out var capturedReceiverSyncId,
                    out var capturedReceiverSyncVersion))
            {
                receivingSyncId = capturedReceiverSyncId;
                receivingSyncVersion = capturedReceiverSyncVersion;
            }

            if (MultiplayerTransferBridge.TryCaptureClientSyncIdentity(
                    sourceGameContainer,
                    out var capturedSourceSyncId,
                    out var capturedSourceSyncVersion))
            {
                sourceSyncId = capturedSourceSyncId;
                sourceSyncVersion = capturedSourceSyncVersion;
            }
        }

        if (string.Equals(
                firstOriginalContainerSpriteName,
                ReferenceSpriteName,
                System.StringComparison.OrdinalIgnoreCase)
            && firstOriginalContainerCapacity > 0f)
        {
            referenceCapacity = firstOriginalContainerCapacity;
        }

        if (string.Equals(
                secondOriginalContainerSpriteName,
                ReferenceSpriteName,
                System.StringComparison.OrdinalIgnoreCase)
            && secondOriginalContainerCapacity > 0f)
        {
            referenceCapacity = secondOriginalContainerCapacity;
        }
    }

    internal LiquidTransferMinigame(
        WaterContainerItem container,
        string originalContainerSpriteName,
        float originalContainerCapacity,
        float originalContainerAmount,
        LiquidProfileEntry[] originalLiquidComposition)
    {
        receivingGameContainer = container;
        sourceGameContainer = null;
        receivingDrainPlan = CreateDrainPlan(container);
        sourceDrainPlan = CreateDrainPlan(null);
        firstOriginalContainerSpriteName = originalContainerSpriteName;
        secondOriginalContainerSpriteName = originalContainerSpriteName;
        firstOriginalContainerCapacity = originalContainerCapacity;
        secondOriginalContainerCapacity = originalContainerCapacity;
        firstOriginalContainerAmount = originalContainerAmount;
        secondOriginalContainerAmount = 0f;
        firstOriginalLiquidComposition = originalLiquidComposition
            ?? System.Array.Empty<LiquidProfileEntry>();
        secondOriginalLiquidComposition = System.Array.Empty<LiquidProfileEntry>();
        drainOnly = true;
        if (MultiplayerTransferBridge.GetRoute() == TransferCommitRoute.Client
            && MultiplayerTransferBridge.TryCaptureClientSyncIdentity(
                receivingGameContainer,
                out var capturedSyncId,
                out var capturedSyncVersion))
        {
            receivingSyncId = capturedSyncId;
            receivingSyncVersion = capturedSyncVersion;
        }

        if (string.Equals(
                originalContainerSpriteName,
                ReferenceSpriteName,
                System.StringComparison.OrdinalIgnoreCase)
            && originalContainerCapacity > 0f)
        {
            referenceCapacity = originalContainerCapacity;
        }
    }

    public override HandSpriteType HandType()
    {
        return HandSpriteType.Grasp;
    }

    public override float HandRotOffset()
    {
        return Minigame.game.handPos.x * 0.02f;
    }

    public override string GuideLocaleString()
    {
        return string.Empty;
    }

    public override bool NeedsItem()
    {
        return false;
    }

    public override bool CanExit()
    {
        return false;
    }

    public override void Start()
    {
        var game = Minigame.game;
        screenRoot = new GameObject("RealisticLiquidTransferScreen", typeof(RectTransform))
            .GetComponent<RectTransform>();
        screenRoot.SetParent(game.minigameScreen, false);
        screenRoot.anchorMin = new Vector2(0.5f, 0.5f);
        screenRoot.anchorMax = new Vector2(0.5f, 0.5f);
        screenRoot.pivot = new Vector2(0.5f, 0.5f);
        screenRoot.sizeDelta = game.minigameScreen.rect.size;
        screenRoot.SetSiblingIndex(0);
        game.spawnedMiniGame = screenRoot;
        liquidTransferAudio = new LiquidTransferAudioController(
            screenRoot,
            receivingGameContainer,
            sourceGameContainer,
            firstOriginalContainerCapacity,
            secondOriginalContainerCapacity);
        overlayRoot = CreateOverlayRoot(game.minigameScreen);
        controlsText = CreateControlsText(overlayRoot);
        if (drainOnly)
        {
            controlsText.text = "Drag the container to pour | Right-click and drag to rotate | Esc: finish";
        }
        if (receivingSyringe != null || sourceSyringe != null)
        {
            controlsText.text =
                "Drag the syringe plunger up to draw liquid and down to inject through the needle | Esc: finish";
        }

        receivingContainer = CreateContainer(
            screenRoot,
            "ReceivingContainer",
            ModSprites.GetContainer(firstOriginalContainerSpriteName, firstOriginalContainerCapacity),
            Vector2.zero,
            0f,
            IsSyringeSprite(firstOriginalContainerSpriteName));
        sourceContainer = CreateContainer(
            screenRoot,
            "SourceContainer",
            ModSprites.GetContainer(secondOriginalContainerSpriteName, secondOriginalContainerCapacity),
            Vector2.zero,
            0f,
            IsSyringeSprite(secondOriginalContainerSpriteName));
        var referenceArea = EstimateSpriteArea(ModSprites.GetContainer(ReferenceSpriteName));
        if (!receivingContainer.IsSyringe)
        {
            ApplyAreaScale(
                receivingContainer,
                firstOriginalContainerCapacity,
                referenceArea,
                firstOriginalContainerSpriteName);
        }

        if (!sourceContainer.IsSyringe)
        {
            ApplyAreaScale(
                sourceContainer,
                secondOriginalContainerCapacity,
                referenceArea,
                secondOriginalContainerSpriteName);
        }
        if (drainOnly)
        {
            receivingContainer.Transform.anchoredPosition = -LiquidContainerLayout.TransformOpeningPoint(
                receivingContainer.Transform,
                receivingContainer.OpeningCenterPoint);
            sourceContainer.Transform.anchoredPosition = Vector2.one * 100000f;
            sourceContainer.Transform.gameObject.SetActive(false);
        }
        else
        {
            LiquidContainerLayout.PositionContainersSideBySide(
                receivingContainer.Transform,
                receivingContainer.OpeningCenterPoint,
                sourceContainer.Transform,
                sourceContainer.OpeningCenterPoint);
        }

        handImage = game.handTransform.GetComponent<Image>();
        originalHandSize = handImage.rectTransform.sizeDelta;
        originalPreserveAspect = handImage.preserveAspect;

        if (hasFunnel)
        {
            CreateFunnelVisuals();
            UpdateFunnelGeometry();
        }

        if (drainOnly)
        {
            fitScale = LiquidContainerLayout.GetFitScale(
                game.minigameScreen,
                screenRoot,
                receivingContainer.Transform);
        }
        else if (hasFunnel)
        {
            fitScale = LiquidContainerLayout.GetFitScale(
                game.minigameScreen,
                screenRoot,
                receivingContainer.Transform,
                sourceContainer.Transform,
                funnelDragSurface.rectTransform);
        }
        else
        {
            fitScale = LiquidContainerLayout.GetFitScale(
                game.minigameScreen,
                screenRoot,
                receivingContainer.Transform,
                sourceContainer.Transform);
        }

        screenRoot.localScale = Vector3.one * fitScale;
        if (hasFunnel)
        {
            UpdateFunnelGeometry();
        }

        liquidSimulation = new LiquidSimulation(
            screenRoot,
            receivingContainer.Transform,
            receivingContainer.CenterWallPoints,
            firstOriginalContainerCapacity,
            sourceContainer.Transform,
            sourceContainer.CenterWallPoints,
            secondOriginalContainerCapacity,
            firstOriginalContainerAmount,
            secondOriginalContainerAmount,
            firstOriginalLiquidComposition,
            secondOriginalLiquidComposition,
            LiquidSimulation.DefaultPackingTenths / 100f,
            funnelWallPoints: funnelWallPoints,
            firstOpeningWidth: Vector2.Distance(
                receivingContainer.LeftOpeningPoint,
                receivingContainer.RightOpeningPoint),
            secondOpeningWidth: Vector2.Distance(
                sourceContainer.LeftOpeningPoint,
                sourceContainer.RightOpeningPoint));
        if (leftFunnelSide)
        {
            leftFunnelSide.transform.SetAsLastSibling();
            rightFunnelSide.transform.SetAsLastSibling();
        }
        var amountBufferLength = liquidSimulation.LiquidTypeBufferLength * 2;
        initialSimulatedLiquidAmounts = new float[amountBufferLength];
        finalSimulatedLiquidAmounts = new float[amountBufferLength];
        targetLiquidAmounts = new float[amountBufferLength];
        if (receivingContainer.IsSyringe)
        {
            receivingSyringe = CreateSyringeVisual(
                receivingContainer,
                0,
                firstOriginalContainerCapacity);
        }

        if (sourceContainer.IsSyringe)
        {
            sourceSyringe = CreateSyringeVisual(
                sourceContainer,
                1,
                secondOriginalContainerCapacity);
        }

        InitializeSyringeHandlePositions();
        liquidSimulation.ConfigureForMinigame(false);
        InitializeDebugOptions();
        liquidSimulation.GetContainerInflowTotals(currentContainerInflowTotals);
        liquidTransferAudio.InitializeInflow(currentContainerInflowTotals);
        DebugLog.Write(
            $"Minigame started: receiver center-wall points={receivingContainer.CenterWallPoints.Length}, "
            + $"source center-wall points={sourceContainer.CenterWallPoints.Length}, fitScale={fitScale:F3}, "
            + $"initial drops={liquidSimulation.Count} "
            + $"(receiver={liquidSimulation.GetContainerDropCount(0)}, "
            + $"source={liquidSimulation.GetContainerDropCount(1)}).");

        handImage.preserveAspect = true;
        handImage.rectTransform.sizeDelta = originalHandSize * (HandScale * fitScale);
        handAlphaGradient = handImage.gameObject.AddComponent<HandAlphaGradient>();
    }

    private static RectTransform CreateOverlayRoot(RectTransform parent)
    {
        var root = new GameObject(
            "RealisticLiquidTransferOverlay",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(GraphicRaycaster))
            .GetComponent<RectTransform>();
        root.SetParent(parent, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = Vector2.zero;
        root.SetAsLastSibling();
        var parentCanvas = parent.GetComponentInParent<Canvas>();
        var overlayCanvas = root.GetComponent<Canvas>();
        if (parentCanvas)
        {
            overlayCanvas.renderMode = parentCanvas.rootCanvas.renderMode;
            overlayCanvas.worldCamera = parentCanvas.rootCanvas.worldCamera;
            overlayCanvas.planeDistance = parentCanvas.rootCanvas.planeDistance;
        }
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = short.MaxValue;
        return root;
    }

    private static Text CreateControlsText(RectTransform parent)
    {
        var textObject = new GameObject("LiquidTransferControls", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        var controls = textObject.GetComponent<Text>();
        var rect = controls.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 20f);
        rect.sizeDelta = new Vector2(parent.rect.width - 80f, 32f);

        controls.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        controls.fontSize = 16;
        controls.alignment = TextAnchor.MiddleCenter;
        controls.text = "Drag containers and funnel to pour | Right-click and drag to rotate | Esc: finish";
        controls.color = Color.white;
        controls.raycastTarget = false;
        return controls;
    }

    public override void Update(List<RaycastResult> uiCasts)
    {
        if (liquidSimulation == null)
        {
            LogMissingSimulation();
            return;
        }

        var game = Minigame.game;
        var pointerPosition = game.handPos / fitScale;
        if (game.handStartedClicking)
        {
            heldContainer = null;
            heldVisual = null;
            activeSyringe = null;
            activeRotationContainer = null;
            rotatingWithRightMouse = false;

            if (GetFunnelUnderPointer(uiCasts, pointerPosition))
            {
                StartDraggingFunnel(pointerPosition);
            }
            else
            {
                draggingFunnel = false;
                var container = GetSyringeBodyUnderPointer(pointerPosition);
                if (container != null)
                {
                    StartDragging(container, game.handPos);
                }
                else
                {
                    activeSyringe = GetSyringeHandleUnderPointer(pointerPosition);
                    if (activeSyringe != null)
                    {
                        var localPointer = ToContainerLocalPoint(activeSyringe.Container, pointerPosition);
                        syringeHandlePointerOffset =
                            activeSyringe.HandleTransform.anchoredPosition.y - localPointer.y;
                    }
                    else
                    {
                        container = GetContainerUnderPointer(uiCasts);
                    }

                    if (container != null)
                    {
                        StartDragging(container, game.handPos);
                    }
                }
            }
        }

        if (Input.GetMouseButtonDown(1))
        {
            var container = GetSyringeBodyUnderPointer(pointerPosition)
                ?? GetContainerUnderPointer(uiCasts);
            if (container != null)
            {
                heldContainer = null;
                heldVisual = null;
                StartRotating(container, game.handPos);
                rotatingWithRightMouse = true;
            }
        }

        if (Input.GetMouseButtonUp(1) && rotatingWithRightMouse)
        {
            activeRotationContainer = null;
            rotatingWithRightMouse = false;
        }

        if (game.handStoppedClicking && !rotatingWithRightMouse)
        {
            heldContainer = null;
            heldVisual = null;
            draggingFunnel = false;
            if (activeSyringe != null)
            {
                activeSyringe.EjectionVolumeCredit = 0f;
                activeSyringe.IntakeVolumeCredit = 0f;
            }

            activeSyringe = null;
            activeRotationContainer = null;
        }

        if (activeRotationContainer != null
            && rotatingWithRightMouse
            && Input.GetMouseButton(1))
        {
            RotateContainer(game.handPos);
        }
        else if (draggingFunnel && game.handClicking)
        {
            MoveFunnel(pointerPosition + funnelPointerOffset - funnelBaseCenter);
        }
        else if (activeSyringe != null && game.handClicking)
        {
            UpdateSyringePlunger(activeSyringe, pointerPosition);
        }
        else if (heldContainer && game.handClicking)
        {
            var previousPosition = heldContainer.anchoredPosition;
            heldContainer.anchoredPosition = game.handPos / fitScale + heldOffset;
            var targetPosition = heldContainer.anchoredPosition;
            heldContainer.anchoredPosition = previousPosition;
            MoveContainer(heldVisual, targetPosition);
        }

        UpdateSyringeIntakeQueues();
        if (hasFunnel)
        {
            UpdateFunnelGeometry();
        }

        UpdateDebugContainerLines();
        liquidSimulation.Tick(Time.unscaledDeltaTime);
        liquidSimulation.GetContainerLiquidAmounts(currentContainerLiquidAmounts);
        liquidSimulation.GetContainerInflowTotals(currentContainerInflowTotals);
        liquidTransferAudio.UpdateFill(
            Time.unscaledTime,
            currentContainerInflowTotals,
            currentContainerLiquidAmounts);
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
        var pointerPosition = Minigame.game.handPos / fitScale;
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

    internal void RestoreHand()
    {
        if (overlayRoot)
        {
            var root = overlayRoot.gameObject;
            root.SetActive(false);
            Object.Destroy(root);
            overlayRoot = null;
        }

        if (!handImage)
        {
            return;
        }

        if (handAlphaGradient)
        {
            handAlphaGradient.enabled = false;
            handImage.SetVerticesDirty();
            Object.Destroy(handAlphaGradient);
            handAlphaGradient = null;
        }

        handImage.rectTransform.sizeDelta = originalHandSize;
        handImage.preserveAspect = originalPreserveAspect;
        handImage.SetVerticesDirty();
        Minigame.game.UpdateHandSprite(reset: true);
    }

    internal void CommitTransfer()
    {
        if (transferCommitted)
        {
            return;
        }

        if (liquidSimulation == null)
        {
            LogMissingSimulation();
            throw new System.InvalidOperationException(
                "The liquid simulation did not initialize; the transfer was not applied.");
        }

        var route = MultiplayerTransferBridge.GetRoute();
        if (route == TransferCommitRoute.Unavailable)
        {
            throw new System.InvalidOperationException(
                "The multiplayer liquid-transfer bridge is unavailable; the transfer was not applied.");
        }

        if (route != TransferCommitRoute.Client
            && (!receivingGameContainer || (!drainOnly && !sourceGameContainer)))
        {
            var message = !receivingGameContainer
                ? "The receiving game container became unavailable before commit."
                : "The source game container became unavailable before commit.";
            DebugLog.Write(
                $"Aborted liquid-transfer commit: {message} "
                + $"route={route}, drainOnly={drainOnly}, receiverSyncId={receivingSyncId}, "
                + $"sourceSyncId={sourceSyncId}.");
            throw new System.InvalidOperationException(message);
        }

        liquidSimulation.GetInitialSimulatedLiquidAmounts(initialSimulatedLiquidAmounts);
        liquidSimulation.GetFinalSimulatedLiquidAmounts(finalSimulatedLiquidAmounts);
        var typeCount = liquidSimulation.LiquidTypeCount;
        var stride = liquidSimulation.LiquidTypeBufferLength;
        var useOriginalSnapshot = route == TransferCommitRoute.Client;
        BuildTargetLiquidAmounts(
            receivingGameContainer,
            firstOriginalLiquidComposition,
            firstOriginalContainerAmount,
            0,
            typeCount,
            stride,
            useOriginalSnapshot);
        if (!drainOnly)
        {
            BuildTargetLiquidAmounts(
                sourceGameContainer,
                secondOriginalLiquidComposition,
                secondOriginalContainerAmount,
                1,
                typeCount,
                stride,
                useOriginalSnapshot);
        }

        var noLiquidLossEnabled = !drainOnly && NoLiquidLossSetting.IsEnabled;
        if (noLiquidLossEnabled)
        {
            CaptureUnreturnedLiquid(typeCount, stride);
        }

        var receiverCapacity = useOriginalSnapshot
            ? firstOriginalContainerCapacity
            : receivingGameContainer.Capacity;
        ValidateCapacity(receiverCapacity, "receiver capacity");
        var discardedOverflow = 0f;
        var sourceCapacity = 0f;
        if (drainOnly)
        {
            discardedOverflow = ClampLiquidAmountsToCapacity(
                targetLiquidAmounts,
                0,
                typeCount,
                receiverCapacity);
        }
        else
        {
            sourceCapacity = useOriginalSnapshot
                ? secondOriginalContainerCapacity
                : sourceGameContainer.Capacity;
            ValidateCapacity(sourceCapacity, "source capacity");
            discardedOverflow = RouteLiquidCapacityOverflow(
                targetLiquidAmounts,
                typeCount,
                stride,
                receiverCapacity,
                sourceCapacity);
        }

        if (noLiquidLossEnabled)
        {
            discardedOverflow += RedistributeUnreturnedLiquid(
                typeCount,
                stride,
                receiverCapacity,
                sourceCapacity);
        }

        if (route == TransferCommitRoute.Client)
        {
            var request = new LiquidTransferCommitRequest
            {
                RequestId = System.Guid.NewGuid(),
                DrainOnly = drainOnly,
                NoLiquidLoss = noLiquidLossEnabled
            };
            if (!MultiplayerTransferBridge.TryCreateChange(
                    receivingGameContainer,
                    receivingSyncId,
                    receivingSyncVersion,
                    CreateInitialComposition(firstOriginalLiquidComposition),
                    CreateTargetComposition(0, typeCount),
                    out request.Receiver))
            {
                throw new System.InvalidOperationException(
                    "Could not identify the receiving container in the multiplayer session; no transfer was applied.");
            }

            if (!drainOnly
                && !MultiplayerTransferBridge.TryCreateChange(
                    sourceGameContainer,
                    sourceSyncId,
                    sourceSyncVersion,
                    CreateInitialComposition(secondOriginalLiquidComposition),
                    CreateTargetComposition(stride, typeCount),
                    out request.Source))
            {
                throw new System.InvalidOperationException(
                    "Could not identify the source container in the multiplayer session; no transfer was applied.");
            }

            if (!MultiplayerTransferBridge.SendCommit(request))
            {
                throw new System.InvalidOperationException(
                    "Could not send the liquid-transfer result to the multiplayer host.");
            }

            transferCommitted = true;
            DebugLog.Write($"Submitted multiplayer liquid-transfer commit {request.RequestId:N}.");
            return;
        }

        ApplyLiquidTargets(receivingGameContainer, 0, typeCount, stride, receivingDrainPlan);
        if (!drainOnly)
        {
            ApplyLiquidTargets(sourceGameContainer, 1, typeCount, stride, sourceDrainPlan);
        }

        transferCommitted = true;
        DebugLog.Write(drainOnly
            ? $"Committed liquid drain: amount={receivingGameContainer.CurrentTotal:F2}, "
                + $"liquid not retained={discardedOverflow:F2} ml."
            : $"Committed liquid transfer: amounts receiver={receivingGameContainer.CurrentTotal:F2}, "
                + $"source={sourceGameContainer.CurrentTotal:F2}, "
                + $"liquid not retained={discardedOverflow:F2} ml.");
    }

    private void LogMissingSimulation()
    {
        if (warnedMissingSimulation)
        {
            return;
        }

        warnedMissingSimulation = true;
        DebugLog.Write(
            "Aborted liquid-transfer minigame: the liquid simulation did not initialize; "
            + $"no transfer will be applied. receiverSyncId={receivingSyncId}, "
            + $"sourceSyncId={sourceSyncId}.");
    }

    private List<LiquidAmount> CreateTargetComposition(
        int offset,
        int typeCount)
    {
        var composition = new List<LiquidAmount>(typeCount);
        for (var type = 0; type < typeCount; type++)
        {
            var amount = targetLiquidAmounts[offset + type];
            if (amount > 0f)
            {
                composition.Add(new LiquidAmount(liquidSimulation.GetLiquidId(type), amount));
            }
        }

        return composition;
    }

    private static List<LiquidAmount> CreateInitialComposition(LiquidProfileEntry[] profile)
    {
        var amounts = new Dictionary<string, float>(System.StringComparer.Ordinal);
        foreach (var entry in profile)
        {
            if (string.IsNullOrWhiteSpace(entry.LiquidId) || entry.Amount <= 0f)
            {
                continue;
            }

            amounts.TryGetValue(entry.LiquidId, out var currentAmount);
            amounts[entry.LiquidId] = currentAmount + entry.Amount;
        }

        var composition = new List<LiquidAmount>(amounts.Count);
        foreach (var entry in amounts)
        {
            composition.Add(new LiquidAmount(entry.Key, entry.Value));
        }

        return composition;
    }

    private void CaptureUnreturnedLiquid(int typeCount, int stride)
    {
        unreturnedLiquidByType = new float[typeCount];
        for (var type = 0; type < typeCount; type++)
        {
            var initialTotal = initialSimulatedLiquidAmounts[type]
                + initialSimulatedLiquidAmounts[stride + type];
            var targetTotal = targetLiquidAmounts[type]
                + (drainOnly ? 0f : targetLiquidAmounts[stride + type]);
            var unreturnedAmount = Mathf.Max(0f, initialTotal - targetTotal);
            unreturnedLiquidByType[type] = unreturnedAmount > 0.001f
                ? unreturnedAmount
                : 0f;
        }
    }

    private float RedistributeUnreturnedLiquid(
        int typeCount,
        int stride,
        float receiverCapacity,
        float sourceCapacity)
    {
        var receiverSpace = Mathf.Max(
            0f,
            receiverCapacity - SumLiquidAmounts(targetLiquidAmounts, 0, typeCount));
        var sourceSpace = drainOnly
            ? 0f
            : Mathf.Max(
                0f,
                sourceCapacity - SumLiquidAmounts(targetLiquidAmounts, stride, typeCount));
        var unreturnedTotal = SumLiquidAmounts(unreturnedLiquidByType, 0, typeCount);

        var sourceRestore = Mathf.Min(unreturnedTotal, sourceSpace);
        if (sourceRestore > 0f && unreturnedTotal > 0f)
        {
            var sourceRestoreRatio = sourceRestore / unreturnedTotal;
            for (var type = 0; type < typeCount; type++)
            {
                var amount = unreturnedLiquidByType[type] * sourceRestoreRatio;
                targetLiquidAmounts[stride + type] += amount;
                unreturnedLiquidByType[type] -= amount;
            }
        }

        unreturnedTotal = SumLiquidAmounts(unreturnedLiquidByType, 0, typeCount);
        var receiverRestore = Mathf.Min(unreturnedTotal, receiverSpace);
        if (receiverRestore > 0f && unreturnedTotal > 0f)
        {
            var receiverRestoreRatio = receiverRestore / unreturnedTotal;
            for (var type = 0; type < typeCount; type++)
            {
                var amount = unreturnedLiquidByType[type] * receiverRestoreRatio;
                targetLiquidAmounts[type] += amount;
                unreturnedLiquidByType[type] -= amount;
            }
        }

        return SumLiquidAmounts(unreturnedLiquidByType, 0, typeCount);
    }

    private void BuildTargetLiquidAmounts(
        WaterContainerItem container,
        LiquidProfileEntry[] originalComposition,
        float originalAmount,
        int containerIndex,
        int typeCount,
        int stride,
        bool useOriginalSnapshot)
    {
        var currentTotal = useOriginalSnapshot
            ? originalAmount
            : container.CurrentTotal;
        ValidateAmount(currentTotal, $"container {containerIndex + 1} amount");
        var offset = containerIndex * stride;
        var compositionTotal = 0f;
        for (var type = 0; type < typeCount; type++)
        {
            var liquidId = liquidSimulation.GetLiquidId(type);
            var currentAmount = useOriginalSnapshot
                ? GetLiquidAmount(originalComposition, liquidId)
                : GetLiquidAmount(container, liquidId);
            compositionTotal += currentAmount;
            var delta = finalSimulatedLiquidAmounts[offset + type]
                - initialSimulatedLiquidAmounts[offset + type];
            var targetAmount = currentAmount + delta;
            if (targetAmount < -0.001f)
            {
                throw new System.InvalidOperationException(
                    $"The simulation tried to remove more liquid '{liquidId}' than container "
                    + $"{containerIndex + 1} holds.");
            }

            targetLiquidAmounts[offset + type] = Mathf.Max(0f, targetAmount);
        }

        if (Mathf.Abs(compositionTotal - currentTotal) > 0.01f)
        {
            throw new System.InvalidOperationException(
                $"Container {containerIndex + 1} liquid stacks total {compositionTotal:F3} ml, "
                + $"but the game reports {currentTotal:F3} ml.");
        }

        var initialSimulatedTotal = SumLiquidAmounts(
            initialSimulatedLiquidAmounts,
            offset,
            typeCount);
        var finalSimulatedTotal = SumLiquidAmounts(
            finalSimulatedLiquidAmounts,
            offset,
            typeCount);
        var clearUnrepresentedRemainder = finalSimulatedTotal <= 0.001f
            && (drainOnly
                || (initialSimulatedTotal > 0.001f && !NoLiquidLossSetting.IsEnabled));
        if (clearUnrepresentedRemainder)
        {
            var unrepresentedRemainder = Mathf.Max(0f, currentTotal - initialSimulatedTotal);
            if (unrepresentedRemainder > 0.001f)
            {
                DebugLog.Write(
                    $"Clearing {unrepresentedRemainder:F2} ml below simulation resolution from "
                    + $"container {containerIndex + 1}, whose simulated liquid is fully emptied.");
            }

            System.Array.Clear(targetLiquidAmounts, offset, typeCount);
        }
    }

    private float GetLiquidAmount(WaterContainerItem container, string liquidId)
    {
        var amount = 0f;
        foreach (var stack in container.stack)
        {
            if (stack != null && string.Equals(stack.liquidId, liquidId, System.StringComparison.Ordinal))
            {
                amount += stack.amount;
            }
        }

        return amount;
    }

    private static float GetLiquidAmount(LiquidProfileEntry[] composition, string liquidId)
    {
        var amount = 0f;
        foreach (var entry in composition)
        {
            if (string.Equals(entry.LiquidId, liquidId, System.StringComparison.Ordinal))
            {
                amount += entry.Amount;
            }
        }

        return amount;
    }

    private float ClampLiquidAmountsToCapacity(
        float[] amounts,
        int offset,
        int typeCount,
        float capacity)
    {
        var total = SumLiquidAmounts(amounts, offset, typeCount);
        var overflow = Mathf.Max(0f, total - capacity);
        RemoveLiquidProportionally(amounts, offset, typeCount, overflow, total);
        return overflow;
    }

    private float RouteLiquidCapacityOverflow(
        float[] amounts,
        int typeCount,
        int stride,
        float receiverCapacity,
        float sourceCapacity)
    {
        var discarded = 0f;
        var receiverTotal = SumLiquidAmounts(amounts, 0, typeCount);
        var receiverOverflow = Mathf.Max(0f, receiverTotal - receiverCapacity);
        if (receiverOverflow > 0f)
        {
            var sourceTotal = SumLiquidAmounts(amounts, stride, typeCount);
            var moved = Mathf.Min(receiverOverflow, Mathf.Max(0f, sourceCapacity - sourceTotal));
            MoveLiquidProportionally(amounts, 0, stride, typeCount, moved, receiverTotal);
            RemoveLiquidProportionally(
                amounts,
                0,
                typeCount,
                receiverOverflow - moved,
                receiverTotal - moved);
            discarded += receiverOverflow - moved;
        }

        var sourceTotalAfterReceiverOverflow = SumLiquidAmounts(amounts, stride, typeCount);
        var sourceOverflow = Mathf.Max(0f, sourceTotalAfterReceiverOverflow - sourceCapacity);
        if (sourceOverflow > 0f)
        {
            var receiverTotalAfterRouting = SumLiquidAmounts(amounts, 0, typeCount);
            var moved = Mathf.Min(sourceOverflow, Mathf.Max(0f, receiverCapacity - receiverTotalAfterRouting));
            MoveLiquidProportionally(
                amounts,
                stride,
                0,
                typeCount,
                moved,
                sourceTotalAfterReceiverOverflow);
            RemoveLiquidProportionally(
                amounts,
                stride,
                typeCount,
                sourceOverflow - moved,
                sourceTotalAfterReceiverOverflow - moved);
            discarded += sourceOverflow - moved;
        }

        return discarded;
    }

    private static float SumLiquidAmounts(float[] amounts, int offset, int typeCount)
    {
        var total = 0f;
        for (var type = 0; type < typeCount; type++)
        {
            total += amounts[offset + type];
        }

        return total;
    }

    private static void MoveLiquidProportionally(
        float[] amounts,
        int sourceOffset,
        int destinationOffset,
        int typeCount,
        float moved,
        float sourceTotal)
    {
        if (moved <= 0f || sourceTotal <= 0f)
        {
            return;
        }

        var ratio = Mathf.Min(1f, moved / sourceTotal);
        for (var type = 0; type < typeCount; type++)
        {
            var amount = amounts[sourceOffset + type] * ratio;
            amounts[sourceOffset + type] -= amount;
            amounts[destinationOffset + type] += amount;
        }
    }

    private static void RemoveLiquidProportionally(
        float[] amounts,
        int offset,
        int typeCount,
        float removed,
        float total)
    {
        if (removed <= 0f || total <= 0f)
        {
            return;
        }

        var remainingRatio = Mathf.Clamp01(1f - removed / total);
        for (var type = 0; type < typeCount; type++)
        {
            amounts[offset + type] *= remainingRatio;
        }
    }

    private void ApplyLiquidTargets(
        WaterContainerItem container,
        int containerIndex,
        int typeCount,
        int stride,
        List<float> drainPlan)
    {
        var offset = containerIndex * stride;
        if (drainPlan.Count != container.stack.Count)
        {
            throw new System.InvalidOperationException(
                $"Container {containerIndex + 1} stack changed while the minigame was active.");
        }

        for (var stackIndex = 0; stackIndex < drainPlan.Count; stackIndex++)
        {
            drainPlan[stackIndex] = 0f;
        }

        for (var type = 0; type < typeCount; type++)
        {
            var liquidId = liquidSimulation.GetLiquidId(type);
            var currentAmount = GetLiquidAmount(container, liquidId);
            var drain = currentAmount - targetLiquidAmounts[offset + type];
            if (drain <= 0.001f)
            {
                continue;
            }

            var remaining = drain;
            for (var stackIndex = 0; stackIndex < container.stack.Count && remaining > 0.001f; stackIndex++)
            {
                var stack = container.stack[stackIndex];
                if (stack == null || !string.Equals(
                        stack.liquidId,
                        liquidId,
                        System.StringComparison.Ordinal))
                {
                    continue;
                }

                var available = Mathf.Max(0f, stack.amount - drainPlan[stackIndex]);
                var portion = Mathf.Min(available, remaining);
                drainPlan[stackIndex] += portion;
                remaining -= portion;
            }

            if (remaining > 0.001f)
            {
                throw new System.InvalidOperationException(
                    $"The container could not drain {drain:F3} ml of liquid '{liquidId}'.");
            }
        }

        if (Sum(drainPlan) > 0.001f)
        {
            container.Drain(drainPlan);
        }

        for (var type = 0; type < typeCount; type++)
        {
            var liquidId = liquidSimulation.GetLiquidId(type);
            var currentAmount = GetLiquidAmount(container, liquidId);
            var addition = targetLiquidAmounts[offset + type] - currentAmount;
            if (addition <= 0.001f)
            {
                continue;
            }

            var added = container.AddLiquid(liquidId, addition);
            if (Mathf.Abs(added - addition) > 0.001f)
            {
                throw new System.InvalidOperationException(
                    $"The container accepted {added:F3} of {addition:F3} ml of liquid '{liquidId}'.");
            }
        }

    }

    private static List<float> CreateDrainPlan(WaterContainerItem container)
    {
        var plan = new List<float>(container && container.stack != null ? container.stack.Count : 0);
        if (container && container.stack != null)
        {
            for (var i = 0; i < container.stack.Count; i++)
            {
                plan.Add(0f);
            }
        }

        return plan;
    }

    private static void ApplySingleContainerAmount(
        WaterContainerItem container,
        float targetAmount)
    {
        const float AmountTolerance = 0.001f;
        var currentAmount = container.CurrentTotal;
        var change = targetAmount - currentAmount;
        if (change < -AmountTolerance)
        {
            DrainLiquid(container, -change);
        }
        else if (change > AmountTolerance)
        {
            AddLiquid(container, GetLiquidComposition(container), change);
        }
    }

    private static void ApplyLiquidAmounts(
        WaterContainerItem receiver,
        WaterContainerItem source,
        float targetReceiverAmount,
        float targetSourceAmount)
    {
        const float AmountTolerance = 0.001f;
        var receiverAmount = receiver.CurrentTotal;
        var sourceAmount = source.CurrentTotal;
        var receiverChange = targetReceiverAmount - receiverAmount;
        var sourceChange = targetSourceAmount - sourceAmount;
        var transferToReceiver = receiverChange > 0f && sourceChange < 0f
            ? Mathf.Min(receiverChange, -sourceChange)
            : 0f;
        var transferToSource = sourceChange > 0f && receiverChange < 0f
            ? Mathf.Min(sourceChange, -receiverChange)
            : 0f;
        var receiverAddition = Mathf.Max(0f, receiverChange - transferToReceiver);
        var sourceAddition = Mathf.Max(0f, sourceChange - transferToSource);
        var sourceComposition = GetLiquidComposition(source);
        var receiverComposition = GetLiquidComposition(receiver);
        var addedLiquidComposition = sourceComposition.Count > 0
            ? sourceComposition
            : receiverComposition;

        if (addedLiquidComposition.Count == 0
            && (receiverAddition > AmountTolerance || sourceAddition > AmountTolerance))
        {
            throw new System.InvalidOperationException(
                "Cannot add simulated liquid because neither game container has a liquid type to use.");
        }

        if (transferToReceiver > AmountTolerance)
        {
            TransferLiquid(source, receiver, transferToReceiver);
        }

        if (transferToSource > AmountTolerance)
        {
            TransferLiquid(receiver, source, transferToSource);
        }

        var excessReceiver = receiver.CurrentTotal - targetReceiverAmount;
        if (excessReceiver > AmountTolerance)
        {
            DrainLiquid(receiver, excessReceiver);
        }

        var excessSource = source.CurrentTotal - targetSourceAmount;
        if (excessSource > AmountTolerance)
        {
            DrainLiquid(source, excessSource);
        }

        var missingReceiver = targetReceiverAmount - receiver.CurrentTotal;
        if (missingReceiver > AmountTolerance)
        {
            AddLiquid(receiver, addedLiquidComposition, missingReceiver);
        }

        var missingSource = targetSourceAmount - source.CurrentTotal;
        if (missingSource > AmountTolerance)
        {
            AddLiquid(source, addedLiquidComposition, missingSource);
        }
    }

    private static List<LiquidPortion> GetLiquidComposition(WaterContainerItem container)
    {
        var composition = new List<LiquidPortion>(container.stack.Count);
        foreach (var stack in container.stack)
        {
            if (stack != null
                && !string.IsNullOrEmpty(stack.liquidId)
                && stack.amount > 0f
                && !float.IsNaN(stack.amount)
                && !float.IsInfinity(stack.amount))
            {
                composition.Add(new LiquidPortion(stack.liquidId, stack.amount));
            }
        }

        return composition;
    }

    private static void TransferLiquid(
        WaterContainerItem donor,
        WaterContainerItem receiver,
        float amount)
    {
        var liquidIds = new List<string>(donor.stack.Count);
        foreach (var stack in donor.stack)
        {
            liquidIds.Add(stack?.liquidId);
        }

        var drainedAmounts = donor.CalculateDrain(amount);
        if (drainedAmounts.Count != liquidIds.Count)
        {
            throw new System.InvalidOperationException(
                "The game's liquid stack changed while calculating the transfer.");
        }

        var drainedTotal = Sum(drainedAmounts);
        donor.Drain(drainedAmounts);
        for (var i = 0; i < drainedAmounts.Count; i++)
        {
            var drained = drainedAmounts[i];
            if (drained <= 0f)
            {
                continue;
            }

            var added = receiver.AddLiquid(liquidIds[i], drained);
            if (Mathf.Abs(added - drained) > 0.001f)
            {
                throw new System.InvalidOperationException(
                    $"The receiver accepted {added:F3} of {drained:F3} ml of liquid '{liquidIds[i]}'.");
            }
        }

        if (Mathf.Abs(drainedTotal - amount) > 0.001f)
        {
            throw new System.InvalidOperationException(
                $"The donor could provide {drainedTotal:F3} of {amount:F3} ml for transfer.");
        }
    }

    private static void DrainLiquid(WaterContainerItem container, float amount)
    {
        var drainedAmounts = container.CalculateDrain(amount);
        var drainedTotal = Sum(drainedAmounts);
        container.Drain(drainedAmounts);
        if (Mathf.Abs(drainedTotal - amount) > 0.001f)
        {
            throw new System.InvalidOperationException(
                $"The container could drain {drainedTotal:F3} of {amount:F3} ml.");
        }
    }

    private static void AddLiquid(
        WaterContainerItem container,
        List<LiquidPortion> composition,
        float amount)
    {
        const float AmountTolerance = 0.001f;
        var totalComposition = 0f;
        foreach (var portion in composition)
        {
            totalComposition += portion.Amount;
        }

        if (totalComposition <= 0f)
        {
            throw new System.InvalidOperationException("The selected liquid composition is empty.");
        }

        var remaining = amount;
        for (var i = 0; i < composition.Count && remaining > AmountTolerance; i++)
        {
            var portionAmount = i == composition.Count - 1
                ? remaining
                : amount * (composition[i].Amount / totalComposition);
            portionAmount = Mathf.Min(portionAmount, remaining);
            var added = container.AddLiquid(composition[i].LiquidId, portionAmount);
            remaining -= added;
        }

        if (remaining > AmountTolerance)
        {
            throw new System.InvalidOperationException(
                $"The container could not accept {remaining:F3} ml of simulated liquid.");
        }
    }

    private static float RouteCapacityOverflow(
        ref float receiverAmount,
        float receiverCapacity,
        ref float sourceAmount,
        float sourceCapacity)
    {
        receiverAmount = Mathf.Max(0f, receiverAmount);
        sourceAmount = Mathf.Max(0f, sourceAmount);
        var discarded = 0f;

        if (receiverAmount > receiverCapacity)
        {
            var overflow = receiverAmount - receiverCapacity;
            receiverAmount = receiverCapacity;
            var accepted = Mathf.Min(overflow, Mathf.Max(0f, sourceCapacity - sourceAmount));
            sourceAmount += accepted;
            discarded += overflow - accepted;
        }

        if (sourceAmount > sourceCapacity)
        {
            var overflow = sourceAmount - sourceCapacity;
            sourceAmount = sourceCapacity;
            var accepted = Mathf.Min(overflow, Mathf.Max(0f, receiverCapacity - receiverAmount));
            receiverAmount += accepted;
            discarded += overflow - accepted;
        }

        return discarded;
    }

    private static float Sum(List<float> amounts)
    {
        var total = 0f;
        foreach (var amount in amounts)
        {
            total += amount;
        }

        return total;
    }

    private static void ValidateAmount(float amount, string label)
    {
        if (amount < 0f || float.IsNaN(amount) || float.IsInfinity(amount))
        {
            throw new System.InvalidOperationException($"The game reported an invalid {label}: {amount}.");
        }
    }

    private static void ValidateCapacity(float capacity, string label)
    {
        if (capacity < 0f || float.IsNaN(capacity) || float.IsInfinity(capacity))
        {
            throw new System.InvalidOperationException($"The game reported an invalid {label}: {capacity}.");
        }
    }

    private readonly struct LiquidPortion
    {
        internal LiquidPortion(string liquidId, float amount)
        {
            LiquidId = liquidId;
            Amount = amount;
        }

        internal string LiquidId { get; }
        internal float Amount { get; }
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
        var encounteredOverlap = ContainerShapeCollision.TryGetLastNonOverlappingPosition(
            startPosition,
            targetPosition,
            CollisionStep,
            candidatePosition =>
            {
                transform.anchoredPosition = candidatePosition;
                return WouldOverlap(visual);
            },
            out var lastNonOverlappingPosition,
            out var firstOverlappingPosition);
        transform.anchoredPosition = lastNonOverlappingPosition;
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
            true,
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
            true,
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
            bool isSyringe,
            SyringeGeometry geometry)
        {
            Transform = transform;
            OpeningCenterPoint = openingCenterPoint;
            LeftOpeningPoint = leftOpeningPoint;
            RightOpeningPoint = rightOpeningPoint;
            HasOpening = hasOpening;
            CenterWallPoints = centerWallPoints;
            IsSyringe = isSyringe;
            Geometry = geometry;
        }

        internal RectTransform Transform { get; }
        internal Vector2 OpeningCenterPoint { get; }
        internal Vector2 LeftOpeningPoint { get; }
        internal Vector2 RightOpeningPoint { get; }
        internal bool HasOpening { get; }
        internal Vector2[] CenterWallPoints { get; }
        internal bool IsSyringe { get; }
        internal SyringeGeometry Geometry { get; }
        internal bool HasRotationPivot { get; set; }
        internal bool PivotIsRight { get; set; }
    }

}
