using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal sealed class LiquidTransferMinigame : Minigame
{
    private const float HandScale = 0.85f;
    private const float CollisionStep = ContainerShapeCollision.MovementStep;
    private const float PivotSwitchHysteresis = 2f;
    private const float ContainerSeparatedGap = 50f;
    private const float MinimumContainerImpactThreshold = 1f;
    private const float MaximumContainerImpactThreshold = 1500f;
    private const float DefaultContainerImpactThreshold = 900f;
    private const float DefaultContainerImpactPitchVariation = 10f;
    private const float MinimumFillAudioSpeed = 0f;
    private const float MaximumFillAudioSpeed = 1000f;
    private const float DefaultMaximumFillAudioSpeed = 100f;
    private const float FillAudioWindowDuration = 1f;
    private const float FillAudioFadeStartFillPercent = 0.95f;
    private const float FillAudioEffectStartFillPercent = 0f;
    private const float DefaultFillAudioSpeedAtFull = 0.5f;
    private const float MinimumFillAudioSpeedAtFull = 0.1f;
    private const float MaximumFillAudioSpeedAtFull = 1f;
    private const float DefaultFillAudioLowPassCutoff = 22000f;
    private const float DefaultFillAudioLowPassCutoffAtFull = 1200f;
    private const float MinimumFillAudioLowPassCutoff = 10f;
    private const float MaximumFillAudioLowPassCutoff = 22000f;
    private const string FillAudioAddress = "Liquid.DrippingLoop";
    private const string ContainerImpactThresholdPref =
        "realliquidtransfer.containerimpactthreshold";
    private const string ContainerImpactWeakVolumeMultiplierPref =
        "realliquidtransfer.containerimpactweakvolumemultiplier";
    private const string ContainerImpactStrongVolumeMultiplierPref =
        "realliquidtransfer.containerimpactstrongvolumemultiplier";
    private const string ContainerImpactStrongMinimumVolumePref =
        "realliquidtransfer.containerimpactstrongminimumvolume";
    private const string ContainerImpactFullVolumeVelocityPref =
        "realliquidtransfer.containerimpactfullvolumevelocity";
    private const string ContainerImpactMasterVolumeMultiplierPref =
        "realliquidtransfer.containerimpactmastervolumemultiplier";
    private const string ContainerImpactPitchVariationPref =
        "realliquidtransfer.containerimpactpitchvariation";
    private const string MinimumFillAudioSpeedPref =
        "realliquidtransfer.minimumfillaudiospeed";
    private const string MaximumFillAudioSpeedPref =
        "realliquidtransfer.maximumfillaudiospeed";
    private const string FillAudioVolumeMultiplierPref =
        "realliquidtransfer.fillaudiovolumemultiplier";
    private const string FillAudioSpeedAtFullPref =
        "realliquidtransfer.fillaudiospeedatfull";
    private const string FillAudioLowPassCutoffAtFullPref =
        "realliquidtransfer.fillaudiolowpasscutoffatfull";
    private const string FastDropCollisionChancePref =
        "realliquidtransfer.fastdropcollisionchance";
    private const string MaximumConcurrentSplashSoundsPref =
        "realliquidtransfer.maximumconcurrentsplashsounds";
    private const string FastDropCollisionSpeedThresholdPref =
        "realliquidtransfer.fastdropcollisionspeedthreshold";
    private const string DensitySwapMinimumSpeedPref =
        "realliquidtransfer.densityswapminimumspeed";
    private const string DensitySwapMaximumSpeedPref =
        "realliquidtransfer.densityswapmaximumspeed";
    private const string DensitySwapPairsPerStepPref =
        "realliquidtransfer.densityswappairsperstep";
    private const string SurfaceShaderEnabledPref =
        "realliquidtransfer.surfaceshaderenabled";
    private const float DefaultDensitySwapMinimumSpeed = 60f;
    private const float DefaultDensitySwapMaximumSpeed = 300f;
    private const int MinimumConcurrentSplashSounds = 1;
    private const int MaximumConcurrentSplashSounds = 16;
    private const float MinimumFastDropCollisionSpeed = 0f;
    private const float MaximumFastDropCollisionSpeed = 3000f;
    private const float DefaultFastDropCollisionSpeed = 700f;
    private const float DefaultFastDropCollisionChance = 0.01f;
    private const int DefaultConcurrentSplashSounds = 1;
    private const int SplashAudioClipCount = 8;
    private const string SplashAudioAddressPrefix = "Liquid.Splash";
    private const int MaximumSplashAudioSources = MaximumConcurrentSplashSounds;
    private const float RotationMovementInfluence = 1f;
    private const float TranslationHorizontalInfluence = 1f;
    private const float TranslationVerticalInfluence = 1f;
    private const float SyringeFreePistonSpeed = 420f;
    private const float SyringeVolumeTransferRate = 24f;
    private const float SyringeIntakeVolumeTransferRate = SyringeVolumeTransferRate * 1.05f;
    private const float SyringeIntakePistonRate = SyringeIntakeVolumeTransferRate * 0.8f;
    private const float SyringeEjectionSpeed = 1000f;
    private const float SyringeIntakeSourceDistanceMultiplier = 4f;
    private const float SyringeContainerScaleMultiplier = 1.2f;
    private const string ReferenceSpriteName = "coffee";
    private const float ReferenceCapacity = 250f;
    private static float referenceCapacity = ReferenceCapacity;

    private const bool SimulationFrozen = false;

    private readonly struct FillRateSample
    {
        internal FillRateSample(int containerIndex, float time, float amount)
        {
            ContainerIndex = containerIndex;
            Time = time;
            Amount = amount;
        }

        internal int ContainerIndex { get; }
        internal float Time { get; }
        internal float Amount { get; }
    }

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
    private Image funnelDragSurface;
    private Image leftFunnelSide;
    private Image rightFunnelSide;
    private Image[] funnelDebugLines;
    private Text controlsText;
    private UnityEngine.UI.Text fastDropCollisionStatusLabel;
    private AudioSource[] splashAudioSources;
#if LIQUID_TRANSFER_DEBUG_LAUNCH
    private Slider funnelGapSlider;
    private Text funnelGapLabel;
    private Slider densitySwapMinimumSpeedSlider;
    private Slider densitySwapMaximumSpeedSlider;
    private UnityEngine.UI.Toggle surfaceShaderToggle;
#endif
    private RectTransform screenRoot;
    private RectTransform overlayRoot;
    private LiquidSimulation liquidSimulation;
    private HandAlphaGradient handAlphaGradient;
    private Vector2 originalHandSize;
    private bool originalPreserveAspect;
    private ContainerVisual receivingContainer;
    private ContainerVisual sourceContainer;
    private AudioSource impactAudioSource;
    private AudioSource fillAudioSource;
    private AudioLowPassFilter fillAudioLowPassFilter;
    private AudioClip fillAudioClip;
    private readonly List<FillRateSample> fillRateSamples =
        new List<FillRateSample>();
    private readonly float[] fillRateWindowAmounts = new float[2];
    private readonly float[] lastContainerInflowTotals = new float[2];
    private readonly float[] currentContainerInflowTotals = new float[2];
    private readonly float[] currentContainerLiquidAmounts = new float[2];
    private ContainerMaterial receivingContainerMaterial;
    private ContainerMaterial sourceContainerMaterial;
    private float containerImpactThreshold = DefaultContainerImpactThreshold;
    private float containerImpactPitchVariation = DefaultContainerImpactPitchVariation;
    private float containerImpactWeakVolumeMultiplier =
        ContainerImpactAudioCatalog.DefaultWeakVolumeMultiplier;
    private float containerImpactStrongVolumeMultiplier =
        ContainerImpactAudioCatalog.DefaultStrongVolumeMultiplier;
    private float containerImpactStrongMinimumVolume =
        ContainerImpactAudioCatalog.DefaultStrongMinimumVolume;
    private float containerImpactFullVolumeVelocity =
        ContainerImpactAudioCatalog.DefaultFullVolumeVelocity;
    private float containerImpactMasterVolumeMultiplier =
        ContainerImpactAudioCatalog.DefaultMasterVolumeMultiplier;
    private float minimumFillAudioSpeed = MinimumFillAudioSpeed;
    private float maximumFillAudioSpeed = DefaultMaximumFillAudioSpeed;
    private float fillAudioVolumeMultiplier = 1f;
    private float fillAudioSpeedAtFull = DefaultFillAudioSpeedAtFull;
    private float fillAudioLowPassCutoffAtFull = DefaultFillAudioLowPassCutoffAtFull;
    private float fastDropCollisionChance = DefaultFastDropCollisionChance;
    private float fastDropCollisionSpeedThreshold = DefaultFastDropCollisionSpeed;
    private float densitySwapMinimumSpeed = DefaultDensitySwapMinimumSpeed;
    private float densitySwapMaximumSpeed = DefaultDensitySwapMaximumSpeed;
    private int maximumDensitySwapPairsPerStep = LiquidSimulation.DefaultDensitySwapPairsPerStep;
    private int maximumConcurrentSplashSounds = DefaultConcurrentSplashSounds;
    private bool containerImpactContact;
    private bool funnelImpactContact;
    private RectTransform heldContainer;
    private ContainerVisual heldVisual;
    private Vector2 heldOffset;
    private bool draggingFunnel;
    private bool funnelPositionInitialized;
    private Vector2 funnelPositionOffset;
    private Vector2 funnelPointerOffset;
    private Vector2 funnelBaseCenter;
    private float funnelOpeningWidth;
    private float funnelFitWidth;
    private float funnelSpriteScale;
    private float funnelGapMultiplier = 1f;
    private SyringeVisual receivingSyringe;
    private SyringeVisual sourceSyringe;
    private SyringeVisual activeSyringe;
    private float syringeHandlePointerOffset;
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
    private readonly bool hasFunnel;
    private Vector2[] funnelWallPoints;
    private bool warnedMissingFunnelOpening;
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
        impactAudioSource = screenRoot.gameObject.AddComponent<AudioSource>();
        impactAudioSource.playOnAwake = false;
        impactAudioSource.loop = false;
        impactAudioSource.spatialBlend = 0f;
        impactAudioSource.volume = 1f;
        impactAudioSource.dopplerLevel = 0f;
        splashAudioSources = new AudioSource[MaximumSplashAudioSources];
        var fillAudioObject = new GameObject("LiquidFillAudioSource");
        fillAudioObject.transform.SetParent(screenRoot, false);
        fillAudioSource = fillAudioObject.AddComponent<AudioSource>();
        fillAudioSource.playOnAwake = false;
        fillAudioSource.loop = true;
        fillAudioSource.spatialBlend = 0f;
        fillAudioSource.volume = 0f;
        fillAudioSource.dopplerLevel = 0f;
        fillAudioLowPassFilter = fillAudioObject.AddComponent<AudioLowPassFilter>();
        fillAudioLowPassFilter.cutoffFrequency = DefaultFillAudioLowPassCutoff;
        if (LiquidShaderAssets.TryGetAudioClip(FillAudioAddress, out fillAudioClip))
        {
            fillAudioSource.clip = fillAudioClip;
        }
        receivingContainerMaterial = ContainerMaterialCatalog.GetMaterial(receivingGameContainer);
        sourceContainerMaterial = ContainerMaterialCatalog.GetMaterial(sourceGameContainer);
        containerImpactThreshold = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactThresholdPref,
                DefaultContainerImpactThreshold),
            MinimumContainerImpactThreshold,
            MaximumContainerImpactThreshold);
        containerImpactPitchVariation = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactPitchVariationPref,
                DefaultContainerImpactPitchVariation),
            0f,
            50f);
        containerImpactWeakVolumeMultiplier = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactWeakVolumeMultiplierPref,
                ContainerImpactAudioCatalog.DefaultWeakVolumeMultiplier),
            0f,
            2f);
        containerImpactStrongVolumeMultiplier = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactStrongVolumeMultiplierPref,
                ContainerImpactAudioCatalog.DefaultStrongVolumeMultiplier),
            0f,
            2f);
        containerImpactStrongMinimumVolume = Mathf.Clamp01(
            PlayerPrefs.GetFloat(
                ContainerImpactStrongMinimumVolumePref,
                ContainerImpactAudioCatalog.DefaultStrongMinimumVolume));
        containerImpactFullVolumeVelocity = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactFullVolumeVelocityPref,
                ContainerImpactAudioCatalog.DefaultFullVolumeVelocity),
            containerImpactThreshold + 1f,
            ContainerImpactAudioCatalog.MaximumFullVolumeVelocity);
        containerImpactMasterVolumeMultiplier = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                ContainerImpactMasterVolumeMultiplierPref,
                ContainerImpactAudioCatalog.DefaultMasterVolumeMultiplier),
            0f,
            2f);
        minimumFillAudioSpeed = Mathf.Clamp(
            PlayerPrefs.GetFloat(MinimumFillAudioSpeedPref, MinimumFillAudioSpeed),
            MinimumFillAudioSpeed,
            MaximumFillAudioSpeed - 1f);
        maximumFillAudioSpeed = Mathf.Clamp(
            PlayerPrefs.GetFloat(MaximumFillAudioSpeedPref, DefaultMaximumFillAudioSpeed),
            minimumFillAudioSpeed + 1f,
            MaximumFillAudioSpeed);
        fillAudioVolumeMultiplier = Mathf.Clamp(
            PlayerPrefs.GetFloat(FillAudioVolumeMultiplierPref, 1f),
            0f,
            2f);
        fillAudioSpeedAtFull = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                FillAudioSpeedAtFullPref,
                DefaultFillAudioSpeedAtFull),
            MinimumFillAudioSpeedAtFull,
            MaximumFillAudioSpeedAtFull);
        fillAudioLowPassCutoffAtFull = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                FillAudioLowPassCutoffAtFullPref,
                DefaultFillAudioLowPassCutoffAtFull),
            MinimumFillAudioLowPassCutoff,
            MaximumFillAudioLowPassCutoff);
        fastDropCollisionChance = Mathf.Clamp01(
            PlayerPrefs.GetFloat(
                FastDropCollisionChancePref,
                DefaultFastDropCollisionChance));
        maximumConcurrentSplashSounds = Mathf.Clamp(
            PlayerPrefs.GetInt(
                MaximumConcurrentSplashSoundsPref,
                DefaultConcurrentSplashSounds),
            MinimumConcurrentSplashSounds,
            MaximumConcurrentSplashSounds);
        fastDropCollisionSpeedThreshold = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                FastDropCollisionSpeedThresholdPref,
                DefaultFastDropCollisionSpeed),
            MinimumFastDropCollisionSpeed,
            MaximumFastDropCollisionSpeed);
        densitySwapMinimumSpeed = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                DensitySwapMinimumSpeedPref,
                DefaultDensitySwapMinimumSpeed),
            LiquidSimulation.MinimumDensitySwapSpeed,
            LiquidSimulation.MaximumDensitySwapSpeed);
        densitySwapMaximumSpeed = Mathf.Clamp(
            PlayerPrefs.GetFloat(
                DensitySwapMaximumSpeedPref,
                DefaultDensitySwapMaximumSpeed),
            densitySwapMinimumSpeed,
            LiquidSimulation.MaximumDensitySwapSpeed);
        maximumDensitySwapPairsPerStep = Mathf.Clamp(
            PlayerPrefs.GetInt(
                DensitySwapPairsPerStepPref,
                LiquidSimulation.DefaultDensitySwapPairsPerStep),
            LiquidSimulation.MinimumDensitySwapPairsPerStep,
            LiquidSimulation.MaximumDensitySwapPairsPerStep);
        overlayRoot = CreateOverlayRoot(game.minigameScreen);
        controlsText = CreateControlsText(overlayRoot);
#if LIQUID_TRANSFER_DEBUG_LAUNCH
        CreateDropCollisionDebugSliders();
#endif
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
            receivingContainer.OutlinePoints,
            receivingContainer.InteriorWalls,
            firstOriginalContainerCapacity,
            sourceContainer.Transform,
            sourceContainer.OutlinePoints,
            sourceContainer.InteriorWalls,
            secondOriginalContainerCapacity,
            firstOriginalContainerAmount,
            secondOriginalContainerAmount,
            firstOriginalLiquidComposition,
            secondOriginalLiquidComposition,
            LiquidSimulation.DefaultPackingTenths / 100f,
            funnelWallPoints: funnelWallPoints,
            densitySwapMinimumSpeed: densitySwapMinimumSpeed,
            densitySwapMaximumSpeed: densitySwapMaximumSpeed,
            maximumDensitySwapPairsPerStep: maximumDensitySwapPairsPerStep);
        liquidSimulation.SetHighSpeedCollisionThreshold(fastDropCollisionSpeedThreshold);
        liquidSimulation.HighSpeedDropCollisionDetected += OnHighSpeedDropCollision;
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
        liquidSimulation.ConfigureForMinigame(SimulationFrozen);
#if LIQUID_TRANSFER_DEBUG_LAUNCH
        if (surfaceShaderToggle)
        {
            liquidSimulation.SetSurfaceShaderEnabled(surfaceShaderToggle.isOn);
        }
#endif
        liquidSimulation.GetContainerInflowTotals(lastContainerInflowTotals);
        DebugLog.Write(
            $"Minigame started: receiver outline points={receivingContainer.OutlinePoints.Length}, "
            + $"source outline points={sourceContainer.OutlinePoints.Length}, fitScale={fitScale:F3}, "
            + $"initial drops={liquidSimulation.Count} "
            + $"(receiver={liquidSimulation.GetContainerDropCount(0)}, "
            + $"source={liquidSimulation.GetContainerDropCount(1)}).");

        handImage.preserveAspect = true;
        handImage.rectTransform.sizeDelta = originalHandSize * (HandScale * fitScale);
        handAlphaGradient = handImage.gameObject.AddComponent<HandAlphaGradient>();
    }

    private static RectTransform CreateOverlayRoot(RectTransform parent)
    {
        var root = new GameObject("RealisticLiquidTransferOverlay", typeof(RectTransform))
            .GetComponent<RectTransform>();
        root.SetParent(parent, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = Vector2.zero;
        root.SetAsLastSibling();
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

        liquidSimulation.Tick(Time.unscaledDeltaTime, false, pointerPosition);
#if LIQUID_TRANSFER_DEBUG_LAUNCH
        UpdateFastDropCollisionDebugLabel();
#endif
        liquidSimulation.GetContainerLiquidAmounts(currentContainerLiquidAmounts);
        liquidSimulation.GetContainerInflowTotals(currentContainerInflowTotals);
        UpdateFillAudio(Time.unscaledTime, currentContainerInflowTotals);
        System.Array.Copy(
            currentContainerInflowTotals,
            lastContainerInflowTotals,
            currentContainerInflowTotals.Length);
    }

    private void UpdateFillAudio(float currentTime, float[] inflowTotals)
    {
        for (var containerIndex = 0;
            containerIndex < currentContainerLiquidAmounts.Length;
            containerIndex++)
        {
            var enteredAmount = inflowTotals[containerIndex]
                - lastContainerInflowTotals[containerIndex];
            if (enteredAmount > 0.001f)
            {
                fillRateSamples.Add(
                    new FillRateSample(containerIndex, currentTime, enteredAmount));
                fillRateWindowAmounts[containerIndex] += enteredAmount;
            }
        }

        var cutoffTime = currentTime - FillAudioWindowDuration;
        while (fillRateSamples.Count > 0 && fillRateSamples[0].Time < cutoffTime)
        {
            var sample = fillRateSamples[0];
            fillRateWindowAmounts[sample.ContainerIndex] -= sample.Amount;
            fillRateSamples.RemoveAt(0);
        }

        for (var containerIndex = 0;
            containerIndex < fillRateWindowAmounts.Length;
            containerIndex++)
        {
            fillRateWindowAmounts[containerIndex] =
                Mathf.Max(0f, fillRateWindowAmounts[containerIndex]);
        }
        if (!fillAudioSource || !fillAudioClip)
        {
            return;
        }

        var volume = Mathf.Max(
            GetFillAudioVolume(0),
            GetFillAudioVolume(1));
        fillAudioSource.volume = volume;
        if (volume > 0f)
        {
            if (!fillAudioSource.isPlaying)
            {
                fillAudioSource.Play();
            }

            var effectProgress = GetFillAudioEffectProgress();
            fillAudioSource.pitch = Mathf.Lerp(1f, fillAudioSpeedAtFull, effectProgress);
            fillAudioLowPassFilter.cutoffFrequency = Mathf.Lerp(
                DefaultFillAudioLowPassCutoff,
                fillAudioLowPassCutoffAtFull,
                effectProgress);
        }
        else if (fillAudioSource.isPlaying)
        {
            fillAudioSource.Stop();
            fillAudioSource.pitch = 1f;
            fillAudioLowPassFilter.cutoffFrequency = DefaultFillAudioLowPassCutoff;
        }
    }

    private void OnHighSpeedDropCollision(float speed)
    {
        if (fastDropCollisionChance <= 0f
            || (fastDropCollisionChance < 1f
                && UnityEngine.Random.value >= fastDropCollisionChance))
        {
            return;
        }

        AudioSource availableSource = null;
        for (var index = 0; index < maximumConcurrentSplashSounds; index++)
        {
            var source = splashAudioSources[index];
            if (source && source.isPlaying)
            {
                continue;
            }

            if (!source)
            {
                var sourceObject = new GameObject($"LiquidSplashAudioSource{index + 1}");
                sourceObject.transform.SetParent(screenRoot, false);
                source = sourceObject.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = false;
                source.spatialBlend = 0f;
                source.dopplerLevel = 0f;
                splashAudioSources[index] = source;
            }

            availableSource = source;
            break;
        }

        if (!availableSource)
        {
            return;
        }

        var clipIndex = UnityEngine.Random.Range(1, SplashAudioClipCount + 1);
        var addressName = SplashAudioAddressPrefix + clipIndex;
        if (!LiquidShaderAssets.TryGetAudioClip(addressName, out var clip))
        {
            return;
        }

        var maximumAudibleSpeed = fastDropCollisionSpeedThreshold > 0f
            ? fastDropCollisionSpeedThreshold * 2f
            : MaximumFastDropCollisionSpeed;
        var volume = Mathf.Clamp01(speed / maximumAudibleSpeed);
        availableSource.clip = clip;
        availableSource.volume = volume;
        availableSource.Play();
    }

    private void StopExcessSplashSounds()
    {
        if (splashAudioSources == null)
        {
            return;
        }

        for (var index = maximumConcurrentSplashSounds;
            index < splashAudioSources.Length;
            index++)
        {
            if (splashAudioSources[index])
            {
                splashAudioSources[index].Stop();
            }
        }
    }

    private float GetFillAudioEffectProgress()
    {
        var loudestContainer = -1;
        var loudestVolume = 0f;
        for (var containerIndex = 0; containerIndex < fillRateWindowAmounts.Length; containerIndex++)
        {
            var containerVolume = GetFillAudioVolume(containerIndex);
            if (containerVolume > loudestVolume)
            {
                loudestContainer = containerIndex;
                loudestVolume = containerVolume;
            }
        }

        if (loudestContainer < 0)
        {
            return 0f;
        }

        var capacity = loudestContainer == 0
            ? firstOriginalContainerCapacity
            : secondOriginalContainerCapacity;
        var fullness = capacity > 0f
            ? currentContainerLiquidAmounts[loudestContainer] / capacity
            : 0f;
        return Mathf.InverseLerp(
            FillAudioEffectStartFillPercent,
            1f,
            fullness);
    }

    private float GetFillAudioVolume(int containerIndex)
    {
        if (fillRateWindowAmounts[containerIndex] <= minimumFillAudioSpeed
            || IsMiniBarrelContainer(containerIndex))
        {
            return 0f;
        }

        var capacity = containerIndex == 0
            ? firstOriginalContainerCapacity
            : secondOriginalContainerCapacity;
        if (capacity <= 0f)
        {
            return 0f;
        }

        var fullness = Mathf.Clamp01(currentContainerLiquidAmounts[containerIndex] / capacity);
        var fullnessMultiplier = 1f - Mathf.InverseLerp(
            FillAudioFadeStartFillPercent,
            1f,
            fullness);
        var fullVolumeSpeed = Mathf.Max(
            maximumFillAudioSpeed,
            minimumFillAudioSpeed + 1f);
        var speedMultiplier = Mathf.InverseLerp(
            minimumFillAudioSpeed,
            fullVolumeSpeed,
            fillRateWindowAmounts[containerIndex]);
        return Mathf.Clamp01(speedMultiplier * fillAudioVolumeMultiplier)
            * fullnessMultiplier;
    }

    private bool IsMiniBarrelContainer(int containerIndex)
    {
        var container = containerIndex == 0
            ? receivingGameContainer
            : sourceGameContainer;
        return container
            && container.TryGetComponent<Item>(out var item)
            && string.Equals(
                item.id,
                "minibarrel",
                System.StringComparison.OrdinalIgnoreCase);
    }

    private void CreateFunnelVisuals()
    {
        var sprite = FunnelItem.TransferSprite;
        funnelFitWidth = receivingContainer.Transform.rect.width
            * Mathf.Abs(receivingContainer.Transform.localScale.x);
        funnelDragSurface = CreateFunnelDragSurface();
        leftFunnelSide = CreateFunnelSide("FunnelLeftSide", sprite);
        rightFunnelSide = CreateFunnelSide("FunnelRightSide", sprite);
#if LIQUID_TRANSFER_DEBUG_LAUNCH
        CreateFunnelGapDebugSlider();
#endif
        funnelWallPoints = new Vector2[FunnelGeometry.WallPointCount];
        funnelDebugLines = new Image[FunnelGeometry.WallPointCount / 2];
        for (var index = 0; index < funnelDebugLines.Length; index++)
        {
            funnelDebugLines[index] = CreateFunnelDebugLine(index);
        }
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

    private Image CreateFunnelDebugLine(int index)
    {
        var image = new GameObject(
                $"FunnelHitboxDebug{index}",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image))
            .GetComponent<Image>();
        var rect = image.rectTransform;
        rect.SetParent(screenRoot, false);
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1f, 2f);
        image.color = Color.blue;
        image.raycastTarget = false;
        return image;
    }

#if LIQUID_TRANSFER_DEBUG_LAUNCH
    private void CreateFunnelGapDebugSlider()
    {
        var panel = new GameObject(
                "FunnelGapDebugPanel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image))
            .GetComponent<Image>();
        var panelRect = panel.rectTransform;
        panelRect.SetParent(overlayRoot, false);
        panelRect.anchorMin = Vector2.one;
        panelRect.anchorMax = Vector2.one;
        panelRect.pivot = Vector2.one;
        panelRect.anchoredPosition = new Vector2(-24f, -24f);
        panelRect.sizeDelta = new Vector2(320f, 68f);
        panel.color = new Color(0f, 0f, 0f, 0.75f);
        panel.raycastTarget = true;

        var labelObject = new GameObject(
            "FunnelGapDebugLabel",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(Text));
        funnelGapLabel = labelObject.GetComponent<Text>();
        var labelRect = funnelGapLabel.rectTransform;
        labelRect.SetParent(panelRect, false);
        labelRect.anchorMin = new Vector2(0f, 1f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.anchoredPosition = new Vector2(0f, -4f);
        labelRect.sizeDelta = new Vector2(-16f, 28f);
        funnelGapLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        funnelGapLabel.fontSize = 14;
        funnelGapLabel.alignment = TextAnchor.MiddleCenter;
        funnelGapLabel.color = Color.white;
        funnelGapLabel.raycastTarget = false;

        var sliderObject = new GameObject(
            "FunnelGapDebugSlider",
            typeof(RectTransform),
            typeof(Slider));
        funnelGapSlider = sliderObject.GetComponent<Slider>();
        var sliderRect = funnelGapSlider.GetComponent<RectTransform>();
        sliderRect.SetParent(panelRect, false);
        sliderRect.anchorMin = new Vector2(0f, 0f);
        sliderRect.anchorMax = new Vector2(1f, 0f);
        sliderRect.pivot = new Vector2(0.5f, 0f);
        sliderRect.anchoredPosition = new Vector2(0f, 8f);
        sliderRect.sizeDelta = new Vector2(-24f, 18f);

        var fillArea = new GameObject("FillArea", typeof(RectTransform))
            .GetComponent<RectTransform>();
        fillArea.SetParent(sliderRect, false);
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = new Vector2(8f, 4f);
        fillArea.offsetMax = new Vector2(-8f, -4f);

        var fill = new GameObject(
                "Fill",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image))
            .GetComponent<Image>();
        fill.rectTransform.SetParent(fillArea, false);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.sizeDelta = Vector2.zero;
        fill.color = new Color(0.25f, 0.72f, 1f);
        fill.raycastTarget = false;

        var handle = new GameObject(
                "Handle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image))
            .GetComponent<Image>();
        handle.rectTransform.SetParent(sliderRect, false);
        handle.rectTransform.anchorMin = new Vector2(0f, 0f);
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);
        handle.rectTransform.sizeDelta = new Vector2(16f, 0f);
        handle.color = Color.white;
        handle.raycastTarget = true;

        funnelGapSlider.fillRect = fill.rectTransform;
        funnelGapSlider.handleRect = handle.rectTransform;
        funnelGapSlider.targetGraphic = handle;
        funnelGapSlider.direction = Slider.Direction.LeftToRight;
        funnelGapSlider.minValue = 0.1f;
        funnelGapSlider.maxValue = 5f;
        funnelGapSlider.value = funnelGapMultiplier;
        funnelGapSlider.onValueChanged.AddListener(value =>
        {
            funnelGapMultiplier = value;
            UpdateFunnelGapDebugLabel();
            if (funnelPositionInitialized)
            {
                UpdateFunnelGeometry();
            }
        });
        UpdateFunnelGapDebugLabel();
    }

    private void UpdateFunnelGapDebugLabel()
    {
        if (funnelGapLabel)
        {
            funnelGapLabel.text =
                $"Funnel gap: {funnelGapMultiplier:0.00}x ({funnelGapMultiplier * FunnelGeometry.OutletGapRatio:P0} of opening)";
        }
    }

    private void CreateDropCollisionDebugSliders()
    {
        var panel = new GameObject(
                "DropCollisionDebugPanel",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        var panelRect = panel.rectTransform;
        panelRect.SetParent(overlayRoot, false);
        panelRect.anchorMin = new Vector2(0f, 1f);
        panelRect.anchorMax = new Vector2(0f, 1f);
        panelRect.pivot = new Vector2(0f, 1f);
        panelRect.anchoredPosition = new Vector2(24f, -24f);
        panelRect.sizeDelta = new Vector2(360f, 380f);
        panel.color = new Color(0f, 0f, 0f, 0.75f);
        panel.raycastTarget = true;

        var header = new GameObject(
                "DropCollisionDebugHeader",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Text))
            .GetComponent<UnityEngine.UI.Text>();
        var headerRect = header.rectTransform;
        headerRect.SetParent(panelRect, false);
        headerRect.anchorMin = new Vector2(0f, 1f);
        headerRect.anchorMax = new Vector2(1f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.anchoredPosition = new Vector2(0f, -4f);
        headerRect.sizeDelta = new Vector2(-16f, 22f);
        header.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        header.fontSize = 14;
        header.fontStyle = FontStyle.Bold;
        header.alignment = TextAnchor.MiddleCenter;
        header.text = "Liquid simulation tuning (debug)";
        header.color = Color.white;
        header.raycastTarget = false;

        CreateDropCollisionDebugSlider(
            panelRect,
            "FastDropCollisionChance",
            0,
            0f,
            1f,
            fastDropCollisionChance,
            value => $"Sound chance: {value:P0}",
            value =>
            {
                fastDropCollisionChance = value;
                PlayerPrefs.SetFloat(FastDropCollisionChancePref, value);
            });
        CreateDropCollisionDebugSlider(
            panelRect,
            "MaximumConcurrentSplashSounds",
            1,
            MinimumConcurrentSplashSounds,
            MaximumConcurrentSplashSounds,
            maximumConcurrentSplashSounds,
            value => $"Maximum simultaneous sounds: {value:F0}",
            value =>
            {
                maximumConcurrentSplashSounds = Mathf.RoundToInt(value);
                PlayerPrefs.SetInt(
                    MaximumConcurrentSplashSoundsPref,
                    maximumConcurrentSplashSounds);
                StopExcessSplashSounds();
            },
            wholeNumbers: true);
        CreateDropCollisionDebugSlider(
            panelRect,
            "FastDropCollisionSpeedThreshold",
            2,
            MinimumFastDropCollisionSpeed,
            MaximumFastDropCollisionSpeed,
            fastDropCollisionSpeedThreshold,
            value => $"Speed threshold: {value:F0} px/s",
            value =>
            {
                fastDropCollisionSpeedThreshold = value;
                PlayerPrefs.SetFloat(FastDropCollisionSpeedThresholdPref, value);
                if (liquidSimulation != null)
                {
                    liquidSimulation.SetHighSpeedCollisionThreshold(value);
                }
            });
        densitySwapMinimumSpeedSlider = CreateDropCollisionDebugSlider(
            panelRect,
            "DensitySwapMinimumSpeed",
            3,
            LiquidSimulation.MinimumDensitySwapSpeed,
            densitySwapMaximumSpeed,
            densitySwapMinimumSpeed,
            value => $"Minimum swap speed: {value:F0} px/s",
            value =>
            {
                densitySwapMinimumSpeed = value;
                if (densitySwapMaximumSpeed < value)
                {
                    densitySwapMaximumSpeed = value;
                }

                if (densitySwapMaximumSpeedSlider)
                {
                    densitySwapMaximumSpeedSlider.minValue = value;
                    densitySwapMaximumSpeedSlider.value = densitySwapMaximumSpeed;
                }

                PlayerPrefs.SetFloat(DensitySwapMinimumSpeedPref, densitySwapMinimumSpeed);
                PlayerPrefs.SetFloat(DensitySwapMaximumSpeedPref, densitySwapMaximumSpeed);
                ApplyDensitySwapSpeeds();
            });
        densitySwapMaximumSpeedSlider = CreateDropCollisionDebugSlider(
            panelRect,
            "DensitySwapMaximumSpeed",
            4,
            densitySwapMinimumSpeed,
            LiquidSimulation.MaximumDensitySwapSpeed,
            densitySwapMaximumSpeed,
            value => $"Maximum swap speed: {value:F0} px/s",
            value =>
            {
                densitySwapMaximumSpeed = Mathf.Max(densitySwapMinimumSpeed, value);
                PlayerPrefs.SetFloat(DensitySwapMaximumSpeedPref, densitySwapMaximumSpeed);
                ApplyDensitySwapSpeeds();
            });
        CreateDropCollisionDebugSlider(
            panelRect,
            "DensitySwapPairsPerStep",
            5,
            LiquidSimulation.MinimumDensitySwapPairsPerStep,
            LiquidSimulation.MaximumDensitySwapPairsPerStep,
            maximumDensitySwapPairsPerStep,
            value => $"Maximum swap pairs per tick: {value:F0}",
            value =>
            {
                maximumDensitySwapPairsPerStep = Mathf.RoundToInt(value);
                PlayerPrefs.SetInt(
                    DensitySwapPairsPerStepPref,
                    maximumDensitySwapPairsPerStep);
                if (liquidSimulation != null)
                {
                    liquidSimulation.SetMaximumDensitySwapPairsPerStep(
                        maximumDensitySwapPairsPerStep);
                }
            },
            wholeNumbers: true);

        var toggleObject = new GameObject(
            "SurfaceShaderToggle",
            typeof(RectTransform),
            typeof(UnityEngine.UI.Toggle));
        surfaceShaderToggle = toggleObject.GetComponent<UnityEngine.UI.Toggle>();
        var toggleRect = surfaceShaderToggle.GetComponent<RectTransform>();
        toggleRect.SetParent(panelRect, false);
        toggleRect.anchorMin = new Vector2(0f, 1f);
        toggleRect.anchorMax = new Vector2(0f, 1f);
        toggleRect.pivot = new Vector2(0f, 1f);
        toggleRect.anchoredPosition = new Vector2(18f, -272f);
        toggleRect.sizeDelta = new Vector2(20f, 20f);

        var toggleBackground = new GameObject(
            "Background",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        var toggleBackgroundRect = toggleBackground.rectTransform;
        toggleBackgroundRect.SetParent(toggleRect, false);
        toggleBackgroundRect.anchorMin = Vector2.zero;
        toggleBackgroundRect.anchorMax = Vector2.one;
        toggleBackgroundRect.sizeDelta = Vector2.zero;
        toggleBackground.color = new Color(0.24f, 0.3f, 0.33f, 1f);
        toggleBackground.raycastTarget = true;

        var toggleCheckmark = new GameObject(
            "Checkmark",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        var toggleCheckmarkRect = toggleCheckmark.rectTransform;
        toggleCheckmarkRect.SetParent(toggleBackgroundRect, false);
        toggleCheckmarkRect.anchorMin = Vector2.zero;
        toggleCheckmarkRect.anchorMax = Vector2.one;
        toggleCheckmarkRect.offsetMin = new Vector2(3f, 3f);
        toggleCheckmarkRect.offsetMax = new Vector2(-3f, -3f);
        toggleCheckmark.color = new Color(0.35f, 0.88f, 0.58f, 1f);
        toggleCheckmark.raycastTarget = false;

        surfaceShaderToggle.targetGraphic = toggleBackground;
        surfaceShaderToggle.graphic = toggleCheckmark;
        surfaceShaderToggle.isOn = PlayerPrefs.GetInt(SurfaceShaderEnabledPref, 1) != 0;
        surfaceShaderToggle.onValueChanged.AddListener(enabled =>
        {
            PlayerPrefs.SetInt(SurfaceShaderEnabledPref, enabled ? 1 : 0);
            if (liquidSimulation != null)
            {
                liquidSimulation.SetSurfaceShaderEnabled(enabled);
            }
        });

        var toggleLabel = new GameObject(
            "SurfaceShaderToggleLabel",
            typeof(RectTransform),
            typeof(CanvasRenderer),
            typeof(UnityEngine.UI.Text)).GetComponent<UnityEngine.UI.Text>();
        var toggleLabelRect = toggleLabel.rectTransform;
        toggleLabelRect.SetParent(panelRect, false);
        toggleLabelRect.anchorMin = new Vector2(0f, 1f);
        toggleLabelRect.anchorMax = new Vector2(0f, 1f);
        toggleLabelRect.pivot = new Vector2(0f, 1f);
        toggleLabelRect.anchoredPosition = new Vector2(46f, -272f);
        toggleLabelRect.sizeDelta = new Vector2(210f, 20f);
        toggleLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        toggleLabel.fontSize = 12;
        toggleLabel.alignment = TextAnchor.MiddleLeft;
        toggleLabel.color = Color.white;
        toggleLabel.text = "Surface shader";
        toggleLabel.raycastTarget = false;

        var status = new GameObject(
                "FastDropCollisionStatus",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Text))
            .GetComponent<UnityEngine.UI.Text>();
        fastDropCollisionStatusLabel = status;
        var statusRect = status.rectTransform;
        statusRect.SetParent(panelRect, false);
        statusRect.anchorMin = new Vector2(0f, 1f);
        statusRect.anchorMax = new Vector2(1f, 1f);
        statusRect.pivot = new Vector2(0.5f, 1f);
        statusRect.anchoredPosition = new Vector2(0f, -344f);
        statusRect.sizeDelta = new Vector2(-20f, 18f);
        status.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        status.fontSize = 12;
        status.alignment = TextAnchor.MiddleCenter;
        status.color = Color.white;
        status.raycastTarget = false;
        UpdateFastDropCollisionDebugLabel();
    }

    private void ApplyDensitySwapSpeeds()
    {
        if (liquidSimulation != null)
        {
            liquidSimulation.SetDensitySwapSpeeds(
                densitySwapMinimumSpeed,
                densitySwapMaximumSpeed);
        }
    }

    private void UpdateFastDropCollisionDebugLabel()
    {
        if (fastDropCollisionStatusLabel && liquidSimulation != null)
        {
            fastDropCollisionStatusLabel.text =
                $"High-speed collisions (last 1s): "
                + $"{liquidSimulation.HighSpeedDropCollisionsLastSecond}";
        }
    }

    private static UnityEngine.UI.Slider CreateDropCollisionDebugSlider(
        RectTransform panel,
        string objectName,
        int row,
        float minimum,
        float maximum,
        float initialValue,
        System.Func<float, string> formatLabel,
        System.Action<float> onValueChanged,
        bool wholeNumbers = false)
    {
        var label = new GameObject(
                $"{objectName}Label",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Text))
            .GetComponent<UnityEngine.UI.Text>();
        var labelRect = label.rectTransform;
        labelRect.SetParent(panel, false);
        labelRect.anchorMin = new Vector2(0f, 1f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.anchoredPosition = new Vector2(0f, -30f - row * 40f);
        labelRect.sizeDelta = new Vector2(-20f, 18f);
        label.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        label.fontSize = 12;
        label.alignment = TextAnchor.MiddleLeft;
        label.color = Color.white;
        label.raycastTarget = false;

        var slider = new GameObject(
                $"{objectName}Slider",
                typeof(RectTransform),
                typeof(UnityEngine.UI.Slider))
            .GetComponent<UnityEngine.UI.Slider>();
        var sliderRect = slider.GetComponent<RectTransform>();
        sliderRect.SetParent(panel, false);
        sliderRect.anchorMin = new Vector2(0f, 1f);
        sliderRect.anchorMax = new Vector2(1f, 1f);
        sliderRect.pivot = new Vector2(0.5f, 1f);
        sliderRect.anchoredPosition = new Vector2(0f, -49f - row * 40f);
        sliderRect.sizeDelta = new Vector2(-24f, 14f);

        var background = new GameObject(
                "Background",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        background.rectTransform.SetParent(sliderRect, false);
        background.rectTransform.anchorMin = Vector2.zero;
        background.rectTransform.anchorMax = Vector2.one;
        background.rectTransform.sizeDelta = Vector2.zero;
        background.color = new Color(0.2f, 0.2f, 0.2f);
        background.raycastTarget = false;

        var fillArea = new GameObject("FillArea", typeof(RectTransform))
            .GetComponent<RectTransform>();
        fillArea.SetParent(sliderRect, false);
        fillArea.anchorMin = Vector2.zero;
        fillArea.anchorMax = Vector2.one;
        fillArea.offsetMin = new Vector2(6f, 2f);
        fillArea.offsetMax = new Vector2(-6f, -2f);

        var fill = new GameObject(
                "Fill",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        fill.rectTransform.SetParent(fillArea, false);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = Vector2.one;
        fill.rectTransform.sizeDelta = Vector2.zero;
        fill.color = new Color(0.25f, 0.72f, 1f);
        fill.raycastTarget = false;

        var handle = new GameObject(
                "Handle",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(UnityEngine.UI.Image))
            .GetComponent<UnityEngine.UI.Image>();
        handle.rectTransform.SetParent(sliderRect, false);
        handle.rectTransform.anchorMin = new Vector2(0f, 0f);
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);
        handle.rectTransform.sizeDelta = new Vector2(16f, 0f);
        handle.color = Color.white;
        handle.raycastTarget = true;

        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
        slider.wholeNumbers = wholeNumbers;
        slider.minValue = minimum;
        slider.maxValue = maximum;
        slider.value = Mathf.Clamp(initialValue, minimum, maximum);
        label.text = formatLabel(slider.value);
        slider.onValueChanged.AddListener(value =>
        {
            label.text = formatLabel(value);
            onValueChanged(value);
        });
        return slider;
    }
#endif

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

        var outletGap = funnelOpeningWidth * FunnelGeometry.OutletGapRatio * funnelGapMultiplier;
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
        UpdateFunnelDebugLines();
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

    private void UpdateFunnelDebugLines()
    {
        for (var index = 0; index < funnelDebugLines.Length; index++)
        {
            var start = funnelWallPoints[index * 2];
            var end = funnelWallPoints[index * 2 + 1];
            var direction = end - start;
            var rect = funnelDebugLines[index].rectTransform;
            rect.anchoredPosition = (start + end) * 0.5f;
            rect.sizeDelta = new Vector2(
                direction.magnitude,
                FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale * 2f);
            rect.localRotation = Quaternion.Euler(
                0f,
                0f,
                Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
        }
    }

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
        var collisionOutline = new[]
        {
            bodyTopLeft,
            bodyTopRight,
            bodyBottomRight,
            bodyBottomLeft,
            bodyTopLeft
        };
        var bodyHitbox = Rect.MinMaxRect(
            bodyTopLeft.x,
            bodyBottomLeft.y,
            bodyTopRight.x,
            bodyTopRight.y);
        return new SyringeGeometry(
            fluidOutline,
            collisionOutline,
            FromTop(15f, 9f),
            FromTop(3f, 9f),
            FromTop(27f, 9f),
            fluidBottomLeft.y,
            fluidTopLeft.y,
            bodyHitbox,
            FromTop(15f, 140f));
    }

    private static void ApplyAreaScale(
        ContainerVisual container,
        float targetCapacity,
        double referenceArea,
        string originalSpriteName)
    {
        var spriteArea = EstimateContainerArea(container.OutlinePoints, container.InteriorWalls);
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

        return EstimateContainerArea(
            boundary.WallCenterlinePoints,
            boundary.InteriorWalls);
    }

    private static double EstimateContainerArea(Vector2[] outline, Vector2[][] interiorWalls)
    {
        var area = EstimateOutlineArea(outline);
        foreach (var wall in interiorWalls)
        {
            area -= EstimateOutlineArea(wall);
        }

        return System.Math.Max(0d, area);
    }

    private static double EstimateOutlineArea(Vector2[] outline)
    {
        if (outline.Length < 3)
        {
            return 0d;
        }

        var twiceArea = 0d;
        for (var i = 0; i < outline.Length; i++)
        {
            var current = outline[i];
            var next = outline[(i + 1) % outline.Length];
            twiceArea += (double)current.x * next.y - (double)next.x * current.y;
        }

        return System.Math.Abs(twiceArea) * 0.5d;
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
            container.OutlinePoints,
            transform.anchoredPosition,
            transform.localScale.x,
            transform.localEulerAngles.z,
            funnelWallPoints,
            FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale);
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
        var outlinePoints = System.Array.Empty<Vector2>();
        var interiorWalls = System.Array.Empty<Vector2[]>();
        var containerCollisionPoints = System.Array.Empty<Vector2>();
        var syringeGeometry = isSyringe ? CreateSyringeGeometry(sprite) : default;
        if (isSyringe)
        {
            openingPosition = syringeGeometry.OpeningCenter;
            openingLeft = syringeGeometry.OpeningLeft;
            openingRight = syringeGeometry.OpeningRight;
            openingWidth = Vector2.Distance(openingLeft, openingRight);
            hasOpening = true;
            outlinePoints = syringeGeometry.FluidOutline;
            containerCollisionPoints = syringeGeometry.CollisionOutline;
        }
        else if (!hasOpening)
        {
            Plugin.LogWarning($"Could not detect the open rim of container sprite '{sprite.name}'.");
        }
        else
        {
            openingLeft = openingPosition - new Vector2(openingWidth * 0.5f, 0f);
            openingRight = openingPosition + new Vector2(openingWidth * 0.5f, 0f);
            outlinePoints = boundary.WallCenterlinePoints;
            if (outlinePoints.Length >= 2)
            {
                interiorWalls = boundary.InteriorWalls;
                containerCollisionPoints = boundary.CollisionPoints;
            }
            else
            {
                Plugin.LogWarning($"Could not trace the outline of container sprite '{sprite.name}'.");
            }
        }

        return new ContainerVisual(
            rect,
            openingPosition,
            openingLeft,
            openingRight,
            hasOpening,
            outlinePoints,
            interiorWalls,
            containerCollisionPoints,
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
        var rotationOutline = visual.IsSyringe
            ? visual.CollisionOutlinePoints
            : visual.OutlinePoints;
        foreach (var point in rotationOutline)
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
        var previousPosition = visual.Transform.anchoredPosition;
        var startingAngle = visual.Transform.localEulerAngles.z;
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
            PlayContainerImpact(
                visual,
                arcDistance * fitScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }
        if (blockedByFunnel)
        {
            PlayFunnelImpact(
                visual,
                arcDistance * fitScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }

        if (IsSeparated(visual))
        {
            containerImpactContact = false;
        }
        if (IsSeparatedFromFunnel(visual))
        {
            funnelImpactContact = false;
        }

        liquidSimulation.ApplyContainerPoseChange(
            visual.Transform,
            previousPosition,
            startingAngle,
            visual.Transform.anchoredPosition,
            visual.Transform.localEulerAngles.z,
            Vector2.one * RotationMovementInfluence);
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

        liquidSimulation.TranslateContainerDrops(
            transform,
            transform.anchoredPosition - startPosition,
            new Vector2(
                TranslationHorizontalInfluence,
                TranslationVerticalInfluence));

        if (blockedByContainer)
        {
            PlayContainerImpact(
                visual,
                distance * fitScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }
        if (blockedByFunnel)
        {
            PlayFunnelImpact(
                visual,
                distance * fitScale / Mathf.Max(Time.unscaledDeltaTime, 0.001f));
        }

        if (IsSeparated(visual))
        {
            containerImpactContact = false;
        }
        if (IsSeparatedFromFunnel(visual))
        {
            funnelImpactContact = false;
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

    private bool WouldOverlapFunnel(ContainerVisual moving)
    {
        return hasFunnel && ContainerShapeCollision.OverlapsPolylineSegments(
            moving.OutlinePoints,
            moving.Transform.anchoredPosition,
            moving.Transform.localScale.x,
            moving.Transform.localEulerAngles.z,
            funnelWallPoints,
            FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale);
    }

    private bool IsSeparatedFromFunnel(ContainerVisual moving)
    {
        return !hasFunnel || !ContainerShapeCollision.OverlapsPolylineSegments(
            moving.OutlinePoints,
            moving.Transform.anchoredPosition,
            moving.Transform.localScale.x,
            moving.Transform.localEulerAngles.z,
            funnelWallPoints,
            FunnelGeometry.WallCollisionHalfWidth * funnelSpriteScale + ContainerSeparatedGap);
    }

    private bool WouldOverlapOtherContainer(ContainerVisual moving)
    {
        var other = moving == receivingContainer ? sourceContainer : receivingContainer;
        var movingTransform = moving.Transform;
        var otherTransform = other.Transform;
        return ContainerShapeCollision.Overlaps(
            moving.CollisionOutlinePoints,
            movingTransform.anchoredPosition,
            movingTransform.localScale.x,
            movingTransform.localEulerAngles.z,
            other.CollisionOutlinePoints,
            otherTransform.anchoredPosition,
            otherTransform.localScale.x,
            otherTransform.localEulerAngles.z);
    }

    private bool IsSeparated(ContainerVisual moving)
    {
        var other = moving == receivingContainer ? sourceContainer : receivingContainer;
        var movingTransform = moving.Transform;
        var otherTransform = other.Transform;
        return !ContainerShapeCollision.Near(
            moving.CollisionOutlinePoints,
            movingTransform.anchoredPosition,
            movingTransform.localScale.x,
            movingTransform.localEulerAngles.z,
            other.CollisionOutlinePoints,
            otherTransform.anchoredPosition,
            otherTransform.localScale.x,
            otherTransform.localEulerAngles.z,
            ContainerSeparatedGap);
    }

    private void PlayContainerImpact(ContainerVisual moving, float velocity)
    {
        if (containerImpactContact)
        {
            return;
        }

        var other = moving == receivingContainer ? sourceContainer : receivingContainer;
        var movingMaterial = moving == receivingContainer
            ? receivingContainerMaterial
            : sourceContainerMaterial;
        var otherMaterial = other == receivingContainer
            ? receivingContainerMaterial
            : sourceContainerMaterial;

        containerImpactContact = true;
        TryPlayContainerImpact(movingMaterial, otherMaterial, velocity, moving.IsSyringe);
        TryPlayContainerImpact(otherMaterial, movingMaterial, velocity, other.IsSyringe);
    }

    private void PlayFunnelImpact(ContainerVisual moving, float velocity)
    {
        if (funnelImpactContact)
        {
            return;
        }

        funnelImpactContact = true;
        var movingMaterial = moving == receivingContainer
            ? receivingContainerMaterial
            : sourceContainerMaterial;
        var funnelMaterial = ContainerMaterialCatalog.GetMaterial(FunnelItem.Id);
        TryPlayContainerImpact(movingMaterial, funnelMaterial, velocity, moving.IsSyringe);
        TryPlayContainerImpact(funnelMaterial, movingMaterial, velocity, false);
    }

    private void TryPlayContainerImpact(
        ContainerMaterial material,
        ContainerMaterial otherMaterial,
        float velocity,
        bool forceWeak)
    {
        if (material == ContainerMaterial.Unknown)
        {
            DebugLog.Write(
                $"Container impact ignored: unknown material, velocity={velocity:F1}px/s.");
            return;
        }

        if (otherMaterial == ContainerMaterial.Cardboard
            && material != ContainerMaterial.Cardboard)
        {
            DebugLog.Write(
                $"Container impact sound suppressed: cardboard muted material={material}, "
                + $"velocity={velocity:F1}px/s.");
            return;
        }

        ContainerImpactAudioCatalog.TryPlay(
            material,
            velocity,
            containerImpactThreshold,
            containerImpactWeakVolumeMultiplier,
            containerImpactStrongVolumeMultiplier,
            containerImpactStrongMinimumVolume,
            containerImpactFullVolumeVelocity,
            containerImpactMasterVolumeMultiplier,
            containerImpactPitchVariation,
            forceWeak,
            impactAudioSource);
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
            Vector2[] outlinePoints,
            Vector2[][] interiorWalls,
            Vector2[] collisionOutlinePoints,
            bool isSyringe,
            SyringeGeometry geometry)
        {
            Transform = transform;
            OpeningCenterPoint = openingCenterPoint;
            LeftOpeningPoint = leftOpeningPoint;
            RightOpeningPoint = rightOpeningPoint;
            HasOpening = hasOpening;
            OutlinePoints = outlinePoints;
            InteriorWalls = interiorWalls;
            CollisionOutlinePoints = collisionOutlinePoints;
            IsSyringe = isSyringe;
            Geometry = geometry;
        }

        internal RectTransform Transform { get; }
        internal Vector2 OpeningCenterPoint { get; }
        internal Vector2 LeftOpeningPoint { get; }
        internal Vector2 RightOpeningPoint { get; }
        internal bool HasOpening { get; }
        internal Vector2[] OutlinePoints { get; }
        internal Vector2[][] InteriorWalls { get; }
        internal Vector2[] CollisionOutlinePoints { get; }
        internal bool IsSyringe { get; }
        internal SyringeGeometry Geometry { get; }
        internal bool HasRotationPivot { get; set; }
        internal bool PivotIsRight { get; set; }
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
            Vector2[] fluidOutline,
            Vector2[] collisionOutline,
            Vector2 openingCenter,
            Vector2 openingLeft,
            Vector2 openingRight,
            float fluidBottomY,
            float fluidTopY,
            Rect bodyHitbox,
            Vector2 needlePoint)
        {
            FluidOutline = fluidOutline;
            CollisionOutline = collisionOutline;
            OpeningCenter = openingCenter;
            OpeningLeft = openingLeft;
            OpeningRight = openingRight;
            FluidBottom = new Vector2(0f, fluidBottomY);
            FluidTop = new Vector2(0f, fluidTopY);
            BodyHitbox = bodyHitbox;
            NeedlePoint = needlePoint;
        }

        internal Vector2[] FluidOutline { get; }
        internal Vector2[] CollisionOutline { get; }
        internal Vector2 OpeningCenter { get; }
        internal Vector2 OpeningLeft { get; }
        internal Vector2 OpeningRight { get; }
        internal Vector2 FluidBottom { get; }
        internal Vector2 FluidTop { get; }
        internal Rect BodyHitbox { get; }
        internal Vector2 NeedlePoint { get; }
    }
}
