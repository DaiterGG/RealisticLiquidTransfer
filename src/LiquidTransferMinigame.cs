using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidTransferMinigame : Minigame
{
    private const float HandScale = 0.85f;
    private const float MinimumZoomFactor = 0.5f;
    private const float MaximumZoomFactor = 4f;
    private const float ZoomStep = 1.15f;
    private const float CerealCraftBowlScale = 0.7f;
    private const float GlowfruitSequenceDurationSeconds = 2f;
    private const float GlowfruitDropContainerIgnoreDelaySeconds = 1f;
    private const int GlowfruitSequenceMilliliters = 10;
    private static int glowfruitLayoutSequence;
    private Image handImage;
    private Text controlsText;
    partial void InitializeDebugOptions();
    partial void UpdateDebugContainerLines();
    private RectTransform screenRoot;
    private RectTransform overlayRoot;
    private bool leftPressPendingUntilRightReleased;
    private LiquidSimulation liquidSimulation;
    private HandAlphaGradient handAlphaGradient;
    private Vector2 originalHandSize;
    private bool originalPreserveAspect;
    private LiquidTransferAudioController liquidTransferAudio;
    private float[] currentContainerInflowAmounts;
    private float[] currentContainerLiquidAmounts;
    private ContainerVisual[] interactiveContainers;
    private GlowfruitBiochemSequence[] glowfruitSequences;
    private bool warnedMissingSimulation;
    private bool loggedFirstUpdate;
    private float fitScale;
    private float zoomFactor = 1f;
    private float[] initialSimulatedLiquidAmounts;
    private float[] finalSimulatedLiquidAmounts;
    private float[] targetLiquidAmounts;
    private float[] unreturnedLiquidByType;

    private sealed class GlowfruitBiochemSequence
    {
        internal float ElapsedSeconds;
        internal int SpawnedMilliliters;
        internal int SpriteStage;
        internal bool Started;
        internal bool Finished;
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
        LiquidTransferSettingsPatch.EnsureCurrentSettingsRegistered();
        var game = Minigame.game;
        Plugin.LogDiagnostic(
            $"Minigame Start entered: customCraft={HasCustomCraftCommit}, "
            + $"receiver='{firstOriginalContainerSpriteName}' ({firstOriginalContainerAmount:F2} ml), "
            + $"source='{secondOriginalContainerSpriteName}' ({secondOriginalContainerAmount:F2} ml).");
        screenRoot = new GameObject("RealisticLiquidTransferScreen", typeof(RectTransform))
            .GetComponent<RectTransform>();
        screenRoot.SetParent(game.minigameScreen, false);
        screenRoot.anchorMin = new Vector2(0.5f, 0.5f);
        screenRoot.anchorMax = new Vector2(0.5f, 0.5f);
        screenRoot.pivot = new Vector2(0.5f, 0.5f);
        screenRoot.sizeDelta = game.minigameScreen.rect.size;
        screenRoot.SetSiblingIndex(0);
        game.spawnedMiniGame = screenRoot;
        if (glowfruitCraftCommit != null)
        {
            var containerCapacities = new float[glowfruitBiochemLiquidIds.Length + 1];
            containerCapacities[0] = firstOriginalContainerCapacity;
            for (var index = 1; index < containerCapacities.Length; index++)
            {
                containerCapacities[index] = secondOriginalContainerCapacity;
            }

            liquidTransferAudio = new LiquidTransferAudioController(
                screenRoot,
                receivingGameContainer,
                sourceGameContainer,
                containerCapacities);
        }
        else
        {
            liquidTransferAudio = new LiquidTransferAudioController(
                screenRoot,
                receivingGameContainer,
                sourceGameContainer,
                firstOriginalContainerCapacity,
                secondOriginalContainerCapacity,
                customCraftCommit != null ? CerealParticleContainerCapacity : 0f);
        }
        liquidTransferAudio.SetSoundVolumes(
            LiquidSoundsVolumeSetting.Value,
            ContainerCollisionSoundsVolumeSetting.Value);
        overlayRoot = CreateOverlayRoot(game.minigameScreen);
        controlsText = CreateControlsText(overlayRoot);
        if (glowfruitCraftCommit != null)
        {
            controlsText.text =
                "Pour Biochem into the coffee cup | Right-click fruit for 10 ml / 2s | Esc: craft";
        }
        else if (customCraftCommit != null)
        {
            controlsText.text = "Pour milk and cereal into the bowl | Esc: craft";
        }
        else if (drainOnly)
        {
            controlsText.text = "Drag the container to pour | Right-click and drag to rotate | Esc: finish";
        }
        if (receivingSyringe != null || sourceSyringe != null)
        {
            controlsText.text =
                "Drag the syringe plunger up to draw liquid and down to inject through the needle | Esc: finish";
        }

        controlsText.text += " | Scroll: zoom";

        receivingContainer = CreateContainer(
            screenRoot,
            "ReceivingContainer",
            ModSprites.GetContainer(
                firstOriginalContainerSpriteName,
                GetVisualContainerCapacity(
                    receivingGameContainer,
                    firstOriginalContainerCapacity,
                    firstOriginalContainerAmount)),
            Vector2.zero,
            0f,
            IsSyringeSprite(firstOriginalContainerSpriteName));
        sourceContainer = CreateContainer(
            screenRoot,
            "SourceContainer",
            ModSprites.GetContainer(
                secondOriginalContainerSpriteName,
                GetVisualContainerCapacity(
                    sourceGameContainer,
                    secondOriginalContainerCapacity,
                    secondOriginalContainerAmount)),
            Vector2.zero,
            0f,
                    IsSyringeSprite(secondOriginalContainerSpriteName));
        if (glowfruitCraftCommit != null)
        {
            additionalGlowfruitContainers =
                new ContainerVisual[glowfruitBiochemLiquidIds.Length - 1];
            for (var index = 0; index < additionalGlowfruitContainers.Length; index++)
            {
                additionalGlowfruitContainers[index] = CreateContainer(
                    screenRoot,
                    $"GlowfruitSource{index + 2}",
                    ModSprites.GetContainer("glow1", secondOriginalContainerCapacity),
                    Vector2.zero,
                    0f,
                    false);
            }
        }

        if (customCraftCommit != null)
        {
            cerealParticleContainer = CreateContainer(
                    screenRoot,
                    "CerealParticlesContainer",
                    ModSprites.GetContainer("box", CerealParticleContainerCapacity),
                    Vector2.zero,
                    0f,
                    false);
        }
        var referenceArea = EstimateSpriteArea(ModSprites.GetContainer(ReferenceSpriteName));
        if (!receivingContainer.IsSyringe)
        {
            ApplyAreaScale(
                receivingContainer,
                GetVisualContainerCapacity(
                    receivingGameContainer,
                    firstOriginalContainerCapacity,
                    firstOriginalContainerAmount),
                referenceArea,
                firstOriginalContainerSpriteName);
        }

        if (!sourceContainer.IsSyringe)
        {
            ApplyAreaScale(
                sourceContainer,
                GetVisualContainerCapacity(
                    sourceGameContainer,
                    secondOriginalContainerCapacity,
                    secondOriginalContainerAmount),
                referenceArea,
                secondOriginalContainerSpriteName);
        }
        if (cerealParticleContainer != null)
        {
            ApplyAreaScale(
                cerealParticleContainer,
                CerealParticleContainerCapacity,
                referenceArea,
                "box");
            receivingContainer.Transform.localScale *= CerealCraftBowlScale;
        }
        if (additionalGlowfruitContainers != null)
        {
            foreach (var glowfruitContainer in additionalGlowfruitContainers)
            {
                ApplyAreaScale(
                    glowfruitContainer,
                    secondOriginalContainerCapacity,
                    referenceArea,
                    "glow1");
            }

            var glowfruitScale = LiquidSimulation.GlowfruitContainerScaleMultiplier;
            sourceContainer.Transform.localScale *= glowfruitScale;
            foreach (var glowfruitContainer in additionalGlowfruitContainers)
            {
                glowfruitContainer.Transform.localScale *= glowfruitScale;
            }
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
            if (glowfruitCraftCommit != null)
            {
                receivingContainer.Transform.localScale *=
                    LiquidContainerLayout.GlowfruitCupScaleMultiplier;
                PositionGlowfruitCraftContainers();
            }
            else if (cerealParticleContainer != null)
            {
                receivingContainer.Transform.anchoredPosition = Vector2.zero;
                PositionContainerBeside(receivingContainer, sourceContainer, true);
                PositionContainerBeside(receivingContainer, cerealParticleContainer, false);
            }
            else
            {
                LiquidContainerLayout.PositionContainersSideBySideByCenter(
                    receivingContainer.Transform,
                    sourceContainer.Transform);
            }
        }
        if (glowfruitCraftCommit != null)
        {
            interactiveContainers = new ContainerVisual[glowfruitBiochemLiquidIds.Length + 1];
            interactiveContainers[0] = receivingContainer;
            interactiveContainers[1] = sourceContainer;
            for (var index = 0; index < additionalGlowfruitContainers.Length; index++)
            {
                interactiveContainers[index + 2] = additionalGlowfruitContainers[index];
            }
        }
        else
        {
            interactiveContainers = cerealParticleContainer != null
                ? new[] { receivingContainer, sourceContainer, cerealParticleContainer }
                : new[] { receivingContainer, sourceContainer };
        }
        if (glowfruitCraftCommit != null)
        {
            glowfruitSequences = new GlowfruitBiochemSequence[glowfruitBiochemLiquidIds.Length];
            for (var index = 0; index < glowfruitSequences.Length; index++)
            {
                glowfruitSequences[index] = new GlowfruitBiochemSequence();
            }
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
        else if (glowfruitCraftCommit != null)
        {
            fitScale = LiquidContainerLayout.GetFitScale(
                game.minigameScreen,
                screenRoot,
                GetInteractiveContainerTransforms());
        }
        else if (cerealParticleContainer != null)
        {
            fitScale = LiquidContainerLayout.GetFitScale(
                game.minigameScreen,
                screenRoot,
                receivingContainer.Transform,
                sourceContainer.Transform,
                cerealParticleContainer.Transform);
        }
        else
        {
            fitScale = LiquidContainerLayout.GetFitScale(
                game.minigameScreen,
                screenRoot,
                receivingContainer.Transform,
                sourceContainer.Transform);
        }

        zoomFactor = 1f;
        screenRoot.localScale = Vector3.one * EffectiveScale;
        if (hasFunnel)
        {
            UpdateFunnelGeometry();
        }

        if (glowfruitCraftCommit != null)
        {
            var containerSetups = new LiquidSimulationContainerSetup[glowfruitBiochemLiquidIds.Length + 1];
            containerSetups[0] = CreateSimulationContainerSetup(
                receivingContainer,
                firstOriginalContainerCapacity,
                firstOriginalLiquidComposition);
            containerSetups[1] = CreateSimulationContainerSetup(
                sourceContainer,
                secondOriginalContainerCapacity,
                System.Array.Empty<LiquidProfileEntry>(),
                new[]
                {
                    new LiquidProfileEntry(
                        glowfruitBiochemLiquidIds[0],
                        0f,
                        new Color32(179, 255, 37, 255))
                },
                isGlowfruitSource: true);
            for (var index = 0; index < additionalGlowfruitContainers.Length; index++)
            {
                containerSetups[index + 2] = CreateSimulationContainerSetup(
                    additionalGlowfruitContainers[index],
                    secondOriginalContainerCapacity,
                    System.Array.Empty<LiquidProfileEntry>(),
                    new[]
                    {
                        new LiquidProfileEntry(
                            glowfruitBiochemLiquidIds[index + 1],
                            0f,
                            new Color32(179, 255, 37, 255))
                    },
                    isGlowfruitSource: true);
            }

            liquidSimulation = new LiquidSimulation(
                screenRoot,
                containerSetups,
                LiquidSimulation.DefaultPackingTenths / 100f,
                neverMixLiquidsWithSameDensity:
                    NeverMixLiquidsWithSameDensitySetting.IsEnabled);
            liquidSimulation.SetDropRadiusMultiplier(
                LiquidSimulation.GlowfruitDropRadiusMultiplier);
        }
        else if (cerealParticleContainer != null)
        {
            liquidSimulation = new LiquidSimulation(
                screenRoot,
                new[]
                {
                    CreateSimulationContainerSetup(
                        receivingContainer,
                        firstOriginalContainerCapacity,
                        firstOriginalLiquidComposition),
                    CreateSimulationContainerSetup(
                        sourceContainer,
                        secondOriginalContainerCapacity,
                        secondOriginalLiquidComposition),
                    CreateSimulationContainerSetup(
                        cerealParticleContainer,
                        CerealParticleContainerCapacity,
                        new[]
                        {
                            new LiquidProfileEntry(
                                LiquidDensityCatalog.CerealParticleLiquidId,
                                simulatedCerealParticleAmount,
                                new Color32(255, 219, 156, 255))
                        })
                },
                LiquidSimulation.DefaultPackingTenths / 100f,
                funnelWallPoints: funnelWallPoints,
                funnelWallHalfWidth: FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale,
                neverMixLiquidsWithSameDensity:
                    NeverMixLiquidsWithSameDensitySetting.IsEnabled);
        }
        else
        {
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
                funnelWallHalfWidth: FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale,
                firstOpeningWidth: Vector2.Distance(
                    receivingContainer.LeftOpeningPoint,
                    receivingContainer.RightOpeningPoint),
                secondOpeningWidth: Vector2.Distance(
                    sourceContainer.LeftOpeningPoint,
                    sourceContainer.RightOpeningPoint),
                firstOpeningLeft: receivingContainer.LeftOpeningPoint,
                firstOpeningRight: receivingContainer.RightOpeningPoint,
                secondOpeningLeft: sourceContainer.LeftOpeningPoint,
                secondOpeningRight: sourceContainer.RightOpeningPoint,
                neverMixLiquidsWithSameDensity:
                    NeverMixLiquidsWithSameDensitySetting.IsEnabled,
                firstInteriorWalls: receivingContainer.InteriorWallPoints,
                secondInteriorWalls: sourceContainer.InteriorWallPoints);
        }
        liquidSimulation.HighSpeedDropCollisionDetected +=
            liquidTransferAudio.PlaySplashOnDropCollision;
        if (leftFunnelSide)
        {
            leftFunnelSide.transform.SetAsLastSibling();
            rightFunnelSide.transform.SetAsLastSibling();
        }
        var amountBufferLength =
            liquidSimulation.LiquidTypeBufferLength * liquidSimulation.ContainerCount;
        initialSimulatedLiquidAmounts = new float[amountBufferLength];
        finalSimulatedLiquidAmounts = new float[amountBufferLength];
        targetLiquidAmounts = new float[amountBufferLength];
        currentContainerInflowAmounts = new float[liquidSimulation.ContainerCount];
        currentContainerLiquidAmounts = new float[liquidSimulation.ContainerCount];
        if (glowfruitCraftCommit != null)
        {
            glowfruitTrackingAmounts = new float[amountBufferLength];
        }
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
        DebugLog.Write(
            $"Minigame started: receiver center-wall points={receivingContainer.CenterWallPoints.Length}, "
            + $"source center-wall points={sourceContainer.CenterWallPoints.Length}, "
            + $"container count={liquidSimulation.ContainerCount}, fitScale={fitScale:F3}, "
            + $"initial drops={liquidSimulation.Count} "
            + $"(receiver={liquidSimulation.GetContainerDropCount(0)}, "
            + $"source={liquidSimulation.GetContainerDropCount(1)}"
            + (cerealParticleContainer != null
                ? $", cereal={liquidSimulation.GetContainerDropCount(2)}"
                : string.Empty)
            + ").");
        Plugin.LogDiagnostic(
            $"Minigame initialized: simulationReady={liquidSimulation != null}, "
            + $"containers={liquidSimulation.ContainerCount}, drops={liquidSimulation.Count}, "
            + $"customCraft={HasCustomCraftCommit}, EscapeHandler=LiquidTransferMinigame.Update.");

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
        var sortingLayers = SortingLayer.layers;
        if (sortingLayers.Length > 0)
        {
            var topSortingLayer = sortingLayers[0];
            for (var index = 1; index < sortingLayers.Length; index++)
            {
                if (sortingLayers[index].value > topSortingLayer.value)
                {
                    topSortingLayer = sortingLayers[index];
                }
            }

            overlayCanvas.sortingLayerID = topSortingLayer.id;
        }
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

    private static LiquidSimulationContainerSetup CreateSimulationContainerSetup(
        ContainerVisual visual,
        float capacity,
        LiquidProfileEntry[] composition,
        LiquidProfileEntry[] registeredLiquidTypes = null,
        bool isGlowfruitSource = false)
    {
        var openingWidth = Vector2.Distance(
            visual.LeftOpeningPoint,
            visual.RightOpeningPoint);
        var boundary = new ContainerBoundaryData(
            visual.HasOpening,
            visual.OpeningCenterPoint.x,
            visual.OpeningCenterPoint.y,
            openingWidth,
            visual.CenterWallPoints,
            visual.InteriorWallPoints);
        if (isGlowfruitSource)
        {
            boundary = boundary.ScaleGeometry(
                ContainerBoundaryData.GlowfruitBoundaryExpansion,
                ContainerBoundaryData.GlowfruitBoundaryExpansion);
        }

        return new LiquidSimulationContainerSetup(
            visual.Transform,
            boundary.WallCenterlinePoints,
            capacity,
            composition,
            boundary.OpeningWidth,
            boundary.OpeningPosition
                - new Vector2(boundary.OpeningWidth * 0.5f, 0f),
            boundary.OpeningPosition
                + new Vector2(boundary.OpeningWidth * 0.5f, 0f),
            isGlowfruitSource
                ? System.Array.Empty<Vector2[]>()
                : boundary.InnerWallPoints,
            registeredLiquidTypes);
    }

    private void PositionGlowfruitCraftContainers()
    {
        var sources = new RectTransform[glowfruitBiochemLiquidIds.Length];
        sources[0] = sourceContainer.Transform;
        for (var index = 0; index < additionalGlowfruitContainers.Length; index++)
        {
            sources[index + 1] = additionalGlowfruitContainers[index].Transform;
        }

        var receiver = receivingContainer.Transform;
        var receiverHeight = receiver.rect.height * Mathf.Abs(receiver.localScale.y);
        receiver.anchoredPosition = new Vector2(
            0f,
            -receiverHeight * 0.5f - LiquidContainerLayout.ContainerGap * 2f);
        var receiverTop = receiver.anchoredPosition.y + receiverHeight * 0.5f;
        var random = new System.Random(unchecked(
            System.Environment.TickCount
                ^ Time.frameCount
                ^ (++glowfruitLayoutSequence * 397)));
        InitializeGlowfruitOrientations(sources, random);
        var sourceWidths = new float[sources.Length];
        var sourceHeights = new float[sources.Length];
        for (var index = 0; index < sources.Length; index++)
        {
            var rotation = sources[index].localEulerAngles.z * Mathf.Deg2Rad;
            var width = sources[index].rect.width * Mathf.Abs(sources[index].localScale.x);
            var height = sources[index].rect.height * Mathf.Abs(sources[index].localScale.y);
            sourceWidths[index] =
                Mathf.Abs(Mathf.Cos(rotation)) * width
                + Mathf.Abs(Mathf.Sin(rotation)) * height;
            sourceHeights[index] =
                Mathf.Abs(Mathf.Sin(rotation)) * width
                + Mathf.Abs(Mathf.Cos(rotation)) * height;
        }

        var lowerRowCount = sources.Length <= 2
            ? sources.Length
            : (sources.Length + 1) / 2;
        var upperRowCount = sources.Length - lowerRowCount;
        var lowerRowHeight = 0f;
        var upperRowHeight = 0f;
        for (var index = 0; index < lowerRowCount; index++)
        {
            lowerRowHeight = Mathf.Max(lowerRowHeight, sourceHeights[index]);
        }

        for (var index = lowerRowCount; index < sources.Length; index++)
        {
            upperRowHeight = Mathf.Max(upperRowHeight, sourceHeights[index]);
        }

        var clusterGap = Mathf.Max(1f, LiquidContainerLayout.ContainerGap * 0.03f);
        var positionJitter = clusterGap * 0.4f;
        var lowerRowCenterY = receiverTop
            + LiquidContainerLayout.ContainerGap
            + lowerRowHeight * 0.5f;
        var upperRowCenterY = lowerRowCenterY
            + lowerRowHeight * 0.5f
            + clusterGap
            + upperRowHeight * 0.5f;
        for (var row = 0; row < 2; row++)
        {
            var firstIndex = row == 0 ? 0 : lowerRowCount;
            var rowCount = row == 0 ? lowerRowCount : upperRowCount;
            var rowWidth = clusterGap * Mathf.Max(0, rowCount - 1);
            for (var index = firstIndex; index < firstIndex + rowCount; index++)
            {
                rowWidth += sourceWidths[index];
            }

            var x = -rowWidth * 0.5f;
            var rowCenterY = row == 0 ? lowerRowCenterY : upperRowCenterY;
            for (var index = firstIndex; index < firstIndex + rowCount; index++)
            {
                x += sourceWidths[index] * 0.5f;
                var jitterX = ((float)random.NextDouble() * 2f - 1f) * positionJitter;
                var jitterY = ((float)random.NextDouble() * 2f - 1f) * positionJitter;
                sources[index].anchoredPosition = new Vector2(x + jitterX, rowCenterY + jitterY);
                x += sourceWidths[index] * 0.5f + clusterGap;
            }
        }
    }

    private static void InitializeGlowfruitOrientations(
        RectTransform[] sources,
        System.Random random)
    {
        var sourceIndices = new int[sources.Length];
        for (var index = 0; index < sourceIndices.Length; index++)
        {
            sourceIndices[index] = index;
            sources[index].localRotation = Quaternion.Euler(
                0f,
                0f,
                (float)random.NextDouble() * 10f);
        }

        for (var index = sourceIndices.Length - 1; index > 0; index--)
        {
            var swapIndex = random.Next(index + 1);
            (sourceIndices[index], sourceIndices[swapIndex]) =
                (sourceIndices[swapIndex], sourceIndices[index]);
        }

        for (var index = 0; index < sourceIndices.Length / 2; index++)
        {
            var source = sources[sourceIndices[index]];
            var scale = source.localScale;
            scale.x = -Mathf.Abs(scale.x);
            source.localScale = scale;
        }
    }

    private RectTransform[] GetInteractiveContainerTransforms()
    {
        var transforms = new RectTransform[interactiveContainers.Length];
        for (var index = 0; index < interactiveContainers.Length; index++)
        {
            transforms[index] = interactiveContainers[index].Transform;
        }

        return transforms;
    }

    public override void Update(List<RaycastResult> uiCasts)
    {
        if (!loggedFirstUpdate)
        {
            loggedFirstUpdate = true;
            Plugin.LogDiagnostic(
                $"Minigame first Update: active={MinigameBase.main && MinigameBase.main.currentMinigame == this}, "
                + $"simulationReady={liquidSimulation != null}, EscapeDown={Input.GetKeyDown(KeyCode.Escape)}.");
        }

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            escapeHandledFrame = Time.frameCount;
            Plugin.LogDiagnostic(
                $"Minigame Update detected Escape: active={MinigameBase.main && MinigameBase.main.currentMinigame == this}, "
                + $"simulationReady={liquidSimulation != null}, alreadyCommitted={transferCommitted}.");
            FinishOnEscape();
            return;
        }

        if (liquidSimulation == null)
        {
            LogMissingSimulation();
            return;
        }

        var game = Minigame.game;
        UpdateZoom();
        var pointerPosition = game.handPos / EffectiveScale;
        if (game.handStartedClicking)
        {
            if (Input.GetMouseButton(1))
            {
                leftPressPendingUntilRightReleased = glowfruitCraftCommit == null;
            }
            else
            {
                StartLeftInteraction(uiCasts, pointerPosition, game.handPos);
            }
        }

        if (Input.GetMouseButtonDown(1))
        {
            if (glowfruitCraftCommit != null)
            {
                leftPressPendingUntilRightReleased = false;
                StartGlowfruitBiochemSequence(uiCasts);
            }
            else if (!GetFunnelUnderPointer(uiCasts, pointerPosition))
            {
                var container = GetSyringeBodyUnderPointer(pointerPosition)
                    ?? GetContainerUnderPointer(uiCasts);
                if (container != null)
                {
                    StartRotating(container, game.handPos);
                    rotatingWithRightMouse = true;
                }
            }
        }

        if (Input.GetMouseButtonUp(1) && rotatingWithRightMouse)
        {
            activeRotationContainer = null;
            rotatingWithRightMouse = false;
        }

        if (Input.GetMouseButtonUp(1)
            && leftPressPendingUntilRightReleased
            && game.handClicking)
        {
            leftPressPendingUntilRightReleased = false;
            StartLeftInteraction(uiCasts, pointerPosition, game.handPos);
        }

        if (game.handStoppedClicking)
        {
            leftPressPendingUntilRightReleased = false;
            heldContainer = null;
            heldVisual = null;
            draggingFunnel = false;
            if (activeSyringe != null)
            {
                activeSyringe.EjectionVolumeCredit = 0f;
                activeSyringe.IntakeVolumeCredit = 0f;
            }

            activeSyringe = null;
        }

        if (activeRotationContainer != null
            && rotatingWithRightMouse
            && Input.GetMouseButton(1))
        {
            RotateContainer(game.handPos);
        }
        else if (!Input.GetMouseButton(1)
            && draggingFunnel
            && game.handClicking)
        {
            MoveFunnel(pointerPosition + funnelPointerOffset - funnelBaseCenter);
        }
        else if (!Input.GetMouseButton(1)
            && activeSyringe != null
            && game.handClicking)
        {
            UpdateSyringePlunger(activeSyringe, pointerPosition);
        }
        else if (heldContainer
            && game.handClicking
            && (!Input.GetMouseButton(1)
                || (glowfruitCraftCommit != null && heldVisual != receivingContainer)))
        {
            var previousPosition = heldContainer.anchoredPosition;
            heldContainer.anchoredPosition = game.handPos / EffectiveScale + heldOffset;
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
        UpdateGlowfruitBiochemSequences(Time.unscaledDeltaTime);
        liquidSimulation.Tick(Time.unscaledDeltaTime);
        TrackGlowfruitCraftUsage();
    }

    private void StartGlowfruitBiochemSequence(List<RaycastResult> uiCasts)
    {
        var container = GetContainerUnderPointer(uiCasts);
        if (container == null || container == receivingContainer)
        {
            return;
        }

        var containerIndex = System.Array.IndexOf(interactiveContainers, container);
        if (containerIndex <= 0)
        {
            return;
        }

        var sourceIndex = containerIndex - 1;
        if (glowfruitSequences == null || sourceIndex >= glowfruitSequences.Length)
        {
            return;
        }

        var sequence = glowfruitSequences[sourceIndex];
        if (sequence.Started || sequence.Finished)
        {
            return;
        }

        sequence.Started = true;
        liquidTransferAudio.PlayFruitTriggerSound();
    }

    private void UpdateGlowfruitBiochemSequences(float deltaTime)
    {
        if (glowfruitSequences == null || liquidSimulation == null)
        {
            return;
        }

        for (var sourceIndex = 0; sourceIndex < glowfruitSequences.Length; sourceIndex++)
        {
            var sequence = glowfruitSequences[sourceIndex];
            if (!sequence.Started || sequence.Finished)
            {
                continue;
            }

            sequence.ElapsedSeconds = Mathf.Min(
                GlowfruitSequenceDurationSeconds,
                sequence.ElapsedSeconds + deltaTime);
            var spriteStage = Mathf.Min(
                2,
                Mathf.FloorToInt(sequence.ElapsedSeconds));
            if (spriteStage > sequence.SpriteStage)
            {
                sequence.SpriteStage = spriteStage;
                SetGlowfruitSequenceSprite(sourceIndex, spriteStage);
            }

            var dropsDue = sequence.ElapsedSeconds >= GlowfruitSequenceDurationSeconds
                ? GlowfruitSequenceMilliliters
                : 1 + Mathf.FloorToInt(
                    sequence.ElapsedSeconds
                        * (GlowfruitSequenceMilliliters - 1)
                        / GlowfruitSequenceDurationSeconds);
            while (sequence.SpawnedMilliliters < dropsDue)
            {
                if (!TrySpawnGlowfruitBiochemMilliliter(sourceIndex))
                {
                    break;
                }

                sequence.SpawnedMilliliters++;
            }

            if (sequence.ElapsedSeconds >= GlowfruitSequenceDurationSeconds)
            {
                if (sequence.SpawnedMilliliters < GlowfruitSequenceMilliliters)
                {
                    Plugin.LogWarning(
                        $"Glowfruit source {sourceIndex + 1} completed its sequence after spawning "
                        + $"{sequence.SpawnedMilliliters} of {GlowfruitSequenceMilliliters} ml.");
                }

                sequence.Finished = true;
            }
        }
    }

    private void SetGlowfruitSequenceSprite(int sourceIndex, int spriteStage)
    {
        var spriteName = spriteStage == 1
            ? "glow2"
            : "glow3";
        var sprite = ModSprites.GetContainer(spriteName, secondOriginalContainerCapacity);
        interactiveContainers[sourceIndex + 1].SetDisplaySprite(sprite);
    }

    private bool TrySpawnGlowfruitBiochemMilliliter(int sourceIndex)
    {
        if (!liquidSimulation.TrySpawnLiquidDropInLowerHeight(
                sourceIndex + 1,
                glowfruitBiochemLiquidIds[sourceIndex],
                1f,
                0.3f,
                GlowfruitDropContainerIgnoreDelaySeconds))
        {
            return false;
        }

        liquidSimulation.GetContainerLiquidAmounts(currentContainerLiquidAmounts);
        liquidSimulation.GetContainerInflowAmounts(currentContainerInflowAmounts);
        liquidTransferAudio.UpdateFill(
            currentContainerInflowAmounts,
            currentContainerLiquidAmounts);
        return true;
    }

    private void FinishOnEscape()
    {
        var minigameManager = MinigameBase.main;
        if (!minigameManager || minigameManager.currentMinigame != this)
        {
            Plugin.LogDiagnostic(
                $"Escape finish aborted: managerPresent={minigameManager}, "
                + $"currentMinigameMatches={minigameManager && minigameManager.currentMinigame == this}.");
            return;
        }

        Plugin.LogDiagnostic("Escape finish committing the minigame.");
        try
        {
            CommitTransfer();
            Plugin.LogDiagnostic("Escape finish commit returned successfully.");
        }
        catch (System.Exception exception)
        {
            Plugin.ReportError($"Could not commit the liquid-transfer minigame: {exception}");
            Plugin.LogDiagnostic($"Escape finish commit threw: {exception}");
            DebugLog.Write($"Could not commit the liquid-transfer minigame: {exception}");
        }

        Plugin.LogDiagnostic("Escape finish calling MinigameBase.EndMinigame.");
        minigameManager.EndMinigame();
        Plugin.LogDiagnostic("Escape finish returned from MinigameBase.EndMinigame.");
    }

    private void StartLeftInteraction(
        List<RaycastResult> uiCasts,
        Vector2 pointerPosition,
        Vector2 handPosition)
    {
        heldContainer = null;
        heldVisual = null;
        activeSyringe = null;
        activeRotationContainer = null;
        rotatingWithRightMouse = false;
        if (GetFunnelUnderPointer(uiCasts, pointerPosition))
        {
            StartDraggingFunnel(pointerPosition);
            return;
        }

        draggingFunnel = false;
        var container = GetSyringeBodyUnderPointer(pointerPosition);
        if (container != null)
        {
            StartDragging(container, handPosition);
            return;
        }

        activeSyringe = GetSyringeHandleUnderPointer(pointerPosition);
        if (activeSyringe != null)
        {
            var localPointer = ToContainerLocalPoint(activeSyringe.Container, pointerPosition);
            syringeHandlePointerOffset =
                activeSyringe.HandleTransform.anchoredPosition.y - localPointer.y;
            return;
        }

        container = GetContainerUnderPointer(uiCasts);
        if (container != null)
        {
            StartDragging(container, handPosition);
        }
    }

    private float EffectiveScale => fitScale * zoomFactor;

    private void UpdateZoom()
    {
        var scroll = Input.mouseScrollDelta.y;
        if (Mathf.Approximately(scroll, 0f)
            || Input.GetMouseButton(0)
            || Input.GetMouseButton(1))
        {
            return;
        }

        zoomFactor = Mathf.Clamp(
            zoomFactor * Mathf.Pow(ZoomStep, scroll),
            MinimumZoomFactor,
            MaximumZoomFactor);
        screenRoot.localScale = Vector3.one * EffectiveScale;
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

}
