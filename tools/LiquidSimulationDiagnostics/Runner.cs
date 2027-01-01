using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace RealisticLiquidTransfer
{
public static class LiquidSimulationDiagnosticsRunner
{
    private const int GameUpdatesPerSecond = 60;
    private const int SimulationDurationSeconds = 30;
    private const float UpdateDeltaTime = 1f / GameUpdatesPerSecond;
    private const int SimulationFrames = SimulationDurationSeconds * GameUpdatesPerSecond;
    private const int SettlingWindowFrames = GameUpdatesPerSecond;
    private const float WaterBottleCapacity = 500f;
    private const float ReferenceCapacity = 250f;
    private const string WaterOilDensitySortingScenario = "water-oil-density-sorting";
    private const float BottleMovementDurationSeconds = 8f;
    private const float MaximumSettledSpeed = 8f;
    private const float MiniBarrelCapacity = 5000f;
    private const float MovementMaximumFrameMovement = 12f;
    private const float MovementMaximumSourceRelativeDrift = 120f;
    private const float MovementMaximumTrackedSpeed = 400f;
    private const float ContainerPoseCarryMaximumFrameMovement = 20f;
    private const float ContainerPoseCarryMaximumSourceRelativeDrift = 170f;
    private const float ContainerPoseCarryMaximumVelocity = 550f;
    private const float ContainerPoseCarryPositionTolerance = 0.01f;
    private const float ContainerPoseCarryVelocityTolerance = 0.1f;
    private const float MembershipMaximumFrameMovement = 35f;
    private const float MembershipMaximumSourceRelativeDrift = 35f;
    private const float MembershipMaximumVelocity = 1000f;
    private const float DropCollisionAssignmentMaximumFrameMovement = 35f;
    private const float DropCollisionAssignmentMaximumSourceRelativeDrift = 500f;
    private const float DropCollisionAssignmentMaximumVelocity = 900f;
    private const float WallRecoveryMaximumFrameMovement = 20f;
    private const float WallRecoveryMaximumSourceRelativeDrift = 20f;
    private const float WallRecoveryMaximumVelocity = 450f;
    private const int BottleImpactDurationSeconds = 20;
    private const int BottleImpactCycleSeconds = 2;
    private const float BottleImpactApproachDistance = 160f;
    private const float BottleImpactOverlap = 12f;
    private static readonly float[] BottleImpactAngles =
    {
        0f, 15f, -15f, 30f, -30f, 45f, -45f, 60f, -60f, 90f
    };
    private const float CenterBottleSyringeCapacity = 100f;
    private const float CenterBottleSyringeIntakeRate = 25.2f;
    private const float CenterBottleSyringePlungerRate = CenterBottleSyringeIntakeRate * 0.8f;
    private const float CenterBottleSyringeScaleMultiplier = 1.2f;
    private const float CenterBottleSyringeSourceDistanceMultiplier = 4f;
    private const string SyringeCenterBottleScenario = "syringe-center-bottle-intake";
    private const string SyringeIntoMiniBarrelScenario =
        "syringe-lowered-into-partially-filled-minibarrel";
    private const byte MinimumVisibleAlpha = 32;
    private const string SingleDropScenario = "water-bottle-single-drop";
    private const string WaterOilDensitySwapVelocityScenario =
        "water-oil-inverted-layer-swap-velocity";
    private const string StationaryBottleScenario = "water-bottle-stationary-250-drops";
    private const int StationaryBottleDropCount = 250;
    private const string DropCollisionAssignmentGroupsScenario =
        "drop-collision-assignment-groups";
    private const string ContainerPoseCarryScenario = "container-pose-carries-drops";
    private const string DropContainerMembershipScenario = "drop-container-membership";
    private const string WallRecoveryPushScenario = "wall-recovery-push";
    private const string WaterBottleDownwardImpactScenario =
        "water-bottle-full-downward-impact";
    private const string ContainerMovementNoInflowScenario = "container-movement-no-inflow";
    private const string SquareContainerMovementScenario =
        "square-container-movement-retains-drops";
    private const string AssignedWallSideReentryScenario = "assigned-wall-side-reentry";
    private const string StaticFullMiniBarrelContainmentScenario =
        "static-full-minibarrel-containment";
    private const string RisingMiniBarrelOutsideDropScenario =
        "minibarrel-rises-under-outside-drop";
    private const string BottleLoweredIntoMiniBarrelScenario =
        "bottle-lowered-into-minibarrel-dual-membership";
    private const string FunnelWallSingleDropScenario = "funnel-wall-single-drop";
    private static readonly Vector2 FunnelSeedSourceLocalPosition = new(5.098f, 77.5f);
    private const float FunnelSourceRaise = 60f;
    private const float FunnelMaximumFrameMovement = 35f;
    private const float FunnelMaximumSourceRelativeDrift = 140f;
    private const float FunnelMaximumTrackedSpeed = 950f;
    private const string UprightBottleDownBottleSourceScenario =
        "upright-bottle-down-bottle-source";
    private const string UprightBottleDownBarrelSourceScenario =
        "upright-bottle-down-barrel-source";
    private const string UprightBarrelUpBottleSourceScenario =
        "upright-barrel-up-bottle-source";
    private const string UprightBarrelUpBarrelSourceScenario =
        "upright-barrel-up-barrel-source";
    private const string WaterBottleSelfDrainScenario =
        "water-bottle-self-drain";
    private const string AngledCupOpeningDwellScenario =
        "angled-cup-opening-dwell";
    private const string SidewaysMilkOpeningVelocityScenario =
        "milk-container-sideways-opening-velocity";
    private const string ThreeContainerThirdOwnershipScenario =
        "three-container-third-ownership-physics";
    private const string ThreeContainerOwnerAccountingScenario =
        "three-container-owner-accounting";
    private const string ThreeContainerCarryScenario =
        "three-container-third-container-carry";
    private const float ThreeContainerMaximumFrameMovement = 2f;
    private const float ThreeContainerMaximumSourceRelativeDrift = 15f;
    private const float ThreeContainerMaximumTrackedSpeed = 35f;
    private const string GlowfruitCraftingScenario = "glowfruit-crafting-10ml";
    private const int GlowfruitCraftingTraceDurationSeconds = 16;
    private const float GlowfruitCraftingSequenceDurationSeconds =
        LiquidSimulation.GlowfruitSequenceDurationSeconds;
    private const int GlowfruitCraftingDropMilliliters =
        LiquidSimulation.GlowfruitDropMilliliters;
    private const int GlowfruitCraftingDropCount =
        LiquidSimulation.GlowfruitSequenceDropCount;
    private const int GlowfruitCraftingTotalMilliliters =
        LiquidSimulation.GlowfruitSequenceMilliliters;
    private const float GlowfruitDropSpawnHeightFraction =
        LiquidSimulation.GlowfruitDropSpawnHeightFraction;
    private const float GlowfruitDropIgnoreSourceSeconds =
        LiquidSimulation.GlowfruitDropContainerIgnoreDelaySeconds;
    private const float ThreeContainerOwnerSwitchMaximumFrameMovement = 600f;
    private const float ThreeContainerOwnerSwitchMaximumSourceRelativeDrift = 600f;
    private const float ThreeContainerOwnerSwitchMaximumTrackedSpeed = 400f;
    // Test 1: 5000 ml minibarrel source, upright empty water-bottle receiver.
    private const int MiniBarrelSourceUprightBottleTestNumber = 1;
    private const string MiniBarrelSourceUprightBottleScenario =
        "minibarrel-source-upright-bottle";
    // Test 2: Same liquid and containers as Test 1, with only their internal indices swapped.
    private const int MiniBarrelSourceUprightBottleSwappedIndicesTestNumber = 2;
    private const string MiniBarrelSourceUprightBottleSwappedIndicesScenario =
        "minibarrel-source-upright-bottle-swapped-indices";
    private const int SlowBottlePartialSubmersionTestNumber = 3;
    private const string SlowBottlePartialSubmersionScenario =
        "slow-bottle-20-percent-into-barrel-liquid";
    private static StreamWriter log;

    public static void Run()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var scenario = GetArgument("-scenario");
            if (scenario == ThreeContainerThirdOwnershipScenario
                || scenario == ThreeContainerOwnerAccountingScenario
                || scenario == ThreeContainerCarryScenario)
            {
                RunThreeContainerScenario(scenario);
                return;
            }

            if (scenario == SyringeCenterBottleScenario)
            {
                RunSyringeCenterBottleIntakeScenario();
                return;
            }

            if (scenario == SyringeIntoMiniBarrelScenario)
            {
                RunSyringeIntoMiniBarrelScenario();
                return;
            }

            if (scenario == GlowfruitCraftingScenario)
            {
                RunGlowfruitCraftingScenario();
                return;
            }

            if (scenario == WaterOilDensitySwapVelocityScenario
                || scenario == WaterOilDensitySortingScenario)
            {
                RunWaterOilDensitySwapVelocityScenario(scenario);
                return;
            }

            if (scenario == SquareContainerMovementScenario)
            {
                RunSquareContainerMovementScenario();
                return;
            }

            if (scenario == AssignedWallSideReentryScenario)
            {
                RunAssignedWallSideReentryScenario();
                return;
            }

            if (scenario == StaticFullMiniBarrelContainmentScenario)
            {
                RunStaticFullMiniBarrelContainmentScenario();
                return;
            }

            if (scenario == RisingMiniBarrelOutsideDropScenario)
            {
                RunRisingMiniBarrelOutsideDropScenario();
                return;
            }

            if (scenario == BottleLoweredIntoMiniBarrelScenario)
            {
                RunBottleLoweredIntoMiniBarrelScenario();
                return;
            }

            if (scenario == UprightBottleDownBottleSourceScenario
                || scenario == UprightBottleDownBarrelSourceScenario
                || scenario == UprightBarrelUpBottleSourceScenario
                || scenario == UprightBarrelUpBarrelSourceScenario)
            {
                RunUprightBottleBarrelMovementScenario(scenario);
                return;
            }

            if (scenario == WaterBottleDownwardImpactScenario)
            {
                RunWaterBottleDownwardImpactScenario();
                return;
            }

            if (scenario == WaterBottleSelfDrainScenario)
            {
                RunContainerTraceScenario();
                return;
            }

            if (scenario == AngledCupOpeningDwellScenario)
            {
                RunContainerTraceScenario(angledBottle: true);
                return;
            }

            if (scenario == SidewaysMilkOpeningVelocityScenario)
            {
                RunContainerTraceScenario(sidewaysMilk: true);
                return;
            }

            if (scenario == DropContainerMembershipScenario)
            {
                RunDropContainerMembershipScenario();
                return;
            }

            if (scenario == ContainerPoseCarryScenario)
            {
                RunContainerPoseCarryScenario();
                return;
            }

            if (scenario == DropCollisionAssignmentGroupsScenario)
            {
                RunDropCollisionAssignmentGroupsScenario();
                return;
            }

            if (scenario == WallRecoveryPushScenario)
            {
                RunWallRecoveryPushScenario();
                return;
            }

            if (scenario == MiniBarrelSourceUprightBottleScenario
                || scenario == MiniBarrelSourceUprightBottleSwappedIndicesScenario
                || scenario == SlowBottlePartialSubmersionScenario)
            {
                RunUprightRealContainerSubmersionScenario(scenario);
                return;
            }

            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            var containerMovementScenario = scenario == ContainerMovementNoInflowScenario;
            var funnelWallScenario = scenario == FunnelWallSingleDropScenario;
            var stationaryBottleScenario = scenario == StationaryBottleScenario;
            var singleDropScenario = scenario == SingleDropScenario
                || funnelWallScenario
                || containerMovementScenario;
            var trackedDropScenario = singleDropScenario || stationaryBottleScenario;
            if ((scenario != SingleDropScenario
                    && !containerMovementScenario
                    && !funnelWallScenario
                    && !stationaryBottleScenario)
                || string.IsNullOrWhiteSpace(logPath)
                || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException(
                    "Expected scenario, diagnostic-log, and repository-root arguments.");
            }

            void RunSyringeCenterBottleIntakeScenario()
            {
                GameObject screenObject = null;
                var exitCode = 0;
                try
                {
                    var logPath = GetArgument("-diagnosticLog");
                    var repositoryRoot = GetArgument("-repositoryRoot");
                    if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
                    {
                        throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
                    }

                    if (!Directory.Exists(repositoryRoot))
                    {
                        throw new DirectoryNotFoundException(
                            $"The repository root was not found: {repositoryRoot}");
                    }

                    Directory.CreateDirectory(Path.GetDirectoryName(logPath));
                    log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
                    {
                        AutoFlush = true
                    };
                    DebugLog.Sink = WriteLine;
                    Plugin.LogSink = WriteLine;
                    WriteLine($"Scenario '{SyringeCenterBottleScenario}' started at {DateTime.Now:O}.");

                    if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                        || !GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                        || !bottleBoundary.HasOpening)
                    {
                        throw new InvalidOperationException("Generated coffee or water-bottle boundaries are missing.");
                    }

                    var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
                    var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
                    if (referenceArea <= 0d || bottleArea <= 0d)
                    {
                        throw new InvalidOperationException("Could not calculate gameplay container areas.");
                    }

                    var screenPixelSize = new Vector2(Screen.width, Screen.height);
                    var uiScale = screenPixelSize.y / 1080f;
                    if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
                    {
                        throw new InvalidOperationException($"Invalid Unity screen dimensions: {screenPixelSize}.");
                    }

                    var viewportSize = screenPixelSize / uiScale;
                    screenObject = new GameObject("SyringeIntakeDiagnosticsCanvas", typeof(RectTransform));
                    var canvasRoot = screenObject.GetComponent<RectTransform>();
                    ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
                    canvasRoot.localScale = Vector3.one * uiScale;
                    var screenGameObject = new GameObject("SyringeIntakeDiagnosticsScreen", typeof(RectTransform));
                    var screen = screenGameObject.GetComponent<RectTransform>();
                    ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
                    var rootObject = new GameObject("SyringeIntakeDiagnosticsRoot", typeof(RectTransform));
                    var root = rootObject.GetComponent<RectTransform>();
                    ConfigureRect(root, screen, viewportSize, Vector2.zero);

                    var bottleSpriteSize = LoadVisibleSpriteSize(
                        Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
                    var syringeSpriteSize = new Vector2(30f, 141f);
                    var syringe = CreateContainer(root, "Syringe", syringeSpriteSize);
                    var bottle = CreateContainer(root, "WaterBottle", bottleSpriteSize);
                    var bottleScale = LiquidContainerLayout.TryGetAreaScaledScale(
                        WaterBottleCapacity,
                        ReferenceCapacity,
                        referenceArea,
                        bottleArea,
                        out var calculatedBottleScale)
                        ? calculatedBottleScale
                        : throw new InvalidOperationException("Could not calculate the water-bottle scale.");
                    var syringeScale = LiquidContainerLayout.ContainerScale * CenterBottleSyringeScaleMultiplier;
                    syringe.localScale = Vector3.one * syringeScale;
                    bottle.localScale = Vector3.one * bottleScale;
                    bottle.anchoredPosition = Vector2.zero;

                    Vector2 SyringeFromTop(float x, float y)
                    {
                        return new Vector2(
                            x - syringeSpriteSize.x * 0.5f,
                            syringeSpriteSize.y * 0.5f - y);
                    }

                    var syringeFluidBottom = SyringeFromTop(6f, 87f).y;
                    var syringeFluidTop = SyringeFromTop(6f, 12f).y;
                    var syringeNeedle = SyringeFromTop(15f, 140f);
                    var syringeOutline = new[]
                    {
                        SyringeFromTop(6f, 12f),
                        SyringeFromTop(24f, 12f),
                        SyringeFromTop(24f, 87f),
                        SyringeFromTop(6f, 87f),
                        SyringeFromTop(6f, 12f)
                    };
                    var bottleBounds = GetBounds(bottleBoundary.WallCenterlinePoints);
                    var bottleCenter = (Vector2)root.InverseTransformPoint(
                        bottle.TransformPoint(bottleBounds.center));
                    var bottleTop = root.InverseTransformPoint(
                        bottle.TransformPoint(new Vector2(bottleBounds.center.x, bottleBounds.yMax))).y;
                    var syringeBodyBottom = SyringeFromTop(15f, 87f).y;
                    var barrelClearance = 0.1f;
                    var syringePositionY = bottleTop + barrelClearance - syringeBodyBottom * syringeScale;
                    syringe.anchoredPosition = new Vector2(
                        bottleCenter.x - syringeNeedle.x * syringeScale,
                        syringePositionY);
                    var fitScale = LiquidContainerLayout.GetFitScale(screen, root, syringe, bottle);
                    root.localScale = Vector3.one * fitScale;
                    var needlePoint = syringe.anchoredPosition
                        + Vector2.Scale(syringeNeedle, new Vector2(syringeScale, syringeScale));
                    var needleOffsetFromBottleCenterX = Mathf.Abs(needlePoint.x - bottleCenter.x);
                    var syringeBarrelOverlapsBottle = ContainerShapeCollision.CenterWallsIntersect(
                        syringeOutline,
                        syringe.anchoredPosition,
                        syringeScale,
                        0f,
                        true,
                        bottleBoundary.WallCenterlinePoints,
                        bottle.anchoredPosition,
                        bottleScale,
                        0f,
                        true);

                    var water = new[]
                    {
                        new LiquidProfileEntry("water", WaterBottleCapacity, new Color(0.16f, 0.5f, 0.95f))
                    };
                    var simulation = new LiquidSimulation(
                        root,
                        syringe,
                        syringeOutline,
                        CenterBottleSyringeCapacity,
                        bottle,
                        bottleBoundary.WallCenterlinePoints,
                        WaterBottleCapacity,
                        0f,
                        WaterBottleCapacity,
                        Array.Empty<LiquidProfileEntry>(),
                        water,
                        LiquidSimulation.DefaultPackingTenths / 100f,
                        headless: true);
                    simulation.SetSyringePistonPosition(0, syringeFluidBottom);
                    simulation.ConfigureForMinigame(false);

                    var needleInsideBottle = simulation.ContainsContainer(1, needlePoint);
                    var sourceNearNeedle = simulation.HasContainerDropNear(
                        1,
                        needlePoint,
                        LiquidSimulation.DefaultDropRadius * 3f);
                    var initialDrops = simulation.CaptureDropSnapshots();
                    var liquidSurfaceY = float.NegativeInfinity;
                    foreach (var drop in initialDrops)
                    {
                        if (simulation.ContainsContainer(1, drop.Position))
                        {
                            liquidSurfaceY = Mathf.Max(liquidSurfaceY, drop.Position.y);
                        }
                    }

                    var needleDepthBelowSurface = liquidSurfaceY - needlePoint.y;
                    WriteLine(
                        $"Fixture: syringe capacity={CenterBottleSyringeCapacity:F0}ml, "
                        + $"stroke=({syringeFluidBottom:F2},"
                        + $"{syringeFluidTop:F2}), scale={syringeScale:F3}; "
                        + $"bottle={WaterBottleCapacity:F0}ml, scale={bottleScale:F3}; "
                        + $"needle=({needlePoint.x:F3},{needlePoint.y:F3}), "
                        + $"bottleCenter=({bottleCenter.x:F3},{bottleCenter.y:F3}), "
                        + $"horizontalCenterOffset={needleOffsetFromBottleCenterX:F6}, "
                        + $"depthBelowLiquidSurface={needleDepthBelowSurface:F2}, "
                        + $"insideBottle={needleInsideBottle}, sourceNearNeedle={sourceNearNeedle}, "
                        + $"barrelOverlapsBottle={syringeBarrelOverlapsBottle}, "
                        + $"barrelClearance={barrelClearance:F2}.");
                    WriteLine(
                        $"Simulation: updates={GameUpdatesPerSecond}Hz, duration={SimulationDurationSeconds}s, "
                        + $"liftRate={CenterBottleSyringePlungerRate:F2}ml/s, "
                        + $"intakeRate={CenterBottleSyringeIntakeRate:F2}ml/s, expected lift time="
                        + $"{CenterBottleSyringeCapacity / CenterBottleSyringePlungerRate:F3}s, "
                        + $"seeded source amount={simulation.GetContainerLiquidAmount(1):F1}ml.");
                    if (needleOffsetFromBottleCenterX > 0.001f
                        || needleDepthBelowSurface < 2f * LiquidSimulation.DefaultDropRadius
                        || !needleInsideBottle
                        || !sourceNearNeedle
                        || syringeBarrelOverlapsBottle)
                    {
                        throw new InvalidOperationException(
                            "Syringe placement did not put the needle deep in the liquid without barrel overlap.");
                    }

                    var requests = new List<float>();
                    var movementDeltaTime = Mathf.Min(UpdateDeltaTime, 1f / 30f);
                    var strokeHeight = syringeFluidTop - syringeFluidBottom;
                    var maximumUpwardSpeed = Mathf.Min(
                        420f,
                        strokeHeight * CenterBottleSyringePlungerRate / CenterBottleSyringeCapacity);
                    var handleY = syringeFluidBottom;
                    var lastRequestedAmount = 0f;
                    var intakeCredit = 0f;
                    var totalTransferred = 0f;
                    var framesWithRequests = 0;
                    var framesWithTransfer = 0;
                    var framesWithSourceNearNeedle = 0;
                    var framesWithRequestsButNoTransfer = 0;
                    var liftFrames = 0;
                    var consecutiveLiftFramesWithoutTransfer = 0;
                    var longestLiftGapWithoutTransfer = 0;
                    var amountAtTop = -1f;
                    var firstFullFrame = -1;
                    var maximumSyringeAmount = 0f;
                    var maximumUnaccountedVolume = 0f;
                    var firstUnaccountedFrame = -1;
                    var transferredDropIds = new HashSet<int>();
                    var endedTransferredDropIds = new HashSet<int>();
                    var syringeOwnedDropsOutside = new HashSet<int>();
                    for (var frame = 0; frame <= SimulationFrames; frame++)
                    {
                        var liftingThisFrame = frame > 0 && handleY < syringeFluidTop;
                        if (frame > 0)
                        {
                            if (handleY < syringeFluidTop)
                            {
                                handleY = Mathf.Min(
                                    syringeFluidTop,
                                    handleY + maximumUpwardSpeed * movementDeltaTime);
                            }

                            simulation.SetSyringePistonPosition(0, handleY);
                            var requestedAmount = Mathf.InverseLerp(
                                syringeFluidBottom,
                                syringeFluidTop,
                                handleY) * CenterBottleSyringeCapacity;
                            var requestedDelta = requestedAmount - lastRequestedAmount;
                            if (requestedDelta > 0f)
                            {
                                requests.Add(requestedDelta);
                                framesWithRequests++;
                                liftFrames++;
                            }

                            lastRequestedAmount = requestedAmount;
                        }

                        var pendingVolume = 0f;
                        foreach (var request in requests)
                        {
                            pendingVolume += request;
                        }

                        var currentAmount = simulation.GetContainerLiquidAmount(0);
                        var remainingCapacity = Mathf.Max(0f, CenterBottleSyringeCapacity - currentAmount);
                        var allowedPendingVolume = Mathf.Min(pendingVolume, remainingCapacity);
                        var sourceNearThisFrame = simulation.HasContainerDropNear(
                            1,
                            needlePoint,
                            LiquidSimulation.DefaultDropRadius * CenterBottleSyringeSourceDistanceMultiplier);
                        if (sourceNearThisFrame)
                        {
                            framesWithSourceNearNeedle++;
                        }

                        var frameTransferred = 0;
                        if (allowedPendingVolume <= 0f)
                        {
                            intakeCredit = 0f;
                        }
                        else
                        {
                            intakeCredit = Mathf.Min(
                                intakeCredit + CenterBottleSyringeIntakeRate * movementDeltaTime,
                                allowedPendingVolume);
                            var remainingUnits = Mathf.Min(
                                Mathf.FloorToInt(allowedPendingVolume + 0.001f),
                                Mathf.FloorToInt(intakeCredit + 0.001f));
                            if (remainingUnits > 0)
                            {
                                var localDropRadius = LiquidSimulation.DefaultDropRadius / syringeScale;
                                var fillRatio = Mathf.Clamp01(currentAmount / CenterBottleSyringeCapacity);
                                var surfaceY = Mathf.Lerp(syringeFluidBottom, syringeFluidTop, fillRatio);
                                var destinationY = Mathf.Clamp(
                                    Mathf.Min(surfaceY + localDropRadius, handleY - localDropRadius),
                                    syringeFluidBottom + localDropRadius,
                                    syringeFluidTop - localDropRadius);
                                var destinationPoint = syringe.anchoredPosition
                                    + Vector2.up * destinationY * syringeScale;
                                while (remainingUnits > 0)
                                {
                                    var beforeDrops = simulation.CaptureDropSnapshots();
                                    var beforeOwners = new Dictionary<int, byte>();
                                    foreach (var drop in beforeDrops)
                                    {
                                        beforeOwners[drop.Id] = drop.ContainerAssignment;
                                    }

                                    var moved = simulation.TryTransferNearestDrop(
                                        1,
                                        0,
                                        needlePoint,
                                        LiquidSimulation.DefaultDropRadius
                                            * CenterBottleSyringeSourceDistanceMultiplier,
                                        destinationPoint,
                                        remainingUnits,
                                        Vector2.zero);
                                    if (moved <= 0)
                                    {
                                        break;
                                    }

                                    var afterDrops = simulation.CaptureDropSnapshots();
                                    foreach (var drop in afterDrops)
                                    {
                                        if (drop.ContainerAssignment != 1
                                            || beforeOwners.TryGetValue(drop.Id, out var previousOwner)
                                                && previousOwner == 1
                                            || !transferredDropIds.Add(drop.Id))
                                        {
                                            continue;
                                        }

                                        var insideSyringe = simulation.ContainsContainer(0, drop.Position);
                                        var insideBottle = simulation.ContainsContainer(1, drop.Position);
                                        var syringeLocal = GetSourceLocalPosition(root, syringe, drop.Position);
                                        WriteLine(
                                            $"transferDrop id={drop.Id} volume={drop.Volume} "
                                            + $"owner={drop.ContainerAssignment} "
                                            + $"insideSyringe={insideSyringe} insideBottle={insideBottle} "
                                            + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                                            + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                                            + $"syringeLocal=({syringeLocal.x:F3},{syringeLocal.y:F3}).");
                                    }

                                    remainingUnits -= moved;
                                    frameTransferred += moved;
                                    pendingVolume = Mathf.Max(0f, pendingVolume - moved);
                                    ConsumeIntakeRequests(requests, moved);
                                    intakeCredit = Mathf.Max(0f, intakeCredit - moved);
                                }
                            }
                        }

                        if (frameTransferred > 0)
                        {
                            framesWithTransfer++;
                        }
                        else if (pendingVolume > 0f && frame <= liftFrames + GameUpdatesPerSecond)
                        {
                            framesWithRequestsButNoTransfer++;
                        }

                        totalTransferred += frameTransferred;
                        if (liftingThisFrame)
                        {
                            if (frameTransferred > 0)
                            {
                                consecutiveLiftFramesWithoutTransfer = 0;
                            }
                            else
                            {
                                consecutiveLiftFramesWithoutTransfer++;
                                longestLiftGapWithoutTransfer = Mathf.Max(
                                    longestLiftGapWithoutTransfer,
                                    consecutiveLiftFramesWithoutTransfer);
                            }
                        }

                        if (frame > 0)
                        {
                            simulation.Tick(UpdateDeltaTime);
                        }

                        var actualSyringeAmount = simulation.GetContainerLiquidAmount(0);
                        var actualBottleAmount = simulation.GetContainerLiquidAmount(1);
                        maximumSyringeAmount = Mathf.Max(maximumSyringeAmount, actualSyringeAmount);
                        if (firstFullFrame < 0
                            && actualSyringeAmount >= CenterBottleSyringeCapacity - 0.001f)
                        {
                            firstFullFrame = frame;
                        }

                        if (amountAtTop < 0f && handleY >= syringeFluidTop - 0.001f)
                        {
                            amountAtTop = actualSyringeAmount;
                        }

                        var unaccountedVolume = simulation.Count - actualSyringeAmount - actualBottleAmount;
                        if (unaccountedVolume > maximumUnaccountedVolume)
                        {
                            maximumUnaccountedVolume = unaccountedVolume;
                            firstUnaccountedFrame = frame;
                        }

                        if (frame <= liftFrames || frame % GameUpdatesPerSecond == 0)
                        {
                            var snapshots = simulation.CaptureDropSnapshots();
                            var liveDropIds = new HashSet<int>();
                            var uncontainedVolume = 0;
                            var nearestSourceDropDistance = float.PositiveInfinity;
                            foreach (var drop in snapshots)
                            {
                                liveDropIds.Add(drop.Id);
                                if (drop.ContainerAssignment == 2)
                                {
                                    nearestSourceDropDistance = Mathf.Min(
                                        nearestSourceDropDistance,
                                        Vector2.Distance(drop.Position, needlePoint));
                                }

                                var insideSyringe = simulation.ContainsContainer(0, drop.Position);
                                var insideBottle = simulation.ContainsContainer(1, drop.Position);
                                var syringeLocal = GetSourceLocalPosition(root, syringe, drop.Position);
                                var bottleLocal = GetSourceLocalPosition(root, bottle, drop.Position);
                                if (!insideSyringe && !insideBottle)
                                {
                                    uncontainedVolume += drop.Volume;
                                    WriteLine(
                                        $"lostDrop trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                                        + $"id={drop.Id} volume={drop.Volume} "
                                        + $"owner={drop.ContainerAssignment} "
                                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                                        + $"syringeLocal=({syringeLocal.x:F3},{syringeLocal.y:F3}) "
                                        + $"bottleLocal=({bottleLocal.x:F3},{bottleLocal.y:F3}) removed=false.");
                                }

                                if (drop.ContainerAssignment == 1 && !insideSyringe)
                                {
                                    syringeOwnedDropsOutside.Add(drop.Id);
                                    WriteLine(
                                        $"takenDrop outsideSyringe frame={frame} t={frame * UpdateDeltaTime:F3}s "
                                        + $"id={drop.Id} volume={drop.Volume} "
                                        + $"insideSyringe={insideSyringe} insideBottle={insideBottle} "
                                        + $"owner={drop.ContainerAssignment} "
                                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                                        + $"syringeLocal=({syringeLocal.x:F3},{syringeLocal.y:F3}) "
                                        + $"bottleLocal=({bottleLocal.x:F3},{bottleLocal.y:F3}) removed=false.");
                                }
                            }

                            foreach (var id in transferredDropIds)
                            {
                                if (!liveDropIds.Contains(id) && endedTransferredDropIds.Add(id))
                                {
                                    WriteLine(
                                        $"takenDrop identityEnded frame={frame} t={frame * UpdateDeltaTime:F3}s "
                                        + $"id={id}.");
                                }
                            }

                            WriteLine(
                                $"membership frame={frame} t={frame * UpdateDeltaTime:F3}s "
                                + $"syringe={actualSyringeAmount:F1}ml bottle={actualBottleAmount:F1}ml "
                                + $"uncontained={uncontainedVolume}ml.");
                            WriteLine(
                                $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                                + $"needleInsideBottle={simulation.ContainsContainer(1, needlePoint)} "
                                + $"sourceNearNeedle={sourceNearThisFrame} "
                                + $"nearestSourceDropDistance="
                                + $"{(float.IsPositiveInfinity(nearestSourceDropDistance) ? -1f : nearestSourceDropDistance):F2} "
                                + $"needle=({needlePoint.x:F3},{needlePoint.y:F3}) "
                                + $"handleY={handleY:F3}/{syringeFluidTop:F3} "
                                + $"requested={lastRequestedAmount:F2}ml pending={pendingVolume:F2}ml "
                                + $"intakeCredit={intakeCredit:F2}ml transferredFrame={frameTransferred}ml "
                                + $"syringe={actualSyringeAmount:F1}ml bottle={actualBottleAmount:F1}ml "
                                + $"unfilled={Mathf.Max(0f, lastRequestedAmount - actualSyringeAmount - pendingVolume):F2}ml.");
                        }
                    }

                    var finalSyringeAmount = simulation.GetContainerLiquidAmount(0);
                    var finalBottleAmount = simulation.GetContainerLiquidAmount(1);
                    var finalNeedleCenterOffset = Mathf.Abs(needlePoint.x - bottleCenter.x);
                    WriteLine(
                        $"Syringe intake observations: transferred={totalTransferred:F1}ml, "
                        + $"finalSyringe={finalSyringeAmount:F1}ml, finalBottle={finalBottleAmount:F1}ml, "
                        + $"requested={lastRequestedAmount:F1}ml, "
                        + $"liftRequestFrames={framesWithRequests}, transferFrames={framesWithTransfer}, "
                        + $"sourceNearNeedleFrames={framesWithSourceNearNeedle}, "
                        + $"requestNoTransferFrames={framesWithRequestsButNoTransfer}, "
                        + $"liftFrames={liftFrames}, finalHandleY={handleY:F3}/{syringeFluidTop:F3}, "
                        + $"amountAtTop={amountAtTop:F1}ml, maximumSyringeAmount={maximumSyringeAmount:F1}ml, "
                        + $"firstFullFrame={firstFullFrame}, "
                        + $"longestLiftGapWithoutTransfer={longestLiftGapWithoutTransfer} frames, "
                        + $"needleCenterOffset={finalNeedleCenterOffset:F6}, "
                        + $"finalUnaccounted={simulation.Count - finalSyringeAmount - finalBottleAmount:F1}ml, "
                        + $"maximumUnaccounted={maximumUnaccountedVolume:F1}ml "
                        + $"atFrame={firstUnaccountedFrame}, "
                        + $"trackedTakenDrops={transferredDropIds.Count}, "
                        + $"endedTakenDrops={endedTransferredDropIds.Count}, "
                        + $"syringeOwnedDropsOutside={syringeOwnedDropsOutside.Count}, "
                        + $"totalUnits={simulation.Count}.");
                    var finalUnaccountedVolume = simulation.Count - finalSyringeAmount - finalBottleAmount;
                    WriteLine(
                        $"Full-stroke intake result: shortfallAtTop="
                        + $"{CenterBottleSyringeCapacity - amountAtTop:F1}ml, "
                        + $"finalShortfall={CenterBottleSyringeCapacity - finalSyringeAmount:F1}ml, "
                        + $"finalUnaccounted={finalUnaccountedVolume:F1}ml.");
                    if (amountAtTop < CenterBottleSyringeCapacity - 0.001f
                        || finalSyringeAmount < CenterBottleSyringeCapacity - 0.001f
                        || Mathf.Abs(finalUnaccountedVolume) > 0.001f
                        || maximumUnaccountedVolume > 0.001f
                        || syringeOwnedDropsOutside.Count > 0)
                    {
                        throw new InvalidOperationException(
                            $"Syringe intake failed full-stroke containment/accounting: expected "
                            + $"{CenterBottleSyringeCapacity:F1}ml by end, observed "
                            + $"{finalSyringeAmount:F1}ml (at top={amountAtTop:F1}ml, "
                            + $"peak={maximumSyringeAmount:F1}ml), final unaccounted="
                            + $"{finalUnaccountedVolume:F1}ml, maximum unaccounted="
                            + $"{maximumUnaccountedVolume:F1}ml at frame {firstUnaccountedFrame}, "
                            + $"syringe-owned drops outside="
                            + $"{syringeOwnedDropsOutside.Count}, transferred={totalTransferred:F1}ml.");
                    }

                    WriteLine("PASS: full-stroke syringe intake filled the syringe and conserved liquid.");
                }
                catch (Exception exception)
                {
                    WriteLine($"FAIL: {exception}");
                    exitCode = 1;
                }
                finally
                {
                    DebugLog.Sink = null;
                    Plugin.LogSink = null;
                    if (screenObject)
                    {
                        UnityEngine.Object.DestroyImmediate(screenObject);
                    }

                    if (log != null)
                    {
                        log.Flush();
                        log.Dispose();
                        log = null;
                    }
                }

                EditorApplication.Exit(exitCode);
            }

            Rect GetBounds(Vector2[] points)
            {
                var minimum = points[0];
                var maximum = points[0];
                foreach (var point in points)
                {
                    minimum = Vector2.Min(minimum, point);
                    maximum = Vector2.Max(maximum, point);
                }

                return Rect.MinMaxRect(minimum.x, minimum.y, maximum.x, maximum.y);
            }

            void ConsumeIntakeRequests(List<float> requests, int volume)
            {
                var remainingVolume = (float)volume;
                while (requests.Count > 0 && remainingVolume > 0f)
                {
                    var request = requests[0];
                    var consumedVolume = Mathf.Min(request, remainingVolume);
                    request -= consumedVolume;
                    remainingVolume -= consumedVolume;
                    if (request <= 0.001f)
                    {
                        requests.RemoveAt(0);
                    }
                    else
                    {
                        requests[0] = request;
                    }
                }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Scenario '{scenario}' started at {DateTime.Now:O}.");

            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                || !referenceBoundary.HasOpening
                || !bottleBoundary.HasOpening)
            {
                throw new InvalidOperationException("Generated coffee or water-bottle boundaries are missing.");
            }

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || bottleArea <= 0d)
            {
                throw new InvalidOperationException("Could not calculate gameplay container areas.");
            }

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException($"Invalid Unity screen dimensions: {screenPixelSize}.");
            }
            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject("LiquidDiagnosticsCanvas", typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screenGameObject = new GameObject("LiquidDiagnosticsScreen", typeof(RectTransform));
            var screen = screenGameObject.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject("LiquidDiagnosticsRoot", typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);
            var coffeeSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "coffee.png"));
            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
            var receiver = CreateContainer(
                root,
                "EmptyCoffeeReceiver",
                coffeeSpriteSize);
            var source = CreateContainer(
                root,
                "FullWaterBottle",
                bottleSpriteSize);

            var receiverScale = LiquidContainerLayout.TryGetAreaScaledScale(
                ReferenceCapacity,
                ReferenceCapacity,
                referenceArea,
                referenceArea,
                out var calculatedReceiverScale)
                ? calculatedReceiverScale
                : throw new InvalidOperationException("Could not calculate the coffee receiver scale.");
            var bottleScale = LiquidContainerLayout.TryGetAreaScaledScale(
                WaterBottleCapacity,
                ReferenceCapacity,
                referenceArea,
                bottleArea,
                out var calculatedBottleScale)
                ? calculatedBottleScale
                : throw new InvalidOperationException("Could not calculate the water-bottle scale.");
            receiver.localScale = Vector3.one * receiverScale;
            source.localScale = Vector3.one * bottleScale;
            if (funnelWallScenario)
            {
                source.localRotation = Quaternion.Euler(0f, 0f, 180f);
                var receiverOpening = (Vector2)root.InverseTransformPoint(
                    receiver.TransformPoint(referenceBoundary.OpeningPosition));
                var sourceOpening = (Vector2)root.InverseTransformPoint(
                    source.TransformPoint(bottleBoundary.OpeningPosition));
                source.anchoredPosition += receiverOpening
                    + Vector2.right * (LiquidSimulation.DefaultDropRadius * 2f)
                    + Vector2.up * 60f
                    - sourceOpening;
            }
            else
            {
                LiquidContainerLayout.PositionContainersSideBySide(
                    receiver,
                    referenceBoundary.OpeningPosition,
                    source,
                    bottleBoundary.OpeningPosition);
            }

            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, receiver, source);
            root.localScale = Vector3.one * fitScale;
            Vector2[] funnelWallPoints = null;
            var funnelScale = 0f;
            var actualOutletGap = 0f;
            if (funnelWallScenario)
            {
                var leftFunnelSide = CreateContainer(
                    root,
                    "DiagnosticFunnelLeftSide",
                    new Vector2(59f, 88f));
                var rightFunnelSide = CreateContainer(
                    root,
                    "DiagnosticFunnelRightSide",
                    new Vector2(59f, 88f));
                var funnelSpriteSize = new Vector2(59f, 88f);
                var openingCenterWorld = receiver.TransformPoint(referenceBoundary.OpeningPosition);
                var openingCenter = root.InverseTransformPoint(openingCenterWorld);
                var targetTopWidth = Mathf.Max(
                    coffeeSpriteSize.x * receiverScale,
                    bottleSpriteSize.x * bottleScale);
                var expectedOutletGap = referenceBoundary.OpeningWidth
                    * receiverScale
                    * FunnelGeometry.OutletGapRatio;
                var initialScale = FunnelGeometry.PositionSides(
                    leftFunnelSide,
                    rightFunnelSide,
                    funnelSpriteSize,
                    openingCenter,
                    targetTopWidth,
                    expectedOutletGap);
                var funnelCenter = FunnelGeometry.GetOutletAlignedCenter(openingCenter);
                funnelScale = FunnelGeometry.PositionSides(
                    leftFunnelSide,
                    rightFunnelSide,
                    funnelSpriteSize,
                    funnelCenter,
                    targetTopWidth,
                    expectedOutletGap);
                if (leftFunnelSide.localScale != new Vector3(-funnelScale, funnelScale, 1f)
                    || rightFunnelSide.localScale != new Vector3(funnelScale, funnelScale, 1f)
                    || funnelScale <= 1f)
                {
                    throw new InvalidOperationException("Funnel fixture did not scale proportionally to the container.");
                }

                funnelWallPoints = new Vector2[FunnelGeometry.WallPointCount];
                FunnelGeometry.WriteWallPoints(
                    root,
                    leftFunnelSide,
                    rightFunnelSide,
                    funnelSpriteSize,
                    funnelWallPoints);
                actualOutletGap = Vector2.Distance(funnelWallPoints[3], funnelWallPoints[7]);
                if (Mathf.Abs(actualOutletGap - expectedOutletGap) > 0.01f)
                {
                    throw new InvalidOperationException(
                        $"Funnel outlet gap was {actualOutletGap:F2}px; expected "
                        + $"{FunnelGeometry.OutletGapRatio:P0} of the opening "
                        + $"({expectedOutletGap:F2}px).");
                }

                var sourceSeedPosition = root.InverseTransformPoint(
                    source.TransformPoint(FunnelSeedSourceLocalPosition));
                var leftWallStart = funnelWallPoints[0];
                var leftWallEnd = funnelWallPoints[1];
                var leftWallDirection = (leftWallEnd - leftWallStart).normalized;
                var leftWallCupwardNormal = new Vector2(
                    -leftWallDirection.y,
                    leftWallDirection.x);
                if (leftWallCupwardNormal.x < 0f)
                {
                    leftWallCupwardNormal = -leftWallCupwardNormal;
                }

                var wallContactClearance = LiquidSimulation.DefaultDropRadius
                    + LiquidSimulation.DefaultWallContactOffset
                    + funnelScale * FunnelGeometry.WallCollisionHalfWidth;
                var targetDropY = sourceSeedPosition.y + FunnelSourceRaise;
                var wallFraction = Mathf.Clamp01(
                    (targetDropY - leftWallStart.y) / (leftWallEnd.y - leftWallStart.y));
                var wallAtSeedHeight = Vector2.Lerp(leftWallStart, leftWallEnd, wallFraction);
                var targetDropX = wallAtSeedHeight.x
                    + (wallContactClearance + 1f) / leftWallCupwardNormal.x;
                var receiverOpeningLeft = openingCenter.x
                    - referenceBoundary.OpeningWidth * receiverScale * 0.5f;
                var straightPathMiss = receiverOpeningLeft - targetDropX;
                if (straightPathMiss <= 0f)
                {
                    throw new InvalidOperationException(
                        "Funnel scenario's straight source path would intersect the receiver opening.");
                }

                source.anchoredPosition += Vector2.right * (targetDropX - sourceSeedPosition.x);
                source.anchoredPosition += Vector2.up * FunnelSourceRaise;
                WriteLine(
                    $"Funnel direct-path miss: {straightPathMiss:F3}px left of the receiver opening.");

                var outletCenter = (funnelWallPoints[3] + funnelWallPoints[7]) * 0.5f;
                if (Vector2.Distance(outletCenter, openingCenter) > 0.01f)
                {
                    throw new InvalidOperationException(
                        "Funnel fixture failed its outlet-opening alignment check.");
                }

                var funnelCollisionRadius = FunnelGeometry.WallCollisionHalfWidth * funnelScale;
                var blocksAtOpening = ContainerShapeCollision.OverlapsPolylineSegments(
                    referenceBoundary.WallCenterlinePoints,
                    receiver.anchoredPosition,
                    receiverScale,
                    receiver.localEulerAngles.z,
                    funnelWallPoints,
                    funnelCollisionRadius);
                var blocksAtWall = false;
                for (var shift = 2f; shift <= 600f && !blocksAtWall; shift += 2f)
                {
                    blocksAtWall = ContainerShapeCollision.OverlapsPolylineSegments(
                        referenceBoundary.WallCenterlinePoints,
                        receiver.anchoredPosition + Vector2.left * shift,
                        receiverScale,
                        receiver.localEulerAngles.z,
                        funnelWallPoints,
                        funnelCollisionRadius);
                }

                if (blocksAtOpening || !blocksAtWall)
                {
                    throw new InvalidOperationException(
                        $"Funnel collision fixture at opening={blocksAtOpening}, at wall={blocksAtWall}.");
                }

                var testCenterWall = new[]
                {
                    new Vector2(-5f, -5f),
                    new Vector2(5f, -5f),
                    new Vector2(5f, 5f),
                    new Vector2(-5f, 5f),
                    new Vector2(-5f, -5f)
                };
                var hitboxCenter = (funnelWallPoints[0] + funnelWallPoints[1]) * 0.5f;
                if (!ContainerShapeCollision.OverlapsPolylineSegments(
                        testCenterWall,
                        hitboxCenter,
                        1f,
                        0f,
                        funnelWallPoints,
                        2f)
                    || ContainerShapeCollision.OverlapsPolylineSegments(
                        testCenterWall,
                        hitboxCenter + Vector2.one * 100f,
                        1f,
                        0f,
                        funnelWallPoints,
                        2f))
                {
                    throw new InvalidOperationException("Funnel-to-container collision fixture failed.");
                }

                var openingOutline = new[]
                {
                    new Vector2(-10f, 10f),
                    new Vector2(-10f, -10f),
                    new Vector2(10f, -10f),
                    new Vector2(10f, 10f)
                };
                var funnelInOpening = new[]
                {
                    new Vector2(-1f, 12f),
                    new Vector2(-1f, 8f),
                    new Vector2(1f, 12f),
                    new Vector2(1f, 8f)
                };
                var funnelAgainstInnerWall = new[]
                {
                    new Vector2(9f, 5f),
                    new Vector2(9f, 0f)
                };
                if (ContainerShapeCollision.OverlapsPolylineSegments(
                        openingOutline,
                        Vector2.zero,
                        1f,
                        0f,
                        funnelInOpening,
                        1f)
                    || !ContainerShapeCollision.OverlapsPolylineSegments(
                        openingOutline,
                        Vector2.zero,
                        1f,
                        0f,
                        funnelAgainstInnerWall,
                        1f))
                {
                    throw new InvalidOperationException(
                        "Funnel collision fixture did not allow rim insertion while blocking the inner wall.");
                }
            }

            var water = new[]
            {
                new LiquidProfileEntry(
                    "water",
                    singleDropScenario ? 1f : WaterBottleCapacity,
                    new Color(0.16f, 0.5f, 0.95f))
            };
            var expectedUnits = singleDropScenario ? 1f : WaterBottleCapacity;
            var simulation = new LiquidSimulation(
                root,
                receiver,
                referenceBoundary.WallCenterlinePoints,
                250f,
                source,
                bottleBoundary.WallCenterlinePoints,
                WaterBottleCapacity,
                0f,
                expectedUnits,
                Array.Empty<LiquidProfileEntry>(),
                water,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true,
                funnelWallPoints: funnelWallPoints,
                funnelWallHalfWidth: FunnelGeometry.WallCollisionHalfWidth * funnelScale,
                firstOpeningWidth: referenceBoundary.OpeningWidth,
                secondOpeningWidth: bottleBoundary.OpeningWidth,
                firstOpeningLeft: referenceBoundary.OpeningPosition
                    + Vector2.left * (referenceBoundary.OpeningWidth * 0.5f),
                firstOpeningRight: referenceBoundary.OpeningPosition
                    + Vector2.right * (referenceBoundary.OpeningWidth * 0.5f),
                secondOpeningLeft: bottleBoundary.OpeningPosition
                    + Vector2.left * (bottleBoundary.OpeningWidth * 0.5f),
                secondOpeningRight: bottleBoundary.OpeningPosition
                    + Vector2.right * (bottleBoundary.OpeningWidth * 0.5f));
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (simulation.GetInitialContainerDropCount(0) != 0
                || simulation.GetInitialContainerDropCount(1) != expectedUnits
                || (singleDropScenario && initialDrops.Length != 1)
                || (stationaryBottleScenario
                    && initialDrops.Length != StationaryBottleDropCount))
            {
                throw new InvalidOperationException(
                    $"Fixture seeded {simulation.GetInitialContainerDropCount(1)} units into the bottle; expected "
                    + $"{expectedUnits} units and "
                    + (singleDropScenario
                        ? "exactly one drop."
                        : stationaryBottleScenario
                            ? $"{StationaryBottleDropCount} drops."
                            : "all 500 ml."));
            }

            WriteLine(
                $"Fixture: 250ml coffee receiver {coffeeSpriteSize.x:F0}x{coffeeSpriteSize.y:F0} "
                + $"at ({receiver.anchoredPosition.x:F1},{receiver.anchoredPosition.y:F1}) "
                + $"scale={receiverScale:F3}; water bottle capacity={WaterBottleCapacity:F0}ml, "
                + $"seeded={expectedUnits:F0}ml "
                + $"{bottleSpriteSize.x:F0}x{bottleSpriteSize.y:F0} "
                + $"at ({source.anchoredPosition.x:F1},{source.anchoredPosition.y:F1}) "
                + $"scale={bottleScale:F3}.");
            if (funnelWallScenario)
            {
                WriteLine(
                    $"Funnel fixture: top width={FunnelGeometry.RimFitRatio:P0} of larger container, "
                    + $"sprite scale={funnelScale:F3}, "
                    + $"outlet gap={actualOutletGap:F2}px ({FunnelGeometry.OutletGapRatio:P0} of opening), "
                    + $"insertion margin={FunnelGeometry.RimInsertionMargin:F2}px, "
                    + $"wall endpoints={string.Join("; ", Array.ConvertAll(funnelWallPoints, point => $"({point.x:F2},{point.y:F2})"))}.");
            }
            WriteLine(
                $"ScreenPixels={screenPixelSize.x:F0}x{screenPixelSize.y:F0}, "
                + $"gameUiScale={uiScale:F4}, minigameScreen={viewportSize.x:F0}x{viewportSize.y:F0}, "
                + $"simulationArea={root.rect.width:F0}x{root.rect.height:F0}, "
                + $"simulationAreaScale={root.localScale.x:F4}.");
            WriteLine(
                $"Simulation: updateDelta={UpdateDeltaTime:F6}s, "
                + $"physicsStep={LiquidSimulation.FixedStep:F6}s, "
                + $"duration={SimulationFrames * UpdateDeltaTime:F1}s, "
                + $"settling window={SettlingWindowFrames * UpdateDeltaTime:F1}s.");
            WriteLine(
                $"Seed: particles={initialDrops.Length}, initial units={simulation.Count}.");
            var trackedDropIndex = singleDropScenario ? 0 : -1;
            if (stationaryBottleScenario)
            {
                var seedCenter = Vector2.zero;
                for (var dropIndex = 0; dropIndex < initialDrops.Length; dropIndex++)
                {
                    seedCenter += initialDrops[dropIndex].Position;
                }

                seedCenter /= initialDrops.Length;
                var nearestDistanceSquared = float.PositiveInfinity;
                for (var dropIndex = 0; dropIndex < initialDrops.Length; dropIndex++)
                {
                    var distanceSquared =
                        (initialDrops[dropIndex].Position - seedCenter).sqrMagnitude;
                    if (distanceSquared < nearestDistanceSquared)
                    {
                        nearestDistanceSquared = distanceSquared;
                        trackedDropIndex = dropIndex;
                    }
                }

                WriteLine(
                    $"Tracked middle drop: seedIndex={trackedDropIndex}, "
                    + $"id={initialDrops[trackedDropIndex].Id}, "
                    + $"seedCenter=({seedCenter.x:F3},{seedCenter.y:F3}), "
                    + $"seedPosition=({initialDrops[trackedDropIndex].Position.x:F3},"
                    + $"{initialDrops[trackedDropIndex].Position.y:F3}).");
            }

            var trackedDropId = trackedDropScenario
                ? initialDrops[trackedDropIndex].Id
                : -1;
            var trackedDropPosition = trackedDropScenario
                ? initialDrops[trackedDropIndex].Position
                : Vector2.zero;
            var trackedDropVelocity = trackedDropScenario
                ? initialDrops[trackedDropIndex].Velocity
                : Vector2.zero;
            var trackedSourceOffset = trackedDropScenario
                ? GetSourceLocalPosition(root, source, initialDrops[trackedDropIndex].Position)
                : Vector2.zero;
            var initialSourceOffset = trackedSourceOffset;
            var previousTrackedPosition = trackedDropPosition;
            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumTrackedSpeed = 0f;
            var trackedDropRemoved = false;
            var trackedDropInsideReceiver = false;
            byte trackedDropOwner = 0;
            var previousContainerInflowAmounts = new float[2];
            var currentContainerInflowAmounts = new float[2];
            var movementInitialSourcePosition = source.anchoredPosition;
            var maximumFrameInflow = 0f;
            var totalPositiveInflow = 0f;
            var framesWithPositiveInflow = 0;
            if (containerMovementScenario)
            {
                simulation.GetContainerInflowAmounts(previousContainerInflowAmounts);
            }

            var minimumFunnelWallClearance = float.PositiveInfinity;
            var funnelWallContactFrames = 0;
            var trackedDropRadius = LiquidSimulation.DefaultDropRadiusTenths / 10f;
            var funnelWallContactClearance = simulation.WallContactOffset
                + funnelScale * FunnelGeometry.WallCollisionHalfWidth
                + 0.02f;
            var funnelMinimumWallClearance = simulation.WallContactOffset
                + funnelScale * FunnelGeometry.WallCollisionHalfWidth
                - 0.05f;

            var framesWithEscapedDrops = 0;
            var framesWithOwnershipMismatch = 0;
            var framesWithUnitMismatch = 0;
            var maximumEscapedUnits = 0;
            var maximumSettlingWindowSpeed = 0f;
            var finalMaximumSpeed = 0f;
            for (var frame = 0; frame <= SimulationFrames; frame++)
            {
                var frameInflow = 0f;
                if (frame > 0)
                {
                    if (containerMovementScenario)
                    {
                        var elapsed = frame * UpdateDeltaTime;
                        var currentPosition = movementInitialSourcePosition
                            + new Vector2(
                                Mathf.Sin(elapsed * Mathf.PI * 0.3f) * 18f,
                                Mathf.Sin(elapsed * Mathf.PI * 0.2f) * 10f);
                        var currentAngle = Mathf.Sin(elapsed * Mathf.PI * 0.15f) * 7f;
                        source.anchoredPosition = currentPosition;
                        source.localRotation = Quaternion.Euler(0f, 0f, currentAngle);
                        simulation.RefreshContainerGeometry(source);
                    }

                    simulation.Tick(UpdateDeltaTime);
                }

                if (containerMovementScenario)
                {
                    simulation.GetContainerInflowAmounts(currentContainerInflowAmounts);
                    for (var containerIndex = 0;
                        containerIndex < currentContainerInflowAmounts.Length;
                        containerIndex++)
                    {
                        frameInflow += Mathf.Max(
                            0f,
                            currentContainerInflowAmounts[containerIndex]
                                - previousContainerInflowAmounts[containerIndex]);
                    }

                    maximumFrameInflow = Mathf.Max(maximumFrameInflow, frameInflow);
                    totalPositiveInflow += frameInflow;
                    if (frameInflow > 0.001f)
                    {
                        framesWithPositiveInflow++;
                    }

                    Array.Copy(
                        currentContainerInflowAmounts,
                        previousContainerInflowAmounts,
                        currentContainerInflowAmounts.Length);
                }

                var drops = simulation.CaptureDropSnapshots();
                var escapedUnits = 0;
                var ownershipMismatches = 0;
                var frameUnits = 0;
                var frameMaximumSpeed = 0f;
                var trackedDropFound = false;
                foreach (var drop in drops)
                {
                    frameUnits += drop.Volume;
                    frameMaximumSpeed = Mathf.Max(frameMaximumSpeed, drop.Velocity.magnitude);
                    if (!simulation.ContainsContainer(1, drop.Position))
                    {
                        escapedUnits += drop.Volume;
                    }

                    if (drop.ContainerAssignment != 2)
                    {
                        ownershipMismatches += drop.Volume;
                    }

                    if (trackedDropScenario && drop.Id == trackedDropId)
                    {
                        trackedDropFound = true;
                        trackedDropInsideReceiver = simulation.ContainsContainer(0, drop.Position);
                        trackedDropOwner = drop.ContainerAssignment;
                        var sourceLocalPosition = GetSourceLocalPosition(root, source, drop.Position);
                        var frameMovement = Vector2.Distance(previousTrackedPosition, drop.Position);
                        var sourceRelativeDrift = Vector2.Distance(initialSourceOffset, sourceLocalPosition);
                        maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                        maximumSourceRelativeDrift = Mathf.Max(
                            maximumSourceRelativeDrift,
                            sourceRelativeDrift);
                        maximumTrackedSpeed = Mathf.Max(maximumTrackedSpeed, drop.Velocity.magnitude);
                        var wallClearance = funnelWallScenario
                            ? GetFunnelWallClearance(drop.Position, trackedDropRadius, funnelWallPoints)
                            : float.NaN;
                        if (funnelWallScenario)
                        {
                            minimumFunnelWallClearance = Mathf.Min(minimumFunnelWallClearance, wallClearance);
                            if (wallClearance <= funnelWallContactClearance)
                            {
                                funnelWallContactFrames++;
                            }
                        }

                        WriteLine(
                            $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s id={drop.Id} "
                            + $"insideReceiver={simulation.ContainsContainer(0, drop.Position)} "
                            + $"insideSource={simulation.ContainsContainer(1, drop.Position)} "
                            + $"owner={drop.ContainerAssignment} seedIndex={trackedDropIndex} "
                            + $"position=({drop.Position.x:F3},"
                            + $"{drop.Position.y:F3}) velocity=({drop.Velocity.x:F3},"
                            + $"{drop.Velocity.y:F3}) sourceLocal=({sourceLocalPosition.x:F3},"
                            + $"{sourceLocalPosition.y:F3}) frameMove={frameMovement:F3} "
                            + $"sourceDrift={sourceRelativeDrift:F3} "
                            + (containerMovementScenario ? $"positiveInflow={frameInflow:F3}ml " : string.Empty)
                            + (funnelWallScenario ? $"wallClearance={wallClearance:F3} " : string.Empty)
                            + "removed=false.");
                        trackedDropPosition = drop.Position;
                        trackedDropVelocity = drop.Velocity;
                        trackedSourceOffset = sourceLocalPosition;
                        previousTrackedPosition = drop.Position;
                    }
                }

                if (trackedDropScenario && !trackedDropFound)
                {
                    trackedDropRemoved = true;
                    WriteLine(
                        $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s id={trackedDropId} "
                        + $"insideReceiver=false insideSource=false owner=removed "
                        + $"position=({trackedDropPosition.x:F3},{trackedDropPosition.y:F3}) "
                        + $"velocity=({trackedDropVelocity.x:F3},{trackedDropVelocity.y:F3}) "
                        + $"sourceLocal=({trackedSourceOffset.x:F3},{trackedSourceOffset.y:F3}) "
                        + "frameMove=0.000 sourceDrift=0.000 "
                        + (funnelWallScenario ? "wallClearance=removed " : string.Empty)
                        + "removed=true.");
                }

                if (escapedUnits > 0)
                {
                    framesWithEscapedDrops++;
                    maximumEscapedUnits = Mathf.Max(maximumEscapedUnits, escapedUnits);
                }

                if (ownershipMismatches > 0)
                {
                    framesWithOwnershipMismatch++;
                }

                if (frameUnits != expectedUnits || simulation.Count != expectedUnits)
                {
                    framesWithUnitMismatch++;
                }

                if (frame >= SimulationFrames - SettlingWindowFrames)
                {
                    maximumSettlingWindowSpeed = Mathf.Max(
                        maximumSettlingWindowSpeed,
                        frameMaximumSpeed);
                }

                if (frame == SimulationFrames)
                {
                    finalMaximumSpeed = frameMaximumSpeed;
                }

                if (frame % SettlingWindowFrames == 0 || frame == SimulationFrames)
                {
                    WriteLine(
                        $"frame={frame} t={frame * UpdateDeltaTime:F1}s "
                        + $"units={frameUnits}/{expectedUnits:F0}, "
                        + $"particles={drops.Length}, escapedUnits={escapedUnits}, "
                        + $"maxSpeed={frameMaximumSpeed:F3}px/s.");
                }
            }

            WriteLine(
                $"Assertion summary: escapedFrames={framesWithEscapedDrops}, "
                + $"maxEscapedUnits={maximumEscapedUnits}, "
                + $"ownershipMismatchFrames={framesWithOwnershipMismatch}, "
                + $"unitMismatchFrames={framesWithUnitMismatch}, "
                + $"settlingWindowMaxSpeed={maximumSettlingWindowSpeed:F3}px/s, "
                + $"finalMaxSpeed={finalMaximumSpeed:F3}px/s.");
            if (trackedDropScenario)
            {
                WriteLine(
                    $"{(stationaryBottleScenario ? "Tracked-drop" : "Single-drop")} observed maxima: "
                    + $"frameMovement={maximumFrameMovement:F3}px/frame, "
                    + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                    + $"velocity={maximumTrackedSpeed:F3}px/s, removed={trackedDropRemoved}.");
            }
            if (funnelWallScenario)
            {
                WriteLine(
                    $"Funnel wall observations: minimumClearance={minimumFunnelWallClearance:F3}px "
                    + $"for drop radius={trackedDropRadius:F3}px, "
                    + $"contactThreshold={funnelWallContactClearance:F3}px, "
                    + $"contactFrames={funnelWallContactFrames}.");
                if (maximumFrameMovement > FunnelMaximumFrameMovement
                    || maximumSourceRelativeDrift > FunnelMaximumSourceRelativeDrift
                    || maximumTrackedSpeed > FunnelMaximumTrackedSpeed
                    || minimumFunnelWallClearance < funnelMinimumWallClearance
                    || funnelWallContactFrames == 0
                    || trackedDropRemoved
                    || !trackedDropInsideReceiver
                    || trackedDropOwner != 1)
                {
                    throw new InvalidOperationException(
                        "Funnel single-drop exceeded observed motion/collision bounds, missed the wall, "
                        + "or failed to settle in the receiver. "
                        + $"movement={maximumFrameMovement:F3}/{FunnelMaximumFrameMovement:F3}px/frame, "
                        + $"drift={maximumSourceRelativeDrift:F3}/{FunnelMaximumSourceRelativeDrift:F3}px, "
                        + $"speed={maximumTrackedSpeed:F3}/{FunnelMaximumTrackedSpeed:F3}px/s, "
                        + $"minimumClearance={minimumFunnelWallClearance:F3}/"
                        + $"{funnelMinimumWallClearance:F3}px, "
                        + $"contactFrames={funnelWallContactFrames}, removed={trackedDropRemoved}, "
                        + $"receiver={trackedDropInsideReceiver}, owner={trackedDropOwner}.");
                }
            }
            if (containerMovementScenario)
            {
                WriteLine(
                    $"Container movement inflow observations: maximumFrameMovement="
                    + $"{maximumFrameMovement:F3}px/frame, sourceRelativeDrift="
                    + $"{maximumSourceRelativeDrift:F3}px, maximumVelocity="
                    + $"{maximumTrackedSpeed:F3}px/s, maximumPositiveInflow="
                    + $"{maximumFrameInflow:F3}ml/frame, totalPositiveInflow="
                    + $"{totalPositiveInflow:F3}ml, positiveInflowFrames={framesWithPositiveInflow}.");
                if (maximumFrameInflow > 0.001f
                    || maximumFrameMovement > MovementMaximumFrameMovement
                    || maximumSourceRelativeDrift > MovementMaximumSourceRelativeDrift
                    || maximumTrackedSpeed > MovementMaximumTrackedSpeed)
                {
                    throw new InvalidOperationException(
                        "The container movement diagnostic exceeded its observed motion or inflow bounds: "
                        + $"frameMovement={maximumFrameMovement:F3}/{MovementMaximumFrameMovement:F3}px/frame, "
                        + $"sourceDrift={maximumSourceRelativeDrift:F3}/{MovementMaximumSourceRelativeDrift:F3}px, "
                        + $"velocity={maximumTrackedSpeed:F3}/{MovementMaximumTrackedSpeed:F3}px/s, "
                        + $"inflow={maximumFrameInflow:F3}ml/frame across {framesWithPositiveInflow} frames.");
                }
            }

            if ((!funnelWallScenario && framesWithEscapedDrops > 0)
                || (!funnelWallScenario && framesWithOwnershipMismatch > 0)
                || framesWithUnitMismatch > 0)
            {
                throw new InvalidOperationException(
                    "The simulation lost units or violated the container idle-scenario invariants.");
            }

            if (!singleDropScenario
                && !stationaryBottleScenario
                && (finalMaximumSpeed > MaximumSettledSpeed
                    || maximumSettlingWindowSpeed > MaximumSettledSpeed))
            {
                throw new InvalidOperationException(
                    $"Drops did not settle below {MaximumSettledSpeed:F1}px/s; "
                    + $"final={finalMaximumSpeed:F3}px/s, "
                    + $"last-second maximum={maximumSettlingWindowSpeed:F3}px/s.");
            }

            WriteLine(singleDropScenario
                ? "PASS: single-drop diagnostic completed; inspect observed movement metrics above."
                : stationaryBottleScenario
                    ? "PASS: stationary full-bottle diagnostic completed; inspect tracked-drop metrics above."
                    : "PASS: full water bottle retained all liquid and settled.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunGlowfruitCraftingScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath)
                || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException(
                    "Expected diagnostic-log and repository-root arguments.");
            }

            if (!Directory.Exists(repositoryRoot))
            {
                throw new DirectoryNotFoundException(
                    $"The repository root was not found: {repositoryRoot}");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet(
                    "default351-2000",
                    out var receiverBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("glow1", out var glowfruitBoundary)
                || !receiverBoundary.HasOpening
                || !glowfruitBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    "Generated default receiver or Glowfruit boundaries are missing their openings.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{GlowfruitCraftingScenario}' started at {DateTime.Now:O}.");

            var coffeeBoundary = GeneratedContainerBoundaryCatalog.TryGet(
                "coffee",
                out var foundCoffeeBoundary)
                ? foundCoffeeBoundary
                : throw new InvalidOperationException(
                    "Generated coffee reference boundary is missing.");
            var coffeeArea = EstimateArea(coffeeBoundary.WallCenterlinePoints);
            var receiverArea = EstimateArea(receiverBoundary.WallCenterlinePoints);
            var glowfruitArea = EstimateArea(glowfruitBoundary.WallCenterlinePoints);
            if (coffeeArea <= 0d || receiverArea <= 0d || glowfruitArea <= 0d)
            {
                throw new InvalidOperationException(
                    "Could not calculate Glowfruit fixture container areas.");
            }

            var viewportSize = new Vector2(1920f, 1080f);
            screenObject = new GameObject(
                "GlowfruitCraftingDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            var screenObjectChild = new GameObject(
                "GlowfruitCraftingDiagnosticsScreen",
                typeof(RectTransform));
            var screen = screenObjectChild.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject(
                "GlowfruitCraftingDiagnosticsRoot",
                typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var receiverSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(
                    repositoryRoot,
                    "resources",
                    "sprites",
                    "containers",
                    "default351-2000.png"));
            var glowfruitSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(
                    repositoryRoot,
                    "resources",
                    "sprites",
                    "containers",
                    "glow1.png"));
            var receiver = CreateContainer(root, "DefaultOutputContainer", receiverSpriteSize);
            var glowfruit = CreateContainer(root, "GlowfruitSource", glowfruitSpriteSize);
            var receiverCapacity = LiquidSimulation.GlowfruitDefaultReceiverCapacity;
            var sourceCapacity = LiquidSimulation.GlowfruitFruitContainerCapacity;
            var receiverScale = LiquidContainerLayout.TryGetAreaScaledScale(
                receiverCapacity,
                ReferenceCapacity,
                coffeeArea,
                receiverArea,
                out var calculatedReceiverScale)
                ? calculatedReceiverScale
                : throw new InvalidOperationException(
                    "Could not calculate the default receiver fixture scale.");
            var glowfruitScale = LiquidContainerLayout.TryGetAreaScaledScale(
                sourceCapacity,
                ReferenceCapacity,
                coffeeArea,
                glowfruitArea,
                out var calculatedGlowfruitScale)
                ? calculatedGlowfruitScale
                : throw new InvalidOperationException(
                    "Could not calculate the Glowfruit fixture scale.");
            receiver.localScale = Vector3.one * receiverScale;
            glowfruit.localScale = Vector3.one * glowfruitScale;
            LiquidContainerLayout.PositionGlowfruitCraftContainers(
                receiver,
                new[] { glowfruit },
                new System.Random(1));
            root.localScale = Vector3.one
                * LiquidContainerLayout.GetFitScale(screen, root, receiver, glowfruit);

            var liquidId =
                $"{LiquidDensityCatalog.GlowfruitBiochemSimulationLiquidPrefix}0";
            var biochem = new[]
            {
                new LiquidProfileEntry(
                    liquidId,
                    0f,
                    new Color32(179, 255, 37, 255))
            };
            var simulation = new LiquidSimulation(
                root,
                new[]
                {
                    new LiquidSimulationContainerSetup(
                        receiver,
                        receiverBoundary.WallCenterlinePoints,
                        receiverCapacity,
                        Array.Empty<LiquidProfileEntry>(),
                        receiverBoundary.OpeningWidth,
                        receiverBoundary.OpeningPosition
                            + Vector2.left * (receiverBoundary.OpeningWidth * 0.5f),
                        receiverBoundary.OpeningPosition
                            + Vector2.right * (receiverBoundary.OpeningWidth * 0.5f),
                        receiverBoundary.InnerWallPoints),
                    new LiquidSimulationContainerSetup(
                        glowfruit,
                        glowfruitBoundary.WallCenterlinePoints,
                        sourceCapacity,
                        Array.Empty<LiquidProfileEntry>(),
                        glowfruitBoundary.OpeningWidth,
                        glowfruitBoundary.OpeningPosition
                            + Vector2.left * (glowfruitBoundary.OpeningWidth * 0.5f),
                        glowfruitBoundary.OpeningPosition
                            + Vector2.right * (glowfruitBoundary.OpeningWidth * 0.5f),
                        glowfruitBoundary.InnerWallPoints,
                        biochem)
                },
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);
            simulation.SetDropRadiusMultiplier(
                LiquidSimulation.GlowfruitDropRadiusMultiplier);
            var dropIds = new int[GlowfruitCraftingDropCount];
            var previousPositions = new Vector2[GlowfruitCraftingDropCount];
            var previousVelocities = new Vector2[GlowfruitCraftingDropCount];
            var previousSourceLocalPositions = new Vector2[GlowfruitCraftingDropCount];
            var initialSourceLocalPositions = new Vector2[GlowfruitCraftingDropCount];
            var lastSnapshots = new LiquidDropSnapshot[GlowfruitCraftingDropCount];
            var maximumFrameMovements = new float[GlowfruitCraftingDropCount];
            var maximumSourceRelativeDrifts = new float[GlowfruitCraftingDropCount];
            var maximumVelocities = new float[GlowfruitCraftingDropCount];
            var maximumSettledSpeeds = new float[GlowfruitCraftingDropCount];
            var uncontainedFrames = new int[GlowfruitCraftingDropCount];
            var spawnTimes = new float[GlowfruitCraftingDropCount];
            var dropRemoved = new bool[GlowfruitCraftingDropCount];
            var finalDropFound = new bool[GlowfruitCraftingDropCount];
            var framesWithUnitMismatch = 0;
            var spawnedDrops = 0;
            var elapsedSequenceSeconds = 0f;
            var sequenceFinished = false;
            var traceFrames = GlowfruitCraftingTraceDurationSeconds * GameUpdatesPerSecond;
            WriteLine(
                $"Fixture: no existing output-container case; default output "
                + $"{receiverCapacity:F0}ml (default351-2000), "
                + $"Glowfruit source {sourceCapacity:F0}ml, "
                + $"liquidId={liquidId}, {GlowfruitCraftingDropCount} drops over "
                + $"{GlowfruitCraftingSequenceDurationSeconds:F1}s, "
                + $"spawnHeight={GlowfruitDropSpawnHeightFraction:F2}, "
                + $"sourceIgnore={GlowfruitDropIgnoreSourceSeconds:F2}s, "
                + $"dropRadiusMultiplier={LiquidSimulation.GlowfruitDropRadiusMultiplier:F2}, "
                + $"layoutViewport={viewportSize.x:F0}x{viewportSize.y:F0}, "
                + $"rootScale={root.lossyScale.x:F3}, headlessPhysicsOnly=true, "
                + $"traceDuration={traceFrames * UpdateDeltaTime:F1}s.");

            for (var frame = 0; frame <= traceFrames; frame++)
            {
                if (frame > 0)
                {
                    if (!sequenceFinished)
                    {
                        elapsedSequenceSeconds = Mathf.Min(
                            GlowfruitCraftingSequenceDurationSeconds,
                            elapsedSequenceSeconds + UpdateDeltaTime);
                        var dropsDue = elapsedSequenceSeconds
                                >= GlowfruitCraftingSequenceDurationSeconds
                            ? GlowfruitCraftingDropCount
                            : 1 + Mathf.FloorToInt(
                                elapsedSequenceSeconds
                                    * (GlowfruitCraftingDropCount - 1)
                                    / GlowfruitCraftingSequenceDurationSeconds);
                        while (spawnedDrops < dropsDue)
                        {
                            if (!simulation.TrySpawnLiquidDropInLowerHeight(
                                    1,
                                    liquidId,
                                    GlowfruitCraftingDropMilliliters,
                                    GlowfruitDropSpawnHeightFraction,
                                    GlowfruitDropIgnoreSourceSeconds))
                            {
                                break;
                            }

                            var currentDrops = simulation.CaptureDropSnapshots();
                            var foundNewDrop = false;
                            var newDrop = default(LiquidDropSnapshot);
                            foreach (var drop in currentDrops)
                            {
                                var alreadyTracked = false;
                                for (var trackedIndex = 0;
                                    trackedIndex < spawnedDrops;
                                    trackedIndex++)
                                {
                                    if (dropIds[trackedIndex] == drop.Id)
                                    {
                                        alreadyTracked = true;
                                        break;
                                    }
                                }

                                if (!alreadyTracked)
                                {
                                    newDrop = drop;
                                    foundNewDrop = true;
                                    break;
                                }
                            }

                            if (!foundNewDrop
                                || newDrop.Volume != GlowfruitCraftingDropMilliliters
                                || newDrop.ContainerAssignment != 2
                                || newDrop.ContainerMemberships != 2)
                            {
                                throw new InvalidOperationException(
                                    "The Glowfruit crafting sequence did not create a new "
                                    + "source-owned 2 ml drop.");
                            }

                            dropIds[spawnedDrops] = newDrop.Id;
                            previousPositions[spawnedDrops] = newDrop.Position;
                            previousVelocities[spawnedDrops] = newDrop.Velocity;
                            previousSourceLocalPositions[spawnedDrops] =
                                GetSourceLocalPosition(root, glowfruit, newDrop.Position);
                            initialSourceLocalPositions[spawnedDrops] =
                                previousSourceLocalPositions[spawnedDrops];
                            lastSnapshots[spawnedDrops] = newDrop;
                            spawnTimes[spawnedDrops] = elapsedSequenceSeconds;
                            finalDropFound[spawnedDrops] = true;
                            var physicsRadius =
                                simulation.GetDropRadiusForDiagnostics(newDrop.Id);
                            WriteLine(
                                $"spawned ordinal={spawnedDrops + 1} id={newDrop.Id} "
                                + $"t={elapsedSequenceSeconds:F3}s "
                                + $"x={newDrop.Position.x:F3} y={newDrop.Position.y:F3} "
                                + $"physicsRadiusRootUnits={physicsRadius:F3} "
                                + $"physicsDiameterRootUnits={physicsRadius * 2f:F3} "
                                + $"owner={newDrop.ContainerAssignment} "
                                + $"membership={newDrop.ContainerMemberships}.");
                            spawnedDrops++;
                        }

                        if (elapsedSequenceSeconds >= GlowfruitCraftingSequenceDurationSeconds)
                        {
                            sequenceFinished = true;
                            if (spawnedDrops < GlowfruitCraftingDropCount)
                            {
                                WriteLine(
                                    $"WARNING: Glowfruit sequence ended after spawning "
                                    + $"{spawnedDrops * GlowfruitCraftingDropMilliliters} of "
                                    + $"{GlowfruitCraftingTotalMilliliters} ml.");
                            }
                        }
                    }

                    simulation.Tick(UpdateDeltaTime);
                }

                var currentFrameDrops = simulation.CaptureDropSnapshots();
                for (var trackedIndex = 0; trackedIndex < spawnedDrops; trackedIndex++)
                {
                    var dropFound = false;
                    var snapshot = default(LiquidDropSnapshot);
                    foreach (var drop in currentFrameDrops)
                    {
                        if (drop.Id == dropIds[trackedIndex])
                        {
                            snapshot = drop;
                            dropFound = true;
                            break;
                        }
                    }

                    var frameMovement = 0f;
                    var sourceRelativeDrift = 0f;
                    var sourceLocalPosition = previousSourceLocalPositions[trackedIndex];
                    var insideReceiver = false;
                    var insideGlowfruit = false;
                    if (dropFound)
                    {
                        frameMovement = Vector2.Distance(
                            previousPositions[trackedIndex],
                            snapshot.Position);
                        insideReceiver = simulation.ContainsContainer(0, snapshot.Position);
                        insideGlowfruit = simulation.ContainsContainer(1, snapshot.Position);
                        sourceLocalPosition = GetSourceLocalPosition(
                            root,
                            glowfruit,
                            snapshot.Position);
                        sourceRelativeDrift = Vector2.Distance(
                            initialSourceLocalPositions[trackedIndex],
                            sourceLocalPosition);
                        maximumFrameMovements[trackedIndex] = Mathf.Max(
                            maximumFrameMovements[trackedIndex],
                            frameMovement);
                        maximumSourceRelativeDrifts[trackedIndex] = Mathf.Max(
                            maximumSourceRelativeDrifts[trackedIndex],
                            sourceRelativeDrift);
                        maximumVelocities[trackedIndex] = Mathf.Max(
                            maximumVelocities[trackedIndex],
                            snapshot.Velocity.magnitude);
                        if (!insideReceiver && !insideGlowfruit)
                        {
                            uncontainedFrames[trackedIndex]++;
                        }

                        if (frame >= traceFrames - GameUpdatesPerSecond)
                        {
                            maximumSettledSpeeds[trackedIndex] = Mathf.Max(
                                maximumSettledSpeeds[trackedIndex],
                                snapshot.Velocity.magnitude);
                        }

                        previousPositions[trackedIndex] = snapshot.Position;
                        previousVelocities[trackedIndex] = snapshot.Velocity;
                        previousSourceLocalPositions[trackedIndex] = sourceLocalPosition;
                        lastSnapshots[trackedIndex] = snapshot;
                        finalDropFound[trackedIndex] = true;
                    }
                    else
                    {
                        dropRemoved[trackedIndex] = true;
                        finalDropFound[trackedIndex] = false;
                    }

                    WriteLine(
                        $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                        + $"ordinal={trackedIndex + 1} id={dropIds[trackedIndex]} "
                        + $"x={previousPositions[trackedIndex].x:F3} "
                        + $"y={previousPositions[trackedIndex].y:F3} "
                        + $"membership={(dropFound ? snapshot.ContainerMemberships.ToString() : "removed")} "
                        + $"insideReceiver={insideReceiver} insideGlowfruit={insideGlowfruit} "
                        + $"owner={(dropFound ? snapshot.ContainerAssignment.ToString() : "removed")} "
                        + $"velocity=({previousVelocities[trackedIndex].x:F3},"
                        + $"{previousVelocities[trackedIndex].y:F3}) "
                        + $"sourceLocal=({sourceLocalPosition.x:F3},{sourceLocalPosition.y:F3}) "
                        + $"frameMove={frameMovement:F3} sourceDrift={sourceRelativeDrift:F3} "
                        + $"units={simulation.Count} removed={!dropFound}.");
                }

                if (simulation.Count
                    != spawnedDrops * GlowfruitCraftingDropMilliliters)
                {
                    framesWithUnitMismatch++;
                }
            }

            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = 0f;
            var maximumSettledSpeed = 0f;
            var maximumUncontainedFrames = 0;
            var removedDrops = 0;
            for (var trackedIndex = 0; trackedIndex < spawnedDrops; trackedIndex++)
            {
                maximumFrameMovement = Mathf.Max(
                    maximumFrameMovement,
                    maximumFrameMovements[trackedIndex]);
                maximumSourceRelativeDrift = Mathf.Max(
                    maximumSourceRelativeDrift,
                    maximumSourceRelativeDrifts[trackedIndex]);
                maximumVelocity = Mathf.Max(
                    maximumVelocity,
                    maximumVelocities[trackedIndex]);
                maximumSettledSpeed = Mathf.Max(
                    maximumSettledSpeed,
                    maximumSettledSpeeds[trackedIndex]);
                maximumUncontainedFrames = Mathf.Max(
                    maximumUncontainedFrames,
                    uncontainedFrames[trackedIndex]);
                if (dropRemoved[trackedIndex])
                {
                    removedDrops++;
                }

                WriteLine(
                    $"dropResult ordinal={trackedIndex + 1} id={dropIds[trackedIndex]} "
                    + $"spawnTime={spawnTimes[trackedIndex]:F3}s "
                    + $"y={previousPositions[trackedIndex].y:F3} "
                    + $"owner={(finalDropFound[trackedIndex] ? lastSnapshots[trackedIndex].ContainerAssignment.ToString() : "removed")} "
                    + $"membership={(finalDropFound[trackedIndex] ? lastSnapshots[trackedIndex].ContainerMemberships.ToString() : "removed")} "
                    + $"maxFrameMovement={maximumFrameMovements[trackedIndex]:F3}root-units/frame "
                    + $"maxSourceDrift={maximumSourceRelativeDrifts[trackedIndex]:F3}root-units "
                    + $"maxVelocity={maximumVelocities[trackedIndex]:F3}root-units/s "
                    + $"settledWindowVelocity={maximumSettledSpeeds[trackedIndex]:F3}root-units/s "
                    + $"uncontainedFrames={uncontainedFrames[trackedIndex]} "
                    + $"removed={dropRemoved[trackedIndex]}.");
            }

            WriteLine(
                $"Glowfruit crafting observed maxima: spawned={spawnedDrops}/"
                + $"{GlowfruitCraftingDropCount} drops, frameMovement="
                + $"{maximumFrameMovement:F3}root-units/frame, "
                + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}root-units, "
                + $"velocity={maximumVelocity:F3}root-units/s, settledWindowVelocity="
                + $"{maximumSettledSpeed:F3}root-units/s, maxUncontainedFrames="
                + $"{maximumUncontainedFrames}, unitMismatchFrames={framesWithUnitMismatch}, "
                + $"removedDrops={removedDrops}.");
            var finalContainerAmounts = new float[2];
            simulation.GetContainerLiquidAmounts(finalContainerAmounts);
            var failedDropCount = 0;
            for (var trackedIndex = 0; trackedIndex < spawnedDrops; trackedIndex++)
            {
                var snapshot = lastSnapshots[trackedIndex];
                var insideReceiver = finalDropFound[trackedIndex]
                    && simulation.ContainsContainer(0, snapshot.Position);
                if (!finalDropFound[trackedIndex]
                    || dropRemoved[trackedIndex]
                    || !insideReceiver
                    || snapshot.ContainerAssignment != 1
                    || (snapshot.ContainerMemberships & 1) == 0)
                {
                    failedDropCount++;
                }
            }

            WriteLine(
                $"Final outcome: spawned="
                + $"{spawnedDrops * GlowfruitCraftingDropMilliliters}ml, "
                + $"receiver={finalContainerAmounts[0]:F3}ml, "
                + $"glowfruit={finalContainerAmounts[1]:F3}ml, "
                + $"dropsNotReceiverOwned={failedDropCount}, removedDrops={removedDrops}.");
            if (spawnedDrops != GlowfruitCraftingDropCount
                || !sequenceFinished
                || simulation.Count != GlowfruitCraftingTotalMilliliters
                || framesWithUnitMismatch > 0
                || removedDrops > 0
                || failedDropCount > 0
                || Mathf.Abs(finalContainerAmounts[0] - GlowfruitCraftingTotalMilliliters) > 0.001f
                || Mathf.Abs(finalContainerAmounts[1]) > 0.001f)
            {
                throw new InvalidOperationException(
                    "Glowfruit crafting failed to spawn and retain ten conserved milliliters "
                    + $"in the receiver: spawnedDrops={spawnedDrops}/{GlowfruitCraftingDropCount}, "
                    + $"unitMismatchFrames={framesWithUnitMismatch}, removedDrops={removedDrops}, "
                    + $"dropsNotReceiverOwned={failedDropCount}, "
                    + $"finalReceiver={finalContainerAmounts[0]:F3}ml, "
                    + $"finalSource={finalContainerAmounts[1]:F3}ml.");
            }

            WriteLine(
                "PASS: the Glowfruit crafting sequence spawned 10 ml; every drop's Y position "
                + "was traced and all liquid settled in the receiver.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunWaterOilDensitySwapVelocityScenario(string scenario)
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath)
                || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException(
                    "Expected diagnostic-log and repository-root arguments.");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                || !referenceBoundary.HasOpening
                || !bottleBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    "Generated coffee or water-bottle boundaries are missing.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = false
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Scenario '{scenario}' started at {DateTime.Now:O}.");

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || bottleArea <= 0d)
            {
                throw new InvalidOperationException(
                    "Could not calculate gameplay container areas.");
            }

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException(
                    $"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject("WaterOilSwapDiagnosticsCanvas", typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject(
                    "WaterOilSwapDiagnosticsScreen",
                    typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject(
                    "WaterOilSwapDiagnosticsRoot",
                    typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var coffeeSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "coffee.png"));
            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
            var receiver = CreateContainer(root, "EmptyCoffeeReceiver", coffeeSpriteSize);
            var bottle = CreateContainer(root, "WaterOilBottle", bottleSpriteSize);
            var receiverScale = LiquidContainerLayout.TryGetAreaScaledScale(
                ReferenceCapacity,
                ReferenceCapacity,
                referenceArea,
                referenceArea,
                out var calculatedReceiverScale)
                ? calculatedReceiverScale
                : throw new InvalidOperationException(
                    "Could not calculate the coffee receiver scale.");
            var bottleScale = LiquidContainerLayout.TryGetAreaScaledScale(
                WaterBottleCapacity,
                ReferenceCapacity,
                referenceArea,
                bottleArea,
                out var calculatedBottleScale)
                ? calculatedBottleScale
                : throw new InvalidOperationException(
                    "Could not calculate the water-bottle scale.");
            receiver.localScale = Vector3.one * receiverScale;
            bottle.localScale = Vector3.one * bottleScale;
            receiver.localRotation = Quaternion.identity;
            bottle.localRotation = Quaternion.identity;
            LiquidContainerLayout.PositionContainersSideBySide(
                receiver,
                referenceBoundary.OpeningPosition,
                bottle,
                bottleBoundary.OpeningPosition);
            root.localScale = Vector3.one
                * LiquidContainerLayout.GetFitScale(screen, root, receiver, bottle);

            const float waterAmount = 50f;
            const float oilAmount = 50f;
            const float totalAmount = waterAmount + oilAmount;
            var bottleLiquids = new[]
            {
                new LiquidProfileEntry("water", waterAmount, new Color(0.16f, 0.5f, 0.95f)),
                new LiquidProfileEntry("oil", oilAmount, new Color(0.82f, 0.68f, 0.24f))
            };
            var simulation = new LiquidSimulation(
                root,
                receiver,
                referenceBoundary.WallCenterlinePoints,
                ReferenceCapacity,
                bottle,
                bottleBoundary.WallCenterlinePoints,
                WaterBottleCapacity,
                0f,
                totalAmount,
                Array.Empty<LiquidProfileEntry>(),
                bottleLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true,
                firstOpeningWidth: referenceBoundary.OpeningWidth,
                secondOpeningWidth: bottleBoundary.OpeningWidth,
                firstOpeningLeft: referenceBoundary.OpeningPosition
                    + Vector2.left * (referenceBoundary.OpeningWidth * 0.5f),
                firstOpeningRight: referenceBoundary.OpeningPosition
                    + Vector2.right * (referenceBoundary.OpeningWidth * 0.5f),
                secondOpeningLeft: bottleBoundary.OpeningPosition
                    + Vector2.left * (bottleBoundary.OpeningWidth * 0.5f),
                secondOpeningRight: bottleBoundary.OpeningPosition
                    + Vector2.right * (bottleBoundary.OpeningWidth * 0.5f));
            simulation.ConfigureForMinigame(false);

            if (simulation.GetInitialContainerDropCount(0) != 0
                || simulation.GetInitialContainerDropCount(1) != totalAmount
                || simulation.Count != totalAmount)
            {
                throw new InvalidOperationException(
                    $"Fixture seeded {simulation.Count} units; expected {totalAmount:F0} "
                    + "units in the bottle and none in the receiver.");
            }

            var initialAmounts = new float[2 * simulation.LiquidTypeBufferLength];
            simulation.GetInitialSimulatedLiquidAmounts(initialAmounts);
            var initialWater = 0f;
            var initialOil = 0f;
            for (var type = 0; type < simulation.LiquidTypeCount; type++)
            {
                var liquidId = simulation.GetLiquidId(type);
                var amount = initialAmounts[simulation.LiquidTypeBufferLength + type];
                if (liquidId == "water")
                {
                    initialWater += amount;
                }
                else if (liquidId == "oil")
                {
                    initialOil += amount;
                }
            }

            if (Mathf.Abs(initialWater - waterAmount) > 0.01f
                || Mathf.Abs(initialOil - oilAmount) > 0.01f)
            {
                throw new InvalidOperationException(
                    $"Fixture composition was water={initialWater:F3}ml, "
                    + $"oil={initialOil:F3}ml; expected 50ml each.");
            }

            const int fixtureSettleSeconds = 3;
            for (var frame = 0; frame < fixtureSettleSeconds * GameUpdatesPerSecond; frame++)
            {
                simulation.Tick(UpdateDeltaTime);
            }

            var initialDrops = simulation.CaptureDropSnapshots();
            var lowDensityDrop = default(LiquidDropSnapshot);
            var highDensityDrop = default(LiquidDropSnapshot);
            var lowDensity = 0f;
            var highDensity = 0f;
            var matchedOffset = Vector2.zero;
            var bestOffsetDistanceSquared = float.PositiveInfinity;
            foreach (var firstDrop in initialDrops)
            {
                if (firstDrop.ContainerAssignment != 2)
                {
                    continue;
                }

                var firstDensity = simulation.GetDropDensityForDiagnostics(firstDrop.Id);
                foreach (var secondDrop in initialDrops)
                {
                    if (firstDrop.Id == secondDrop.Id
                        || secondDrop.ContainerAssignment != 2
                        || firstDrop.Volume != secondDrop.Volume)
                    {
                        continue;
                    }

                    var secondDensity =
                        simulation.GetDropDensityForDiagnostics(secondDrop.Id);
                    var highDrop = firstDensity > secondDensity ? firstDrop : secondDrop;
                    var lowDrop = firstDensity > secondDensity ? secondDrop : firstDrop;
                    var pairHighDensity = Mathf.Max(firstDensity, secondDensity);
                    var pairLowDensity = Mathf.Min(firstDensity, secondDensity);
                    if (pairHighDensity - pairLowDensity <= 0.005f
                        || highDrop.Position.y >= lowDrop.Position.y)
                    {
                        continue;
                    }

                    var radius = simulation.GetDropRadiusForDiagnostics(lowDrop.Id);
                    var difference = highDrop.Position - lowDrop.Position;
                    var targetOffsets = new[]
                    {
                        new Vector2(0f, -radius * 2f),
                        new Vector2(-radius, -radius * 1.7320508f),
                        new Vector2(radius, -radius * 1.7320508f)
                    };
                    foreach (var offset in targetOffsets)
                    {
                        var offsetDistanceSquared = (difference - offset).sqrMagnitude;
                        if (offsetDistanceSquared > radius * radius * 0.85f * 0.85f
                            || offsetDistanceSquared >= bestOffsetDistanceSquared)
                        {
                            continue;
                        }

                        lowDensityDrop = lowDrop;
                        highDensityDrop = highDrop;
                        lowDensity = pairLowDensity;
                        highDensity = pairHighDensity;
                        matchedOffset = offset;
                        bestOffsetDistanceSquared = offsetDistanceSquared;
                    }
                }
            }

            if (lowDensityDrop.Id == 0
                || !simulation.ContainsContainer(1, lowDensityDrop.Position)
                || !simulation.ContainsContainer(1, highDensityDrop.Position))
            {
                throw new InvalidOperationException(
                    "Could not find same-volume, adjacent water/oil drops inside the bottle.");
            }

            if (!simulation.SwapDropLiquidsForDiagnostics(
                    lowDensityDrop.Id,
                    highDensityDrop.Id))
            {
                throw new InvalidOperationException(
                    "Could not exchange the selected water/oil compositions.");
            }

            (lowDensityDrop, highDensityDrop) = (highDensityDrop, lowDensityDrop);
            matchedOffset = -matchedOffset;
            var lowStart = lowDensityDrop.Position;
            var highStart = highDensityDrop.Position;
            var densityDifference = highDensity - lowDensity;
            var densityFactor = Mathf.Clamp01(densityDifference / 0.5f);
            var radiusForPair = simulation.GetDropRadiusForDiagnostics(lowDensityDrop.Id);
            var expectedSwapSpeed = Mathf.Lerp(60f, 300f, densityFactor)
                * radiusForPair / LiquidSimulation.DefaultDropRadius;
            WriteLine(
                $"Fixture: bottle={totalAmount:F0}ml, water={waterAmount:F0}ml, "
                + $"oil={oilAmount:F0}ml; inverted pair lowId={lowDensityDrop.Id} "
                + $"density={lowDensity:F4} at ({lowStart.x:F3},{lowStart.y:F3}), "
                + $"highId={highDensityDrop.Id} density={highDensity:F4} "
                + $"at ({highStart.x:F3},{highStart.y:F3}), volume={lowDensityDrop.Volume}ml, "
                + $"composition swap after {fixtureSettleSeconds}s settling, "
                + $"pair offset=({matchedOffset.x:F3},{matchedOffset.y:F3}).");
            WriteLine(
                $"Expected swap-speed source: densityDifference={densityDifference:F4}, "
                + $"densityFactor=clamp01(difference/0.5)={densityFactor:F4}, "
                + $"radius={radiusForPair:F3}, referenceRadius={LiquidSimulation.DefaultDropRadius:F3}, "
                + $"expectedSwapSpeed=lerp(60,300,factor)*radius/reference="
                + $"{expectedSwapSpeed:F3} units/s.");

            var trackedIds = new[] { lowDensityDrop.Id, highDensityDrop.Id };
            var cancellationCountAtTraceStart =
                simulation.GetDensitySwapCancellationCountForDiagnostics();
            var swapCollisionCountAtTraceStart =
                simulation.GetDensitySwapCollisionCountForDiagnostics();
            var previousPositions = new Dictionary<int, Vector2>();
            var previousVisualPositions = new Dictionary<int, Vector2>();
            var previousVisualChangeFrames = new Dictionary<int, int>();
            var initialSourceOffsets = new Dictionary<int, Vector2>();
            foreach (var drop in simulation.CaptureDropSnapshots())
            {
                var localPosition = GetSourceLocalPosition(root, bottle, drop.Position);
                previousPositions[drop.Id] = drop.Position;
                previousVisualPositions[drop.Id] = drop.Position;
                previousVisualChangeFrames[drop.Id] = 0;
                initialSourceOffsets[drop.Id] = localPosition;
            }

            const int durationSeconds = 16;
            var totalFrames = durationSeconds * GameUpdatesPerSecond;
            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumPhysicsVelocity = 0f;
            var maximumActiveSwapPhysicsVelocity = 0f;
            var maximumPostSwapPhysicsVelocity = 0f;
            var maximumActiveSwapPositionMovement = 0f;
            var maximumVisualVelocity = 0f;
            var maximumActiveSwapVisualVelocity = 0f;
            var maximumObservedSwapSpeed = 0f;
            var activeSwapFrames = 0;
            var completedSwapCount = 0;
            var trackedSwapCompleted = false;
            var previousSwapActive = new Dictionary<int, bool>();
            var removedDropIds = new HashSet<int>();

            for (var frame = 0; frame <= totalFrames; frame++)
            {
                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var currentDrops = new Dictionary<int, LiquidDropSnapshot>();
                foreach (var drop in simulation.CaptureDropSnapshots())
                {
                    currentDrops[drop.Id] = drop;
                }

                var anyActive = false;
                foreach (var dropId in trackedIds)
                {
                    if (!currentDrops.TryGetValue(dropId, out var drop))
                    {
                        removedDropIds.Add(dropId);
                        WriteLine(
                            $"frame={frame:D3} t={frame * UpdateDeltaTime:F3}s "
                            + $"dropId={dropId} removed=true.");
                        continue;
                    }

                    if (!simulation.TryGetDensitySwapDiagnostics(
                            dropId,
                            out var swapActive,
                            out var swapPartnerId,
                            out var progress,
                            out var swapSpeed,
                            out var visualPosition))
                    {
                        throw new InvalidOperationException(
                            $"Could not read swap diagnostics for drop {dropId}.");
                    }

                    var sourceLocal = GetSourceLocalPosition(root, bottle, drop.Position);
                    var frameMovement = Vector2.Distance(
                        previousPositions[dropId],
                        drop.Position);
                    var sourceRelativeDrift = Vector2.Distance(
                        initialSourceOffsets[dropId],
                        sourceLocal);
                    var visualMovement = Vector2.Distance(
                        previousVisualPositions[dropId],
                        visualPosition);
                    var framesSinceVisualChange =
                        frame - previousVisualChangeFrames[dropId];
                    var visualVelocity = visualMovement > 0.0001f
                        && framesSinceVisualChange > 0
                        ? visualMovement
                            / (framesSinceVisualChange * UpdateDeltaTime)
                        : 0f;
                    var physicsVelocity = drop.Velocity.magnitude;
                    var wasActive = previousSwapActive.TryGetValue(dropId, out var activeBefore)
                        && activeBefore;
                    if (wasActive && !swapActive)
                    {
                        trackedSwapCompleted = true;
                    }

                    if (wasActive && swapActive)
                    {
                        maximumActiveSwapPositionMovement = Mathf.Max(
                            maximumActiveSwapPositionMovement,
                            frameMovement);
                        if (frameMovement > 0.0001f)
                        {
                            throw new InvalidOperationException(
                                $"Swap drop {dropId} moved {frameMovement:F3} units while its "
                                + "swap remained active.");
                        }
                    }

                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceRelativeDrift = Mathf.Max(
                        maximumSourceRelativeDrift,
                        sourceRelativeDrift);
                    maximumPhysicsVelocity = Mathf.Max(maximumPhysicsVelocity, physicsVelocity);
                    maximumVisualVelocity = Mathf.Max(maximumVisualVelocity, visualVelocity);
                    maximumObservedSwapSpeed = Mathf.Max(maximumObservedSwapSpeed, swapSpeed);
                    if (swapActive)
                    {
                        maximumActiveSwapPhysicsVelocity = Mathf.Max(
                            maximumActiveSwapPhysicsVelocity,
                            physicsVelocity);
                        maximumActiveSwapVisualVelocity = Mathf.Max(
                            maximumActiveSwapVisualVelocity,
                            visualVelocity);
                    }
                    else if (trackedSwapCompleted)
                    {
                        maximumPostSwapPhysicsVelocity = Mathf.Max(
                            maximumPostSwapPhysicsVelocity,
                            physicsVelocity);
                    }

                    anyActive |= swapActive;

                    if (wasActive && !swapActive)
                    {
                        if (dropId == trackedIds[0])
                        {
                            completedSwapCount++;
                        }
                    }

                    if (!wasActive && swapActive)
                    {
                        if (swapPartnerId == 0)
                        {
                            throw new InvalidOperationException(
                                $"Could not identify swap partner for drop {dropId}.");
                        }

                        if (dropId == trackedIds[0] && swapPartnerId != trackedIds[1])
                        {
                            WriteLine(
                                $"Tracked swap pair resolved: selected lowId={trackedIds[0]}, "
                                + $"selected highId={trackedIds[1]}, actual partnerId={swapPartnerId}.");
                            trackedIds[1] = swapPartnerId;
                            if (!currentDrops.ContainsKey(swapPartnerId))
                            {
                                throw new InvalidOperationException(
                                    $"Could not capture swap partner {swapPartnerId}.");
                            }
                        }
                    }

                    previousSwapActive[dropId] = swapActive;
                    WriteLine(
                        $"frame={frame:D3} t={frame * UpdateDeltaTime:F3}s "
                        + $"dropId={dropId} membership=0x{drop.ContainerMemberships:X2} "
                        + $"accountingOwner={drop.ContainerAssignment} volume={drop.Volume}ml "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"speed={physicsVelocity:F3} frameMovement={frameMovement:F3} "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + $"sourceDrift={sourceRelativeDrift:F3} removed=false "
                        + $"swapActive={swapActive} progress={progress:F4} "
                        + $"swapPartnerId={swapPartnerId} swapSpeed={swapSpeed:F3} visualPosition="
                        + $"({visualPosition.x:F3},{visualPosition.y:F3}) "
                        + $"visualSpeed={visualVelocity:F3} composition='{drop.Composition}'.");
                    previousPositions[dropId] = drop.Position;
                    if (visualMovement > 0.0001f)
                    {
                        previousVisualPositions[dropId] = visualPosition;
                        previousVisualChangeFrames[dropId] = frame;
                    }
                }

                if (anyActive)
                {
                    activeSwapFrames++;
                }
            }

            WriteLine(
                $"Observed maxima over {durationSeconds}s: frameMovement={maximumFrameMovement:F3}, "
                + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}, "
                + $"physicsVelocity={maximumPhysicsVelocity:F3}, "
                + $"activeSwapPhysicsVelocity={maximumActiveSwapPhysicsVelocity:F3}, "
                + $"postSwapPhysicsVelocity={maximumPostSwapPhysicsVelocity:F3}, "
                + $"activeSwapPositionMovement={maximumActiveSwapPositionMovement:F3}, "
                + $"visualVelocity={maximumVisualVelocity:F3}, "
                + $"activeSwapVisualVelocity={maximumActiveSwapVisualVelocity:F3}, "
                + $"swapSpeed={maximumObservedSwapSpeed:F3}; "
                + $"activeSwapFrames={activeSwapFrames}, completedSwapTransitions={completedSwapCount}, "
                + $"cancelledSwaps="
                + $"{simulation.GetDensitySwapCancellationCountForDiagnostics() - cancellationCountAtTraceStart}, "
                + $"collisionsWithSwapDrops="
                + $"{simulation.GetDensitySwapCollisionCountForDiagnostics() - swapCollisionCountAtTraceStart}, "
                + $"removedTrackedDrops={removedDropIds.Count}.");

            var finalAmounts = new float[2 * simulation.LiquidTypeBufferLength];
            simulation.GetFinalSimulatedLiquidAmounts(finalAmounts);
            var finalWater = 0f;
            var finalOil = 0f;
            for (var type = 0; type < simulation.LiquidTypeCount; type++)
            {
                var liquidId = simulation.GetLiquidId(type);
                var amount = finalAmounts[simulation.LiquidTypeBufferLength + type];
                if (liquidId == "water")
                {
                    finalWater += amount;
                }
                else if (liquidId == "oil")
                {
                    finalOil += amount;
                }
            }

            if (activeSwapFrames == 0
                || completedSwapCount == 0
                || simulation.GetDensitySwapCollisionCountForDiagnostics()
                    == swapCollisionCountAtTraceStart
                || simulation.GetDensitySwapCancellationCountForDiagnostics()
                    != cancellationCountAtTraceStart
                || removedDropIds.Count > 0
                || Mathf.Abs(finalWater - waterAmount) > 0.01f
                || Mathf.Abs(finalOil - oilAmount) > 0.01f
                || Mathf.Abs(simulation.GetContainerLiquidAmount(1) - totalAmount) > 0.01f)
            {
                throw new InvalidOperationException(
                    $"Swap or accounting invariant failed: activeFrames={activeSwapFrames}, "
                    + $"completed={completedSwapCount}, removed={removedDropIds.Count}, "
                    + $"cancelledSwaps="
                    + $"{simulation.GetDensitySwapCancellationCountForDiagnostics() - cancellationCountAtTraceStart}, "
                    + $"final bottle water={finalWater:F3}ml/oil={finalOil:F3}ml/"
                    + $"{simulation.GetContainerLiquidAmount(1):F3}ml.");
            }

            WriteLine(
                "PASS: the inverted water/oil pair swapped in the bottle; inspect the per-frame "
                + "velocity and animation-speed trace above. No motion thresholds were applied.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunAssignedWallSideReentryScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            if (string.IsNullOrWhiteSpace(logPath))
            {
                throw new ArgumentException("Expected a diagnostic-log argument.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{AssignedWallSideReentryScenario}' started at {DateTime.Now:O}.");

            const float expectedUnits = 1f;
            const float containerHalfSize = 200f;
            const float durationSeconds = 16f;
            const float warmupSeconds = 2f;
            var simulationStepDuration = LiquidSimulation.FixedStep;
            if (simulationStepDuration <= 0f
                || float.IsNaN(simulationStepDuration)
                || float.IsInfinity(simulationStepDuration))
            {
                throw new InvalidOperationException("The simulation fixed-step duration is invalid.");
            }

            var durationSteps = Mathf.CeilToInt(durationSeconds / simulationStepDuration);
            var warmupSteps = Mathf.CeilToInt(warmupSeconds / simulationStepDuration);
            var reentryFrame = warmupSteps + 1;
            var canvasObject = new GameObject(
                "AssignedWallSideReentryDiagnosticsCanvas",
                typeof(RectTransform));
            screenObject = canvasObject;
            var canvasRoot = canvasObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, new Vector2(2000f, 1400f), Vector2.zero);
            var rootObject = new GameObject(
                "AssignedWallSideReentryDiagnosticsRoot",
                typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, canvasRoot, new Vector2(2000f, 1400f), Vector2.zero);

            var source = CreateContainer(
                root,
                "AssignedClosedSquare",
                new Vector2(containerHalfSize * 2f, containerHalfSize * 2f));
            var other = CreateContainer(
                root,
                "OtherClosedSquare",
                new Vector2(containerHalfSize * 2f, containerHalfSize * 2f));
            other.anchoredPosition = new Vector2(700f, 0f);
            var squareBoundary = new[]
            {
                new Vector2(-containerHalfSize, -containerHalfSize),
                new Vector2(containerHalfSize, -containerHalfSize),
                new Vector2(containerHalfSize, containerHalfSize),
                new Vector2(-containerHalfSize, containerHalfSize),
                new Vector2(-containerHalfSize, -containerHalfSize)
            };
            var water = new[]
            {
                new LiquidProfileEntry(
                    "water",
                    expectedUnits,
                    new Color(0.16f, 0.5f, 0.95f))
            };
            var simulation = new LiquidSimulation(
                root,
                source,
                squareBoundary,
                expectedUnits,
                other,
                squareBoundary,
                expectedUnits,
                expectedUnits,
                0f,
                water,
                Array.Empty<LiquidProfileEntry>(),
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 1
                || initialDrops[0].ContainerMemberships != 1
                || initialDrops[0].ContainerAssignment != 1
                || simulation.Count != (int)expectedUnits)
            {
                throw new InvalidOperationException(
                    "Fixture must seed exactly one drop assigned to the first closed square.");
            }

            var dropId = initialDrops[0].Id;
            WriteLine(
                $"Fixture: closed square={containerHalfSize * 2f:F0}x"
                + $"{containerHalfSize * 2f:F0}px, seededDrops={initialDrops.Length}, "
                + $"membership={initialDrops[0].ContainerMemberships}, "
                + $"owner={initialDrops[0].ContainerAssignment}, openings=none.");
            WriteLine(
                $"Simulation: pairedStep={simulationStepDuration:F6}s, "
                + $"duration={durationSteps * simulationStepDuration:F2}s, "
                + $"outside-start reentry begins at t={reentryFrame * simulationStepDuration:F2}s.");

            var outsideStartPosition = new Vector2(containerHalfSize + 20f, 0f);
            var inwardVelocity = new Vector2(-900f, 0f);
            var expectedDropInsideAfterCrossing = false;
            var framesOutsideAfterReentry = 0;
            var framesWithLostDrop = 0;
            var framesWithOwnerMismatch = 0;
            var framesWithUnitMismatch = 0;
            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = 0f;
            var previousPosition = initialDrops[0].Position;
            var initialSourceLocalPosition = GetSourceLocalPosition(
                root,
                source,
                previousPosition);
            var lastDrop = initialDrops[0];
            var removed = false;

            for (var frame = 0; frame <= durationSteps; frame++)
            {
                if (frame > 0)
                {
                    if (frame == reentryFrame)
                    {
                        if (!simulation.SetDropKinematicsForDiagnostics(
                                dropId,
                                outsideStartPosition,
                                inwardVelocity))
                        {
                            throw new InvalidOperationException(
                                $"Could not place tracked drop {dropId} outside the assigned square.");
                        }

                        if (simulation.ContainsContainer(0, outsideStartPosition))
                        {
                            throw new InvalidOperationException(
                                "The reentry precondition unexpectedly lies inside the assigned square.");
                        }

                        previousPosition = outsideStartPosition;
                        initialSourceLocalPosition = GetSourceLocalPosition(
                            root,
                            source,
                            outsideStartPosition);
                        WriteLine(
                            $"Reentry precondition: id={dropId} start="
                            + $"({outsideStartPosition.x:F3},{outsideStartPosition.y:F3}) "
                            + $"sourceLocal=({outsideStartPosition.x:F3},{outsideStartPosition.y:F3}) "
                            + $"velocity=({inwardVelocity.x:F3},{inwardVelocity.y:F3}) "
                            + $"membership=1 owner=1; crossing toward assigned interior.");
                    }

                    simulation.Tick(simulationStepDuration);
                }

                var drops = simulation.CaptureDropSnapshots();
                var frameUnits = 0;
                var frameInside = false;
                var frameOwner = (byte)0;
                var frameMembership = (byte)0;
                var frameMovement = 0f;
                var sourceLocalPosition = GetSourceLocalPosition(
                    root,
                    source,
                    lastDrop.Position);
                var frameVelocity = 0f;
                if (drops.Length == 1 && drops[0].Id == dropId)
                {
                    var drop = drops[0];
                    lastDrop = drop;
                    removed = false;
                    frameUnits = drop.Volume;
                    frameInside = simulation.ContainsContainer(0, drop.Position);
                    frameOwner = drop.ContainerAssignment;
                    frameMembership = drop.ContainerMemberships;
                    frameMovement = Vector2.Distance(previousPosition, drop.Position);
                    sourceLocalPosition = GetSourceLocalPosition(root, source, drop.Position);
                    var sourceRelativeDrift = Vector2.Distance(
                        initialSourceLocalPosition,
                        sourceLocalPosition);
                    frameVelocity = drop.Velocity.magnitude;
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceRelativeDrift = Mathf.Max(
                        maximumSourceRelativeDrift,
                        sourceRelativeDrift);
                    maximumVelocity = Mathf.Max(maximumVelocity, frameVelocity);
                    previousPosition = drop.Position;
                    if (frame >= reentryFrame && !frameInside)
                    {
                        framesOutsideAfterReentry++;
                    }

                    if (frame == reentryFrame)
                    {
                        expectedDropInsideAfterCrossing = frameInside;
                    }

                    if (frameOwner != 1 || frameMembership != 1)
                    {
                        framesWithOwnerMismatch++;
                    }

                    WriteLine(
                        $"trace frame={frame} t={frame * simulationStepDuration:F3}s "
                        + $"id={drop.Id} memberships={frameMembership} owner={frameOwner} "
                        + $"insideAssignedContainer={frameInside} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocalPosition.x:F3},{sourceLocalPosition.y:F3}) "
                        + $"frameMove={frameMovement:F3} "
                        + $"sourceDrift={sourceRelativeDrift:F3} removed=false.");
                }
                else
                {
                    removed = true;
                    framesWithLostDrop++;
                    WriteLine(
                        $"trace frame={frame} t={frame * simulationStepDuration:F3}s "
                        + $"id={dropId} memberships=removed owner=removed "
                        + "insideAssignedContainer=false "
                        + $"position=({lastDrop.Position.x:F3},{lastDrop.Position.y:F3}) "
                        + $"velocity=({lastDrop.Velocity.x:F3},{lastDrop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocalPosition.x:F3},{sourceLocalPosition.y:F3}) "
                        + "frameMove=0.000 sourceDrift=0.000 removed=true.");
                }

                if (simulation.Count != (int)expectedUnits)
                {
                    framesWithUnitMismatch++;
                }

                if (frame % Mathf.Max(1, Mathf.RoundToInt(1f / simulationStepDuration)) == 0
                    || frame == durationSteps)
                {
                    WriteLine(
                        $"frame={frame} t={frame * simulationStepDuration:F2}s "
                        + $"drops={drops.Length}/1 units={frameUnits}/1 "
                        + $"simulationUnits={simulation.Count} inside={frameInside} "
                        + $"owner={frameOwner} velocity={frameVelocity:F3}px/s.");
                }
            }

            WriteLine(
                $"Reentry observations: reenteredOnFirstStep={expectedDropInsideAfterCrossing}, "
                + $"framesOutsideAfterReentry={framesOutsideAfterReentry}, removed={removed}, "
                + $"maxFrameMovement={maximumFrameMovement:F3}px, "
                + $"maxSourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"maxVelocity={maximumVelocity:F3}px/s.");
            WriteLine(
                $"Assertion summary: lostDropFrames={framesWithLostDrop}, "
                + $"ownerMismatchFrames={framesWithOwnerMismatch}, "
                + $"unitMismatchFrames={framesWithUnitMismatch}.");
            if (!expectedDropInsideAfterCrossing
                || framesOutsideAfterReentry > 0
                || framesWithLostDrop > 0
                || framesWithOwnerMismatch > 0
                || framesWithUnitMismatch > 0)
            {
                throw new InvalidOperationException(
                    "A drop crossing back toward its assigned container side was not retained: "
                    + $"reenteredOnFirstStep={expectedDropInsideAfterCrossing}, "
                    + $"framesOutsideAfterReentry={framesOutsideAfterReentry}, "
                    + $"lostDropFrames={framesWithLostDrop}, "
                    + $"ownerMismatchFrames={framesWithOwnerMismatch}, "
                    + $"unitMismatchFrames={framesWithUnitMismatch}.");
            }

            WriteLine("PASS: the outside drop crossed into and stayed in its assigned container.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunContainerPoseCarryScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            if (string.IsNullOrWhiteSpace(logPath))
            {
                throw new ArgumentException("Expected a diagnostic-log argument.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{ContainerPoseCarryScenario}' started at {DateTime.Now:O}.");

            var viewportSize = new Vector2(2400f, 1800f);
            screenObject = new GameObject(
                "ContainerPoseCarryDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            var screenObjectRoot = new GameObject(
                "ContainerPoseCarryDiagnosticsScreen",
                typeof(RectTransform));
            var screen = screenObjectRoot.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject(
                "ContainerPoseCarryDiagnosticsRoot",
                typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);
            var movingContainer = CreateContainer(
                root,
                "MovingClosedSquare",
                new Vector2(480f, 480f));
            var stationaryContainer = CreateContainer(
                root,
                "StationaryClosedSquare",
                new Vector2(480f, 480f));
            stationaryContainer.anchoredPosition = new Vector2(800f, 0f);
            var boundary = new[]
            {
                new Vector2(-240f, -240f),
                new Vector2(240f, -240f),
                new Vector2(240f, 240f),
                new Vector2(-240f, 240f),
                new Vector2(-240f, -240f)
            };
            var water = new[]
            {
                new LiquidProfileEntry(
                    "water",
                    1f,
                    new Color(0.16f, 0.5f, 0.95f))
            };
            var simulation = new LiquidSimulation(
                root,
                movingContainer,
                boundary,
                100f,
                stationaryContainer,
                boundary,
                100f,
                1f,
                0f,
                water,
                Array.Empty<LiquidProfileEntry>(),
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 1
                || initialDrops[0].ContainerMemberships != 1
                || initialDrops[0].ContainerAssignment != 1)
            {
                throw new InvalidOperationException(
                    "The pose-carry fixture must start with one drop owned by the moving container.");
            }

            var dropId = initialDrops[0].Id;
            var lastDrop = initialDrops[0];
            var initialSourceLocalPosition = GetSourceLocalPosition(
                root,
                movingContainer,
                lastDrop.Position);
            var lastSourceLocalPosition = initialSourceLocalPosition;
            var removed = false;
            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = 0f;
            var frame = 0;
            var previousFramePosition = lastDrop.Position;

            WriteLine(
                $"initial frame=0 t=0.000 id={dropId} "
                + $"memberships={lastDrop.ContainerMemberships} "
                + $"owner={lastDrop.ContainerAssignment} "
                + $"position=({lastDrop.Position.x:F3},{lastDrop.Position.y:F3}) "
                + $"velocity=({lastDrop.Velocity.x:F3},{lastDrop.Velocity.y:F3}) "
                + $"sourceLocal=({lastSourceLocalPosition.x:F3},"
                + $"{lastSourceLocalPosition.y:F3}) removed=false.");

            void TraceFrame(string phase)
            {
                var drops = simulation.CaptureDropSnapshots();
                if (drops.Length > 1)
                {
                    throw new InvalidOperationException(
                        $"Expected one tracked drop, but found {drops.Length}.");
                }

                if (drops.Length == 0)
                {
                    var position = lastDrop.Position;
                    var velocity = lastDrop.Velocity;
                    var memberships = lastDrop.ContainerMemberships;
                    var owner = lastDrop.ContainerAssignment;
                    if (!removed && simulation.TryGetLastOffscreenRemovedDropState(
                            dropId,
                            out var removedPosition,
                            out var removedVelocity,
                            out var removedMemberships,
                            out var removedOwner))
                    {
                        position = removedPosition;
                        velocity = removedVelocity;
                        memberships = removedMemberships;
                        owner = removedOwner;
                        lastSourceLocalPosition = GetSourceLocalPosition(
                            root,
                            movingContainer,
                            position);
                    }

                    removed = true;
                    WriteLine(
                        $"trace frame={frame:D3} t={frame * LiquidSimulation.FixedStep:F3}s "
                        + $"phase={phase} id={dropId} memberships={memberships} owner={owner} "
                        + $"position=({position.x:F3},{position.y:F3}) "
                        + $"velocity=({velocity.x:F3},{velocity.y:F3}) "
                        + $"sourceLocal=({lastSourceLocalPosition.x:F3},"
                        + $"{lastSourceLocalPosition.y:F3}) removed=true.");
                    return;
                }

                lastDrop = drops[0];
                lastSourceLocalPosition = GetSourceLocalPosition(
                    root,
                    movingContainer,
                    lastDrop.Position);
                var frameMovement = Vector2.Distance(
                    lastDrop.Position,
                    previousFramePosition);
                var sourceRelativeDrift = Vector2.Distance(
                    initialSourceLocalPosition,
                    lastSourceLocalPosition);
                maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                maximumSourceRelativeDrift = Mathf.Max(
                    maximumSourceRelativeDrift,
                    sourceRelativeDrift);
                maximumVelocity = Mathf.Max(maximumVelocity, lastDrop.Velocity.magnitude);
                previousFramePosition = lastDrop.Position;
                WriteLine(
                    $"trace frame={frame:D3} t={frame * LiquidSimulation.FixedStep:F3}s "
                    + $"phase={phase} id={dropId} "
                    + $"memberships={lastDrop.ContainerMemberships} "
                    + $"owner={lastDrop.ContainerAssignment} "
                    + $"position=({lastDrop.Position.x:F3},{lastDrop.Position.y:F3}) "
                    + $"velocity=({lastDrop.Velocity.x:F3},{lastDrop.Velocity.y:F3}) "
                    + $"sourceLocal=({lastSourceLocalPosition.x:F3},"
                    + $"{lastSourceLocalPosition.y:F3}) "
                    + $"frameMovement={frameMovement:F3} "
                    + $"sourceRelativeDrift={sourceRelativeDrift:F3} removed=false.");
            }

            void Advance(string phase)
            {
                simulation.Tick(LiquidSimulation.FixedStep);
                frame++;
                TraceFrame(phase);
            }

            var totalFrames = Mathf.RoundToInt(16f / LiquidSimulation.FixedStep);
            for (var settleFrame = 0; settleFrame < 70; settleFrame++)
            {
                Advance("settle");
            }

            var testLocalPosition = new Vector2(-150f, -150f);
            var startPosition = GetRootPosition(
                root,
                movingContainer.TransformPoint(testLocalPosition));
            if (!simulation.SetDropKinematicsForDiagnostics(
                    dropId,
                    startPosition,
                    Vector2.zero))
            {
                throw new InvalidOperationException("Could not position the tracked drop for calibration.");
            }

            WriteLine(
                $"fixture reposition id={dropId} sourceLocal="
                + $"({testLocalPosition.x:F3},{testLocalPosition.y:F3}) "
                + $"from=({lastDrop.Position.x:F3},{lastDrop.Position.y:F3}) "
                + $"to=({startPosition.x:F3},{startPosition.y:F3}).");
            previousFramePosition = startPosition;
            Advance("stationary-calibration");
            var calibration = simulation.CaptureDropSnapshots();
            if (calibration.Length != 1)
            {
                throw new InvalidOperationException("The tracked drop was removed during calibration.");
            }

            var calibrationDisplacement = calibration[0].Position - startPosition;
            var calibrationVelocity = calibration[0].Velocity;
            var targetPositions = new[]
            {
                new Vector2(4f, 2f),
                new Vector2(7f, -1f),
                new Vector2(8f, 0f)
            };
            var targetAngles = new[] { 0f, 2f, 4f };
            var maximumPositionError = 0f;
            var maximumVelocityError = 0f;
            for (var pose = 0; pose < targetPositions.Length; pose++)
            {
                startPosition = GetRootPosition(
                    root,
                    movingContainer.TransformPoint(testLocalPosition));
                var priorAngle = movingContainer.localEulerAngles.z;
                var rotationDelta = Mathf.DeltaAngle(priorAngle, targetAngles[pose]);
                var inputVelocity = new Vector2(24f, -13f);
                var expectedRotatedVelocity3 = Quaternion.Euler(
                    0f,
                    0f,
                    rotationDelta) * new Vector3(inputVelocity.x, inputVelocity.y, 0f);
                var expectedRotatedVelocity = new Vector2(
                    expectedRotatedVelocity3.x,
                    expectedRotatedVelocity3.y);

                if (!simulation.SetDropKinematicsForDiagnostics(
                        dropId,
                        startPosition,
                        expectedRotatedVelocity))
                {
                    throw new InvalidOperationException(
                        $"Could not position the tracked drop for pose {pose} calibration.");
                }

                Advance($"pose-{pose}-velocity-control");
                var control = simulation.CaptureDropSnapshots();
                if (control.Length != 1)
                {
                    throw new InvalidOperationException(
                        $"The tracked drop was removed during pose {pose} control.");
                }

                var controlDisplacement = control[0].Position - startPosition;
                var controlVelocity = control[0].Velocity;
                if (!simulation.SetDropKinematicsForDiagnostics(
                        dropId,
                        startPosition,
                        inputVelocity))
                {
                    throw new InvalidOperationException(
                        $"Could not reset the tracked drop for pose {pose}.");
                }

                previousFramePosition = startPosition;
                movingContainer.anchoredPosition = targetPositions[pose];
                movingContainer.localEulerAngles = new Vector3(
                    0f,
                    0f,
                    targetAngles[pose]);
                simulation.RefreshContainerGeometry(movingContainer);
                var expectedCarriedPosition = GetRootPosition(
                    root,
                    movingContainer.TransformPoint(testLocalPosition));
                var inducedVelocity =
                    (expectedCarriedPosition - startPosition) / LiquidSimulation.FixedStep;
                Advance($"pose-{pose}-carry");

                var carriedDrops = simulation.CaptureDropSnapshots();
                if (carriedDrops.Length != 1)
                {
                    throw new InvalidOperationException(
                        $"The tracked drop was removed during pose {pose} carry.");
                }

                var expectedPosition = expectedCarriedPosition + controlDisplacement;
                var expectedVelocity = controlVelocity + inducedVelocity;
                var actualPosition = carriedDrops[0].Position;
                var actualVelocity = carriedDrops[0].Velocity;
                var positionError = Vector2.Distance(actualPosition, expectedPosition);
                var velocityError = Vector2.Distance(actualVelocity, expectedVelocity);
                maximumPositionError = Mathf.Max(maximumPositionError, positionError);
                maximumVelocityError = Mathf.Max(maximumVelocityError, velocityError);
                var expectedLocalPosition = GetSourceLocalPosition(
                    root,
                    movingContainer,
                    expectedPosition);
                var actualLocalPosition = GetSourceLocalPosition(
                    root,
                    movingContainer,
                    actualPosition);
                var localPositionError =
                    Vector2.Distance(actualLocalPosition, expectedLocalPosition);
                WriteLine(
                    $"pose-check index={pose} angleDelta={rotationDelta:F3}deg "
                    + $"expectedLocal=({expectedLocalPosition.x:F4},"
                    + $"{expectedLocalPosition.y:F4}) "
                    + $"actualLocal=({actualLocalPosition.x:F4},"
                    + $"{actualLocalPosition.y:F4}) "
                    + $"positionError={positionError:F5}px "
                    + $"localPositionError={localPositionError:F5}px "
                    + $"velocityError={velocityError:F5}px/s "
                    + $"inducedVelocity=({inducedVelocity.x:F3},"
                    + $"{inducedVelocity.y:F3})px/s.");
                if (positionError > ContainerPoseCarryPositionTolerance
                    || localPositionError > ContainerPoseCarryPositionTolerance
                    || velocityError > ContainerPoseCarryVelocityTolerance
                    || carriedDrops[0].ContainerMemberships != 1
                    || carriedDrops[0].ContainerAssignment != 1)
                {
                    throw new InvalidOperationException(
                        $"Container pose {pose} did not preserve the local drop pose and velocity: "
                        + $"positionError={positionError:F5}px, "
                        + $"localPositionError={localPositionError:F5}px, "
                        + $"velocityError={velocityError:F5}px/s, "
                        + $"membership={carriedDrops[0].ContainerMemberships}, "
                        + $"owner={carriedDrops[0].ContainerAssignment}.");
                }
            }

            while (frame < totalFrames)
            {
                Advance("settle-after-motion");
            }

            WriteLine(
                $"Observed maxima over {frame} fixed steps "
                + $"({frame * LiquidSimulation.FixedStep:F1}s): "
                + $"frameMovement={maximumFrameMovement:F3}px, "
                + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"velocity={maximumVelocity:F3}px/s, "
                + $"posePositionError={maximumPositionError:F5}px, "
                + $"poseVelocityError={maximumVelocityError:F5}px/s, "
                + $"removed={removed}.");
            if (maximumFrameMovement > ContainerPoseCarryMaximumFrameMovement
                || maximumSourceRelativeDrift
                    > ContainerPoseCarryMaximumSourceRelativeDrift
                || maximumVelocity > ContainerPoseCarryMaximumVelocity
                || removed)
            {
                throw new InvalidOperationException(
                    "Container pose carry exceeded bounds based on the initial trace: "
                    + $"frameMovement={maximumFrameMovement:F3}/"
                    + $"{ContainerPoseCarryMaximumFrameMovement:F3}px, "
                    + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}/"
                    + $"{ContainerPoseCarryMaximumSourceRelativeDrift:F3}px, "
                    + $"velocity={maximumVelocity:F3}/"
                    + $"{ContainerPoseCarryMaximumVelocity:F3}px/s, removed={removed}.");
            }

            WriteLine(
                "PASS: translation and rotation preserved the container-local position; "
                + "drops received the corresponding container movement velocity.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunSquareContainerMovementScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            if (string.IsNullOrWhiteSpace(logPath))
            {
                throw new ArgumentException("Expected a diagnostic-log argument.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{SquareContainerMovementScenario}' started at {DateTime.Now:O}.");

            const float expectedUnits = 100f;
            const float movementDurationSeconds = 2f;
            const float stopDurationSeconds = 2f;
            const int movementStageCount = 4;
            const float containerHalfSize = 240f;
            var simulationStepDuration = LiquidSimulation.FixedStep;
            if (simulationStepDuration <= 0f
                || float.IsNaN(simulationStepDuration)
                || float.IsInfinity(simulationStepDuration))
            {
                throw new InvalidOperationException("The simulation fixed-step duration is invalid.");
            }

            var movementSteps = Mathf.Max(
                1,
                Mathf.CeilToInt(movementDurationSeconds / simulationStepDuration));
            var stopSteps = Mathf.Max(
                1,
                Mathf.CeilToInt(stopDurationSeconds / simulationStepDuration));
            var stageSteps = movementSteps + stopSteps;
            var durationSteps = stageSteps * movementStageCount;
            var simulatedDuration = durationSteps * simulationStepDuration;
            var summaryInterval = Mathf.Max(1, Mathf.RoundToInt(1f / simulationStepDuration));
            var canvasObject = new GameObject(
                "SquareContainerMovementDiagnosticsCanvas",
                typeof(RectTransform));
            screenObject = canvasObject;
            var canvasRoot = canvasObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, new Vector2(2400f, 1800f), Vector2.zero);
            var rootObject = new GameObject(
                "SquareContainerMovementDiagnosticsRoot",
                typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, canvasRoot, new Vector2(2400f, 1800f), Vector2.zero);

            var movingContainer = CreateContainer(
                root,
                "MovingClosedSquare",
                new Vector2(containerHalfSize * 2f, containerHalfSize * 2f));
            var stationaryContainer = CreateContainer(
                root,
                "StationaryClosedSquare",
                new Vector2(containerHalfSize * 2f, containerHalfSize * 2f));
            stationaryContainer.anchoredPosition = new Vector2(900f, 0f);
            var squareBoundary = new[]
            {
                new Vector2(-containerHalfSize, -containerHalfSize),
                new Vector2(containerHalfSize, -containerHalfSize),
                new Vector2(containerHalfSize, containerHalfSize),
                new Vector2(-containerHalfSize, containerHalfSize),
                new Vector2(-containerHalfSize, -containerHalfSize)
            };
            var movementTargets = new[]
            {
                new Vector2(120f, 60f),
                new Vector2(-120f, 120f),
                new Vector2(-150f, -110f),
                new Vector2(100f, -100f)
            };
            var water = new[]
            {
                new LiquidProfileEntry(
                    "water",
                    expectedUnits,
                    new Color(0.16f, 0.5f, 0.95f))
            };
            var simulation = new LiquidSimulation(
                root,
                movingContainer,
                squareBoundary,
                expectedUnits,
                stationaryContainer,
                squareBoundary,
                expectedUnits,
                expectedUnits,
                0f,
                water,
                Array.Empty<LiquidProfileEntry>(),
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != (int)expectedUnits
                || simulation.Count != (int)expectedUnits
                || simulation.GetInitialContainerDropCount(0) != expectedUnits
                || simulation.GetInitialContainerDropCount(1) != 0f)
            {
                throw new InvalidOperationException(
                    $"Square fixture seeded {initialDrops.Length} drops and {simulation.Count} units; "
                    + $"expected 100 drops and 100 units in the moving container only.");
            }

            WriteLine(
                $"Fixture: closed square boundary={containerHalfSize * 2f:F0}x"
                + $"{containerHalfSize * 2f:F0}px, seededDrops={initialDrops.Length}, "
                + $"units={simulation.Count}, movementStages={movementStageCount}, "
                + $"moveDuration={movementSteps * simulationStepDuration:F2}s each, "
                + $"stopDuration={stopSteps * simulationStepDuration:F2}s each.");
            WriteLine(
                $"Simulation: pairedStep={simulationStepDuration:F6}s, "
                + $"duration={simulatedDuration:F2}s, "
                + "container movement and snapshots occur once per physics step.");

            var expectedDropIds = new HashSet<int>();
            var initialSourceLocalPositions = new Dictionary<int, Vector2>();
            var previousPositions = new Dictionary<int, Vector2>();
            var lastKnownDrops = new Dictionary<int, LiquidDropSnapshot>();
            foreach (var drop in initialDrops)
            {
                expectedDropIds.Add(drop.Id);
                var sourceLocalPosition = GetSourceLocalPosition(root, movingContainer, drop.Position);
                initialSourceLocalPositions.Add(drop.Id, sourceLocalPosition);
                previousPositions.Add(drop.Id, drop.Position);
                lastKnownDrops.Add(drop.Id, drop);
            }

            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumDropSpeed = 0f;
            var framesWithLostDrops = 0;
            var framesWithEscapedDrops = 0;
            var framesWithOwnershipMismatch = 0;
            var framesWithUnitMismatch = 0;
            var blockedMovementFrames = 0;
            var firstInvariantFailureFrame = -1;

            for (var frame = 0; frame <= durationSteps; frame++)
            {
                if (frame > 0)
                {
                    var elapsedFrame = frame - 1;
                    var stageIndex = elapsedFrame / stageSteps;
                    var stageFrame = elapsedFrame % stageSteps;
                    if (stageIndex < movementStageCount && stageFrame < movementSteps)
                    {
                        var startPosition = stageIndex == 0
                            ? Vector2.zero
                            : movementTargets[stageIndex - 1];
                        var targetPosition = Vector2.Lerp(
                            startPosition,
                            movementTargets[stageIndex],
                            (stageFrame + 1f) / movementSteps);
                        var blocked = ContainerMovementSystem.TryMove(
                            movingContainer,
                            targetPosition,
                            () => ContainerShapeCollision.CenterWallsIntersect(
                                squareBoundary,
                                movingContainer.anchoredPosition,
                                movingContainer.localScale.x,
                                movingContainer.localEulerAngles.z,
                                false,
                                squareBoundary,
                                stationaryContainer.anchoredPosition,
                                stationaryContainer.localScale.x,
                                stationaryContainer.localEulerAngles.z,
                                false),
                            out _,
                            out _);
                        if (blocked
                            || Vector2.Distance(movingContainer.anchoredPosition, targetPosition) > 0.01f)
                        {
                            blockedMovementFrames++;
                        }

                        simulation.RefreshContainerGeometry(movingContainer);
                    }

                    simulation.Tick(simulationStepDuration);
                }

                var drops = simulation.CaptureDropSnapshots();
                var frameIds = new HashSet<int>();
                var frameUnits = 0;
                var escapedDrops = 0;
                var ownershipMismatches = 0;
                var frameMaximumSpeed = 0f;
                foreach (var drop in drops)
                {
                    frameIds.Add(drop.Id);
                    frameUnits += drop.Volume;
                    var insideMovingContainer = simulation.ContainsContainer(0, drop.Position);
                    escapedDrops += insideMovingContainer ? 0 : 1;
                    ownershipMismatches += drop.ContainerAssignment == 1 ? 0 : 1;
                    frameMaximumSpeed = Mathf.Max(frameMaximumSpeed, drop.Velocity.magnitude);
                    maximumDropSpeed = Mathf.Max(maximumDropSpeed, drop.Velocity.magnitude);
                    var sourceLocalPosition = GetSourceLocalPosition(
                        root,
                        movingContainer,
                        drop.Position);
                    var frameMovement = previousPositions.TryGetValue(drop.Id, out var previousPosition)
                        ? Vector2.Distance(previousPosition, drop.Position)
                        : 0f;
                    var sourceRelativeDrift = initialSourceLocalPositions.TryGetValue(
                        drop.Id,
                        out var initialSourceLocalPosition)
                        ? Vector2.Distance(initialSourceLocalPosition, sourceLocalPosition)
                        : 0f;
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceRelativeDrift = Mathf.Max(
                        maximumSourceRelativeDrift,
                        sourceRelativeDrift);

                    WriteLine(
                        $"trace frame={frame} t={frame * simulationStepDuration:F3}s id={drop.Id} "
                        + $"memberships={drop.ContainerMemberships} owner={drop.ContainerAssignment} "
                        + $"insideMovingContainer={insideMovingContainer} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocalPosition.x:F3},{sourceLocalPosition.y:F3}) "
                        + $"frameMove={frameMovement:F3} sourceDrift={sourceRelativeDrift:F3} "
                        + "removed=false.");
                    previousPositions[drop.Id] = drop.Position;
                    lastKnownDrops[drop.Id] = drop;
                }

                var missingDrops = 0;
                foreach (var dropId in expectedDropIds)
                {
                    if (frameIds.Contains(dropId))
                    {
                        continue;
                    }

                    missingDrops++;
                    var lastDrop = lastKnownDrops[dropId];
                    var sourceLocalPosition = GetSourceLocalPosition(
                        root,
                        movingContainer,
                        lastDrop.Position);
                    var sourceRelativeDrift = Vector2.Distance(
                        initialSourceLocalPositions[dropId],
                        sourceLocalPosition);
                    WriteLine(
                        $"trace frame={frame} t={frame * simulationStepDuration:F3}s id={dropId} "
                        + "memberships=removed owner=removed insideMovingContainer=false "
                        + $"position=({lastDrop.Position.x:F3},{lastDrop.Position.y:F3}) "
                        + $"velocity=({lastDrop.Velocity.x:F3},{lastDrop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocalPosition.x:F3},{sourceLocalPosition.y:F3}) "
                        + $"frameMove=0.000 sourceDrift={sourceRelativeDrift:F3} removed=true.");
                }

                if (missingDrops > 0 || frameIds.Count != expectedUnits)
                {
                    framesWithLostDrops++;
                }

                if (escapedDrops > 0)
                {
                    framesWithEscapedDrops++;
                }

                if (ownershipMismatches > 0)
                {
                    framesWithOwnershipMismatch++;
                }

                if (frameUnits != expectedUnits || simulation.Count != (int)expectedUnits)
                {
                    framesWithUnitMismatch++;
                }

                if (firstInvariantFailureFrame < 0
                    && (missingDrops > 0
                        || frameIds.Count != expectedUnits
                        || escapedDrops > 0
                        || ownershipMismatches > 0
                        || frameUnits != expectedUnits
                        || simulation.Count != (int)expectedUnits))
                {
                    firstInvariantFailureFrame = frame;
                }

                if (frame % summaryInterval == 0 || frame == durationSteps)
                {
                    WriteLine(
                        $"frame={frame} t={frame * simulationStepDuration:F2}s "
                        + $"drops={frameIds.Count}/{expectedUnits:F0} "
                        + $"units={frameUnits}/{expectedUnits:F0} "
                        + $"simulationUnits={simulation.Count} escapedDrops={escapedDrops} "
                        + $"ownerMismatches={ownershipMismatches} maxSpeed={frameMaximumSpeed:F3}px/s.");
                }
            }

            WriteLine(
                $"Movement observations: maxFrameMovement={maximumFrameMovement:F3}px, "
                + $"maxSourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"maxVelocity={maximumDropSpeed:F3}px/s, "
                + $"blockedMovementFrames={blockedMovementFrames}.");
            WriteLine(
                $"Assertion summary: lostDropFrames={framesWithLostDrops}, "
                + $"escapedDropFrames={framesWithEscapedDrops}, "
                + $"ownershipMismatchFrames={framesWithOwnershipMismatch}, "
                + $"unitMismatchFrames={framesWithUnitMismatch}, "
                + $"firstInvariantFailureFrame={firstInvariantFailureFrame}.");
            if (framesWithLostDrops > 0
                || framesWithEscapedDrops > 0
                || framesWithOwnershipMismatch > 0
                || framesWithUnitMismatch > 0
                || blockedMovementFrames > 0)
            {
                throw new InvalidOperationException(
                    "The moving closed square failed to retain all 100 drops and units: "
                    + $"lostDropFrames={framesWithLostDrops}, "
                    + $"escapedDropFrames={framesWithEscapedDrops}, "
                    + $"ownershipMismatchFrames={framesWithOwnershipMismatch}, "
                    + $"unitMismatchFrames={framesWithUnitMismatch}, "
                    + $"blockedMovementFrames={blockedMovementFrames}, "
                    + $"firstInvariantFailureFrame={firstInvariantFailureFrame}.");
            }

            WriteLine("PASS: all 100 drops remained inside and accounted to the moving square.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunDropCollisionAssignmentGroupsScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            if (string.IsNullOrWhiteSpace(logPath))
            {
                throw new ArgumentException("Expected a diagnostic-log argument.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{DropCollisionAssignmentGroupsScenario}' started at {DateTime.Now:O}.");

            var viewportSize = new Vector2(1920f, 1080f);
            screenObject = new GameObject(
                "DropCollisionAssignmentGroupsDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            var screenObjectRoot = new GameObject(
                "DropCollisionAssignmentGroupsDiagnosticsScreen",
                typeof(RectTransform));
            var screen = screenObjectRoot.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject(
                "DropCollisionAssignmentGroupsDiagnosticsRoot",
                typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);
            var outerContainer = CreateContainer(
                root,
                "OuterContainer",
                new Vector2(400f, 400f));
            var subContainer = CreateContainer(
                root,
                "SubContainer",
                new Vector2(160f, 160f));
            var outerBoundary = new[]
            {
                new Vector2(-200f, -200f),
                new Vector2(200f, -200f),
                new Vector2(200f, 200f),
                new Vector2(-200f, 200f),
                new Vector2(-200f, -200f)
            };
            var subBoundary = new[]
            {
                new Vector2(-80f, -80f),
                new Vector2(80f, -80f),
                new Vector2(80f, 80f),
                new Vector2(-80f, 80f),
                new Vector2(-80f, -80f)
            };
            var firstLiquids = new[]
            {
                new LiquidProfileEntry("water", 7f, new Color(0.16f, 0.5f, 0.95f))
            };
            var secondLiquids = new[]
            {
                new LiquidProfileEntry("water", 4f, new Color(0.16f, 0.5f, 0.95f))
            };
            var simulation = new LiquidSimulation(
                root,
                outerContainer,
                outerBoundary,
                100f,
                subContainer,
                subBoundary,
                100f,
                7f,
                4f,
                firstLiquids,
                secondLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true,
                firstOpeningWidth: 180f,
                secondOpeningWidth: 40f);
            simulation.ConfigureForMinigame(false);

            var seededDrops = simulation.CaptureDropSnapshots();
            var outerDrops = new List<LiquidDropSnapshot>();
            var subDrops = new List<LiquidDropSnapshot>();
            var sourcesByDropId = new Dictionary<int, RectTransform>();
            foreach (var drop in seededDrops)
            {
                if (drop.ContainerAssignment == 1)
                {
                    outerDrops.Add(drop);
                    sourcesByDropId.Add(drop.Id, outerContainer);
                }
                else if (drop.ContainerAssignment == 2)
                {
                    subDrops.Add(drop);
                    sourcesByDropId.Add(drop.Id, subContainer);
                }
            }

            if (outerDrops.Count != 7 || subDrops.Count != 4)
            {
                throw new InvalidOperationException(
                    $"Expected seven outer and four sub-container drops; got "
                    + $"{outerDrops.Count} outer and {subDrops.Count} sub.");
            }

            if (outerDrops.Exists(drop => drop.ContainerMemberships != 1)
                || subDrops.Exists(drop => drop.ContainerMemberships != 3))
            {
                throw new InvalidOperationException(
                    "The nested fixture did not seed outer-only and sub-container memberships.");
            }

            var outerPositions = new[]
            {
                new Vector2(-150f, 100f),
                new Vector2(-138f, 100f),
                new Vector2(84f, 40f),
                new Vector2(196f, -100f),
                new Vector2(204f, -100f),
                new Vector2(240f, -100f),
                new Vector2(252f, -100f)
            };
            var subPositions = new[]
            {
                new Vector2(-50f, 0f),
                new Vector2(-38f, 0f),
                new Vector2(76f, 40f),
                new Vector2(-60f, -60f)
            };
            for (var index = 0; index < outerDrops.Count; index++)
            {
                if (!simulation.SetDropKinematicsForDiagnostics(
                        outerDrops[index].Id,
                        outerPositions[index],
                        Vector2.zero))
                {
                    throw new InvalidOperationException(
                        $"Could not position outer drop {outerDrops[index].Id}.");
                }
            }

            for (var index = 0; index < subDrops.Count; index++)
            {
                if (!simulation.SetDropKinematicsForDiagnostics(
                        subDrops[index].Id,
                        subPositions[index],
                        Vector2.zero))
                {
                    throw new InvalidOperationException(
                        $"Could not position sub-container drop {subDrops[index].Id}.");
                }
            }

            for (var index = 4; index < 7; index++)
            {
                if (!simulation.SetDropMembershipsForDiagnostics(
                        outerDrops[index].Id,
                        0))
                {
                    throw new InvalidOperationException(
                        $"Could not assign outside group to drop {outerDrops[index].Id}.");
                }
            }

            var initialDrops = simulation.CaptureDropSnapshots();
            var initialById = new Dictionary<int, LiquidDropSnapshot>();
            var initialSourceLocalPositions = new Dictionary<int, Vector2>();
            foreach (var drop in initialDrops)
            {
                initialById.Add(drop.Id, drop);
                var sourceLocal = GetSourceLocalPosition(
                    root,
                    sourcesByDropId[drop.Id],
                    drop.Position);
                initialSourceLocalPositions.Add(drop.Id, sourceLocal);
                WriteLine(
                    $"initial frame=-1 t=0.000 id={drop.Id} "
                    + $"memberships={drop.ContainerMemberships} owner={drop.ContainerAssignment} "
                    + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                    + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                    + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) removed=false.");
            }

            var assignmentGroupCounts = new int[3];
            foreach (var drop in initialDrops)
            {
                assignmentGroupCounts[drop.ContainerAssignment]++;
            }

            if (assignmentGroupCounts[0] != 3
                || assignmentGroupCounts[1] != 4
                || assignmentGroupCounts[2] != 4)
            {
                throw new InvalidOperationException(
                    "The fixture must cover outside, outer-only, and sub-container assignment groups.");
            }

            var sameGroupPairs = new[]
            {
                new[] { outerDrops[0].Id, outerDrops[1].Id },
                new[] { subDrops[0].Id, subDrops[1].Id },
                new[] { outerDrops[5].Id, outerDrops[6].Id }
            };
            var crossGroupPairs = new[]
            {
                new[] { subDrops[2].Id, outerDrops[2].Id },
                new[] { outerDrops[3].Id, outerDrops[4].Id }
            };
            var initialSameGroupDistances = new float[sameGroupPairs.Length];
            var initialCrossGroupDistances = new float[crossGroupPairs.Length];
            var maximumContactDistance =
                LiquidSimulation.DefaultDropRadiusTenths / 10f * 2f;
            for (var pair = 0; pair < sameGroupPairs.Length; pair++)
            {
                var first = initialById[sameGroupPairs[pair][0]];
                var second = initialById[sameGroupPairs[pair][1]];
                initialSameGroupDistances[pair] =
                    Vector2.Distance(first.Position, second.Position);
                if (initialSameGroupDistances[pair] >= maximumContactDistance)
                {
                    throw new InvalidOperationException(
                        $"Same-assignment pair {first.Id}/{second.Id} does not begin in contact.");
                }
            }

            for (var pair = 0; pair < crossGroupPairs.Length; pair++)
            {
                var first = initialById[crossGroupPairs[pair][0]];
                var second = initialById[crossGroupPairs[pair][1]];
                initialCrossGroupDistances[pair] =
                    Vector2.Distance(first.Position, second.Position);
                if (initialCrossGroupDistances[pair] >= maximumContactDistance)
                {
                    throw new InvalidOperationException(
                        $"Cross-assignment pair {first.Id}/{second.Id} does not begin in contact.");
                }
            }

            var previousById = initialById;
            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = 0f;
            var traceFrames = 16 * GameUpdatesPerSecond;
            var behaviorVerified = false;
            for (var frame = 0; frame < traceFrames; frame++)
            {
                simulation.Tick(UpdateDeltaTime);
                var currentById = new Dictionary<int, LiquidDropSnapshot>();
                foreach (var drop in simulation.CaptureDropSnapshots())
                {
                    currentById.Add(drop.Id, drop);
                    var sourceLocal = GetSourceLocalPosition(
                        root,
                        sourcesByDropId[drop.Id],
                        drop.Position);
                    var frameMovement = previousById.TryGetValue(drop.Id, out var previousDrop)
                        ? Vector2.Distance(previousDrop.Position, drop.Position)
                        : 0f;
                    var sourceRelativeDrift = Vector2.Distance(
                        initialSourceLocalPositions[drop.Id],
                        sourceLocal);
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceRelativeDrift = Mathf.Max(
                        maximumSourceRelativeDrift,
                        sourceRelativeDrift);
                    maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);
                    WriteLine(
                        $"frame={frame:D4} t={(frame + 1) * UpdateDeltaTime:F3} "
                        + $"id={drop.Id} memberships={drop.ContainerMemberships} "
                        + $"owner={drop.ContainerAssignment} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + $"frameMovement={frameMovement:F3} "
                        + $"sourceRelativeDrift={sourceRelativeDrift:F3} removed=false.");
                }

                foreach (var previous in previousById)
                {
                    if (currentById.ContainsKey(previous.Key))
                    {
                        continue;
                    }

                    var removed = previous.Value;
                    var sourceLocal = GetSourceLocalPosition(
                        root,
                        sourcesByDropId[previous.Key],
                        removed.Position);
                    WriteLine(
                        $"frame={frame:D4} t={(frame + 1) * UpdateDeltaTime:F3} "
                        + $"id={removed.Id} memberships={removed.ContainerMemberships} "
                        + $"owner={removed.ContainerAssignment} "
                        + $"position=({removed.Position.x:F3},{removed.Position.y:F3}) "
                        + $"velocity=({removed.Velocity.x:F3},{removed.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + "removed=true (last observed state).");
                }

                previousById = currentById;
                if (frame != 1)
                {
                    continue;
                }

                foreach (var pair in sameGroupPairs)
                {
                    var before = initialById[pair[0]].Position;
                    var beforeSecond = initialById[pair[1]].Position;
                    var afterFirst = currentById[pair[0]].Position;
                    var afterSecond = currentById[pair[1]].Position;
                    if (Vector2.Distance(afterFirst, afterSecond)
                        <= Vector2.Distance(before, beforeSecond))
                    {
                        throw new InvalidOperationException(
                            $"Same-assignment collision was not resolved for drops "
                            + $"{pair[0]} and {pair[1]}.");
                    }
                }

                for (var pair = 0; pair < crossGroupPairs.Length; pair++)
                {
                    var firstId = crossGroupPairs[pair][0];
                    var secondId = crossGroupPairs[pair][1];
                    var afterDistance = Vector2.Distance(
                        currentById[firstId].Position,
                        currentById[secondId].Position);
                    if (Mathf.Abs(afterDistance - initialCrossGroupDistances[pair]) > 0.001f)
                    {
                        throw new InvalidOperationException(
                            $"Cross-assignment drops {firstId} and {secondId} affected "
                            + $"each other: separation {initialCrossGroupDistances[pair]:F3} "
                            + $"-> {afterDistance:F3}.");
                    }
                }

                behaviorVerified = true;
            }

            if (!behaviorVerified)
            {
                throw new InvalidOperationException(
                    "The first simulation step did not run the collision-group assertions.");
            }

            WriteLine(
                $"Observed maxima over {traceFrames} frames "
                + $"({traceFrames * UpdateDeltaTime:F1}s): "
                + $"frameMovement={maximumFrameMovement:F3}px, "
                + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"velocity={maximumVelocity:F3}px/s.");
            if (maximumFrameMovement > DropCollisionAssignmentMaximumFrameMovement
                || maximumSourceRelativeDrift
                    > DropCollisionAssignmentMaximumSourceRelativeDrift
                || maximumVelocity > DropCollisionAssignmentMaximumVelocity)
            {
                throw new InvalidOperationException(
                    "Observed motion exceeded diagnostic limits based on the initial run: "
                    + $"frameMovement={maximumFrameMovement:F3}/"
                    + $"{DropCollisionAssignmentMaximumFrameMovement:F3}px, "
                    + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}/"
                    + $"{DropCollisionAssignmentMaximumSourceRelativeDrift:F3}px, "
                    + $"velocity={maximumVelocity:F3}/"
                    + $"{DropCollisionAssignmentMaximumVelocity:F3}px/s.");
            }

            WriteLine(
                "PASS: same-assignment pairs collided in outer, sub-container, and outside "
                + "groups; cross-assignment pairs did not collide.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunThreeContainerScenario(string scenario)
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            if (string.IsNullOrWhiteSpace(logPath))
            {
                throw new ArgumentException("Expected a diagnostic-log argument.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Scenario '{scenario}' started at {DateTime.Now:O}.");

            var viewportSize = new Vector2(1920f, 1080f);
            screenObject = new GameObject(
                "ThreeContainerDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            var screenObjectRoot = new GameObject(
                "ThreeContainerDiagnosticsScreen",
                typeof(RectTransform));
            var screen = screenObjectRoot.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject(
                "ThreeContainerDiagnosticsRoot",
                typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var containers = new[]
            {
                CreateContainer(root, "Container1", new Vector2(220f, 220f)),
                CreateContainer(root, "Container2", new Vector2(220f, 220f)),
                CreateContainer(root, "Container3", new Vector2(220f, 220f))
            };
            containers[0].anchoredPosition = new Vector2(-300f, 0f);
            containers[1].anchoredPosition = Vector2.zero;
            containers[2].anchoredPosition = new Vector2(300f, 0f);
            var squareWall = new[]
            {
                new Vector2(-100f, -100f),
                new Vector2(100f, -100f),
                new Vector2(100f, 100f),
                new Vector2(-100f, 100f),
                new Vector2(-100f, -100f)
            };
            var empty = Array.Empty<LiquidProfileEntry>();
            var water = new[]
            {
                new LiquidProfileEntry("water", 1f, new Color(0.16f, 0.5f, 0.95f))
            };
            var setups = new[]
            {
                new LiquidSimulationContainerSetup(
                    containers[0],
                    squareWall,
                    500f,
                    empty),
                new LiquidSimulationContainerSetup(
                    containers[1],
                    squareWall,
                    500f,
                    empty),
                new LiquidSimulationContainerSetup(
                    containers[2],
                    squareWall,
                    500f,
                    water)
            };
            var simulation = new LiquidSimulation(
                root,
                setups,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);
            var initialDrops = simulation.CaptureDropSnapshots();
            if (simulation.ContainerCount != 3
                || initialDrops.Length != 1
                || initialDrops[0].Volume != 1
                || initialDrops[0].ContainerAssignment != 3
                || initialDrops[0].ContainerMemberships != 4)
            {
                throw new InvalidOperationException(
                    "The initial drop was not owned exclusively by the third container.");
            }

            var trackedId = initialDrops[0].Id;
            var previousPosition = initialDrops[0].Position;
            var currentOwner = initialDrops[0].ContainerAssignment;
            var previousMemberships = initialDrops[0].ContainerMemberships;
            var previousVelocity = initialDrops[0].Velocity;
            var ownerLocalOrigin = GetSourceLocalPosition(
                root,
                containers[currentOwner - 1],
                previousPosition);
            var initialSourceLocalOffset = GetSourceLocalPosition(
                root,
                containers[2],
                previousPosition);
            var previousSourceLocalOffset = initialSourceLocalOffset;
            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = 0f;
            var transferFrames = GameUpdatesPerSecond * 4;
            var thirdContainerStart = containers[2].anchoredPosition;
            var removed = false;

            WriteLine(
                $"Fixture: containers={simulation.ContainerCount}, seededDrops={initialDrops.Length}, "
                + $"initialOwner={currentOwner}, initialMemberships=0x{initialDrops[0].ContainerMemberships:X2}, "
                + $"sourceLocalOffset={ownerLocalOrigin}.");
            WriteLine(
                $"Trace begins: updates={GameUpdatesPerSecond}Hz, "
                + $"duration={SimulationDurationSeconds}s; no motion limits are applied in this observation run.");

            for (var frame = 0; frame < SimulationFrames; frame++)
            {
                if (scenario == ThreeContainerOwnerAccountingScenario
                    && frame > 0
                    && frame % transferFrames == 0
                    && frame / transferFrames <= 3)
                {
                    var destinationIndex = (frame / transferFrames) switch
                    {
                        1 => 0,
                        2 => 1,
                        _ => 2
                    };
                    var destinationPosition = containers[destinationIndex].anchoredPosition;
                    if (!simulation.SetDropKinematicsForDiagnostics(
                            trackedId,
                            destinationPosition,
                            Vector2.zero)
                        || !simulation.SetDropMembershipsForDiagnostics(
                            trackedId,
                            (byte)(1 << destinationIndex)))
                    {
                        throw new InvalidOperationException(
                            $"Could not transfer the tracked drop to container {destinationIndex + 1}.");
                    }
                }

                if (scenario == ThreeContainerCarryScenario && frame < transferFrames)
                {
                    containers[2].anchoredPosition = thirdContainerStart
                        + Vector2.right * (120f * (frame + 1) / transferFrames);
                    simulation.RefreshContainerGeometry(containers[2]);
                }

                simulation.Tick(UpdateDeltaTime);
                var drop = default(LiquidDropSnapshot);
                var found = false;
                foreach (var snapshot in simulation.CaptureDropSnapshots())
                {
                    if (snapshot.Id == trackedId)
                    {
                        drop = snapshot;
                        found = true;
                        break;
                    }
                }

                if (!found)
                {
                    removed = true;
                    var removedCounts = new[]
                    {
                        simulation.GetContainerDropCount(0),
                        simulation.GetContainerDropCount(1),
                        simulation.GetContainerDropCount(2)
                    };
                    WriteLine(
                        $"frame={frame:D4} time={(frame + 1) * UpdateDeltaTime:F3}s "
                        + $"drop={trackedId} memberships=0x{previousMemberships:X2} "
                        + $"owner={currentOwner} pos=({previousPosition.x:F3},{previousPosition.y:F3}) "
                        + $"vel=({previousVelocity.x:F3},{previousVelocity.y:F3}) "
                        + $"sourceLocalOffset=({previousSourceLocalOffset.x:F3},"
                        + $"{previousSourceLocalOffset.y:F3}) "
                        + $"counts=[{removedCounts[0]},{removedCounts[1]},{removedCounts[2]}] "
                        + "removed=true.");
                    continue;
                }

                var frameMovement = Vector2.Distance(previousPosition, drop.Position);
                maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                var offset = GetSourceLocalPosition(root, containers[drop.ContainerAssignment - 1], drop.Position);
                var sourceLocalOffset = GetSourceLocalPosition(root, containers[2], drop.Position);
                if (drop.ContainerAssignment != currentOwner)
                {
                    currentOwner = drop.ContainerAssignment;
                    ownerLocalOrigin = offset;
                }

                var sourceRelativeDrift = Vector2.Distance(
                    sourceLocalOffset,
                    initialSourceLocalOffset);
                var ownerLocalDrift = Vector2.Distance(offset, ownerLocalOrigin);
                maximumSourceRelativeDrift = Mathf.Max(
                    maximumSourceRelativeDrift,
                    sourceRelativeDrift);
                maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);
                var counts = new int[containers.Length];
                for (var index = 0; index < counts.Length; index++)
                {
                    counts[index] = simulation.GetContainerDropCount(index);
                }

                var countTotal = counts[0] + counts[1] + counts[2];
                var expectedOwner = 3;
                if (scenario == ThreeContainerOwnerAccountingScenario)
                {
                    expectedOwner = frame < transferFrames
                        ? 3
                        : frame < transferFrames * 2
                            ? 1
                            : frame < transferFrames * 3
                                ? 2
                                : 3;
                }

                var expectedCountsMatch = countTotal == 1
                    && counts[expectedOwner - 1] == 1
                    && counts[(expectedOwner) % 3] == 0
                    && counts[(expectedOwner + 1) % 3] == 0;
                var ownerMembershipMatch = drop.ContainerAssignment > 0
                    && (drop.ContainerMemberships
                        & (1 << (drop.ContainerAssignment - 1))) != 0;
                if (!expectedCountsMatch || !ownerMembershipMatch)
                {
                    throw new InvalidOperationException(
                        $"Frame {frame}: drop ownership/accounting mismatch; "
                        + $"owner={drop.ContainerAssignment}, memberships=0x{drop.ContainerMemberships:X2}, "
                        + $"counts=[{counts[0]},{counts[1]},{counts[2]}], expectedOwner={expectedOwner}.");
                }

                var actualOwnerContainerContainsDrop = simulation.ContainsContainer(
                    drop.ContainerAssignment - 1,
                    drop.Position);
                WriteLine(
                    $"frame={frame:D4} time={(frame + 1) * UpdateDeltaTime:F3}s "
                    + $"drop={drop.Id} memberships=0x{drop.ContainerMemberships:X2} "
                    + $"owner={drop.ContainerAssignment} pos=({drop.Position.x:F3},{drop.Position.y:F3}) "
                    + $"vel=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                    + $"sourceLocalOffset=({sourceLocalOffset.x:F3},{sourceLocalOffset.y:F3}) "
                    + $"ownerLocalOffset=({offset.x:F3},{offset.y:F3}) "
                    + $"sourceRelativeDrift={sourceRelativeDrift:F3} "
                    + $"ownerLocalDrift={ownerLocalDrift:F3} frameMovement={frameMovement:F3} "
                    + $"counts=[{counts[0]},{counts[1]},{counts[2]}] "
                    + $"insideOwner={actualOwnerContainerContainsDrop} removed=false.");
                if (!actualOwnerContainerContainsDrop)
                {
                    throw new InvalidOperationException(
                        $"Frame {frame}: the owner container does not contain its assigned drop.");
                }

                previousPosition = drop.Position;
                previousMemberships = drop.ContainerMemberships;
                previousVelocity = drop.Velocity;
                previousSourceLocalOffset = sourceLocalOffset;
            }

            var finalCounts = simulation.GetFinalContainerDropCounts();
            if (removed
                || finalCounts.Length != 3
                || finalCounts[0] != 0
                || finalCounts[1] != 0
                || finalCounts[2] != 1)
            {
                throw new InvalidOperationException(
                    $"Final ownership was not retained by container 3: "
                    + $"removed={removed}, counts=[{string.Join(",", finalCounts)}].");
            }

            WriteLine(
                $"Observed maxima over {SimulationFrames} frames "
                + $"({SimulationDurationSeconds}s): frameMovement={maximumFrameMovement:F3}px, "
                + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"velocity={maximumVelocity:F3}px/s.");
            var maximumAllowedFrameMovement = scenario == ThreeContainerOwnerAccountingScenario
                ? ThreeContainerOwnerSwitchMaximumFrameMovement
                : ThreeContainerMaximumFrameMovement;
            var maximumAllowedSourceRelativeDrift =
                scenario == ThreeContainerOwnerAccountingScenario
                    ? ThreeContainerOwnerSwitchMaximumSourceRelativeDrift
                    : ThreeContainerMaximumSourceRelativeDrift;
            var maximumAllowedSpeed = scenario == ThreeContainerOwnerAccountingScenario
                ? ThreeContainerOwnerSwitchMaximumTrackedSpeed
                : ThreeContainerMaximumTrackedSpeed;
            if (maximumFrameMovement > maximumAllowedFrameMovement
                || maximumSourceRelativeDrift > maximumAllowedSourceRelativeDrift
                || maximumVelocity > maximumAllowedSpeed)
            {
                throw new InvalidOperationException(
                    $"Observed motion exceeded limits: frameMovement={maximumFrameMovement:F3}/"
                    + $"{maximumAllowedFrameMovement:F3}px, "
                    + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}/"
                    + $"{maximumAllowedSourceRelativeDrift:F3}px, "
                    + $"velocity={maximumVelocity:F3}/{maximumAllowedSpeed:F3}px/s.");
            }

            WriteLine(
                scenario == ThreeContainerOwnerAccountingScenario
                    ? "PASS: one drop transferred through owners 3 -> 1 -> 2 -> 3 without count loss."
                    : scenario == ThreeContainerCarryScenario
                        ? "PASS: moving the third container carried its drop without changing ownership."
                        : "PASS: the third container retained ownership and contained its settling drop.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunDropContainerMembershipScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            if (string.IsNullOrWhiteSpace(logPath))
            {
                throw new ArgumentException("Expected a diagnostic-log argument.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{DropContainerMembershipScenario}' started at {DateTime.Now:O}.");

            var viewportSize = new Vector2(1920f, 1080f);
            screenObject = new GameObject(
                "DropContainerMembershipDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            var screenObjectRoot = new GameObject(
                "DropContainerMembershipDiagnosticsScreen",
                typeof(RectTransform));
            var screen = screenObjectRoot.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject(
                "DropContainerMembershipDiagnosticsRoot",
                typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);
            var outerContainer = CreateContainer(
                root,
                "OuterContainer",
                new Vector2(500f, 500f));
            var subContainer = CreateContainer(
                root,
                "SubContainer",
                new Vector2(160f, 160f));
            var outerBoundary = new[]
            {
                new Vector2(-200f, -200f),
                new Vector2(200f, -200f),
                new Vector2(200f, 200f),
                new Vector2(-200f, 200f),
                new Vector2(-200f, -200f)
            };
            var subBoundary = new[]
            {
                new Vector2(-80f, -80f),
                new Vector2(80f, -80f),
                new Vector2(80f, 80f),
                new Vector2(-80f, 80f),
                new Vector2(-80f, -80f)
            };
            var sourceLiquids = new[]
            {
                new LiquidProfileEntry(
                    "water",
                    1f,
                    new Color(0.16f, 0.5f, 0.95f)),
                new LiquidProfileEntry(
                    "olive oil",
                    1f,
                    new Color(0.85f, 0.75f, 0.2f))
            };
            var simulation = new LiquidSimulation(
                root,
                outerContainer,
                outerBoundary,
                500f,
                subContainer,
                subBoundary,
                500f,
                0f,
                2f,
                Array.Empty<LiquidProfileEntry>(),
                sourceLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true,
                firstOpeningWidth: 180f,
                secondOpeningWidth: 40f);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 1
                || initialDrops[0].Volume != 2
                || initialDrops[0].ContainerMemberships != 3
                || initialDrops[0].ContainerAssignment != 2)
            {
                throw new InvalidOperationException(
                    "The seeded drop must belong to both outlines and be accounted to the sub-container.");
            }

            var containerAmounts = new float[2];
            var containerInflows = new float[2];
            var liquidTypeCapacity = simulation.LiquidTypeBufferLength;
            var finalLiquidTypeAmounts = new float[2 * liquidTypeCapacity];
            simulation.GetContainerLiquidAmounts(containerAmounts);
            simulation.GetContainerInflowAmounts(containerInflows);
            simulation.GetFinalSimulatedLiquidAmounts(finalLiquidTypeAmounts);
            if (simulation.LiquidTypeCount != 2
                || simulation.GetLiquidId(0) != "water"
                || simulation.GetLiquidId(1) != "olive oil"
                || Mathf.Abs(finalLiquidTypeAmounts[0]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[1]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity] - 1f) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity + 1] - 1f) > 0.001f)
            {
                throw new InvalidOperationException(
                    "Initial liquid type state did not match the two seeded liquid types.");
            }

            if (simulation.GetContainerDropCount(0) != 0
                || simulation.GetContainerDropCount(1) != 2
                || Mathf.Abs(simulation.GetContainerLiquidAmount(0)) > 0.001f
                || Mathf.Abs(simulation.GetContainerLiquidAmount(1) - 2f) > 0.001f
                || Mathf.Abs(containerAmounts[0]) > 0.001f
                || Mathf.Abs(containerAmounts[1] - 2f) > 0.001f
                || Mathf.Abs(containerInflows[0]) > 0.001f
                || Mathf.Abs(containerInflows[1]) > 0.001f)
            {
                throw new InvalidOperationException(
                    "Initial container state did not match the seeded drop count, liquid amount, "
                    + "and zero inflow.");
            }
            WriteLine(
                $"Initialized state: container1 drops={simulation.GetContainerDropCount(0)}, "
                + $"ml={containerAmounts[0]:F3}; container2 drops="
                + $"{simulation.GetContainerDropCount(1)}, ml={containerAmounts[1]:F3}; "
                + $"inflow=({containerInflows[0]:F3},{containerInflows[1]:F3}) ml.");

            var seedPosition = initialDrops[0].Position;
            var compositionColor = initialDrops[0].Color;
            simulation.SetContainerAssignmentColoringEnabled(true);
            var bothContainerColor = simulation.CaptureDropSnapshots()[0].Color;
            if (Vector4.Distance(bothContainerColor, new Vector4(1f, 1f, 0f, 1f)) > 0.001f)
            {
                throw new InvalidOperationException(
                    $"A drop in both containers was not colored yellow: {bothContainerColor}.");
            }

            simulation.SetContainerAssignmentColoringEnabled(false);
            var restoredColor = simulation.CaptureDropSnapshots()[0].Color;
            if (Vector4.Distance(restoredColor, compositionColor) > 0.001f)
            {
                throw new InvalidOperationException(
                    "Disabling assignment coloring did not restore the liquid composition color.");
            }

            simulation.SetContainerAssignmentColoringEnabled(true);
            var transferredUnits = simulation.TryTransferNearestDrop(
                1,
                0,
                seedPosition,
                0f,
                new Vector2(150f, 0f),
                1,
                Vector2.zero,
                forceDestination: true);
            initialDrops = simulation.CaptureDropSnapshots();
            simulation.GetContainerLiquidAmounts(containerAmounts);
            simulation.GetContainerInflowAmounts(containerInflows);
            simulation.GetFinalSimulatedLiquidAmounts(finalLiquidTypeAmounts);
            if (transferredUnits != 1
                || initialDrops.Length != 2
                || simulation.GetContainerDropCount(0) != 1
                || simulation.GetContainerDropCount(1) != 1
                || Mathf.Abs(simulation.GetContainerLiquidAmount(0) - 1f) > 0.001f
                || Mathf.Abs(simulation.GetContainerLiquidAmount(1) - 1f) > 0.001f
                || Mathf.Abs(containerAmounts[0] - 1f) > 0.001f
                || Mathf.Abs(containerAmounts[1] - 1f) > 0.001f
                || Mathf.Abs(containerInflows[0] - 1f) > 0.001f
                || Mathf.Abs(containerInflows[1]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[0] - 1f) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[1]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity + 1] - 1f) > 0.001f)
            {
                throw new InvalidOperationException(
                    "Partial transfer did not split container counts and mL amounts or record "
                    + "the recipient inflow.");
            }

            var finalDropCounts = simulation.GetFinalContainerDropCounts();
            if (finalDropCounts[0] != 1 || finalDropCounts[1] != 1)
            {
                throw new InvalidOperationException(
                    "Final container drop counts did not match the partial-transfer state.");
            }
            WriteLine(
                $"After partial transfer: moved={transferredUnits} unit; container1 drops="
                + $"{finalDropCounts[0]}, ml={containerAmounts[0]:F3}; "
                + $"container2 drops={finalDropCounts[1]}, ml={containerAmounts[1]:F3}; "
                + $"inflow=({containerInflows[0]:F3},{containerInflows[1]:F3}) ml.");

            var movedRemainingUnits = simulation.TryTransferNearestDrop(
                1,
                -1,
                seedPosition,
                0f,
                new Vector2(2000f, 0f),
                int.MaxValue,
                Vector2.zero,
                forceDestination: true);
            simulation.Tick(2f * UpdateDeltaTime);
            initialDrops = simulation.CaptureDropSnapshots();
            simulation.GetContainerLiquidAmounts(containerAmounts);
            simulation.GetContainerInflowAmounts(containerInflows);
            simulation.GetFinalSimulatedLiquidAmounts(finalLiquidTypeAmounts);
            finalDropCounts = simulation.GetFinalContainerDropCounts();
            var expectedDecayedInflow = Mathf.Exp(-4f * 2f * UpdateDeltaTime);
            if (movedRemainingUnits != 1
                || initialDrops.Length != 1
                || simulation.Count != 1
                || simulation.GetContainerDropCount(0) != 1
                || simulation.GetContainerDropCount(1) != 0
                || Mathf.Abs(containerAmounts[0] - 1f) > 0.001f
                || Mathf.Abs(containerAmounts[1]) > 0.001f
                || Mathf.Abs(containerInflows[0] - expectedDecayedInflow) > 0.001f
                || Mathf.Abs(containerInflows[1]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[0] - 1f) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[1]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity + 1]) > 0.001f
                || finalDropCounts[0] != 1
                || finalDropCounts[1] != 0)
            {
                throw new InvalidOperationException(
                    "Spilling the remaining source drop did not remove its assignment without "
                    + $"changing the received drop's state: moved={movedRemainingUnits}, "
                    + $"particles={initialDrops.Length}, totalUnits={simulation.Count}, "
                    + $"counts=({finalDropCounts[0]},{finalDropCounts[1]}), "
                    + $"amounts=({containerAmounts[0]:F3},{containerAmounts[1]:F3}).");
            }
            WriteLine(
                $"After spill: moved={movedRemainingUnits} unit; container1 drops="
                + $"{finalDropCounts[0]}, ml={containerAmounts[0]:F3}; "
                + $"container2 drops={finalDropCounts[1]}, ml={containerAmounts[1]:F3}; "
                + $"inflow=({containerInflows[0]:F3},{containerInflows[1]:F3}) ml.");

            var assignmentTestDropId = initialDrops[0].Id;
            if (!simulation.SetDropKinematicsForDiagnostics(
                    assignmentTestDropId,
                    Vector2.zero,
                    Vector2.zero))
            {
                throw new InvalidOperationException(
                    "Could not move the transferred drop into the sub-container for assignment testing.");
            }

            simulation.Tick(2f * UpdateDeltaTime);
            initialDrops = simulation.CaptureDropSnapshots();
            simulation.GetContainerLiquidAmounts(containerAmounts);
            simulation.GetFinalSimulatedLiquidAmounts(finalLiquidTypeAmounts);
            if (initialDrops.Length != 1
                || initialDrops[0].ContainerMemberships != 3
                || initialDrops[0].ContainerAssignment != 2
                || simulation.GetContainerDropCount(0) != 0
                || simulation.GetContainerDropCount(1) != 1
                || Mathf.Abs(containerAmounts[0]) > 0.001f
                || Mathf.Abs(containerAmounts[1] - 1f) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[0]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[1]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity] - 1f) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity + 1]) > 0.001f)
            {
                throw new InvalidOperationException(
                    "Entering the sub-container did not transfer the assigned drop and its "
                    + $"liquid type totals to that container. Snapshot="
                    + (initialDrops.Length == 1
                        ? $"membership={initialDrops[0].ContainerMemberships},owner="
                            + $"{initialDrops[0].ContainerAssignment},position="
                            + $"{initialDrops[0].Position}"
                        : "none")
                    + $", counts=({simulation.GetContainerDropCount(0)},"
                    + $"{simulation.GetContainerDropCount(1)}), amounts="
                    + $"({containerAmounts[0]:F3},{containerAmounts[1]:F3}).");
            }

            if (!simulation.SetDropKinematicsForDiagnostics(
                    assignmentTestDropId,
                    new Vector2(150f, 0f),
                    Vector2.zero))
            {
                throw new InvalidOperationException(
                    "Could not move the transferred drop back into the outer container.");
            }

            simulation.Tick(2f * UpdateDeltaTime);
            initialDrops = simulation.CaptureDropSnapshots();
            simulation.GetContainerLiquidAmounts(containerAmounts);
            simulation.GetFinalSimulatedLiquidAmounts(finalLiquidTypeAmounts);
            if (initialDrops.Length != 1
                || initialDrops[0].ContainerMemberships != 1
                || initialDrops[0].ContainerAssignment != 1
                || simulation.GetContainerDropCount(0) != 1
                || simulation.GetContainerDropCount(1) != 0
                || Mathf.Abs(containerAmounts[0] - 1f) > 0.001f
                || Mathf.Abs(containerAmounts[1]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[0] - 1f) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[1]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity]) > 0.001f
                || Mathf.Abs(finalLiquidTypeAmounts[liquidTypeCapacity + 1]) > 0.001f)
            {
                throw new InvalidOperationException(
                    "Leaving the sub-container did not restore the assigned drop and its "
                    + "liquid type totals to the outer container.");
            }

            WriteLine(
                "Frame assignment reconciliation: outer -> sub-container -> outer; "
                + "count, mL, and per-liquid totals followed each owner transition.");

            var trackedId = initialDrops[0].Id;
            var outerOnlyDropPosition = new Vector2(150f, 0f);
            if (!simulation.SetDropKinematicsForDiagnostics(
                    trackedId,
                    outerOnlyDropPosition,
                    Vector2.zero))
            {
                throw new InvalidOperationException(
                    "Could not position the outer-only drop for nested-outline correction testing.");
            }

            simulation.Tick(2f * UpdateDeltaTime);
            subContainer.anchoredPosition = new Vector2(100f, 0f);
            simulation.Tick(2f * UpdateDeltaTime);
            initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 1
                || initialDrops[0].ContainerMemberships != 1
                || initialDrops[0].ContainerAssignment != 1
                || !simulation.ContainsContainer(0, initialDrops[0].Position)
                || simulation.ContainsContainer(1, initialDrops[0].Position))
            {
                throw new InvalidOperationException(
                    "Outer-only correction did not keep the drop inside the outer container "
                    + "and outside the moved sub-container. "
                    + (initialDrops.Length == 1
                        ? $"membership={initialDrops[0].ContainerMemberships}, "
                            + $"owner={initialDrops[0].ContainerAssignment}, "
                            + $"position={initialDrops[0].Position}, "
                            + $"insideOuter={simulation.ContainsContainer(0, initialDrops[0].Position)}, "
                            + $"insideSub={simulation.ContainsContainer(1, initialDrops[0].Position)}."
                        : $"drop count={initialDrops.Length}."));
            }

            WriteLine(
                $"Nested-outline correction: outer-only drop corrected to "
                + $"{initialDrops[0].Position}; inside outer=true, inside sub=false.");

            subContainer.anchoredPosition = Vector2.zero;
            if (!simulation.SetDropKinematicsForDiagnostics(
                    trackedId,
                    outerOnlyDropPosition,
                    Vector2.zero))
            {
                throw new InvalidOperationException(
                    "Could not restore the outer-only drop after nested-outline correction testing.");
            }
            simulation.Tick(2f * UpdateDeltaTime);
            initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 1
                || initialDrops[0].ContainerMemberships != 1
                || initialDrops[0].ContainerAssignment != 1)
            {
                throw new InvalidOperationException(
                    "Could not restore the outer-only drop fixture after correction testing.");
            }

            var initialMemberships = initialDrops[0].ContainerMemberships;
            var initialOwner = initialDrops[0].ContainerAssignment;
            var previousPosition = initialDrops[0].Position;
            var previousVelocity = initialDrops[0].Velocity;
            var previousSourceLocal = GetSourceLocalPosition(
                root,
                subContainer,
                previousPosition);
            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = 0f;
            var sawOuterOnly = false;
            var sawOutside = false;
            var removed = false;
            var frameCount = 16 * GameUpdatesPerSecond;
            var frameLiquidTypeAmounts = new float[2 * liquidTypeCapacity];
            WriteLine(
                $"Fixture: one seeded drop transferred from sub-container to outer-only; "
                + "outer opening=180px, sub opening=40px; "
                + $"initial memberships={initialDrops[0].ContainerMemberships}, "
                + $"owner={initialDrops[0].ContainerAssignment}; "
                + $"trace duration={frameCount * UpdateDeltaTime:F1}s.");

            for (var frame = 0; frame <= frameCount; frame++)
            {
                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var dropFound = false;
                var snapshot = default(LiquidDropSnapshot);
                foreach (var drop in simulation.CaptureDropSnapshots())
                {
                    if (drop.Id == trackedId)
                    {
                        snapshot = drop;
                        dropFound = true;
                        break;
                    }
                }

                if (!dropFound)
                {
                    var removalPosition = previousPosition;
                    var removalVelocity = previousVelocity;
                    var removalMemberships = (byte)0;
                    var removalOwner = (byte)0;
                    if (!simulation.TryGetLastOffscreenRemovedDropState(
                        trackedId,
                        out removalPosition,
                        out removalVelocity,
                        out removalMemberships,
                        out removalOwner))
                    {
                        removalPosition = previousPosition;
                        removalVelocity = previousVelocity;
                        removalMemberships = (byte)(
                            (simulation.ContainsContainer(0, removalPosition) ? 1 : 0)
                            | (simulation.ContainsContainer(1, removalPosition) ? 2 : 0));
                        removalOwner = 0;
                    }
                    if (removalMemberships != 0 || removalOwner != 0)
                    {
                        throw new InvalidOperationException(
                            $"Drop {trackedId} was removed with position membership "
                            + $"{removalMemberships} and owner {removalOwner}; expected "
                            + "no current membership and no accounting owner.");
                    }
                    var removalSourceLocal = GetSourceLocalPosition(
                        root,
                        subContainer,
                        removalPosition);
                    var removalMovement = removed
                        ? 0f
                        : Vector2.Distance(previousPosition, removalPosition);
                    var removalDrift = removed
                        ? 0f
                        : Vector2.Distance(previousSourceLocal, removalSourceLocal);
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, removalMovement);
                    maximumSourceRelativeDrift = Mathf.Max(
                        maximumSourceRelativeDrift,
                        removalDrift);
                    maximumVelocity = Mathf.Max(maximumVelocity, removalVelocity.magnitude);
                    removed = true;
                    WriteLine(
                        $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={trackedId} insideOuter={(removalMemberships & 1) != 0} "
                        + $"insideSub={(removalMemberships & 2) != 0} "
                        + $"positionMemberships={removalMemberships} "
                        + $"accountingOwner={removalOwner} "
                        + $"position=({removalPosition.x:F3},{removalPosition.y:F3}) "
                        + $"velocity=({removalVelocity.x:F3},{removalVelocity.y:F3}) "
                        + $"sourceLocal=({removalSourceLocal.x:F3},{removalSourceLocal.y:F3}) "
                        + $"stateDrops=({simulation.GetContainerDropCount(0)},"
                        + $"{simulation.GetContainerDropCount(1)}) "
                        + $"stateMl=({simulation.GetContainerLiquidAmount(0):F3},"
                        + $"{simulation.GetContainerLiquidAmount(1):F3}) "
                        + $"frameMove={removalMovement:F3} sourceDrift={removalDrift:F3} "
                        + "removed=true.");
                    previousPosition = removalPosition;
                    previousVelocity = removalVelocity;
                    previousSourceLocal = removalSourceLocal;
                    continue;
                }

                var positionMemberships = (byte)(
                    (simulation.ContainsContainer(0, snapshot.Position) ? 1 : 0)
                    | (simulation.ContainsContainer(1, snapshot.Position) ? 2 : 0));
                var expectedAssignment = positionMemberships switch
                {
                    1 => (byte)1,
                    2 or 3 => (byte)2,
                    _ => (byte)0
                };
                if (snapshot.ContainerMemberships != positionMemberships
                    || snapshot.ContainerAssignment != expectedAssignment)
                {
                    throw new InvalidOperationException(
                        $"Drop {trackedId} frame assignment did not match its position: "
                        + $"membership={snapshot.ContainerMemberships}/{positionMemberships}, "
                        + $"owner={snapshot.ContainerAssignment}/{expectedAssignment}.");
                }

                var expectedColor = snapshot.ContainerMemberships == 3
                    ? new Vector4(1f, 1f, 0f, 1f)
                    : snapshot.ContainerAssignment == 1
                        ? new Vector4(1f, 0f, 0f, 1f)
                        : snapshot.ContainerAssignment == 2
                            ? new Vector4(0f, 1f, 0f, 1f)
                            : new Vector4(0f, 0f, 1f, 1f);
                if (Vector4.Distance(snapshot.Color, expectedColor) > 0.001f)
                {
                    throw new InvalidOperationException(
                        $"Drop {trackedId} color {snapshot.Color} did not match membership "
                        + $"{snapshot.ContainerMemberships} and owner {snapshot.ContainerAssignment}.");
                }

                var expectedFirstContainerCount = snapshot.ContainerAssignment == 1 ? 1 : 0;
                var expectedSecondContainerCount = snapshot.ContainerAssignment == 2 ? 1 : 0;
                simulation.GetFinalSimulatedLiquidAmounts(frameLiquidTypeAmounts);
                if (simulation.GetContainerDropCount(0) != expectedFirstContainerCount
                    || simulation.GetContainerDropCount(1) != expectedSecondContainerCount
                    || Mathf.Abs(simulation.GetContainerLiquidAmount(0)
                        - expectedFirstContainerCount) > 0.001f
                    || Mathf.Abs(simulation.GetContainerLiquidAmount(1)
                        - expectedSecondContainerCount) > 0.001f
                    || Mathf.Abs(frameLiquidTypeAmounts[0]
                        - expectedFirstContainerCount) > 0.001f
                    || Mathf.Abs(frameLiquidTypeAmounts[1]) > 0.001f
                    || Mathf.Abs(frameLiquidTypeAmounts[liquidTypeCapacity]
                        - expectedSecondContainerCount) > 0.001f
                    || Mathf.Abs(frameLiquidTypeAmounts[liquidTypeCapacity + 1]) > 0.001f)
                {
                    throw new InvalidOperationException(
                        $"Drop {trackedId} assignment {snapshot.ContainerAssignment} did not "
                        + "match its container count, mL, and liquid-type totals.");
                }

                sawOuterOnly |= positionMemberships == 1;
                sawOutside |= positionMemberships == 0;
                var sourceLocal = GetSourceLocalPosition(root, subContainer, snapshot.Position);
                var frameMovement = Vector2.Distance(previousPosition, snapshot.Position);
                var sourceRelativeDrift = Vector2.Distance(previousSourceLocal, sourceLocal);
                var speed = snapshot.Velocity.magnitude;
                maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                maximumSourceRelativeDrift = Mathf.Max(
                    maximumSourceRelativeDrift,
                    sourceRelativeDrift);
                maximumVelocity = Mathf.Max(maximumVelocity, speed);
                WriteLine(
                    $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s id={snapshot.Id} "
                    + $"insideOuter={(positionMemberships & 1) != 0} "
                    + $"insideSub={(positionMemberships & 2) != 0} "
                    + $"positionMemberships={positionMemberships} "
                    + $"assignmentMemberships={snapshot.ContainerMemberships} "
                    + $"accountingOwner={snapshot.ContainerAssignment} "
                    + $"position=({snapshot.Position.x:F3},{snapshot.Position.y:F3}) "
                    + $"velocity=({snapshot.Velocity.x:F3},{snapshot.Velocity.y:F3}) "
                    + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                    + $"stateDrops=({simulation.GetContainerDropCount(0)},"
                    + $"{simulation.GetContainerDropCount(1)}) "
                    + $"stateMl=({simulation.GetContainerLiquidAmount(0):F3},"
                    + $"{simulation.GetContainerLiquidAmount(1):F3}) "
                    + $"frameMove={frameMovement:F3} sourceDrift={sourceRelativeDrift:F3} "
                    + "removed=false.");
                previousPosition = snapshot.Position;
                previousVelocity = snapshot.Velocity;
                previousSourceLocal = sourceLocal;
            }

            WriteLine(
                $"Observed maxima: frameMovement={maximumFrameMovement:F3}px, "
                + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"velocity={maximumVelocity:F3}px/s, removed={removed}, "
                + $"outerOnlyObserved={sawOuterOnly}, outsideObserved={sawOutside}.");
            if (!sawOuterOnly || !sawOutside || !removed || simulation.Count != 0)
            {
                throw new InvalidOperationException(
                    $"Expected one drop to transition through outer-only and outside states, "
                    + $"then be removed; outerOnly={sawOuterOnly}, outside={sawOutside}, "
                    + $"removed={removed}, remainingUnits={simulation.Count}.");
            }

            var finalContainerCounts = simulation.GetFinalContainerDropCounts();
            simulation.GetContainerLiquidAmounts(containerAmounts);
            var finalSimulatedAmounts = new float[2 * simulation.LiquidTypeBufferLength];
            simulation.GetFinalSimulatedLiquidAmounts(finalSimulatedAmounts);
            var finalComponentAmount = 0f;
            foreach (var amount in finalSimulatedAmounts)
            {
                finalComponentAmount += amount;
            }
            if (finalContainerCounts[0] != 0
                || finalContainerCounts[1] != 0
                || Mathf.Abs(simulation.GetContainerLiquidAmount(0)) > 0.001f
                || Mathf.Abs(simulation.GetContainerLiquidAmount(1)) > 0.001f
                || Mathf.Abs(containerAmounts[0]) > 0.001f
                || Mathf.Abs(containerAmounts[1]) > 0.001f
                || Mathf.Abs(finalComponentAmount) > 0.001f)
            {
                throw new InvalidOperationException(
                    "Removing the offscreen drop did not clear its assigned container state.");
            }
            WriteLine(
                $"After removal: container1 drops={finalContainerCounts[0]}, "
                + $"ml={containerAmounts[0]:F3}; container2 drops={finalContainerCounts[1]}, "
                + $"ml={containerAmounts[1]:F3}.");

            if (maximumFrameMovement > MembershipMaximumFrameMovement
                || maximumSourceRelativeDrift > MembershipMaximumSourceRelativeDrift
                || maximumVelocity > MembershipMaximumVelocity)
            {
                throw new InvalidOperationException(
                    $"Observed movement exceeded membership trace limits: "
                    + $"frameMovement={maximumFrameMovement:F3}/{MembershipMaximumFrameMovement:F3}px, "
                    + $"sourceDrift={maximumSourceRelativeDrift:F3}/"
                    + $"{MembershipMaximumSourceRelativeDrift:F3}px, "
                    + $"velocity={maximumVelocity:F3}/{MembershipMaximumVelocity:F3}px/s.");
            }

            WriteLine(
                "PASS: frame assignment changes kept container count, mL, and liquid-type totals in sync.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunWallRecoveryPushScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            if (string.IsNullOrWhiteSpace(logPath))
            {
                throw new ArgumentException("Expected a diagnostic-log argument.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Scenario '{WallRecoveryPushScenario}' started at {DateTime.Now:O}.");

            var viewportSize = new Vector2(1920f, 1080f);
            screenObject = new GameObject(
                "WallRecoveryPushDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            var screenObjectRoot = new GameObject(
                "WallRecoveryPushDiagnosticsScreen",
                typeof(RectTransform));
            var screen = screenObjectRoot.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject(
                "WallRecoveryPushDiagnosticsRoot",
                typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var firstContainer = CreateContainer(root, "WallTestContainer", new Vector2(220f, 220f));
            var secondContainer = CreateContainer(root, "UnusedContainer", new Vector2(220f, 220f));
            secondContainer.anchoredPosition = new Vector2(600f, 0f);
            var boundary = new[]
            {
                new Vector2(-100f, -100f),
                new Vector2(100f, -100f),
                new Vector2(100f, 100f),
                new Vector2(-100f, 100f),
                new Vector2(-100f, -100f)
            };
            var water = new[]
            {
                new LiquidProfileEntry("water", 1f, new Color(0.16f, 0.5f, 0.95f))
            };
            var simulation = new LiquidSimulation(
                root,
                firstContainer,
                boundary,
                100f,
                secondContainer,
                boundary,
                100f,
                1f,
                0f,
                water,
                Array.Empty<LiquidProfileEntry>(),
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);
            const float recoveryPushSpeed = 123f;
            const float contactOffset = 0.25f;
            simulation.WallRecoveryPushSpeed = recoveryPushSpeed;
            simulation.WallContactOffset = contactOffset;

            var initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 1)
            {
                throw new InvalidOperationException(
                    $"Expected one seeded drop; found {initialDrops.Length}.");
            }

            var trackedId = initialDrops[0].Id;
            var previousPosition = initialDrops[0].Position;
            var previousSourceLocal = GetSourceLocalPosition(
                root,
                firstContainer,
                previousPosition);
            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = initialDrops[0].Velocity.magnitude;
            var recoveryTestFrame = 2 * GameUpdatesPerSecond;
            var traceFrames = 16 * GameUpdatesPerSecond;
            var recoveryCrossingObserved = false;
            var recoveryPushObserved = false;
            var removed = false;

            WriteLine(
                $"Fixture: one water drop in a closed 200px square; "
                + $"wallRecoveryPushSpeed={simulation.WallRecoveryPushSpeed:F1}px/s; "
                + $"wallContactOffset={simulation.WallContactOffset:F2}px; "
                + $"test frame={recoveryTestFrame}; trace duration="
                + $"{traceFrames * UpdateDeltaTime:F1}s.");

            for (var frame = 0; frame <= traceFrames; frame++)
            {
                if (frame > 0)
                {
                    if (frame == recoveryTestFrame
                        && !simulation.SetDropKinematicsForDiagnostics(
                            trackedId,
                            new Vector2(90f, 0f),
                            new Vector2(900f, 0f)))
                    {
                        throw new InvalidOperationException(
                            "Could not set drop kinematics for the wall recovery test.");
                    }
                    if (frame == recoveryTestFrame)
                    {
                        previousPosition = new Vector2(90f, 0f);
                        previousSourceLocal = GetSourceLocalPosition(
                            root,
                            firstContainer,
                            previousPosition);
                        WriteLine(
                            $"Test setup at frame {frame}: set position to "
                            + $"({previousPosition.x:F3},{previousPosition.y:F3}) and "
                            + "velocity to (900.000,0.000); setup teleport excluded from "
                            + "frame-movement measurements.");
                    }

                    simulation.Tick(UpdateDeltaTime);
                }

                var dropFound = false;
                var snapshot = default(LiquidDropSnapshot);
                foreach (var drop in simulation.CaptureDropSnapshots())
                {
                    if (drop.Id == trackedId)
                    {
                        snapshot = drop;
                        dropFound = true;
                        break;
                    }
                }

                if (!dropFound)
                {
                    removed = true;
                    WriteLine(
                        $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={trackedId} positionMemberships=0 accountingOwner=0 "
                        + $"position=({previousPosition.x:F3},{previousPosition.y:F3}) "
                        + "velocity=(0.000,0.000) "
                        + $"sourceLocal=({previousSourceLocal.x:F3},{previousSourceLocal.y:F3}) "
                        + "removed=true.");
                    continue;
                }

                var positionMemberships = (byte)(
                    (simulation.ContainsContainer(0, snapshot.Position) ? 1 : 0)
                    | (simulation.ContainsContainer(1, snapshot.Position) ? 2 : 0));
                var sourceLocal = GetSourceLocalPosition(root, firstContainer, snapshot.Position);
                var frameMovement = Vector2.Distance(previousPosition, snapshot.Position);
                var sourceRelativeDrift = Vector2.Distance(previousSourceLocal, sourceLocal);
                maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                maximumSourceRelativeDrift = Mathf.Max(
                    maximumSourceRelativeDrift,
                    sourceRelativeDrift);
                maximumVelocity = Mathf.Max(maximumVelocity, snapshot.Velocity.magnitude);

                if (frame == recoveryTestFrame)
                {
                    recoveryCrossingObserved = Mathf.Abs(
                        snapshot.Position.x - (100f - contactOffset)) < 0.01f
                        && positionMemberships == 1;
                    recoveryPushObserved = Mathf.Abs(
                        snapshot.Velocity.x + recoveryPushSpeed) < 0.1f;
                    WriteLine(
                        $"wall-crossing result: crossing={recoveryCrossingObserved}, "
                        + $"pushVelocityObserved={recoveryPushObserved}, "
                        + $"expectedX={100f - contactOffset:F3}, "
                        + $"actualX={snapshot.Position.x:F3}, "
                        + $"expectedXVelocity={-recoveryPushSpeed:F3}, "
                        + $"actualXVelocity={snapshot.Velocity.x:F3}.");
                }

                WriteLine(
                    $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s id={snapshot.Id} "
                    + $"positionMemberships={positionMemberships} "
                    + $"assignmentMemberships={snapshot.ContainerMemberships} "
                    + $"accountingOwner={snapshot.ContainerAssignment} "
                    + $"position=({snapshot.Position.x:F3},{snapshot.Position.y:F3}) "
                    + $"velocity=({snapshot.Velocity.x:F3},{snapshot.Velocity.y:F3}) "
                    + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                    + $"frameMove={frameMovement:F3} sourceDrift={sourceRelativeDrift:F3} "
                    + "removed=false.");
                previousPosition = snapshot.Position;
                previousSourceLocal = sourceLocal;
            }

            WriteLine(
                $"Observed maxima: frameMovement={maximumFrameMovement:F3}px, "
                + $"sourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"velocity={maximumVelocity:F3}px/s, removed={removed}.");
            if (!recoveryCrossingObserved || !recoveryPushObserved || removed)
            {
                throw new InvalidOperationException(
                    $"Wall recovery push check failed: crossing={recoveryCrossingObserved}, "
                    + $"push={recoveryPushObserved}, removed={removed}.");
            }

            if (maximumFrameMovement > WallRecoveryMaximumFrameMovement
                || maximumSourceRelativeDrift > WallRecoveryMaximumSourceRelativeDrift
                || maximumVelocity > WallRecoveryMaximumVelocity)
            {
                throw new InvalidOperationException(
                    $"Wall recovery movement exceeded observed limits: "
                    + $"frameMovement={maximumFrameMovement:F3}/"
                    + $"{WallRecoveryMaximumFrameMovement:F3}px, "
                    + $"sourceDrift={maximumSourceRelativeDrift:F3}/"
                    + $"{WallRecoveryMaximumSourceRelativeDrift:F3}px, "
                    + $"velocity={maximumVelocity:F3}/{WallRecoveryMaximumVelocity:F3}px/s.");
            }

            WriteLine("PASS: wall crossing rolled back and retained the configured recovery push.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunStaticFullMiniBarrelContainmentScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("minibarreltop", out var barrelBoundary)
                || !barrelBoundary.HasOpening
                || barrelBoundary.WallCenterlinePoints.Length < 3)
            {
                throw new InvalidOperationException("Generated coffee or minibarrel boundary is missing.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = false
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{StaticFullMiniBarrelContainmentScenario}' started at {DateTime.Now:O}.");

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var barrelArea = EstimateArea(barrelBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || barrelArea <= 0d)
            {
                throw new InvalidOperationException("Could not calculate minibarrel geometry area.");
            }

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException($"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject("StaticMiniBarrelDiagnosticsCanvas", typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject("StaticMiniBarrelDiagnosticsScreen", typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject("StaticMiniBarrelDiagnosticsRoot", typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var barrelSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "minibarreltop.png"));
            var barrel = CreateContainer(root, "StationaryFullMiniBarrel", barrelSpriteSize);
            if (!LiquidContainerLayout.TryGetAreaScaledScale(
                    MiniBarrelCapacity,
                    ReferenceCapacity,
                    referenceArea,
                    barrelArea,
                    out var barrelScale))
            {
                throw new InvalidOperationException("Could not calculate the minibarrel scale.");
            }

            barrel.localScale = Vector3.one * barrelScale;
            barrel.anchoredPosition = Vector2.zero;
            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, barrel);
            if (fitScale <= 0f)
            {
                throw new InvalidOperationException("Could not fit the minibarrel on the diagnostic screen.");
            }

            root.localScale = Vector3.one * fitScale;
            var emptyPlaceholder = CreateContainer(
                root,
                "EmptyDiagnosticPlaceholder",
                Vector2.one);

            var barrelLiquids = new[]
            {
                new LiquidProfileEntry(
                    "water",
                    MiniBarrelCapacity,
                    new Color(0.16f, 0.5f, 0.95f))
            };
            var barrelWall = barrelBoundary.WallCenterlinePoints;
            var simulation = new LiquidSimulation(
                root,
                barrel,
                barrelWall,
                MiniBarrelCapacity,
                emptyPlaceholder,
                Array.Empty<Vector2>(),
                1f,
                MiniBarrelCapacity,
                0f,
                barrelLiquids,
                Array.Empty<LiquidProfileEntry>(),
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true,
                firstOpeningWidth: barrelBoundary.OpeningWidth,
                firstOpeningLeft: barrelWall[0],
                firstOpeningRight: barrelWall[barrelWall.Length - 1]);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            var initialUnits = 0;
            foreach (var drop in initialDrops)
            {
                initialUnits += drop.Volume;
            }

            if (simulation.GetInitialContainerDropCount(0) != (int)MiniBarrelCapacity
                || initialUnits != (int)MiniBarrelCapacity
                || initialDrops.Length == 0)
            {
                throw new InvalidOperationException(
                    $"The minibarrel did not seed full: "
                    + $"owned={simulation.GetInitialContainerDropCount(0)}ml, "
                    + $"live={initialUnits}ml/{MiniBarrelCapacity:F0}ml, "
                    + $"drops={initialDrops.Length}.");
            }

            const int durationSeconds = 16;
            var totalFrames = durationSeconds * GameUpdatesPerSecond;
            var previousDrops = new Dictionary<int, LiquidDropSnapshot>();
            var initialSourceOffsets = new Dictionary<int, Vector2>();
            foreach (var drop in initialDrops)
            {
                previousDrops[drop.Id] = drop;
                initialSourceOffsets[drop.Id] =
                    GetSourceLocalPosition(root, barrel, drop.Position);
            }

            var outsideFrames = 0;
            var removedDrops = 0;
            var volumeMismatchFrames = 0;
            var firstOutsideFrame = -1;
            var firstOutsideDropId = -1;
            var firstOutsidePosition = Vector2.zero;
            var maximumFrameMovement = 0f;
            var maximumSourceDrift = 0f;
            var maximumVelocity = 0f;
            WriteLine(
                $"Fixture: full stationary minibarrel; amount={MiniBarrelCapacity:F0}ml, "
                + $"drops={initialDrops.Length}, position=({barrel.anchoredPosition.x:F2},"
                + $"{barrel.anchoredPosition.y:F2}), scale={barrel.localScale.x:F4}, "
                + $"duration={durationSeconds}s, sampleRate={GameUpdatesPerSecond}Hz.");

            for (var frame = 0; frame <= totalFrames; frame++)
            {
                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var liveIds = new HashSet<int>();
                var liveUnits = 0;
                var outsideDrops = 0;
                var removedThisFrame = 0;
                foreach (var drop in drops)
                {
                    liveIds.Add(drop.Id);
                    liveUnits += drop.Volume;
                    var insideBarrel = simulation.ContainsContainer(0, drop.Position);
                    if (!insideBarrel)
                    {
                        outsideDrops++;
                        if (firstOutsideFrame < 0)
                        {
                            firstOutsideFrame = frame;
                            firstOutsideDropId = drop.Id;
                            firstOutsidePosition = drop.Position;
                        }
                    }

                    var sourceLocal =
                        GetSourceLocalPosition(root, barrel, drop.Position);
                    var hadPrevious = previousDrops.TryGetValue(drop.Id, out var previousDrop);
                    var frameMovement = hadPrevious
                        ? Vector2.Distance(previousDrop.Position, drop.Position)
                        : 0f;
                    var initialOffset = initialSourceOffsets.TryGetValue(drop.Id, out var offset)
                        ? offset
                        : sourceLocal;
                    var sourceDrift = Vector2.Distance(initialOffset, sourceLocal);
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceDrift = Mathf.Max(maximumSourceDrift, sourceDrift);
                    maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);
                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} "
                        + $"memberships={drop.ContainerMemberships} owner={drop.ContainerAssignment} "
                        + $"insideBarrel={insideBarrel} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + $"frameMove={frameMovement:F3} sourceDrift={sourceDrift:F3} "
                        + "removed=false.");
                }

                foreach (var previousDrop in previousDrops)
                {
                    if (liveIds.Contains(previousDrop.Key))
                    {
                        continue;
                    }

                    removedThisFrame++;
                    removedDrops++;
                    var drop = previousDrop.Value;
                    var sourceLocal =
                        GetSourceLocalPosition(root, barrel, drop.Position);
                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} "
                        + $"memberships={drop.ContainerMemberships} owner=removed "
                        + "insideBarrel=false "
                        + $"lastPosition=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"lastVelocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + "frameMove=removed sourceDrift=removed removed=true.");
                }

                previousDrops.Clear();
                foreach (var drop in drops)
                {
                    previousDrops[drop.Id] = drop;
                    if (!initialSourceOffsets.ContainsKey(drop.Id))
                    {
                        initialSourceOffsets[drop.Id] =
                            GetSourceLocalPosition(root, barrel, drop.Position);
                    }
                }

                if (outsideDrops > 0)
                {
                    outsideFrames++;
                }

                if (liveUnits != initialUnits)
                {
                    volumeMismatchFrames++;
                }

                WriteLine(
                    $"frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                    + $"drops={drops.Length}/{initialDrops.Length} live={liveUnits}/{initialUnits}ml "
                    + $"outsideDrops={outsideDrops} removedThisFrame={removedThisFrame}.");
            }

            WriteLine(
                $"Observations: outsideFrames={outsideFrames}, "
                + $"firstOutside=(frame:{firstOutsideFrame},id:{firstOutsideDropId},"
                + $"position:({firstOutsidePosition.x:F3},{firstOutsidePosition.y:F3})), "
                + $"removedDrops={removedDrops}, "
                + $"volumeMismatchFrames={volumeMismatchFrames}, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px, "
                + $"maximumSourceRelativeDrift={maximumSourceDrift:F3}px, "
                + $"maximumVelocity={maximumVelocity:F3}px/s.");
            if (outsideFrames > 0 || removedDrops > 0 || volumeMismatchFrames > 0)
            {
                throw new InvalidOperationException(
                    "A full stationary minibarrel had drops outside its outline or lost liquid: "
                    + $"outsideFrames={outsideFrames}, "
                    + $"firstOutsideFrame={firstOutsideFrame}, "
                    + $"firstOutsideDrop={firstOutsideDropId}, "
                    + $"removedDrops={removedDrops}, "
                    + $"volumeMismatchFrames={volumeMismatchFrames}.");
            }

            WriteLine(
                $"PASS: all minibarrel drop centers remained inside for {durationSeconds} seconds.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunRisingMiniBarrelOutsideDropScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("minibarreltop", out var barrelBoundary)
                || !barrelBoundary.HasOpening
                || barrelBoundary.WallCenterlinePoints.Length < 3)
            {
                throw new InvalidOperationException("Generated coffee or minibarrel boundary is missing.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = false
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{RisingMiniBarrelOutsideDropScenario}' started at {DateTime.Now:O}.");

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var barrelArea = EstimateArea(barrelBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || barrelArea <= 0d)
            {
                throw new InvalidOperationException("Could not calculate minibarrel geometry area.");
            }

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException(
                    $"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject(
                "RisingMiniBarrelOutsideDropDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject(
                "RisingMiniBarrelOutsideDropDiagnosticsScreen",
                typeof(RectTransform)).GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject(
                "RisingMiniBarrelOutsideDropDiagnosticsRoot",
                typeof(RectTransform)).GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var barrelSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(
                    repositoryRoot,
                    "resources",
                    "sprites",
                    "containers",
                    "minibarreltop.png"));
            var barrel = CreateContainer(root, "RisingMiniBarrel", barrelSpriteSize);
            if (!LiquidContainerLayout.TryGetAreaScaledScale(
                    MiniBarrelCapacity,
                    ReferenceCapacity,
                    referenceArea,
                    barrelArea,
                    out var barrelScale))
            {
                throw new InvalidOperationException("Could not calculate the minibarrel scale.");
            }

            barrel.localScale = Vector3.one * barrelScale;
            barrel.anchoredPosition = Vector2.down * 160f;
            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, barrel);
            if (fitScale <= 0f)
            {
                throw new InvalidOperationException(
                    "Could not fit the minibarrel on the diagnostic screen.");
            }

            root.localScale = Vector3.one * fitScale;
            var outsideWater = new[]
            {
                new LiquidProfileEntry("water", 1f, new Color(0.16f, 0.5f, 0.95f))
            };
            var barrelWall = barrelBoundary.WallCenterlinePoints;
            var simulation = new LiquidSimulation(
                root,
                barrel,
                barrelWall,
                MiniBarrelCapacity,
                root,
                Array.Empty<Vector2>(),
                100f,
                0f,
                1f,
                Array.Empty<LiquidProfileEntry>(),
                outsideWater,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true,
                firstOpeningWidth: barrelBoundary.OpeningWidth,
                firstOpeningLeft: barrelWall[0],
                firstOpeningRight: barrelWall[barrelWall.Length - 1]);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 0)
            {
                throw new InvalidOperationException(
                    "Expected the minibarrel and outside space to start without drops.");
            }

            if (!simulation.TryGetContainerOpeningPositions(
                    0,
                    out var openingStart,
                    out var openingEnd,
                    out _,
                    out _))
            {
                throw new InvalidOperationException("Could not read the minibarrel opening.");
            }

            const int GridColumns = 5;
            const int GridRows = 3;
            const float OpeningGap = 20f;
            var gridPitch = Mathf.Max(LiquidSimulation.DefaultDropRadius * 4f, 40f);
            var gridDropIds = new List<int>(GridColumns * GridRows);
            for (var row = 0; row < GridRows; row++)
            {
                for (var column = 0; column < GridColumns; column++)
                {
                    var horizontalFraction = (column + 1f) / (GridColumns + 1f);
                    var spawnPosition = Vector2.Lerp(
                            openingStart,
                            openingEnd,
                            horizontalFraction)
                        + Vector2.up * (OpeningGap + row * gridPitch);
                    gridDropIds.Add(
                        simulation.SeedDropOutsideForDiagnostics(
                            spawnPosition,
                            Vector2.zero));
                }
            }

            var initialPairwiseDistance = float.PositiveInfinity;
            var gridPositions = new List<Vector2>(gridDropIds.Count);
            foreach (var drop in simulation.CaptureDropSnapshots())
            {
                gridPositions.Add(drop.Position);
            }

            for (var first = 0; first < gridPositions.Count; first++)
            {
                for (var second = first + 1; second < gridPositions.Count; second++)
                {
                    initialPairwiseDistance = Mathf.Min(
                        initialPairwiseDistance,
                        Vector2.Distance(gridPositions[first], gridPositions[second]));
                }
            }

            if (gridPositions.Count != gridDropIds.Count
                || initialPairwiseDistance <= LiquidSimulation.DefaultDropRadius * 2f)
            {
                throw new InvalidOperationException(
                    "The seeded drop grid is incomplete or contains touching drops.");
            }

            var simulationStep = LiquidSimulation.FixedStep;
            simulation.Tick(simulationStep);
            var spawnDrops = simulation.CaptureDropSnapshots();
            var expectedDropIds = new HashSet<int>(gridDropIds);
            if (spawnDrops.Length != gridDropIds.Count)
            {
                throw new InvalidOperationException(
                    "The seeded drop grid changed size before the simulation started.");
            }

            foreach (var drop in spawnDrops)
            {
                if (!expectedDropIds.Remove(drop.Id)
                    || simulation.ContainsContainer(0, drop.Position)
                    || drop.ContainerMemberships != 0
                    || drop.ContainerAssignment != 0)
                {
                    throw new InvalidOperationException(
                        $"Drop {drop.Id} must start outside the minibarrel and unowned.");
                }
            }

            if (expectedDropIds.Count != 0)
            {
                throw new InvalidOperationException("One or more seeded drops are missing.");
            }

            var durationSeconds = 16;
            var totalFrames = Mathf.CeilToInt(durationSeconds / simulationStep);
            var previousPositions = new Dictionary<int, Vector2>();
            var initialSourceLocalPositions = new Dictionary<int, Vector2>();
            var lastDrops = new Dictionary<int, LiquidDropSnapshot>();
            foreach (var drop in spawnDrops)
            {
                previousPositions.Add(drop.Id, drop.Position);
                initialSourceLocalPositions.Add(
                    drop.Id,
                    GetSourceLocalPosition(root, barrel, drop.Position));
                lastDrops.Add(drop.Id, drop);
            }

            var enteredBarrelFrames = new Dictionary<int, int>();
            var removedDropIds = new HashSet<int>();
            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = 0f;
            var maximumBarrelRise = 0f;
            var barrelStartY = barrel.anchoredPosition.y;
            var barrelStopYAfterContact = float.NaN;
            var barrelStopped = false;
            var firstAccountingMismatch = string.Empty;
            var accountingMismatchFrames = 0;
            var firstUpwardMovementBeforeContact = string.Empty;
            var maximumPositiveUpwardMovement = 0f;
            var maximumPositiveUpwardMovementBeforeContact = 0f;
            var framesOutsideAfterEntry = 0;
            const float BarrelRisePerFrame = 0.5f;
            const float AdditionalBarrelRiseAfterContact = 20f;
            WriteLine(
                $"Fixture: seeded {gridDropIds.Count} drops directly into unowned outside space "
                + $"in a {GridColumns}x{GridRows} grid; "
                + $"opening=({openingStart.x:F3},{openingStart.y:F3})"
                + $"-({openingEnd.x:F3},{openingEnd.y:F3}), "
                + $"openingGap={OpeningGap:F3}px, gridPitch={gridPitch:F3}px, "
                + $"minimumInitialDropSeparation={initialPairwiseDistance:F3}px, "
                + $"barrelRisePerFrame={BarrelRisePerFrame:F3}px, "
                + $"additionalRiseAfterContact={AdditionalBarrelRiseAfterContact:F3}px, "
                + $"traceDuration={totalFrames * simulationStep:F3}s, "
                + $"physicsStep={simulationStep:F6}s.");

            for (var frame = 0; frame <= totalFrames; frame++)
            {
                var barrelWasRising = frame > 0 && !barrelStopped;
                if (barrelWasRising)
                {
                    barrel.anchoredPosition += Vector2.up * BarrelRisePerFrame;
                    maximumBarrelRise = barrel.anchoredPosition.y - barrelStartY;
                    simulation.RefreshContainerGeometry(barrel);
                }

                if (frame > 0)
                {
                    simulation.Tick(simulationStep);
                }

                var drops = simulation.CaptureDropSnapshots();
                if (!simulation.TryGetContainerOpeningPositions(
                        0,
                        out var currentOpeningStart,
                        out var currentOpeningEnd,
                        out var previousOpeningStart,
                        out var previousOpeningEnd))
                {
                    throw new InvalidOperationException(
                        "Could not read the minibarrel's current and previous opening positions.");
                }

                var currentDropsById = new Dictionary<int, LiquidDropSnapshot>();
                foreach (var drop in drops)
                {
                    currentDropsById.Add(drop.Id, drop);
                }

                foreach (var dropId in gridDropIds)
                {
                    if (!currentDropsById.TryGetValue(dropId, out var drop))
                    {
                        if (removedDropIds.Add(dropId))
                        {
                            var lastDrop = lastDrops[dropId];
                            var lastSourceLocal = GetSourceLocalPosition(
                                root,
                                barrel,
                                lastDrop.Position);
                            WriteLine(
                                $"trace frame={frame:D4} t={frame * simulationStep:F3}s "
                                + $"id={dropId} memberships={lastDrop.ContainerMemberships} "
                                + "accountingOwner=removed "
                                + $"position=({lastDrop.Position.x:F3},{lastDrop.Position.y:F3}) "
                                + $"velocity=({lastDrop.Velocity.x:F3},{lastDrop.Velocity.y:F3}) "
                                + $"sourceLocal=({lastSourceLocal.x:F3},{lastSourceLocal.y:F3}) "
                                + "dropDelta=(removed) "
                                + $"liveDrops={drops.Length} removed=true.");
                        }

                        continue;
                    }

                    var insideBarrel = simulation.ContainsContainer(0, drop.Position);
                    var positionMemberships = insideBarrel ? (byte)1 : (byte)0;
                    var expectedOwner = insideBarrel ? (byte)1 : (byte)0;
                    if (drop.ContainerMemberships != positionMemberships
                        || drop.ContainerAssignment != expectedOwner)
                    {
                        accountingMismatchFrames++;
                        if (string.IsNullOrEmpty(firstAccountingMismatch))
                        {
                            firstAccountingMismatch =
                                $"frame={frame}, id={dropId}, "
                                + $"memberships={drop.ContainerMemberships}/"
                                + $"{positionMemberships}, owner={drop.ContainerAssignment}/"
                                + $"{expectedOwner}";
                        }
                    }

                    var sourceLocal = GetSourceLocalPosition(root, barrel, drop.Position);
                    var dropDelta = drop.Position - previousPositions[dropId];
                    var frameMovement = Vector2.Distance(
                        previousPositions[dropId],
                        drop.Position);
                    var sourceDrift = Vector2.Distance(
                        initialSourceLocalPositions[dropId],
                        sourceLocal);
                    var upwardMovement = dropDelta.y;
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceRelativeDrift = Mathf.Max(maximumSourceRelativeDrift, sourceDrift);
                    maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);

                    WriteLine(
                        $"trace frame={frame:D4} t={frame * simulationStep:F3}s "
                        + $"id={drop.Id} memberships={drop.ContainerMemberships} "
                        + $"insideBarrel={insideBarrel} "
                        + $"accountingOwner={drop.ContainerAssignment} "
                        + $"barrelRising={barrelWasRising} "
                        + $"barrelY={barrel.anchoredPosition.y:F3} "
                        + $"openingCurrent=({currentOpeningStart.x:F3},{currentOpeningStart.y:F3})"
                        + $"-({currentOpeningEnd.x:F3},{currentOpeningEnd.y:F3}) "
                        + $"openingPrevious=({previousOpeningStart.x:F3},{previousOpeningStart.y:F3})"
                        + $"-({previousOpeningEnd.x:F3},{previousOpeningEnd.y:F3}) "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + $"dropDelta=({dropDelta.x:F3},{dropDelta.y:F3}) "
                        + $"frameMove={frameMovement:F3} upwardMove={upwardMovement:F3} "
                        + $"sourceDrift={sourceDrift:F3} removed=false.");

                    if (barrelWasRising && upwardMovement > 0.001f)
                    {
                        maximumPositiveUpwardMovement = Mathf.Max(
                            maximumPositiveUpwardMovement,
                            upwardMovement);
                        if (!enteredBarrelFrames.ContainsKey(dropId))
                        {
                            maximumPositiveUpwardMovementBeforeContact = Mathf.Max(
                                maximumPositiveUpwardMovementBeforeContact,
                                upwardMovement);
                            if (string.IsNullOrEmpty(firstUpwardMovementBeforeContact))
                            {
                                firstUpwardMovementBeforeContact =
                                    $"frame={frame}, id={dropId}, deltaY={upwardMovement:F3}px";
                            }
                        }
                    }

                    if (!enteredBarrelFrames.ContainsKey(dropId) && insideBarrel)
                    {
                        enteredBarrelFrames.Add(dropId, frame);
                        WriteLine(
                            $"Minibarrel contacted drop id={dropId} at frame={frame}; "
                            + $"captured={enteredBarrelFrames.Count}/{gridDropIds.Count}, "
                            + $"position=({drop.Position.x:F3},{drop.Position.y:F3}), "
                            + $"barrelY={barrel.anchoredPosition.y:F3}.");
                    }
                    else if (enteredBarrelFrames.ContainsKey(dropId) && !insideBarrel)
                    {
                        framesOutsideAfterEntry++;
                    }

                    previousPositions[dropId] = drop.Position;
                    lastDrops[dropId] = drop;
                }

                if (enteredBarrelFrames.Count == gridDropIds.Count
                    && float.IsNaN(barrelStopYAfterContact))
                {
                    barrelStopYAfterContact = barrel.anchoredPosition.y
                        + AdditionalBarrelRiseAfterContact;
                    WriteLine(
                        $"Minibarrel captured all {gridDropIds.Count} drops at frame={frame}; "
                        + $"continue rising {AdditionalBarrelRiseAfterContact:F3}px to "
                        + $"targetY={barrelStopYAfterContact:F3}.");
                }

                if (!float.IsNaN(barrelStopYAfterContact)
                    && !barrelStopped
                    && barrel.anchoredPosition.y >= barrelStopYAfterContact - 0.001f)
                {
                    barrelStopped = true;
                    WriteLine(
                        $"Minibarrel stopped after extra lift at frame={frame}; "
                        + $"barrelY={barrel.anchoredPosition.y:F3}, "
                        + $"targetY={barrelStopYAfterContact:F3}.");
                }
            }

            WriteLine(
                $"Observations: enteredDrops={enteredBarrelFrames.Count}/{gridDropIds.Count}, "
                + $"barrelStopped={barrelStopped}, barrelRise={maximumBarrelRise:F3}px, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px, "
                + $"maximumSourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"maximumVelocity={maximumVelocity:F3}px/s, "
                + $"maximumPositiveUpwardMovement={maximumPositiveUpwardMovement:F3}px, "
                + $"maximumPositiveUpwardMovementBeforeContact="
                + $"{maximumPositiveUpwardMovementBeforeContact:F3}px, "
                + $"firstUpwardMovementBeforeContact={firstUpwardMovementBeforeContact}, "
                + $"framesOutsideAfterEntry={framesOutsideAfterEntry}, "
                + $"accountingMismatchFrames={accountingMismatchFrames}, "
                + $"removedDrops={removedDropIds.Count}, "
                + $"firstAccountingMismatch={firstAccountingMismatch}.");
            if (!string.IsNullOrEmpty(firstUpwardMovementBeforeContact))
            {
                throw new InvalidOperationException(
                    $"The minibarrel opening raised an outside drop before contact by up to "
                    + $"{maximumPositiveUpwardMovementBeforeContact:F3}px while rising "
                    + $"({firstUpwardMovementBeforeContact}).");
            }

            if (!string.IsNullOrEmpty(firstAccountingMismatch))
            {
                throw new InvalidOperationException(
                    $"Drop membership and accounting diverged for {accountingMismatchFrames} "
                    + $"frames: {firstAccountingMismatch}; "
                    + $"outside-after-entry frames={framesOutsideAfterEntry}.");
            }

            if (framesOutsideAfterEntry > 0)
            {
                throw new InvalidOperationException(
                    $"{framesOutsideAfterEntry} drop-frame(s) left the minibarrel outline "
                    + "after first entering it.");
            }

            if (removedDropIds.Count > 0)
            {
                throw new InvalidOperationException(
                    $"{removedDropIds.Count} tracked drop(s) were removed.");
            }

            if (enteredBarrelFrames.Count != gridDropIds.Count)
            {
                throw new InvalidOperationException(
                    $"Only {enteredBarrelFrames.Count} of {gridDropIds.Count} drops entered "
                    + "the minibarrel.");
            }

            if (!barrelStopped)
            {
                throw new InvalidOperationException(
                    "The minibarrel did not rise until it contained the outside drop grid.");
            }

            WriteLine(
                $"PASS: all {gridDropIds.Count} outside drops entered the rising minibarrel "
                + "without being moved upward by its opening before contact.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunSyringeIntoMiniBarrelScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("minibarreltop", out var barrelBoundary)
                || !barrelBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    "Generated coffee or minibarrel boundaries are missing.");
            }

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var barrelArea = EstimateArea(barrelBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || barrelArea <= 0d)
            {
                throw new InvalidOperationException("Could not calculate gameplay container areas.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{SyringeIntoMiniBarrelScenario}' started at {DateTime.Now:O}.");

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException(
                    $"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject(
                "SyringeIntoMiniBarrelDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject(
                "SyringeIntoMiniBarrelDiagnosticsScreen",
                typeof(RectTransform)).GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject(
                "SyringeIntoMiniBarrelDiagnosticsRoot",
                typeof(RectTransform)).GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            const float syringeCapacity = CenterBottleSyringeCapacity;
            const float syringeAmount = 1f;
            const float barrelAmount = 1f;
            var barrelSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(
                    repositoryRoot,
                    "resources",
                    "sprites",
                    "containers",
                    "minibarreltop.png"));
            var syringe = CreateContainer(
                root,
                "PartiallyFilledSyringe",
                new Vector2(30f, 141f));
            var barrel = CreateContainer(root, "PartiallyFilledMiniBarrel", barrelSpriteSize);
            var barrelScale = LiquidContainerLayout.TryGetAreaScaledScale(
                MiniBarrelCapacity,
                ReferenceCapacity,
                referenceArea,
                barrelArea,
                out var calculatedBarrelScale)
                ? calculatedBarrelScale
                : throw new InvalidOperationException("Could not calculate the minibarrel scale.");
            var syringeScale =
                LiquidContainerLayout.ContainerScale * CenterBottleSyringeScaleMultiplier;
            syringe.localScale = Vector3.one * syringeScale;
            barrel.localScale = Vector3.one * barrelScale;
            syringe.localRotation = Quaternion.identity;
            barrel.localRotation = Quaternion.identity;
            barrel.anchoredPosition = Vector2.zero;

            Vector2 SyringeFromTop(float x, float y)
            {
                return new Vector2(x - 15f, 70.5f - y);
            }

            var syringeOutline = new[]
            {
                SyringeFromTop(6f, 12f),
                SyringeFromTop(24f, 12f),
                SyringeFromTop(24f, 87f),
                SyringeFromTop(6f, 87f),
                SyringeFromTop(6f, 12f)
            };
            var syringeFluidBottom = SyringeFromTop(6f, 87f).y;
            var syringeFluidTop = SyringeFromTop(6f, 12f).y;
            var syringeBodyBottom = SyringeFromTop(15f, 87f).y;
            var barrelOpening = (Vector2)root.InverseTransformPoint(
                barrel.TransformPoint(barrelBoundary.OpeningPosition));
            var barrelMinimumY = float.PositiveInfinity;
            foreach (var point in barrelBoundary.WallCenterlinePoints)
            {
                barrelMinimumY = Mathf.Min(barrelMinimumY, point.y);
            }

            var barrelBottom = (Vector2)root.InverseTransformPoint(
                barrel.TransformPoint(new Vector2(0f, barrelMinimumY)));
            var startPosition = new Vector2(
                barrelOpening.x,
                barrelOpening.y + 20f - syringeBodyBottom * syringeScale);
            var endPosition = new Vector2(
                barrelOpening.x,
                barrelBottom.y
                    + LiquidSimulation.DefaultDropRadius * 3f
                    - syringeBodyBottom * syringeScale);
            syringe.anchoredPosition = startPosition;
            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, syringe, barrel);
            root.localScale = Vector3.one * fitScale;

            var waterColor = new Color(0.16f, 0.5f, 0.95f);
            var syringeLiquids = new[]
            {
                new LiquidProfileEntry("water", syringeAmount, waterColor)
            };
            var barrelLiquids = new[]
            {
                new LiquidProfileEntry("water", barrelAmount, waterColor)
            };
            const int barrelReceiverIndex = 0;
            const int syringeSourceIndex = 1;
            var simulation = new LiquidSimulation(
                root,
                barrel,
                barrelBoundary.WallCenterlinePoints,
                MiniBarrelCapacity,
                syringe,
                syringeOutline,
                syringeCapacity,
                barrelAmount,
                syringeAmount,
                barrelLiquids,
                syringeLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.SetSyringePistonPosition(
                syringeSourceIndex,
                Mathf.Lerp(
                    syringeFluidBottom,
                    syringeFluidTop,
                    syringeAmount / syringeCapacity));
            simulation.ConfigureForMinigame(false);

            bool IsSyringeInsideBarrel()
            {
                var syringeCenter = (Vector2)root.InverseTransformPoint(
                    syringe.TransformPoint(Vector2.zero));
                foreach (var point in syringeOutline)
                {
                    var rootPoint = (Vector2)root.InverseTransformPoint(
                        syringe.TransformPoint(point));
                    var interiorPoint = Vector2.Lerp(rootPoint, syringeCenter, 0.02f);
                    if (!simulation.ContainsContainer(barrelReceiverIndex, interiorPoint))
                    {
                        return false;
                    }
                }

                return true;
            }

            const int durationSeconds = 16;
            const int movementDurationSeconds = 8;
            var totalFrames = durationSeconds * GameUpdatesPerSecond;
            var movementFrames = movementDurationSeconds * GameUpdatesPerSecond;
            var initialDrops = simulation.CaptureDropSnapshots();
            var previousDrops = new Dictionary<int, LiquidDropSnapshot>();
            var initialSyringeLocalPositions = new Dictionary<int, Vector2>();
            foreach (var drop in initialDrops)
            {
                previousDrops[drop.Id] = drop;
                initialSyringeLocalPositions[drop.Id] =
                    GetSourceLocalPosition(root, syringe, drop.Position);
            }

            var initialSyringeDropId = -1;
            foreach (var drop in initialDrops)
            {
                if (drop.ContainerAssignment == syringeSourceIndex + 1)
                {
                    initialSyringeDropId = drop.Id;
                    break;
                }
            }

            var maximumSyringeFrameMovement = 0f;
            var maximumSyringeSourceRelativeDrift = 0f;
            var maximumSyringeVelocity = 0f;
            var syringeDropRemoved = false;
            var syringeDropRemovalFrame = -1;
            var initialLiquid = 0;
            foreach (var drop in initialDrops)
            {
                initialLiquid += drop.Volume;
            }

            WriteLine(
                $"Fixture: syringe={syringeAmount:F0}/{syringeCapacity:F0}ml "
                + $"barrel={barrelAmount:F0}/{MiniBarrelCapacity:F0}ml, "
                + $"roles=(syringe source index {syringeSourceIndex}, "
                + $"barrel receiver index {barrelReceiverIndex}), "
                + $"initialDrops={initialDrops.Length}, initialLiquid={initialLiquid}ml, "
                + $"syringeStart=({startPosition.x:F2},{startPosition.y:F2}), "
                + $"syringeEnd=({endPosition.x:F2},{endPosition.y:F2}), "
                + $"barrelOpening=({barrelOpening.x:F2},{barrelOpening.y:F2}), "
                + $"barrelBottomY={barrelBottom.y:F2}, "
                + $"movement={movementDurationSeconds}s trace={durationSeconds}s.");

            for (var frame = 0; frame <= totalFrames; frame++)
            {
                if (frame > 0 && frame <= movementFrames)
                {
                    var progress = (float)frame / movementFrames;
                    syringe.anchoredPosition = Vector2.Lerp(
                        startPosition,
                        endPosition,
                        progress);
                    simulation.RefreshContainerGeometry(syringe);
                }

                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var liveDropIds = new HashSet<int>();
                foreach (var drop in drops)
                {
                    liveDropIds.Add(drop.Id);
                    var insideSyringe = simulation.ContainsContainer(
                        syringeSourceIndex,
                        drop.Position);
                    var insideBarrel = simulation.ContainsContainer(
                        barrelReceiverIndex,
                        drop.Position);
                    var syringeLocal = GetSourceLocalPosition(root, syringe, drop.Position);
                    var hasPrevious = previousDrops.TryGetValue(drop.Id, out var previousDrop);
                    var frameMovement = hasPrevious
                        ? Vector2.Distance(previousDrop.Position, drop.Position)
                        : 0f;
                    var initialSyringeLocal = initialSyringeLocalPositions.TryGetValue(
                        drop.Id,
                        out var initialLocal)
                        ? initialLocal
                        : syringeLocal;
                    var sourceRelativeDrift = Vector2.Distance(
                        initialSyringeLocal,
                        syringeLocal);
                    if (drop.Id == initialSyringeDropId)
                    {
                        maximumSyringeFrameMovement = Mathf.Max(
                            maximumSyringeFrameMovement,
                            frameMovement);
                        maximumSyringeSourceRelativeDrift = Mathf.Max(
                            maximumSyringeSourceRelativeDrift,
                            sourceRelativeDrift);
                        maximumSyringeVelocity = Mathf.Max(
                            maximumSyringeVelocity,
                            drop.Velocity.magnitude);
                    }

                    var ownerIndex = drop.ContainerAssignment > 0
                        ? drop.ContainerAssignment - 1
                        : byte.MaxValue;
                    var ownerLocal = ownerIndex == syringeSourceIndex
                        ? GetSourceLocalPosition(root, syringe, drop.Position)
                        : ownerIndex == barrelReceiverIndex
                            ? GetSourceLocalPosition(root, barrel, drop.Position)
                            : Vector2.zero;
                    var ownerLocalText = ownerIndex < 2
                        ? $"({ownerLocal.x:F3},{ownerLocal.y:F3})"
                        : "unassigned";
                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} "
                        + $"insideSyringe={insideSyringe} insideBarrel={insideBarrel} "
                        + $"memberships={drop.ContainerMemberships} "
                        + $"accountingOwner={drop.ContainerAssignment} "
                        + $"syringeOwned={simulation.GetContainerLiquidAmount(syringeSourceIndex):F3}ml "
                        + $"barrelOwned={simulation.GetContainerLiquidAmount(barrelReceiverIndex):F3}ml "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"syringeLocal=({syringeLocal.x:F3},{syringeLocal.y:F3}) "
                        + $"ownerLocal={ownerLocalText} "
                        + $"frameMove={frameMovement:F3} "
                        + $"sourceRelativeDrift={sourceRelativeDrift:F3} removed=false.");
                }

                foreach (var previous in previousDrops)
                {
                    if (liveDropIds.Contains(previous.Key))
                    {
                        continue;
                    }

                    var removedDrop = previous.Value;
                    var removedPosition = removedDrop.Position;
                    var removedVelocity = removedDrop.Velocity;
                    var removedMemberships = removedDrop.ContainerMemberships;
                    var removedOwner = removedDrop.ContainerAssignment;
                    if (simulation.TryGetLastOffscreenRemovedDropState(
                            previous.Key,
                            out var lastPosition,
                            out var lastVelocity,
                            out var lastMemberships,
                            out var lastOwner))
                    {
                        removedPosition = lastPosition;
                        removedVelocity = lastVelocity;
                        removedMemberships = lastMemberships;
                        removedOwner = lastOwner;
                    }

                    var syringeLocal = GetSourceLocalPosition(
                        root,
                        syringe,
                        removedPosition);
                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={previous.Key} volume={removedDrop.Volume} "
                        + $"memberships={removedMemberships} accountingOwner={removedOwner} "
                        + $"position=({removedPosition.x:F3},{removedPosition.y:F3}) "
                        + $"velocity=({removedVelocity.x:F3},{removedVelocity.y:F3}) "
                        + $"syringeLocal=({syringeLocal.x:F3},{syringeLocal.y:F3}) "
                        + "frameMove=removed sourceRelativeDrift=removed removed=true.");
                    if (previous.Key == initialSyringeDropId)
                    {
                        syringeDropRemoved = true;
                        syringeDropRemovalFrame = frame;
                    }
                }

                var liveLiquid = 0;
                foreach (var drop in drops)
                {
                    liveLiquid += drop.Volume;
                }

                WriteLine(
                    $"membership frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                    + $"syringeOwned={simulation.GetContainerLiquidAmount(syringeSourceIndex):F3}ml "
                    + $"barrelOwned={simulation.GetContainerLiquidAmount(barrelReceiverIndex):F3}ml "
                    + $"live={liveLiquid}/{initialLiquid}ml "
                    + $"particles={drops.Length} syringeInsideBarrel={IsSyringeInsideBarrel()}.");

                previousDrops.Clear();
                foreach (var drop in drops)
                {
                    previousDrops[drop.Id] = drop;
                }
            }

            var finalDrops = simulation.CaptureDropSnapshots();
            var finalLiquid = 0;
            foreach (var drop in finalDrops)
            {
                finalLiquid += drop.Volume;
            }

            WriteLine(
                $"Observations: finalSyringe={simulation.GetContainerLiquidAmount(syringeSourceIndex):F3}ml, "
                + $"finalBarrel={simulation.GetContainerLiquidAmount(barrelReceiverIndex):F3}ml, "
                + $"liveLiquid={finalLiquid}ml/{initialLiquid}ml, "
                + $"finalDrops={finalDrops.Length}, "
                + $"syringeInsideBarrel={IsSyringeInsideBarrel()}, "
                + $"trackedSyringeDropId={initialSyringeDropId}, "
                + $"trackedSyringeDropRemoved={syringeDropRemoved}, "
                + $"trackedSyringeDropRemovalFrame={syringeDropRemovalFrame}, "
                + $"maximumSyringeFrameMovement={maximumSyringeFrameMovement:F3}px/frame, "
                + $"maximumSyringeSourceRelativeDrift="
                + $"{maximumSyringeSourceRelativeDrift:F3}px, "
                + $"maximumSyringeVelocity={maximumSyringeVelocity:F3}px/s.");
            WriteLine(
                "PASS: 16-second syringe/barrel observation completed; "
                + "no behavior assertions were applied.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }

            EditorApplication.Exit(exitCode);
        }
    }

    private static void RunBottleLoweredIntoMiniBarrelScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("minibarreltop", out var barrelBoundary)
                || !bottleBoundary.HasOpening
                || !barrelBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    "Generated coffee, water-bottle, or minibarrel boundaries are missing.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = false
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{BottleLoweredIntoMiniBarrelScenario}' started at {DateTime.Now:O}.");

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
            var barrelArea = EstimateArea(barrelBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || bottleArea <= 0d || barrelArea <= 0d)
            {
                throw new InvalidOperationException("Could not calculate gameplay container areas.");
            }

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException(
                    $"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject(
                "BottleLoweredIntoMiniBarrelDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject(
                "BottleLoweredIntoMiniBarrelDiagnosticsScreen",
                typeof(RectTransform)).GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject(
                "BottleLoweredIntoMiniBarrelDiagnosticsRoot",
                typeof(RectTransform)).GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
            var barrelSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "minibarreltop.png"));
            var bottle = CreateContainer(root, "FullWaterBottle", bottleSpriteSize);
            var barrel = CreateContainer(root, "EmptyMiniBarrel", barrelSpriteSize);
            if (!LiquidContainerLayout.TryGetAreaScaledScale(
                    WaterBottleCapacity,
                    ReferenceCapacity,
                    referenceArea,
                    bottleArea,
                    out var bottleScale)
                || !LiquidContainerLayout.TryGetAreaScaledScale(
                    MiniBarrelCapacity,
                    ReferenceCapacity,
                    referenceArea,
                    barrelArea,
                    out var barrelScale))
            {
                throw new InvalidOperationException("Could not calculate container scales.");
            }

            bottle.localScale = Vector3.one * bottleScale;
            barrel.localScale = Vector3.one * barrelScale;
            bottle.localRotation = Quaternion.identity;
            barrel.localRotation = Quaternion.identity;
            bottle.anchoredPosition = Vector2.zero;
            barrel.anchoredPosition = Vector2.zero;
            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, bottle, barrel);
            if (fitScale <= 0f)
            {
                throw new InvalidOperationException("Could not fit the containers on screen.");
            }

            root.localScale = Vector3.one * fitScale;

            var bottleMinimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var bottleMaximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var point in bottleBoundary.WallCenterlinePoints)
            {
                var rootPoint = (Vector2)root.InverseTransformPoint(bottle.TransformPoint(point));
                bottleMinimum = Vector2.Min(bottleMinimum, rootPoint);
                bottleMaximum = Vector2.Max(bottleMaximum, rootPoint);
            }

            var barrelMinimum = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var barrelMaximum = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            foreach (var point in barrelBoundary.WallCenterlinePoints)
            {
                var rootPoint = (Vector2)root.InverseTransformPoint(barrel.TransformPoint(point));
                barrelMinimum = Vector2.Min(barrelMinimum, rootPoint);
                barrelMaximum = Vector2.Max(barrelMaximum, rootPoint);
            }

            var bottleBoundsCenter = (bottleMinimum + bottleMaximum) * 0.5f;
            var barrelBoundsCenter = (barrelMinimum + barrelMaximum) * 0.5f;
            var finalBottlePosition = barrelBoundsCenter - bottleBoundsCenter;
            var bottleBottomOffset = bottleMinimum.y - bottle.anchoredPosition.y;
            var barrelOpening = (Vector2)root.InverseTransformPoint(
                barrel.TransformPoint(barrelBoundary.OpeningPosition));
            const float OpeningClearance = 20f;
            var startBottlePosition = new Vector2(
                finalBottlePosition.x,
                barrelOpening.y + OpeningClearance - bottleBottomOffset);
            if (startBottlePosition.y <= finalBottlePosition.y)
            {
                throw new InvalidOperationException(
                    "The bottle's lowered motion path must move down into the minibarrel.");
            }

            bottle.anchoredPosition = startBottlePosition;
            var bottleOpeningWidth = bottleBoundary.OpeningWidth;
            var barrelOpeningWidth = barrelBoundary.OpeningWidth;
            var bottleOpeningLeft = bottleBoundary.OpeningPosition
                + Vector2.left * (bottleOpeningWidth * 0.5f);
            var bottleOpeningRight = bottleBoundary.OpeningPosition
                + Vector2.right * (bottleOpeningWidth * 0.5f);
            var barrelOpeningLeft = barrelBoundary.OpeningPosition
                + Vector2.left * (barrelOpeningWidth * 0.5f);
            var barrelOpeningRight = barrelBoundary.OpeningPosition
                + Vector2.right * (barrelOpeningWidth * 0.5f);
            var bottleLiquids = new[]
            {
                new LiquidProfileEntry("water", 1f, new Color(0.16f, 0.5f, 0.95f))
            };
            var simulation = new LiquidSimulation(
                root,
                bottle,
                bottleBoundary.WallCenterlinePoints,
                WaterBottleCapacity,
                barrel,
                barrelBoundary.WallCenterlinePoints,
                MiniBarrelCapacity,
                1f,
                0f,
                bottleLiquids,
                Array.Empty<LiquidProfileEntry>(),
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true,
                firstOpeningWidth: bottleOpeningWidth,
                secondOpeningWidth: barrelOpeningWidth,
                firstOpeningLeft: bottleOpeningLeft,
                firstOpeningRight: bottleOpeningRight,
                secondOpeningLeft: barrelOpeningLeft,
                secondOpeningRight: barrelOpeningRight);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 1
                || initialDrops[0].Volume != 1
                || initialDrops[0].ContainerMemberships != 1
                || initialDrops[0].ContainerAssignment != 1
                || simulation.ContainsContainer(1, initialDrops[0].Position))
            {
                throw new InvalidOperationException(
                    "Expected one 1 ml drop inside the bottle and outside the minibarrel.");
            }

            bool IsBottleFullyInsideMiniBarrel()
            {
                var bottleCenter = (Vector2)root.InverseTransformPoint(
                    bottle.TransformPoint(Vector2.zero));
                foreach (var point in bottleBoundary.WallCenterlinePoints)
                {
                    var rootPoint = (Vector2)root.InverseTransformPoint(
                        bottle.TransformPoint(point));
                    var interiorPoint = Vector2.Lerp(rootPoint, bottleCenter, 0.02f);
                    if (!simulation.ContainsContainer(1, interiorPoint))
                    {
                        return false;
                    }
                }

                return true;
            }

            const int DurationSeconds = 16;
            const int MovementDurationSeconds = 8;
            const float LiquidAmount = 1f;
            var totalFrames = DurationSeconds * GameUpdatesPerSecond;
            var movementFrames = MovementDurationSeconds * GameUpdatesPerSecond;
            var initialDrop = initialDrops[0];
            var previousPosition = initialDrop.Position;
            var initialBottleLocal = GetSourceLocalPosition(root, bottle, initialDrop.Position);
            var lastDrop = initialDrop;
            var firstDualMembershipFrame = -1;
            var firstFullyInsideFrame = -1;
            var dualMembershipFramesAfterFullContainment = 0;
            var membershipMismatchFrames = 0;
            var firstMembershipMismatch = string.Empty;
            var removed = false;
            var maximumFrameMovement = 0f;
            var maximumBottleRelativeDrift = 0f;
            var maximumVelocity = 0f;

            WriteLine(
                $"Fixture: full water bottle={bottleSpriteSize.x:F0}x{bottleSpriteSize.y:F0}, "
                + $"liquid={LiquidAmount:F0}ml, scale={bottleScale:F4}; "
                + $"empty minibarrel={barrelSpriteSize.x:F0}x{barrelSpriteSize.y:F0}, "
                + $"scale={barrelScale:F4}; "
                + $"bottleStart=({startBottlePosition.x:F2},{startBottlePosition.y:F2}), "
                + $"bottleEnd=({finalBottlePosition.x:F2},{finalBottlePosition.y:F2}), "
                + $"barrelOpeningY={barrelOpening.y:F2}, "
                + $"movement={MovementDurationSeconds}s, trace={DurationSeconds}s.");

            for (var frame = 0; frame <= totalFrames; frame++)
            {
                if (frame > 0)
                {
                    var progress = Mathf.Clamp01((float)frame / movementFrames);
                    bottle.anchoredPosition = Vector2.Lerp(
                        startBottlePosition,
                        finalBottlePosition,
                        progress);
                    simulation.RefreshContainerGeometry(bottle);
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var bottleFullyInside = IsBottleFullyInsideMiniBarrel();
                if (bottleFullyInside && firstFullyInsideFrame < 0)
                {
                    firstFullyInsideFrame = frame;
                    WriteLine(
                        $"Bottle fully entered minibarrel at frame={frame}, "
                        + $"t={frame * UpdateDeltaTime:F3}s.");
                }

                if (drops.Length != 1 || drops[0].Id != initialDrop.Id)
                {
                    if (!removed)
                    {
                        removed = true;
                        var lastLocal = GetSourceLocalPosition(root, bottle, lastDrop.Position);
                        WriteLine(
                            $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                            + $"id={initialDrop.Id} memberships={lastDrop.ContainerMemberships} "
                            + "accountingOwner=removed "
                            + $"position=({lastDrop.Position.x:F3},{lastDrop.Position.y:F3}) "
                            + $"velocity=({lastDrop.Velocity.x:F3},{lastDrop.Velocity.y:F3}) "
                            + $"sourceLocal=({lastLocal.x:F3},{lastLocal.y:F3}) "
                            + "dropDelta=(removed) removed=true.");
                    }

                    continue;
                }

                var drop = drops[0];
                var insideBottle = simulation.ContainsContainer(0, drop.Position);
                var insideBarrel = simulation.ContainsContainer(1, drop.Position);
                var expectedMemberships = (byte)(
                    (insideBottle ? 1 : 0) | (insideBarrel ? 2 : 0));
                var expectedOwnerIndex = simulation.GetContainerIndexAtPoint(drop.Position);
                var expectedOwner = expectedOwnerIndex >= 0
                    ? (byte)(expectedOwnerIndex + 1)
                    : (byte)0;
                if (drop.ContainerMemberships != expectedMemberships
                    || drop.ContainerAssignment != expectedOwner)
                {
                    membershipMismatchFrames++;
                    if (string.IsNullOrEmpty(firstMembershipMismatch))
                    {
                        firstMembershipMismatch =
                            $"frame={frame}, id={drop.Id}, "
                            + $"storedMemberships={drop.ContainerMemberships}, "
                            + $"positionMemberships={expectedMemberships}, "
                            + $"storedOwner={drop.ContainerAssignment}, "
                            + $"positionOwner={expectedOwner}";
                    }
                }

                if (drop.ContainerMemberships == 3 && firstDualMembershipFrame < 0)
                {
                    firstDualMembershipFrame = frame;
                }

                if (bottleFullyInside && drop.ContainerMemberships == 3)
                {
                    dualMembershipFramesAfterFullContainment++;
                }

                var sourceLocal = GetSourceLocalPosition(root, bottle, drop.Position);
                var dropDelta = drop.Position - previousPosition;
                var frameMovement = Vector2.Distance(previousPosition, drop.Position);
                var bottleRelativeDrift = Vector2.Distance(initialBottleLocal, sourceLocal);
                maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                maximumBottleRelativeDrift = Mathf.Max(
                    maximumBottleRelativeDrift,
                    bottleRelativeDrift);
                maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);
                WriteLine(
                    $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                    + $"id={drop.Id} volume={drop.Volume} "
                    + $"insideBottle={insideBottle} insideBarrel={insideBarrel} "
                    + $"bottleFullyInsideBarrel={bottleFullyInside} "
                    + $"memberships={drop.ContainerMemberships} "
                    + $"accountingOwner={drop.ContainerAssignment} "
                    + $"bottleOwned={simulation.GetContainerLiquidAmount(0):F3}ml "
                    + $"barrelOwned={simulation.GetContainerLiquidAmount(1):F3}ml "
                    + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                    + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                    + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                    + $"dropDelta=({dropDelta.x:F3},{dropDelta.y:F3}) "
                    + $"frameMove={frameMovement:F3} "
                    + $"bottleRelativeDrift={bottleRelativeDrift:F3} removed=false.");

                previousPosition = drop.Position;
                lastDrop = drop;
            }

            var finalDrops = simulation.CaptureDropSnapshots();
            var finalBottleAmount = simulation.GetContainerLiquidAmount(0);
            var finalBarrelAmount = simulation.GetContainerLiquidAmount(1);
            var finalDrop = finalDrops.Length == 1 ? finalDrops[0] : default;
            var finalBottleFullyInside = IsBottleFullyInsideMiniBarrel();
            var finalInsideBottle = finalDrops.Length == 1
                && simulation.ContainsContainer(0, finalDrop.Position);
            var finalInsideBarrel = finalDrops.Length == 1
                && simulation.ContainsContainer(1, finalDrop.Position);
            var finalPositionMemberships = (byte)(
                (finalInsideBottle ? 1 : 0) | (finalInsideBarrel ? 2 : 0));
            WriteLine(
                $"Observations: finalBottleFullyInsideBarrel={finalBottleFullyInside}, "
                + $"firstFullyInsideFrame={firstFullyInsideFrame}, "
                + $"firstDualMembershipFrame={firstDualMembershipFrame}, "
                + $"dualMembershipFramesAfterContainment="
                + $"{dualMembershipFramesAfterFullContainment}, "
                + $"finalPositionMemberships={finalPositionMemberships}, "
                + $"finalMemberships={finalDrop.ContainerMemberships}, "
                + $"finalOwner={finalDrop.ContainerAssignment}, "
                + $"finalBottle={finalBottleAmount:F3}ml, "
                + $"finalBarrel={finalBarrelAmount:F3}ml, removed={removed}, "
                + $"membershipMismatchFrames={membershipMismatchFrames}, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px, "
                + $"maximumBottleRelativeDrift={maximumBottleRelativeDrift:F3}px, "
                + $"maximumVelocity={maximumVelocity:F3}px/s, "
                + $"firstMembershipMismatch={firstMembershipMismatch}.");

            if (!finalBottleFullyInside
                || firstFullyInsideFrame < 0
                || dualMembershipFramesAfterFullContainment == 0
                || finalDrops.Length != 1
                || finalDrop.ContainerMemberships != 3
                || finalDrop.ContainerAssignment != 1
                || Mathf.Abs(finalBottleAmount - LiquidAmount) > 0.001f
                || Mathf.Abs(finalBarrelAmount) > 0.001f
                || simulation.Count != (int)LiquidAmount
                || removed
                || membershipMismatchFrames > 0)
            {
                throw new InvalidOperationException(
                    "After the bottle was lowered fully inside the minibarrel, the water drop "
                    + "did not remain a dual-membered, bottle-owned drop with conserved liquid. "
                    + $"Final position memberships={finalPositionMemberships}, "
                    + $"stored memberships={finalDrop.ContainerMemberships}, "
                    + $"stored owner={finalDrop.ContainerAssignment}, "
                    + $"first mismatch={firstMembershipMismatch}.");
            }

            WriteLine(
                "PASS: the bottle entered the minibarrel; its liquid had both container "
                + "memberships while remaining accounted only to the bottle.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

    private static void RunUprightRealContainerSubmersionScenario(string scenarioName)
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            var partialSubmersion = scenarioName == SlowBottlePartialSubmersionScenario;
            var swappedIndices = scenarioName == MiniBarrelSourceUprightBottleSwappedIndicesScenario;
            var testNumber = partialSubmersion
                ? SlowBottlePartialSubmersionTestNumber
                : swappedIndices
                    ? MiniBarrelSourceUprightBottleSwappedIndicesTestNumber
                    : MiniBarrelSourceUprightBottleTestNumber;
            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("minibarreltop", out var barrelBoundary)
                || !bottleBoundary.HasOpening
                || !barrelBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    "Generated coffee, water-bottle, or minibarrel boundaries are missing.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = false
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Test {testNumber}: scenario '{scenarioName}' started at {DateTime.Now:O}.");

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
            var barrelArea = EstimateArea(barrelBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || bottleArea <= 0d || barrelArea <= 0d)
            {
                throw new InvalidOperationException("Could not calculate gameplay container areas.");
            }

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException($"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject("UprightSubmersionDiagnosticsCanvas", typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject("UprightSubmersionDiagnosticsScreen", typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject("UprightSubmersionDiagnosticsRoot", typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
            var barrelSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "minibarreltop.png"));
            var bottle = CreateContainer(root, "UprightWaterBottle", bottleSpriteSize);
            var barrel = CreateContainer(root, "UprightMiniBarrel", barrelSpriteSize);
            var bottleScale = LiquidContainerLayout.TryGetAreaScaledScale(
                WaterBottleCapacity,
                ReferenceCapacity,
                referenceArea,
                bottleArea,
                out var calculatedBottleScale)
                ? calculatedBottleScale
                : throw new InvalidOperationException("Could not calculate the water-bottle scale.");
            var barrelScale = LiquidContainerLayout.TryGetAreaScaledScale(
                MiniBarrelCapacity,
                ReferenceCapacity,
                referenceArea,
                barrelArea,
                out var calculatedBarrelScale)
                ? calculatedBarrelScale
                : throw new InvalidOperationException("Could not calculate the minibarrel scale.");
            bottle.localScale = Vector3.one * bottleScale;
            barrel.localScale = Vector3.one * barrelScale;
            bottle.localRotation = Quaternion.identity;
            barrel.localRotation = Quaternion.identity;
            barrel.anchoredPosition = Vector2.zero;

            var barrelOpening = (Vector2)root.InverseTransformPoint(
                barrel.TransformPoint(barrelBoundary.OpeningPosition));
            var bottleOpening = bottleBoundary.OpeningPosition;
            var initialOpening = barrelOpening
                + Vector2.up * LiquidSimulation.DefaultDropRadius * 3f;
            bottle.anchoredPosition += initialOpening - (Vector2)root.InverseTransformPoint(
                bottle.TransformPoint(bottleOpening));
            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, bottle, barrel);
            root.localScale = Vector3.one * fitScale;
            barrelOpening = (Vector2)root.InverseTransformPoint(
                barrel.TransformPoint(barrelBoundary.OpeningPosition));
            if (partialSubmersion)
            {
                var bottleMinimumY = float.PositiveInfinity;
                foreach (var point in bottleBoundary.WallCenterlinePoints)
                {
                    bottleMinimumY = Mathf.Min(bottleMinimumY, point.y);
                }

                var bottleBottom = (Vector2)root.InverseTransformPoint(
                    bottle.TransformPoint(new Vector2(0f, bottleMinimumY)));
                var startBottomY = barrelOpening.y
                    + LiquidSimulation.DefaultDropRadius * 4f;
                bottle.anchoredPosition += Vector2.up * (startBottomY - bottleBottom.y);
            }

            var receiverCapacity = WaterBottleCapacity;
            var sourceContainer = barrel;
            var sourceCapacity = MiniBarrelCapacity;
            const float receiverAmount = 0f;
            const float sourceAmount = MiniBarrelCapacity;
            var waterColor = new Color(0.16f, 0.5f, 0.95f);
            var bottleLiquids = Array.Empty<LiquidProfileEntry>();
            var barrelLiquids = new[]
            {
                new LiquidProfileEntry("water", sourceAmount, waterColor)
            };
            var firstContainer = swappedIndices ? barrel : bottle;
            var firstBoundary = swappedIndices ? barrelBoundary : bottleBoundary;
            var firstCapacity = swappedIndices ? sourceCapacity : receiverCapacity;
            var firstAmount = swappedIndices ? sourceAmount : receiverAmount;
            var firstLiquids = swappedIndices ? barrelLiquids : bottleLiquids;
            var secondContainer = swappedIndices ? bottle : barrel;
            var secondBoundary = swappedIndices ? bottleBoundary : barrelBoundary;
            var secondCapacity = swappedIndices ? receiverCapacity : sourceCapacity;
            var secondAmount = swappedIndices ? receiverAmount : sourceAmount;
            var secondLiquids = swappedIndices ? bottleLiquids : barrelLiquids;
            var simulation = new LiquidSimulation(
                root,
                firstContainer,
                firstBoundary.WallCenterlinePoints,
                firstCapacity,
                secondContainer,
                secondBoundary.WallCenterlinePoints,
                secondCapacity,
                firstAmount,
                secondAmount,
                firstLiquids,
                secondLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            const int durationSeconds = 16;
            const int movementDurationSeconds = 8;
            const int partialSubmersionMovementDurationSeconds = 12;
            var bottleIndex = swappedIndices ? 1 : 0;
            var barrelIndex = swappedIndices ? 0 : 1;
            var destinationContainerIndex = bottleIndex;
            var initialUnits = (int)(receiverAmount + sourceAmount);
            var initialDrops = simulation.CaptureDropSnapshots();
            if (simulation.Count != initialUnits
                || simulation.GetInitialContainerDropCount(bottleIndex)
                    != receiverAmount
                || simulation.GetInitialContainerDropCount(barrelIndex)
                    != sourceAmount)
            {
                throw new InvalidOperationException(
                    $"Fixture did not seed the requested source and receiver amounts: "
                    + $"bottle={simulation.GetInitialContainerDropCount(bottleIndex)}ml, "
                    + $"barrel={simulation.GetInitialContainerDropCount(barrelIndex)}ml, "
                    + $"live={simulation.Count}/{initialUnits}ml.");
            }

            var startPosition = bottle.anchoredPosition;
            var targetOpeningY = barrelOpening.y - LiquidSimulation.DefaultDropRadius * 3f;
            var openingOffset = (Vector2)root.InverseTransformPoint(
                bottle.TransformPoint(bottleOpening)) - bottle.anchoredPosition;
            var endPosition = startPosition
                + Vector2.up * (targetOpeningY - (startPosition.y + openingOffset.y));
            if (partialSubmersion)
            {
                var bottleMinimumY = float.PositiveInfinity;
                var bottleMaximumY = float.NegativeInfinity;
                foreach (var point in bottleBoundary.WallCenterlinePoints)
                {
                    bottleMinimumY = Mathf.Min(bottleMinimumY, point.y);
                    bottleMaximumY = Mathf.Max(bottleMaximumY, point.y);
                }

                var bottleBottom = (Vector2)root.InverseTransformPoint(
                    bottle.TransformPoint(new Vector2(0f, bottleMinimumY)));
                var bottleTop = (Vector2)root.InverseTransformPoint(
                    bottle.TransformPoint(new Vector2(0f, bottleMaximumY)));
                var bottleHeight = bottleTop.y - bottleBottom.y;
                var liquidSurfaceY = float.NegativeInfinity;
                foreach (var drop in initialDrops)
                {
                    liquidSurfaceY = Mathf.Max(
                        liquidSurfaceY,
                        drop.Position.y + LiquidSimulation.DefaultDropRadius);
                }

                if (bottleHeight <= 0f || float.IsNegativeInfinity(liquidSurfaceY))
                {
                    throw new InvalidOperationException(
                        "Could not determine the bottle height or barrel liquid surface.");
                }

                var startBottomY = bottleBottom.y;
                if (startBottomY <= liquidSurfaceY)
                {
                    throw new InvalidOperationException(
                        $"Partial-submersion start is not above the liquid surface: "
                        + $"startBottomY={startBottomY:F3}, liquidSurfaceY={liquidSurfaceY:F3}.");
                }

                var targetBottomY = liquidSurfaceY - bottleHeight * 0.2f;
                endPosition = startPosition + Vector2.up * (targetBottomY - bottleBottom.y);
                WriteLine(
                    $"Partial submersion target: bottleHeight={bottleHeight:F3}px, "
                    + $"liquidSurfaceY={liquidSurfaceY:F3}px, "
                    + $"startBottomY={startBottomY:F3}px, "
                    + $"targetBottomY={targetBottomY:F3}px, "
                    + $"immersedHeight={bottleHeight * 0.2f:F3}px "
                    + "(20% of bottle height).");
            }

            var previousDrops = new Dictionary<int, LiquidDropSnapshot>();
            var initialSourceOffsets = new Dictionary<int, Vector2>();
            var maximumFrameMovement = 0f;
            var maximumSourceDrift = 0f;
            var maximumVelocity = 0f;
            var activeMovementDurationSeconds = partialSubmersion
                ? partialSubmersionMovementDurationSeconds
                : movementDurationSeconds;
            foreach (var drop in initialDrops)
            {
                previousDrops[drop.Id] = drop;
                initialSourceOffsets[drop.Id] =
                    GetSourceLocalPosition(root, sourceContainer, drop.Position);
            }

            WriteLine(
                $"Test {testNumber} fixture: source=minibarrel receiver=waterbottle "
                + $"sourceAmount={sourceAmount:F0}ml receiverAmount={receiverAmount:F0}ml, "
                + $"containerIndices=(bottle:{bottleIndex},minibarrel:{barrelIndex}), "
                + $"bottleRotation={bottle.localEulerAngles.z:F0}deg, "
                + $"barrelRotation={barrel.localEulerAngles.z:F0}deg, "
                + $"bottleStart=({startPosition.x:F2},{startPosition.y:F2}), "
                + $"bottleEnd=({endPosition.x:F2},{endPosition.y:F2}), "
                + $"movementDuration={activeMovementDurationSeconds}s, "
                + $"duration={durationSeconds}s.");

            var maximumUnaccounted = 0;
            var destinationAmountAtEnd = 0f;
            var finalLiveUnits = 0;
            var anyDropAssignedToBottle = false;
            var anyDropPositionallyInsideBottle = false;
            for (var frame = 0; frame <= durationSeconds * GameUpdatesPerSecond; frame++)
            {
                if (frame > 0 && frame <= activeMovementDurationSeconds * GameUpdatesPerSecond)
                {
                    var progress = (float)frame
                        / (activeMovementDurationSeconds * GameUpdatesPerSecond);
                    bottle.anchoredPosition = Vector2.Lerp(startPosition, endPosition, progress);
                    simulation.RefreshContainerGeometry(bottle);
                }

                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var liveIds = new HashSet<int>();
                var bottleOwned = 0;
                var barrelOwned = 0;
                var unassigned = 0;
                var insideBottleUnits = 0;
                foreach (var drop in drops)
                {
                    liveIds.Add(drop.Id);
                    if (drop.ContainerAssignment == bottleIndex + 1)
                    {
                        bottleOwned += drop.Volume;
                    }
                    else if (drop.ContainerAssignment == barrelIndex + 1)
                    {
                        barrelOwned += drop.Volume;
                    }
                    else
                    {
                        unassigned += drop.Volume;
                    }

                    var insideBottle = simulation.ContainsContainer(bottleIndex, drop.Position);
                    var insideBarrel = simulation.ContainsContainer(barrelIndex, drop.Position);
                    if (drop.ContainerAssignment == bottleIndex + 1)
                    {
                        anyDropAssignedToBottle = true;
                    }
                    if (insideBottle)
                    {
                        insideBottleUnits += drop.Volume;
                        anyDropPositionallyInsideBottle = true;
                    }
                    var sourceLocal =
                        GetSourceLocalPosition(root, sourceContainer, drop.Position);
                    var hadPrevious = previousDrops.TryGetValue(drop.Id, out var previousDrop);
                    var frameMovement = hadPrevious
                        ? Vector2.Distance(previousDrop.Position, drop.Position)
                        : 0f;
                    var initialOffset = initialSourceOffsets.TryGetValue(drop.Id, out var sourceOffset)
                        ? sourceOffset
                        : sourceLocal;
                    var sourceDrift = Vector2.Distance(initialOffset, sourceLocal);
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceDrift = Mathf.Max(maximumSourceDrift, sourceDrift);
                    maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);
                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} insideBottle={insideBottle} "
                        + $"insideBarrel={insideBarrel} accountingOwner={drop.ContainerAssignment} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + $"frameMove={frameMovement:F3} sourceDrift={sourceDrift:F3} "
                        + "removed=false.");
                }

                foreach (var previousDrop in previousDrops)
                {
                    if (liveIds.Contains(previousDrop.Key))
                    {
                        continue;
                    }

                    var drop = previousDrop.Value;
                    var sourceLocal = GetSourceLocalPosition(root, sourceContainer, drop.Position);
                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} "
                        + $"insideBottle={simulation.ContainsContainer(bottleIndex, drop.Position)} "
                        + $"insideBarrel={simulation.ContainsContainer(barrelIndex, drop.Position)} "
                        + $"accountingOwner={drop.ContainerAssignment} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + "frameMove=removed sourceDrift=removed removed=true.");
                }

                var liveUnits = 0;
                foreach (var drop in drops)
                {
                    liveUnits += drop.Volume;
                }
                var unaccounted = Mathf.Abs(initialUnits - liveUnits);
                maximumUnaccounted = Mathf.Max(maximumUnaccounted, unaccounted);
                WriteLine(
                    $"membership frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                    + $"bottleOwned={bottleOwned}ml barrelOwned={barrelOwned}ml "
                    + $"insideBottle={insideBottleUnits}ml "
                    + $"unassigned={unassigned}ml live={liveUnits}/{initialUnits}ml "
                    + $"unaccounted={unaccounted}ml particles={drops.Length}.");

                previousDrops.Clear();
                foreach (var drop in drops)
                {
                    previousDrops[drop.Id] = drop;
                }

                finalLiveUnits = liveUnits;
                if (frame == durationSeconds * GameUpdatesPerSecond)
                {
                    destinationAmountAtEnd =
                        simulation.GetContainerLiquidAmount(destinationContainerIndex);
                }
            }

            WriteLine(
                $"Observations: destination=waterbottle "
                + $"finalDestination={destinationAmountAtEnd:F1}ml, "
                + $"liveUnits={finalLiveUnits}/{initialUnits}ml, "
                + $"maximumUnaccounted={maximumUnaccounted}ml, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px/frame, "
                + $"maximumSourceRelativeDrift={maximumSourceDrift:F3}px, "
                + $"maximumVelocity={maximumVelocity:F3}px/s.");
            var noLiquidDeleted = maximumUnaccounted == 0 && finalLiveUnits == initialUnits;
            var receiverHasMinimumAmount = destinationAmountAtEnd >= ReferenceCapacity;
            var noBottleAssignments = !anyDropAssignedToBottle;
            var noDropsInsideBottle = !anyDropPositionallyInsideBottle;
            WriteLine(
                $"Test {testNumber} assertions: noLiquidDeleted={noLiquidDeleted} "
                + $"(live={finalLiveUnits}/{initialUnits}ml, "
                + $"maximumUnaccounted={maximumUnaccounted}ml); "
                + (partialSubmersion
                    ? $"noBottleAssignments={noBottleAssignments} "
                        + $"noDropsInsideBottle={noDropsInsideBottle} "
                        + $"(receiver={destinationAmountAtEnd:F1}ml)."
                    : $"receiverAtLeast250ml={receiverHasMinimumAmount} "
                        + $"(receiver={destinationAmountAtEnd:F1}ml)."));
            if (!noLiquidDeleted)
            {
                throw new InvalidOperationException(
                    $"Liquid was deleted during the upright transfer: "
                    + $"live={finalLiveUnits}/{initialUnits}ml, "
                    + $"maximumUnaccounted={maximumUnaccounted}ml.");
            }
            if (partialSubmersion && (!noBottleAssignments || !noDropsInsideBottle))
            {
                throw new InvalidOperationException(
                    $"Liquid entered the partially submerged bottle: "
                    + $"bottleAssignments={anyDropAssignedToBottle}, "
                    + $"dropsPositionallyInsideBottle={anyDropPositionallyInsideBottle}.");
            }
            if (!partialSubmersion && !receiverHasMinimumAmount)
            {
                throw new InvalidOperationException(
                    $"The receiver got {destinationAmountAtEnd:F1}ml; "
                    + $"expected at least {ReferenceCapacity:F0}ml.");
            }

            WriteLine(
                $"PASS: Test {testNumber} ({scenarioName}); asserted no liquid was deleted "
                + (partialSubmersion
                    ? "and no drops were assigned to or positioned inside the bottle."
                    : "and receiver held "
                        + $"at least {ReferenceCapacity:F0}ml."));
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }
            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

#if false
    private static void RunBottleImpactAngleScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Scenario '{BottleImpactAngleScenario}' started at {DateTime.Now:O}.");

            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                || !referenceBoundary.HasOpening
                || !bottleBoundary.HasOpening)
            {
                throw new InvalidOperationException("Generated coffee or water-bottle boundaries are missing.");
            }

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || bottleArea <= 0d)
            {
                throw new InvalidOperationException("Could not calculate gameplay container areas.");
            }

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException($"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject("BottleImpactAngleDiagnosticsCanvas", typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screenObjectRoot = new GameObject(
                "BottleImpactAngleDiagnosticsScreen",
                typeof(RectTransform));
            var screen = screenObjectRoot.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject("BottleImpactAngleDiagnosticsRoot", typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var bottleSpritePath = Path.Combine(
                repositoryRoot,
                "resources",
                "sprites",
                "containers",
                "waterbottle.png");
            var bottleSpriteSize = LoadVisibleSpriteSize(bottleSpritePath);
            var sideBottle = CreateContainer(root, "StationaryWaterBottle", bottleSpriteSize);
            var movingBottle = CreateContainer(root, "ImpactingFullWaterBottle", bottleSpriteSize);
            var bottleScale = LiquidContainerLayout.TryGetAreaScaledScale(
                WaterBottleCapacity,
                ReferenceCapacity,
                referenceArea,
                bottleArea,
                out var calculatedBottleScale)
                ? calculatedBottleScale
                : throw new InvalidOperationException("Could not calculate the water-bottle scale.");
            sideBottle.localScale = Vector3.one * bottleScale;
            movingBottle.localScale = Vector3.one * bottleScale;
            sideBottle.anchoredPosition = Vector2.left * (bottleSpriteSize.x * bottleScale * 0.5f);
            movingBottle.anchoredPosition = Vector2.zero;

            var stationaryBottleRight = float.NegativeInfinity;
            foreach (var point in bottleBoundary.WallCenterlinePoints)
            {
                stationaryBottleRight = Mathf.Max(
                    stationaryBottleRight,
                    root.InverseTransformPoint(sideBottle.TransformPoint(point)).x);
            }

            var impactPositions = new Vector2[BottleImpactAngles.Length];
            for (var angleIndex = 0; angleIndex < BottleImpactAngles.Length; angleIndex++)
            {
                movingBottle.localRotation = Quaternion.Euler(0f, 0f, BottleImpactAngles[angleIndex]);
                var movingBottleLeft = float.PositiveInfinity;
                foreach (var point in bottleBoundary.WallCenterlinePoints)
                {
                    movingBottleLeft = Mathf.Min(
                        movingBottleLeft,
                        root.InverseTransformPoint(movingBottle.TransformPoint(point)).x);
                }

                impactPositions[angleIndex] = new Vector2(
                    stationaryBottleRight - movingBottleLeft - BottleImpactOverlap,
                    0f);
            }

            movingBottle.localRotation = Quaternion.identity;
            var farPosition = impactPositions[0] + Vector2.right * BottleImpactApproachDistance;
            movingBottle.anchoredPosition = farPosition;

            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, sideBottle, movingBottle);
            root.localScale = Vector3.one * fitScale;
            var water = new[]
            {
                new LiquidProfileEntry(
                    "water",
                    WaterBottleCapacity,
                    new Color(0.16f, 0.5f, 0.95f))
            };
            var simulation = new LiquidSimulation(
                root,
                sideBottle,
                bottleBoundary.WallCenterlinePoints,
                WaterBottleCapacity,
                movingBottle,
                bottleBoundary.WallCenterlinePoints,
                WaterBottleCapacity,
                WaterBottleCapacity,
                WaterBottleCapacity,
                water,
                water,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            var expectedUnits = simulation.Count;
            var initialSourceLocalPositions = new Dictionary<int, Vector2>();
            var initialDropOwners = new Dictionary<int, byte>();
            var previousDrops = new Dictionary<int, LiquidDropSnapshot>();
            var tracedDropIds = new HashSet<int>();
            var dropsThatLeftBottle = new HashSet<int>();
            var removedTrackedDropIds = new HashSet<int>();
            var removedAfterLeavingIds = new HashSet<int>();
            foreach (var drop in initialDrops)
            {
                var ownerContainer = drop.ContainerAssignment == 1 ? sideBottle : movingBottle;
                initialSourceLocalPositions[drop.Id] = GetSourceLocalPosition(
                    root,
                    ownerContainer,
                    drop.Position);
                initialDropOwners[drop.Id] = drop.ContainerAssignment;
                previousDrops[drop.Id] = drop;
            }

            var primaryTraceDropId = -1;
            foreach (var drop in initialDrops)
            {
                if (drop.ContainerAssignment == 2)
                {
                    primaryTraceDropId = drop.Id;
                    break;
                }
            }

            if (primaryTraceDropId >= 0)
            {
                tracedDropIds.Add(primaryTraceDropId);
            }

            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumTrackedSpeed = 0f;
            var maximumEscapedDrops = 0;
            var maximumEscapedUnits = 0;
            var maximumEscapedAngle = 0f;
            var finalSourceDrops = 0;
            var finalOutsideSourceDrops = 0;
            var finalReceiverDrops = 0;
            var finalEscapedDrops = 0;
            var finalEscapedUnits = 0;
            var frameCount = BottleImpactDurationSeconds * GameUpdatesPerSecond;
            var impactCycleFrames = BottleImpactCycleSeconds * GameUpdatesPerSecond;
            var approachFrames = GameUpdatesPerSecond / 3;
            var contactFrames = GameUpdatesPerSecond / 10;
            var retreatFrames = GameUpdatesPerSecond / 3;
            WriteLine(
                $"Fixture: stationary upright bottle at ({sideBottle.anchoredPosition.x:F1},"
                + $"{sideBottle.anchoredPosition.y:F1}) and impacting bottle both start upright "
                + $"with {WaterBottleCapacity:F1}ml water; full bottle starts at "
                + $"({movingBottle.anchoredPosition.x:F1},{movingBottle.anchoredPosition.y:F1}) "
                + $"with {simulation.GetContainerLiquidAmount(1):F1}ml water "
                + $"({bottleSpriteSize.x:F0}x{bottleSpriteSize.y:F0}, scale={bottleScale:F3}).");
            WriteLine(
                $"Motion: {BottleImpactAngles.Length} bottle-to-bottle impacts over "
                + $"{BottleImpactDurationSeconds}s at {GameUpdatesPerSecond} updates/s; "
                + $"source angles={string.Join(",", BottleImpactAngles)}deg; "
                + $"approach={BottleImpactApproachDistance:F1}px, overlap={BottleImpactOverlap:F1}px.");
            WriteLine(
                $"Seed: particles={initialDrops.Length}, liquidUnits={simulation.Count}, "
                + $"primaryTraceDrop={primaryTraceDropId}.");

            for (var frame = 0; frame <= frameCount; frame++)
            {
                if (frame > 0)
                {
                    var previousPosition = movingBottle.anchoredPosition;
                    var angleIndex = Mathf.Min(frame / impactCycleFrames, BottleImpactAngles.Length - 1);
                    var cycleFrame = frame % impactCycleFrames;
                    var angle = BottleImpactAngles[angleIndex];
                    Vector2 currentPosition;
                    if (cycleFrame <= approachFrames)
                    {
                        currentPosition = Vector2.Lerp(
                            impactPositions[angleIndex] + Vector2.right * BottleImpactApproachDistance,
                            impactPositions[angleIndex],
                            (float)cycleFrame / approachFrames);
                    }
                    else if (cycleFrame <= approachFrames + contactFrames)
                    {
                        currentPosition = impactPositions[angleIndex];
                    }
                    else if (cycleFrame <= approachFrames + contactFrames + retreatFrames)
                    {
                        currentPosition = Vector2.Lerp(
                            impactPositions[angleIndex],
                            impactPositions[angleIndex] + Vector2.right * BottleImpactApproachDistance,
                            (float)(cycleFrame - approachFrames - contactFrames) / retreatFrames);
                    }
                    else
                    {
                        currentPosition = impactPositions[angleIndex]
                            + Vector2.right * BottleImpactApproachDistance;
                    }

                    movingBottle.anchoredPosition = currentPosition;
                    movingBottle.localRotation = Quaternion.Euler(0f, 0f, angle);
                    simulation.RefreshContainerGeometry(movingBottle);
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var currentDrops = new Dictionary<int, LiquidDropSnapshot>();
                var insideMovingBottle = 0;
                var outsideMovingBottle = 0;
                var insideSideBottle = 0;
                var outsideLiquidUnits = 0;
                var sourceUnits = 0;
                var receiverUnits = 0;
                var sourceOwnedUnits = 0;
                var receiverOwnedUnits = 0;
                var unassignedUnits = 0;
                var escapedDrops = 0;
                var escapedUnits = 0;
                foreach (var drop in drops)
                {
                    currentDrops[drop.Id] = drop;
                    if (drop.ContainerAssignment == 2)
                    {
                        sourceOwnedUnits += drop.Volume;
                    }
                    else if (drop.ContainerAssignment == 1)
                    {
                        receiverOwnedUnits += drop.Volume;
                    }
                    else
                    {
                        unassignedUnits += drop.Volume;
                    }

                    var inMovingBottle = simulation.ContainsContainer(1, drop.Position);
                    var inSideBottle = simulation.ContainsContainer(0, drop.Position);
                    var ownerContainer = drop.ContainerAssignment == 1 ? sideBottle : movingBottle;
                    var sourceLocal = GetSourceLocalPosition(root, ownerContainer, drop.Position);
                    if (inMovingBottle)
                    {
                        insideMovingBottle++;
                        sourceUnits += drop.Volume;
                    }
                    else if (initialDropOwners.TryGetValue(drop.Id, out var initialOwner)
                        && initialOwner == 2)
                    {
                        outsideMovingBottle++;
                        outsideLiquidUnits += drop.Volume;
                        dropsThatLeftBottle.Add(drop.Id);
                        tracedDropIds.Add(drop.Id);
                    }
                    else
                    {
                        outsideMovingBottle++;
                        outsideLiquidUnits += drop.Volume;
                    }

                    if (inSideBottle)
                    {
                        insideSideBottle++;
                        receiverUnits += drop.Volume;
                    }

                    if (!inMovingBottle && !inSideBottle)
                    {
                        escapedDrops++;
                        escapedUnits += drop.Volume;
                        tracedDropIds.Add(drop.Id);
                    }

                    if (initialDropOwners.TryGetValue(drop.Id, out var originalOwner)
                        && originalOwner != drop.ContainerAssignment)
                    {
                        tracedDropIds.Add(drop.Id);
                    }

                    if (!tracedDropIds.Contains(drop.Id))
                    {
                        continue;
                    }

                    initialSourceLocalPositions.TryGetValue(drop.Id, out var initialSourceLocal);
                    if (!initialSourceLocalPositions.ContainsKey(drop.Id))
                    {
                        initialSourceLocalPositions[drop.Id] = sourceLocal;
                        initialSourceLocal = sourceLocal;
                    }

                    var frameMovement = previousDrops.TryGetValue(drop.Id, out var previousDrop)
                        ? Vector2.Distance(previousDrop.Position, drop.Position)
                        : 0f;
                    var sourceRelativeDrift = Vector2.Distance(initialSourceLocal, sourceLocal);
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceRelativeDrift = Mathf.Max(
                        maximumSourceRelativeDrift,
                        sourceRelativeDrift);
                    maximumTrackedSpeed = Mathf.Max(maximumTrackedSpeed, drop.Velocity.magnitude);
                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} membership(side={inSideBottle},moving={inMovingBottle}) "
                        + $"owner={drop.ContainerAssignment} volume={drop.Volume} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + $"angle={movingBottle.localEulerAngles.z:F1}deg "
                        + $"frameMove={frameMovement:F3} sourceDrift={sourceRelativeDrift:F3} "
                        + "removed=false.");
                }

                foreach (var previousEntry in previousDrops)
                {
                    if (currentDrops.ContainsKey(previousEntry.Key))
                    {
                        continue;
                    }

                    var previousDrop = previousEntry.Value;
                    var insideMovingAtRemoval = simulation.ContainsContainer(1, previousDrop.Position);
                    if (!insideMovingAtRemoval
                        && initialDropOwners.TryGetValue(previousEntry.Key, out var initialOwner)
                        && initialOwner == 2)
                    {
                        dropsThatLeftBottle.Add(previousEntry.Key);
                        tracedDropIds.Add(previousEntry.Key);
                    }

                    if (!removedTrackedDropIds.Add(previousEntry.Key))
                    {
                        continue;
                    }

                    if (dropsThatLeftBottle.Contains(previousEntry.Key))
                    {
                        removedAfterLeavingIds.Add(previousEntry.Key);
                    }

                    var insideSideAtRemoval = simulation.ContainsContainer(0, previousDrop.Position);
                    var ownerContainerAtRemoval = previousDrop.ContainerAssignment == 1
                        ? sideBottle
                        : movingBottle;
                    var sourceLocalAtRemoval = GetSourceLocalPosition(
                        root,
                        ownerContainerAtRemoval,
                        previousDrop.Position);
                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={previousEntry.Key} membership(side={insideSideAtRemoval},"
                        + $"moving={insideMovingAtRemoval}) owner=removed "
                        + $"lastOwner={previousDrop.ContainerAssignment} volume={previousDrop.Volume} "
                        + $"position=({previousDrop.Position.x:F3},{previousDrop.Position.y:F3}) "
                        + $"velocity=({previousDrop.Velocity.x:F3},{previousDrop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocalAtRemoval.x:F3},{sourceLocalAtRemoval.y:F3}) "
                        + $"angle={movingBottle.localEulerAngles.z:F1}deg "
                        + "frameMove=removed sourceDrift=removed removed=true.");
                }

                finalSourceDrops = insideMovingBottle;
                finalOutsideSourceDrops = outsideMovingBottle;
                finalReceiverDrops = insideSideBottle;
                finalEscapedDrops = escapedDrops;
                finalEscapedUnits = escapedUnits;
                if (escapedDrops > maximumEscapedDrops)
                {
                    maximumEscapedDrops = escapedDrops;
                    maximumEscapedUnits = escapedUnits;
                    maximumEscapedAngle = BottleImpactAngles[
                        Mathf.Min(frame / impactCycleFrames, BottleImpactAngles.Length - 1)];
                }

                WriteLine(
                    $"frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                    + $"impactAngle={BottleImpactAngles[Mathf.Min(frame / impactCycleFrames, BottleImpactAngles.Length - 1)]:F1}deg "
                    + $"liveDrops={drops.Length} movingBottleDrops={insideMovingBottle} "
                    + $"outsideMovingBottle={outsideMovingBottle} sideBottleDrops={insideSideBottle} "
                    + $"movingBottleUnits={sourceUnits} outsideUnits={outsideLiquidUnits} "
                    + $"sideBottleUnits={receiverUnits} sourceOwnedUnits={sourceOwnedUnits} "
                    + $"receiverOwnedUnits={receiverOwnedUnits} unassignedUnits={unassignedUnits} "
                    + $"escapedDrops={escapedDrops} "
                    + $"escapedUnits={escapedUnits} simulationUnits={simulation.Count} "
                    + $"missingUnits={Mathf.Max(0, expectedUnits - simulation.Count)}.");
                previousDrops = currentDrops;
            }

            WriteLine(
                $"Observation summary: uniqueDropsThatLeft={dropsThatLeftBottle.Count}, "
                + $"removedAfterLeaving={removedAfterLeavingIds.Count}, "
                + $"removedTrackedDrops={removedTrackedDropIds.Count}, "
                + $"initialUnits={expectedUnits}, finalUnits={simulation.Count}, "
                + $"missingUnits={Mathf.Max(0, expectedUnits - simulation.Count)}, "
                + $"finalLiveDrops={simulation.CaptureDropSnapshots().Length}, "
                + $"finalMovingBottleDrops={finalSourceDrops}, "
                + $"finalOutsideSourceDrops={finalOutsideSourceDrops}, "
                + $"finalSideBottleDrops={finalReceiverDrops}, "
                + $"finalEscapedDrops={finalEscapedDrops}, finalEscapedUnits={finalEscapedUnits}ml, "
                + $"maximumEscapedDrops={maximumEscapedDrops}, "
                + $"maximumEscapedUnits={maximumEscapedUnits}ml at angle={maximumEscapedAngle:F1}deg, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px, "
                + $"maximumSourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"maximumTrackedVelocity={maximumTrackedSpeed:F3}px/s.");
        }
        catch (Exception exception)
        {
            WriteLine($"ERROR: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

#endif
    private static void RunWaterBottleDownwardImpactScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        const float initialLiquidAmount = WaterBottleCapacity;
        const float bottleApproachDistance = 220f;
        const float cursorTravelPastCollision = 100f;
        const int bottleApproachFrames = GameUpdatesPerSecond;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                || !referenceBoundary.HasOpening
                || !bottleBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    "Generated coffee or water-bottle boundaries are missing.");
            }

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || bottleArea <= 0d)
            {
                throw new InvalidOperationException("Could not calculate gameplay container areas.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine(
                $"Scenario '{WaterBottleDownwardImpactScenario}' started at {DateTime.Now:O}.");

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException(
                    $"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject(
                "WaterBottleDownwardImpactDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject(
                "WaterBottleDownwardImpactDiagnosticsScreen",
                typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject(
                "WaterBottleDownwardImpactDiagnosticsRoot",
                typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(
                    repositoryRoot,
                    "resources",
                    "sprites",
                    "containers",
                    "waterbottle.png"));
            var receiver = CreateContainer(root, "EmptyBottleBelow", bottleSpriteSize);
            var source = CreateContainer(root, "FullImpactingBottle", bottleSpriteSize);
            var bottleScale = LiquidContainerLayout.TryGetAreaScaledScale(
                WaterBottleCapacity,
                ReferenceCapacity,
                referenceArea,
                bottleArea,
                out var calculatedBottleScale)
                ? calculatedBottleScale
                : throw new InvalidOperationException("Could not calculate the water-bottle scale.");
            receiver.localScale = Vector3.one * bottleScale;
            source.localScale = Vector3.one * bottleScale;
            receiver.anchoredPosition = new Vector2(0f, -170f);

            var bottleMinimumY = float.PositiveInfinity;
            var bottleMaximumY = float.NegativeInfinity;
            foreach (var point in bottleBoundary.WallCenterlinePoints)
            {
                bottleMinimumY = Mathf.Min(bottleMinimumY, point.y);
                bottleMaximumY = Mathf.Max(bottleMaximumY, point.y);
            }

            var receiverTopY = receiver.anchoredPosition.y + bottleMaximumY * bottleScale;
            var sourceBottomOffsetY = bottleMinimumY * bottleScale;
            var sourceStartY = receiverTopY - sourceBottomOffsetY + bottleApproachDistance;
            var sourceStartPosition = new Vector2(0f, sourceStartY);
            var cursorTargetPosition = sourceStartPosition
                + Vector2.down * (bottleApproachDistance + cursorTravelPastCollision);
            source.anchoredPosition = sourceStartPosition;

            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, receiver, source);
            root.localScale = Vector3.one * fitScale;
            var water = new[]
            {
                new LiquidProfileEntry(
                    "water",
                    initialLiquidAmount,
                    new Color(0.16f, 0.5f, 0.95f))
            };
            var simulation = new LiquidSimulation(
                root,
                receiver,
                bottleBoundary.WallCenterlinePoints,
                WaterBottleCapacity,
                source,
                bottleBoundary.WallCenterlinePoints,
                WaterBottleCapacity,
                0f,
                initialLiquidAmount,
                Array.Empty<LiquidProfileEntry>(),
                water,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (simulation.GetInitialContainerDropCount(0) != 0f
                || simulation.GetInitialContainerDropCount(1) != initialLiquidAmount
                || initialDrops.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Fixture seeded receiver={simulation.GetInitialContainerDropCount(0)}ml, "
                    + $"source={simulation.GetInitialContainerDropCount(1)}ml; expected "
                    + $"0ml and {initialLiquidAmount:F0}ml.");
            }

            var expectedUnits = simulation.Count;
            var previousDrops = new Dictionary<int, LiquidDropSnapshot>();
            var initialSourceOffsets = new Dictionary<int, Vector2>();
            var removedIds = new HashSet<int>();
            foreach (var drop in initialDrops)
            {
                previousDrops[drop.Id] = drop;
                initialSourceOffsets[drop.Id] = GetSourceLocalPosition(root, source, drop.Position);
            }

            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = 0f;
            var maximumSourceOwnedUnits = 0f;
            var maximumReceiverOwnedUnits = 0f;
            var maximumUnassignedUnits = 0f;
            var maximumUnaccountedUnits = 0f;
            var firstReceiverOwnedFrame = -1;
            var lastTrackedPosition = Vector2.zero;
            var lastTrackedVelocity = Vector2.zero;
            var firstImpactFrame = -1;
            var firstRejectedPosition = Vector2.zero;
            var firstStoppedPosition = Vector2.zero;
            var blockedFrames = 0;
            var frameCount = SimulationDurationSeconds * GameUpdatesPerSecond;

            WriteLine(
                $"Fixture: stationary empty bottle at ({receiver.anchoredPosition.x:F1},"
                + $"{receiver.anchoredPosition.y:F1}), source bottle starts at "
                + $"({sourceStartPosition.x:F1},{sourceStartPosition.y:F1}), "
                + $"initial source liquid={initialLiquidAmount:F1}ml, "
                + $"bottle scale={bottleScale:F3}, initial drops={initialDrops.Length}.");
            WriteLine(
                $"Motion: cursor moves down {bottleApproachDistance + cursorTravelPastCollision:F1}px over "
                + $"{bottleApproachFrames * UpdateDeltaTime:F2}s, using "
                + $"{ContainerShapeCollision.MovementStep:F1}px collision steps; "
                + $"duration={SimulationDurationSeconds}s.");
            WriteLine(
                $"Starting clearance: receiverTopY={receiverTopY:F2}, "
                + $"sourceBottomOffsetY={sourceBottomOffsetY:F2}, "
                + $"sourceBottomY={sourceStartY + sourceBottomOffsetY:F2}.");

            for (var frame = 0; frame <= frameCount; frame++)
            {
                var requestedPosition = frame <= bottleApproachFrames
                    ? Vector2.Lerp(
                        sourceStartPosition,
                        cursorTargetPosition,
                        (float)frame / bottleApproachFrames)
                    : cursorTargetPosition;
                var overlapEncountered = false;
                var rejectedPosition = Vector2.zero;
                if (frame > 0 && frame <= bottleApproachFrames)
                {
                    var previousPosition = source.anchoredPosition;
                    overlapEncountered = ContainerShapeCollision.TryGetLastNonOverlappingPosition(
                        previousPosition,
                        requestedPosition,
                        ContainerShapeCollision.MovementStep,
                        candidatePosition => ContainerShapeCollision.CenterWallsIntersect(
                            bottleBoundary.WallCenterlinePoints,
                            candidatePosition,
                            source.localScale.x,
                            source.localEulerAngles.z,
                            true,
                            bottleBoundary.WallCenterlinePoints,
                            receiver.anchoredPosition,
                            receiver.localScale.x,
                            receiver.localEulerAngles.z,
                            true),
                        out var lastNonOverlappingPosition,
                        out var firstOverlappingPosition);
                    if (overlapEncountered)
                    {
                        blockedFrames++;
                        if (firstImpactFrame < 0)
                        {
                            firstImpactFrame = frame;
                            firstRejectedPosition = firstOverlappingPosition;
                            firstStoppedPosition = lastNonOverlappingPosition;
                        }
                        rejectedPosition = firstOverlappingPosition;
                    }

                    source.anchoredPosition = lastNonOverlappingPosition;
                    simulation.RefreshContainerGeometry(source);
                }

                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var motionPhase = frame == 0
                    ? "initial"
                    : firstImpactFrame < 0
                        ? "approach"
                        : frame <= bottleApproachFrames
                            ? "blocked"
                            : "settle";
                var actualOverlap = ContainerShapeCollision.CenterWallsIntersect(
                    bottleBoundary.WallCenterlinePoints,
                    source.anchoredPosition,
                    source.localScale.x,
                    source.localEulerAngles.z,
                    true,
                    bottleBoundary.WallCenterlinePoints,
                    receiver.anchoredPosition,
                    receiver.localScale.x,
                    receiver.localEulerAngles.z,
                    true);
                WriteLine(
                    $"motion frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                    + $"phase={motionPhase} cursorTarget=({requestedPosition.x:F3},"
                    + $"{requestedPosition.y:F3}) sourcePosition=({source.anchoredPosition.x:F3},"
                    + $"{source.anchoredPosition.y:F3}) receiverPosition="
                    + $"({receiver.anchoredPosition.x:F3},{receiver.anchoredPosition.y:F3}) "
                    + $"blockedByBottle={overlapEncountered} actualOverlap={actualOverlap}.");

                if (overlapEncountered)
                {
                    WriteLine(
                        $"cursor collision frame={frame:D4} rejectedCandidate="
                        + $"({rejectedPosition.x:F3},{rejectedPosition.y:F3}) "
                        + $"stoppedAt=({source.anchoredPosition.x:F3},"
                        + $"{source.anchoredPosition.y:F3}) actualOverlap={actualOverlap}.");
                }

                var drops = simulation.CaptureDropSnapshots();
                var liveUnits = 0f;
                var sourceOwnedUnits = 0f;
                var receiverOwnedUnits = 0f;
                var unassignedUnits = 0f;
                var outsideBothUnits = 0f;
                foreach (var drop in drops)
                {
                    liveUnits += drop.Volume;
                    if (drop.ContainerAssignment == 2)
                    {
                        sourceOwnedUnits += drop.Volume;
                    }
                    else if (drop.ContainerAssignment == 1)
                    {
                        receiverOwnedUnits += drop.Volume;
                    }
                    else
                    {
                        unassignedUnits += drop.Volume;
                    }

                    var insideReceiver = simulation.ContainsContainer(0, drop.Position);
                    var insideSource = simulation.ContainsContainer(1, drop.Position);
                    if (!insideReceiver && !insideSource)
                    {
                        outsideBothUnits += drop.Volume;
                    }

                    var frameMovement = 0f;
                    if (previousDrops.TryGetValue(drop.Id, out var previousDrop))
                    {
                        frameMovement = Vector2.Distance(previousDrop.Position, drop.Position);
                    }
                    previousDrops[drop.Id] = drop;

                    if (!initialSourceOffsets.TryGetValue(drop.Id, out var initialOffset))
                    {
                        initialOffset = GetSourceLocalPosition(root, source, drop.Position);
                        initialSourceOffsets[drop.Id] = initialOffset;
                    }

                    var sourceLocal = GetSourceLocalPosition(root, source, drop.Position);
                    var sourceDrift = Vector2.Distance(initialOffset, sourceLocal);
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceRelativeDrift = Mathf.Max(
                        maximumSourceRelativeDrift,
                        sourceDrift);
                    maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);
                    lastTrackedPosition = drop.Position;
                    lastTrackedVelocity = drop.Velocity;

                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} "
                        + $"insideReceiver={insideReceiver} insideSource={insideSource} "
                        + $"owner={drop.ContainerAssignment} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + $"frameMove={frameMovement:F3} sourceDrift={sourceDrift:F3} "
                        + "removed=false.");
                }

                foreach (var previousEntry in previousDrops)
                {
                    if (removedIds.Contains(previousEntry.Key))
                    {
                        continue;
                    }

                    var stillPresent = false;
                    foreach (var drop in drops)
                    {
                        if (drop.Id == previousEntry.Key)
                        {
                            stillPresent = true;
                            break;
                        }
                    }

                    if (!stillPresent)
                    {
                        removedIds.Add(previousEntry.Key);
                        var removedDrop = previousEntry.Value;
                        var sourceLocal = GetSourceLocalPosition(
                            root,
                            source,
                            removedDrop.Position);
                        WriteLine(
                            $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                            + $"id={previousEntry.Key} volume={removedDrop.Volume} "
                            + "insideReceiver=false insideSource=false owner=removed "
                            + $"lastOwner={removedDrop.ContainerAssignment} "
                            + $"position=({removedDrop.Position.x:F3},{removedDrop.Position.y:F3}) "
                            + $"velocity=({removedDrop.Velocity.x:F3},{removedDrop.Velocity.y:F3}) "
                            + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                            + "frameMove=removed sourceDrift=removed removed=true.");
                    }
                }

                maximumSourceOwnedUnits = Mathf.Max(maximumSourceOwnedUnits, sourceOwnedUnits);
                maximumReceiverOwnedUnits = Mathf.Max(
                    maximumReceiverOwnedUnits,
                    receiverOwnedUnits);
                maximumUnassignedUnits = Mathf.Max(maximumUnassignedUnits, unassignedUnits);
                maximumUnaccountedUnits = Mathf.Max(
                    maximumUnaccountedUnits,
                    Mathf.Abs(expectedUnits - liveUnits));
                if (receiverOwnedUnits > 0f && firstReceiverOwnedFrame < 0)
                {
                    firstReceiverOwnedFrame = frame;
                }

                if (frame % GameUpdatesPerSecond == 0 || frame == frameCount)
                {
                    WriteLine(
                        $"membership frame={frame:D4} t={frame * UpdateDeltaTime:F1}s "
                        + $"sourceOwned={sourceOwnedUnits:F1}ml "
                        + $"receiverOwned={receiverOwnedUnits:F1}ml "
                        + $"unassigned={unassignedUnits:F1}ml outsideBoth={outsideBothUnits:F1}ml "
                        + $"live={liveUnits:F1}/{expectedUnits:F1}ml particles={drops.Length}.");
                }
            }

            var finalDrops = simulation.CaptureDropSnapshots();
            var finalSourceUnits = 0f;
            var finalReceiverUnits = 0f;
            var finalUnassignedUnits = 0f;
            foreach (var drop in finalDrops)
            {
                if (drop.ContainerAssignment == 2)
                {
                    finalSourceUnits += drop.Volume;
                }
                else if (drop.ContainerAssignment == 1)
                {
                    finalReceiverUnits += drop.Volume;
                }
                else
                {
                    finalUnassignedUnits += drop.Volume;
                }
            }

            var finalBottleOverlap = ContainerShapeCollision.CenterWallsIntersect(
                bottleBoundary.WallCenterlinePoints,
                source.anchoredPosition,
                source.localScale.x,
                source.localEulerAngles.z,
                true,
                bottleBoundary.WallCenterlinePoints,
                receiver.anchoredPosition,
                receiver.localScale.x,
                receiver.localEulerAngles.z,
                true);
            WriteLine(
                $"Downward-impact observations: initial={initialLiquidAmount:F1}ml, "
                + $"finalSource={finalSourceUnits:F1}ml, "
                + $"finalReceiver={finalReceiverUnits:F1}ml, "
                + $"finalUnassigned={finalUnassignedUnits:F1}ml, "
                + $"finalLiveUnits={simulation.Count:F1}/{expectedUnits:F1}ml, "
                + $"finalParticles={finalDrops.Length}, "
                + $"firstCollisionFrame={firstImpactFrame}, blockedFrames={blockedFrames}, "
                + $"rejectedCandidate=({firstRejectedPosition.x:F3},"
                + $"{firstRejectedPosition.y:F3}), stoppedAt=({firstStoppedPosition.x:F3},"
                + $"{firstStoppedPosition.y:F3}), actualBottleOverlap={finalBottleOverlap}, "
                + $"firstReceiverOwnershipFrame={firstReceiverOwnedFrame}, "
                + $"maximumSourceOwned={maximumSourceOwnedUnits:F1}ml, "
                + $"maximumReceiverOwned={maximumReceiverOwnedUnits:F1}ml, "
                + $"maximumUnassigned={maximumUnassignedUnits:F1}ml, "
                + $"maximumUnaccounted={maximumUnaccountedUnits:F1}ml, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px, "
                + $"maximumSourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"maximumVelocity={maximumVelocity:F3}px/s, "
                + $"lastPosition=({lastTrackedPosition.x:F3},{lastTrackedPosition.y:F3}), "
                + $"lastVelocity=({lastTrackedVelocity.x:F3},{lastTrackedVelocity.y:F3}), "
                + $"duration={SimulationDurationSeconds:F1}s.");

            if (maximumUnaccountedUnits > 0.001f)
            {
                throw new InvalidOperationException(
                    $"The impact diagnostic lost {maximumUnaccountedUnits:F3}ml "
                    + "of its seeded liquid.");
            }

            if (firstImpactFrame < 0 || finalBottleOverlap)
            {
                throw new InvalidOperationException(
                    "The cursor-path collision did not stop the source bottle at contact.");
            }

            WriteLine(
                "PASS: cursor-path collision stopped at bottle contact without overlap; "
                + "inspect liquid movement observations above.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }
            log?.Dispose();
            log = null;
            EditorApplication.Exit(exitCode);
        }
    }
    private static void RunContainerTraceScenario(
        bool angledBottle = false,
        bool sidewaysMilk = false)
    {
        GameObject screenObject = null;
        var exitCode = 0;
        var singleVisibleContainer = angledBottle || sidewaysMilk;
        var selfDrainSeedAmount = angledBottle ? 20f : WaterBottleCapacity * 0.5f;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            var sourceBoundaryName = angledBottle
                ? "coffee"
                : sidewaysMilk ? "milk" : "waterbottle";
            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var receiverBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet(sourceBoundaryName, out var bottleBoundary)
                || !receiverBoundary.HasOpening
                || !bottleBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    $"Generated coffee or {sourceBoundaryName} boundaries are missing.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            var scenarioName = angledBottle
                ? AngledCupOpeningDwellScenario
                : sidewaysMilk
                    ? SidewaysMilkOpeningVelocityScenario
                    : WaterBottleSelfDrainScenario;
            WriteLine(
                $"Scenario '{scenarioName}' started at {DateTime.Now:O}.");

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException(
                    $"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject(
                "ContainerTraceDiagnosticsCanvas",
                typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject(
                "ContainerTraceDiagnosticsScreen",
                typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject(
                "ContainerTraceDiagnosticsRoot",
                typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var receiverSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(
                    repositoryRoot,
                    "resources",
                    "sprites",
                    "containers",
                    "coffee.png"));
            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(
                    repositoryRoot,
                    "resources",
                    "sprites",
                    "containers",
                    angledBottle ? "coffee.png" : sidewaysMilk ? "milk.png" : "waterbottle.png"));
            var receiver = CreateContainer(
                root,
                singleVisibleContainer ? "UnusedContainerSlot" : "SelfDrainReceiver",
                receiverSpriteSize);
            var bottle = CreateContainer(
                root,
                angledBottle
                    ? "AngledSingleDropCup"
                    : sidewaysMilk ? "SidewaysMilkContainer" : "HalfFullInvertedSelfDrainBottle",
                bottleSpriteSize);
            var referenceArea = EstimateArea(receiverBoundary.WallCenterlinePoints);
            var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || bottleArea <= 0d)
            {
                throw new InvalidOperationException(
                    "Could not calculate gameplay container areas.");
            }

            var receiverScale = LiquidContainerLayout.TryGetAreaScaledScale(
                ReferenceCapacity,
                ReferenceCapacity,
                referenceArea,
                referenceArea,
                out var calculatedReceiverScale)
                ? calculatedReceiverScale
                : throw new InvalidOperationException(
                    "Could not calculate the coffee receiver scale.");
            var bottleScale = LiquidContainerLayout.TryGetAreaScaledScale(
                angledBottle ? ReferenceCapacity : WaterBottleCapacity,
                ReferenceCapacity,
                referenceArea,
                bottleArea,
                out var calculatedBottleScale)
                ? calculatedBottleScale
                : throw new InvalidOperationException(
                    angledBottle
                        ? "Could not calculate the cup scale."
                        : "Could not calculate the water-bottle scale.");
            receiver.localScale = Vector3.one * receiverScale;
            bottle.localRotation = Quaternion.Euler(
                0f,
                0f,
                angledBottle || sidewaysMilk ? -90f : 180f);
            bottle.localScale = Vector3.one * bottleScale;

            var bottleOutletDirection = ((Vector2)bottle.TransformVector(Vector2.up)).normalized;
            var outletGap = LiquidSimulation.DefaultDropRadius * 2f;
            Vector2 bottleWallContactPoint;
            if (singleVisibleContainer)
            {
                receiver.anchoredPosition = new Vector2(10000f, 10000f);
                bottleWallContactPoint = Vector2.zero;
            }
            else
            {
                var receiverOpening = (Vector2)root.InverseTransformPoint(
                    receiver.TransformPoint(receiverBoundary.OpeningPosition));
                var bottleOpening = (Vector2)root.InverseTransformPoint(
                    bottle.TransformPoint(bottleBoundary.OpeningPosition));
                bottle.anchoredPosition += receiverOpening
                    - bottleOutletDirection * outletGap
                    - bottleOpening;
                bottleWallContactPoint = Vector2.zero;
            }

            var fitScale = singleVisibleContainer
                ? LiquidContainerLayout.GetFitScale(screen, root, bottle)
                : LiquidContainerLayout.GetFitScale(screen, root, receiver, bottle);
            root.localScale = Vector3.one * fitScale;
            var bottleOpeningPosition = (Vector2)root.InverseTransformPoint(
                bottle.TransformPoint(bottleBoundary.OpeningPosition));
            var leftOpeningJunction = (Vector2)root.InverseTransformPoint(
                bottle.TransformPoint(bottleBoundary.WallCenterlinePoints[0]));
            var rightOpeningJunction = (Vector2)root.InverseTransformPoint(
                bottle.TransformPoint(
                    bottleBoundary.WallCenterlinePoints[
                        bottleBoundary.WallCenterlinePoints.Length - 1]));
            if (angledBottle || sidewaysMilk)
            {
                bottleWallContactPoint = rightOpeningJunction;
            }
            var bottleOpeningHalfWidth = bottleBoundary.OpeningWidth * bottleScale * 0.5f;
            var liquidId = sidewaysMilk ? "milk" : "water";
            var liquidColor = sidewaysMilk
                ? new Color(0.94f, 0.93f, 0.82f)
                : new Color(0.16f, 0.5f, 0.95f);
            var sourceLiquids = new[]
            {
                new LiquidProfileEntry(
                    liquidId,
                    selfDrainSeedAmount,
                    liquidColor)
            };
            var simulation = new LiquidSimulation(
                root,
                receiver,
                receiverBoundary.WallCenterlinePoints,
                ReferenceCapacity,
                bottle,
                bottleBoundary.WallCenterlinePoints,
                angledBottle ? ReferenceCapacity : WaterBottleCapacity,
                0f,
                selfDrainSeedAmount,
                Array.Empty<LiquidProfileEntry>(),
                sourceLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true,
                firstOpeningWidth: receiverBoundary.OpeningWidth,
                secondOpeningWidth: bottleBoundary.OpeningWidth,
                firstOpeningLeft: receiverBoundary.OpeningPosition
                    + Vector2.left * (receiverBoundary.OpeningWidth * 0.5f),
                firstOpeningRight: receiverBoundary.OpeningPosition
                    + Vector2.right * (receiverBoundary.OpeningWidth * 0.5f),
                secondOpeningLeft: bottleBoundary.OpeningPosition
                    + Vector2.left * (bottleBoundary.OpeningWidth * 0.5f),
                secondOpeningRight: bottleBoundary.OpeningPosition
                    + Vector2.right * (bottleBoundary.OpeningWidth * 0.5f));
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (simulation.GetInitialContainerDropCount(0) != 0
                || simulation.GetInitialContainerDropCount(1) != selfDrainSeedAmount
                || initialDrops.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Fixture seeded {simulation.GetInitialContainerDropCount(1)}ml "
                    + $"in the source container as {initialDrops.Length} drop(s); "
                    + $"expected {selfDrainSeedAmount:F0}ml"
                    + (angledBottle ? " in one or more drops." : "."));
            }

            var maximumFrameMovement = 0f;
            var maximumSourceRelativeDrift = 0f;
            var maximumVelocity = 0f;
            var maximumSourceOwnedUnits = 0f;
            var framesWithSourceOwnedDrops = 0;
            var framesWithDropsOutsideSource = 0;
            var maximumDropsOutsideSource = 0f;
            var maximumUnaccountedUnits = 0f;
            var previousPositions = new Dictionary<int, Vector2>();
            var previousVelocities = new Dictionary<int, Vector2>();
            var previousSourceLocalPositions = new Dictionary<int, Vector2>();
            var openingDwellFramesByDrop = new Dictionary<int, int>();
            var removedDropIds = new HashSet<int>();
            var initialOffsets = new Dictionary<int, Vector2>();
            var previousInsideSourceByDrop = new Dictionary<int, bool>();
            var sourceExitSpeedsByDrop = new Dictionary<int, float>();
            var maximumOpeningDwellFrames = 0;
            var maximumOpeningDwellDropId = -1;
            var maximumOpeningSpeed = 0f;
            var maximumOpeningSpeedDropId = -1;
            var maximumOpeningSpeedFrame = -1;
            var maximumOpeningSpeedWasInsideSource = false;
            var maximumOpeningVelocity = Vector2.zero;
            foreach (var drop in initialDrops)
            {
                previousPositions[drop.Id] = drop.Position;
                previousVelocities[drop.Id] = drop.Velocity;
                var sourceLocalPosition = GetSourceLocalPosition(root, bottle, drop.Position);
                previousSourceLocalPositions[drop.Id] = sourceLocalPosition;
                initialOffsets[drop.Id] = sourceLocalPosition;
                previousInsideSourceByDrop[drop.Id] = simulation.ContainsContainer(
                    1,
                    drop.Position);
            }
            var maximumBoundaryUpwardVelocityChange = 0f;
            var boundaryUpwardVelocityChangeCount = 0;
            var maximumJunctionUpwardVelocityChange = 0f;
            var junctionUpwardVelocityChangeCount = 0;
            var sourceRimDirection = (rightOpeningJunction - leftOpeningJunction).normalized;
            WriteLine(
                $"Fixture: visibleContainers={(singleVisibleContainer ? 1 : 2)}, "
                + $"sourceContainer={sourceBoundaryName}, "
                + $"containerAngle={(angledBottle || sidewaysMilk ? -90f : 180f):F1}deg, "
                + (singleVisibleContainer
                    ? $"containerPosition=({bottle.anchoredPosition.x:F3},"
                        + $"{bottle.anchoredPosition.y:F3}), "
                        + $"unusedContainerSlot=offscreen, "
                        + $"sourceRimDirection=({sourceRimDirection.x:F3},"
                        + $"{sourceRimDirection.y:F3}), "
                    : $"outletDirection=({bottleOutletDirection.x:F3},{bottleOutletDirection.y:F3}), ")
                + $"openingCenter=({bottleOpeningPosition.x:F3},{bottleOpeningPosition.y:F3}), "
                + $"openingJunctions=({leftOpeningJunction.x:F3},{leftOpeningJunction.y:F3});"
                + $"({rightOpeningJunction.x:F3},{rightOpeningJunction.y:F3}), "
                + $"openingHalfWidth={bottleOpeningHalfWidth:F3}px, "
                + (angledBottle ? string.Empty : $"outletGap={outletGap:F3}px, ")
                + $"seed={selfDrainSeedAmount:F0}ml, duration={SimulationDurationSeconds}s.");

            for (var frame = 0; frame <= SimulationFrames; frame++)
            {
                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var liveUnits = 0f;
                var sourceOwnedUnits = 0f;
                var unassignedUnits = 0f;
                var dropsOutsideSource = 0f;
                foreach (var drop in drops)
                {
                    liveUnits += drop.Volume;
                    var insideSource = simulation.ContainsContainer(1, drop.Position);
                    var wasInsideSource = previousInsideSourceByDrop.TryGetValue(
                        drop.Id,
                        out var previousInsideSource)
                        && previousInsideSource;
                    if (!insideSource)
                    {
                        dropsOutsideSource += drop.Volume;
                    }
                    if (drop.ContainerAssignment == 2)
                    {
                        sourceOwnedUnits += drop.Volume;
                    }
                    else if (drop.ContainerAssignment == 0)
                    {
                        unassignedUnits += drop.Volume;
                    }

                    if (!previousPositions.TryGetValue(drop.Id, out var previousPosition))
                    {
                        previousPosition = drop.Position;
                        previousPositions[drop.Id] = previousPosition;
                    }
                    if (!previousVelocities.TryGetValue(drop.Id, out var previousVelocity))
                    {
                        previousVelocity = drop.Velocity;
                        previousVelocities[drop.Id] = previousVelocity;
                    }
                    if (!initialOffsets.TryGetValue(drop.Id, out var initialOffset))
                    {
                        initialOffset = GetSourceLocalPosition(root, bottle, drop.Position);
                        initialOffsets[drop.Id] = initialOffset;
                    }

                    var sourceLocal = GetSourceLocalPosition(root, bottle, drop.Position);
                    var frameMovement = Vector2.Distance(previousPosition, drop.Position);
                    var sourceDrift = Vector2.Distance(initialOffset, sourceLocal);
                    var velocityChange = drop.Velocity - previousVelocity;
                    var wallClearance = GetContainerWallClearance(
                        root,
                        bottle,
                        bottleBoundary.WallCenterlinePoints,
                        drop.Position,
                        LiquidSimulation.DefaultDropRadius);
                    var openingDistance = Vector2.Distance(drop.Position, bottleOpeningPosition);
                    var openingSegment = rightOpeningJunction - leftOpeningJunction;
                    var openingSegmentLengthSquared = openingSegment.sqrMagnitude;
                    if (openingSegmentLengthSquared <= 0.0001f)
                    {
                        throw new InvalidOperationException(
                            "The cup opening segment has zero length.");
                    }

                    var openingSegmentFraction = Mathf.Clamp01(
                        Vector2.Dot(
                            drop.Position - leftOpeningJunction,
                            openingSegment)
                        / openingSegmentLengthSquared);
                    var nearestOpeningPoint = leftOpeningJunction
                        + openingSegment * openingSegmentFraction;
                    var openingSegmentDistance = Vector2.Distance(
                        drop.Position,
                        nearestOpeningPoint);
                    var openingJunctionDistance = angledBottle
                        ? Vector2.Distance(drop.Position, bottleWallContactPoint)
                        : Mathf.Min(
                            Vector2.Distance(drop.Position, leftOpeningJunction),
                            Vector2.Distance(drop.Position, rightOpeningJunction));
                    var nearOpening = openingSegmentDistance
                        <= LiquidSimulation.DefaultDropRadius;
                    var speed = drop.Velocity.magnitude;
                    if (nearOpening && speed > maximumOpeningSpeed)
                    {
                        maximumOpeningSpeed = speed;
                        maximumOpeningSpeedDropId = drop.Id;
                        maximumOpeningSpeedFrame = frame;
                        maximumOpeningSpeedWasInsideSource = insideSource;
                        maximumOpeningVelocity = drop.Velocity;
                    }
                    if (wasInsideSource && !insideSource)
                    {
                        if (!sourceExitSpeedsByDrop.TryGetValue(drop.Id, out var previousExitSpeed)
                            || speed > previousExitSpeed)
                        {
                            sourceExitSpeedsByDrop[drop.Id] = speed;
                        }

                        WriteLine(
                            $"SOURCE-EXIT frame={frame} t={frame * UpdateDeltaTime:F3}s "
                            + $"id={drop.Id} speed={speed:F3}px/s "
                            + $"nearOpening={nearOpening} "
                            + $"openingSegmentDistance={openingSegmentDistance:F3} "
                            + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                            + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}).");
                    }
                    previousInsideSourceByDrop[drop.Id] = insideSource;
                    var openingDwellFrames = 0;
                    if (angledBottle && nearOpening && insideSource)
                    {
                        openingDwellFrames = openingDwellFramesByDrop.TryGetValue(
                            drop.Id,
                            out var previousOpeningDwellFrames)
                            ? previousOpeningDwellFrames + 1
                            : 1;
                        if (openingDwellFrames > maximumOpeningDwellFrames)
                        {
                            maximumOpeningDwellFrames = openingDwellFrames;
                            maximumOpeningDwellDropId = drop.Id;
                        }
                    }
                    openingDwellFramesByDrop[drop.Id] = openingDwellFrames;
                    var nearOpeningJunction = openingJunctionDistance
                        <= LiquidSimulation.DefaultDropRadius;
                    var nearWall = wallClearance <= LiquidSimulation.DefaultDropRadius;
                    var boundaryUpwardVelocityChange = velocityChange.y > 0f
                        && (nearOpening || nearWall);
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceRelativeDrift = Mathf.Max(
                        maximumSourceRelativeDrift,
                        sourceDrift);
                    maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);
                    if (boundaryUpwardVelocityChange)
                    {
                        maximumBoundaryUpwardVelocityChange = Mathf.Max(
                            maximumBoundaryUpwardVelocityChange,
                            velocityChange.y);
                        boundaryUpwardVelocityChangeCount++;
                        WriteLine(
                            $"UPWARD-BOUNDARY-CANDIDATE frame={frame} t={frame * UpdateDeltaTime:F3}s "
                            + $"id={drop.Id} velocityY={drop.Velocity.y:F3} "
                            + $"deltaVelocityY={velocityChange.y:F3} "
                            + $"wallClearance={wallClearance:F3} "
                            + $"openingDistance={openingDistance:F3}.");
                    }
                    if (velocityChange.y > 0f && nearOpeningJunction)
                    {
                        maximumJunctionUpwardVelocityChange = Mathf.Max(
                            maximumJunctionUpwardVelocityChange,
                            velocityChange.y);
                        junctionUpwardVelocityChangeCount++;
                        WriteLine(
                            $"UPWARD-OPENING-JUNCTION-CANDIDATE frame={frame} "
                            + $"t={frame * UpdateDeltaTime:F3}s id={drop.Id} "
                            + $"previousVelocityY={previousVelocity.y:F3} "
                            + $"velocityY={drop.Velocity.y:F3} "
                            + $"deltaVelocityY={velocityChange.y:F3} "
                            + $"junctionDistance={openingJunctionDistance:F3}.");
                    }
                    if (angledBottle && nearOpening && insideSource)
                    {
                        WriteLine(
                            $"OPENING-RESIDENT frame={frame} t={frame * UpdateDeltaTime:F3}s "
                            + $"id={drop.Id} dwellFrames={openingDwellFrames} "
                            + $"dwellSeconds={Mathf.Max(0, openingDwellFrames - 1) * UpdateDeltaTime:F3} "
                            + $"openingSegmentDistance={openingSegmentDistance:F3} "
                            + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                            + $"speed={speed:F3} "
                            + $"frameMove={frameMovement:F3} owner={drop.ContainerAssignment}.");
                    }
                    previousPositions[drop.Id] = drop.Position;
                    previousVelocities[drop.Id] = drop.Velocity;
                    previousSourceLocalPositions[drop.Id] = sourceLocal;

                    WriteLine(
                        $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} "
                        + (singleVisibleContainer
                            ? $"insideContainer={insideSource} "
                            : $"insideReceiver={simulation.ContainsContainer(0, drop.Position)} "
                                + $"insideSource={insideSource} ")
                        + (singleVisibleContainer
                            ? $"nearOpening={nearOpening} "
                                + (angledBottle
                                    ? $"openingDwellFrames={openingDwellFrames} "
                                    : string.Empty)
                            : string.Empty)
                        + $"owner={drop.ContainerAssignment} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"velocityDelta=({velocityChange.x:F3},{velocityChange.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + $"frameMove={frameMovement:F3} sourceDrift={sourceDrift:F3} "
                        + $"wallClearance={wallClearance:F3} "
                        + $"openingDistance={openingDistance:F3} "
                        + $"openingSegmentDistance={openingSegmentDistance:F3} "
                        + $"openingJunctionDistance={openingJunctionDistance:F3} "
                        + $"removed=false unassigned={unassignedUnits}ml.");
                }

                foreach (var id in previousPositions.Keys)
                {
                    var present = false;
                    foreach (var drop in drops)
                    {
                        if (drop.Id == id)
                        {
                            present = true;
                            break;
                        }
                    }
                    if (!present && removedDropIds.Add(id))
                    {
                        var lastPosition = previousPositions[id];
                        var lastVelocity = previousVelocities[id];
                        var lastSourceLocal = previousSourceLocalPositions[id];
                        var lastOpeningDwellFrames = openingDwellFramesByDrop.TryGetValue(
                            id,
                            out var openingDwellFrames)
                            ? openingDwellFrames
                            : 0;
                        WriteLine(
                            $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                            + $"id={id} volume=0 "
                            + (singleVisibleContainer
                                ? "insideContainer=false "
                                : "insideReceiver=false insideSource=false ")
                            + "owner=removed "
                            + $"position=({lastPosition.x:F3},{lastPosition.y:F3}) "
                            + $"velocity=({lastVelocity.x:F3},{lastVelocity.y:F3}) "
                            + $"sourceLocal=({lastSourceLocal.x:F3},{lastSourceLocal.y:F3}) "
                            + "frameMove=0.000 sourceDrift=0.000 "
                            + (angledBottle
                                ? $"openingDwellFrames={lastOpeningDwellFrames} "
                                : string.Empty)
                            + "wallClearance=removed "
                            + "openingDistance=removed openingJunctionDistance=removed "
                            + "removed=true.");
                    }
                }

                maximumSourceOwnedUnits = Mathf.Max(
                    maximumSourceOwnedUnits,
                    sourceOwnedUnits);
                if (sourceOwnedUnits > 0)
                {
                    framesWithSourceOwnedDrops++;
                }
                if (dropsOutsideSource > 0)
                {
                    framesWithDropsOutsideSource++;
                    maximumDropsOutsideSource = Mathf.Max(
                        maximumDropsOutsideSource,
                        dropsOutsideSource);
                }
                maximumUnaccountedUnits = Mathf.Max(
                    maximumUnaccountedUnits,
                    Mathf.Abs(selfDrainSeedAmount - liveUnits));

                if (frame % 300 == 0 || frame == SimulationFrames)
                {
                    WriteLine(
                        $"membership frame={frame} t={frame * UpdateDeltaTime:F1}s "
                        + $"receiverOwned={simulation.GetContainerLiquidAmount(0):F3}ml "
                        + $"sourceOwned={simulation.GetContainerLiquidAmount(1):F3}ml "
                        + $"sourceDropUnits={sourceOwnedUnits}ml "
                        + $"dropsOutsideSource={dropsOutsideSource}ml "
                        + $"unassigned={unassignedUnits}ml live={liveUnits}/{selfDrainSeedAmount:F0}ml "
                        + $"particles={drops.Length}.");
                }
            }

            var finalSourceAmount = simulation.GetContainerLiquidAmount(1);
            var finalSourceDrops = 0f;
            foreach (var drop in simulation.CaptureDropSnapshots())
            {
                if (drop.ContainerAssignment == 2)
                {
                    finalSourceDrops += drop.Volume;
                }
            }

            var maximumOtherExitSpeed = 0f;
            var otherExitSpeedTotal = 0f;
            var otherExitDropCount = 0;
            foreach (var exitSpeed in sourceExitSpeedsByDrop)
            {
                if (exitSpeed.Key == maximumOpeningSpeedDropId)
                {
                    continue;
                }

                maximumOtherExitSpeed = Mathf.Max(maximumOtherExitSpeed, exitSpeed.Value);
                otherExitSpeedTotal += exitSpeed.Value;
                otherExitDropCount++;
            }

            var observationLabel = angledBottle
                ? "Cup-opening dwell"
                : sidewaysMilk ? "Sideways milk opening velocity" : "Self-drain";
            WriteLine(
                $"{observationLabel} observations: "
                + $"initialSource={selfDrainSeedAmount:F0}ml, "
                + $"finalSource={finalSourceAmount:F3}ml, "
                + $"finalSourceDropUnits={finalSourceDrops}ml, "
                + $"framesWithSourceOwnedDrops={framesWithSourceOwnedDrops}, "
                + $"maximumSourceOwnedUnits={maximumSourceOwnedUnits}ml, "
                + $"maximumUnaccountedUnits={maximumUnaccountedUnits}ml, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px, "
                + $"maximumSourceRelativeDrift={maximumSourceRelativeDrift:F3}px, "
                + $"maximumVelocity={maximumVelocity:F3}px/s, "
                + $"maximumOpeningSpeedDropId={maximumOpeningSpeedDropId}, "
                + $"maximumOpeningSpeed={maximumOpeningSpeed:F3}px/s "
                + $"atFrame={maximumOpeningSpeedFrame}, "
                + $"insideSourceAtMaximum={maximumOpeningSpeedWasInsideSource}, "
                + $"velocityAtMaximumOpeningSpeed=({maximumOpeningVelocity.x:F3},"
                + $"{maximumOpeningVelocity.y:F3})px/s, "
                + $"maximumOtherSourceExitSpeed={maximumOtherExitSpeed:F3}px/s, "
                + $"meanOtherSourceExitSpeed="
                + $"{(otherExitDropCount > 0 ? otherExitSpeedTotal / otherExitDropCount : 0f):F3}px/s "
                + $"acrossOtherExitDrops={otherExitDropCount}, "
                + $"boundaryUpwardVelocityChangeCount={boundaryUpwardVelocityChangeCount}, "
                + $"maximumBoundaryUpwardVelocityChange={maximumBoundaryUpwardVelocityChange:F3}px/s, "
                + $"junctionUpwardVelocityChangeCount={junctionUpwardVelocityChangeCount}, "
                + $"maximumJunctionUpwardVelocityChange={maximumJunctionUpwardVelocityChange:F3}px/s, "
                + (angledBottle
                    ? $"maximumOpeningDwellDropId={maximumOpeningDwellDropId}, "
                        + $"maximumOpeningDwellFrames={maximumOpeningDwellFrames}, "
                        + $"maximumOpeningDwellSeconds={Mathf.Max(0, maximumOpeningDwellFrames - 1) * UpdateDeltaTime:F3}s, "
                    : string.Empty)
                + $"framesWithDropsOutsideSource={framesWithDropsOutsideSource}, "
                + $"maximumDropsOutsideSource={maximumDropsOutsideSource}ml, "
                + $"duration={SimulationDurationSeconds:F1}s.");

            if (!singleVisibleContainer && (finalSourceAmount > 0.001f || finalSourceDrops > 0))
            {
                throw new InvalidOperationException(
                    $"Source container still contains liquid at the end: "
                    + $"amount={finalSourceAmount:F3}ml, "
                    + $"source-owned drop units={finalSourceDrops}ml.");
            }

            WriteLine(angledBottle
                ? "PASS: traced 20ml in a horizontal cup and recorded drop dwell at the opening; no velocity threshold applied."
                : sidewaysMilk
                    ? "PASS: traced milk in a sideways container and compared the fastest opening drop with other source exits; no velocity threshold applied."
                    : "PASS: bottle drained completely; no drops remain in the bottle.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }
            log?.Dispose();
            log = null;
            EditorApplication.Exit(exitCode);
        }
    }

    private static void RunUprightBottleBarrelMovementScenario(string scenarioName)
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Scenario '{scenarioName}' started at {DateTime.Now:O}.");

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException($"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject("UprightMovementDiagnosticsCanvas", typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject("UprightMovementDiagnosticsScreen", typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject("UprightMovementDiagnosticsRoot", typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
            var barrelSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "minibarreltop.png"));
            var bottle = CreateContainer(root, "UprightFullWaterBottle", bottleSpriteSize);
            var barrel = CreateContainer(root, "UprightEmptyMiniBarrel", barrelSpriteSize);
            bottle.localScale = Vector3.one;
            barrel.localScale = Vector3.one;
            var bottleOutline = new[]
            {
                new Vector2(-300f, 300f),
                new Vector2(-300f, -300f),
                new Vector2(300f, -300f),
                new Vector2(300f, 300f)
            };
            var barrelOutline = new[]
            {
                new Vector2(-125f, 100f),
                new Vector2(-125f, -100f),
                new Vector2(125f, -100f),
                new Vector2(125f, 100f)
            };

            var moveBottleDown = scenarioName == UprightBottleDownBottleSourceScenario
                || scenarioName == UprightBottleDownBarrelSourceScenario;
            var bottleIsSource = scenarioName == UprightBottleDownBottleSourceScenario
                || scenarioName == UprightBarrelUpBottleSourceScenario;

            bottle.anchoredPosition = moveBottleDown
                ? new Vector2(0f, 280f)
                : new Vector2(0f, 100f);
            barrel.anchoredPosition = moveBottleDown
                ? new Vector2(0f, -300f)
                : new Vector2(0f, -320f);

            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, bottle, barrel);
            root.localScale = Vector3.one * fitScale;

            var bottleStart = bottle.anchoredPosition;
            var barrelStart = barrel.anchoredPosition;
            var bottleEnd = bottleStart;
            var barrelEnd = barrelStart;
            if (moveBottleDown)
            {
                var barrelTop = barrelStart.y + 100f;
                var bottleBottom = bottleStart.y - 150f;
                bottleEnd = bottleStart + Vector2.up * (barrelTop - bottleBottom);
                bottleEnd.y = barrelTop + 150f;
            }
            else
            {
                var bottleBottom = bottleStart.y - 150f;
                var barrelTop = barrelStart.y + 100f;
                barrelEnd = barrelStart + Vector2.up * (bottleBottom - barrelTop);
            }
            WriteLine(
                $"Movement endpoints: bottleStart=({bottleStart.x:F1},{bottleStart.y:F1}), "
                + $"bottleEnd=({bottleEnd.x:F1},{bottleEnd.y:F1}), "
                + $"barrelStart=({barrelStart.x:F1},{barrelStart.y:F1}), "
                + $"barrelEnd=({barrelEnd.x:F1},{barrelEnd.y:F1}).");

            if (moveBottleDown
                ? bottleEnd.y >= bottleStart.y
                : barrelEnd.y <= barrelStart.y)
            {
                throw new InvalidOperationException(
                    "Upright movement fixture did not move in the requested direction.");
            }

            var water = new[]
            {
                new LiquidProfileEntry("water", WaterBottleCapacity,
                    new Color(0.16f, 0.5f, 0.95f))
            };
            var bottleIndex = bottleIsSource ? 1 : 0;
            var barrelIndex = bottleIsSource ? 0 : 1;
            var receiverContainer = bottleIsSource ? barrel : bottle;
            var receiverOutline = bottleIsSource ? barrelOutline : bottleOutline;
            var receiverCapacity = bottleIsSource ? MiniBarrelCapacity : WaterBottleCapacity;
            var sourceContainer = bottleIsSource ? bottle : barrel;
            var sourceOutline = bottleIsSource ? bottleOutline : barrelOutline;
            var sourceCapacity = bottleIsSource ? WaterBottleCapacity : MiniBarrelCapacity;
            var receiverAmount = bottleIsSource ? 0f : WaterBottleCapacity;
            var sourceAmount = bottleIsSource ? WaterBottleCapacity : 0f;
            var receiverLiquids = receiverAmount > 0f ? water : Array.Empty<LiquidProfileEntry>();
            var sourceLiquids = sourceAmount > 0f ? water : Array.Empty<LiquidProfileEntry>();
            var simulation = new LiquidSimulation(
                root,
                receiverContainer,
                receiverOutline,
                receiverCapacity,
                sourceContainer,
                sourceOutline,
                sourceCapacity,
                receiverAmount,
                sourceAmount,
                receiverLiquids,
                sourceLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (simulation.Count != (int)WaterBottleCapacity
                || simulation.GetInitialContainerDropCount(0) != receiverAmount
                || simulation.GetInitialContainerDropCount(1) != sourceAmount)
            {
                throw new InvalidOperationException(
                    "Upright bottle/barrel fixture did not seed the expected source and receiver.");
            }

            var previousPositions = new Dictionary<int, Vector2>();
            var initialOffsets = new Dictionary<int, Vector2>();
            var previousDrops = new Dictionary<int, LiquidDropSnapshot>();
            foreach (var drop in initialDrops)
            {
                previousPositions[drop.Id] = drop.Position;
                previousDrops[drop.Id] = drop;
                initialOffsets[drop.Id] =
                    GetSourceLocalPosition(root, sourceContainer, drop.Position);
            }

            var maximumFrameMovement = 0f;
            var maximumSourceDrift = 0f;
            var maximumVelocity = 0f;
            var maximumUnaccounted = 0f;
            var outsideFrames = 0;
            var movementFrames = BottleMovementDurationSeconds * GameUpdatesPerSecond;
            var totalFrames = SimulationDurationSeconds * GameUpdatesPerSecond;

            WriteLine(
                $"Fixture: source={(bottleIsSource ? "bottle" : "barrel")}, "
                + $"movement={(moveBottleDown ? "bottle-down" : "barrel-up")}, "
                + $"bottle start=({bottleStart.x:F1},{bottleStart.y:F1}), "
                + $"bottle end=({bottleEnd.x:F1},{bottleEnd.y:F1}), "
                + $"barrel start=({barrelStart.x:F1},{barrelStart.y:F1}), "
                + $"barrel end=({barrelEnd.x:F1},{barrelEnd.y:F1}), "
                + $"duration={SimulationDurationSeconds}s.");

            for (var frame = 0; frame <= totalFrames; frame++)
            {
                if (frame > 0)
                {
                    var progress = Mathf.Clamp01((float)frame / movementFrames);
                    if (moveBottleDown)
                    {
                        bottle.anchoredPosition = Vector2.Lerp(bottleStart, bottleEnd, progress);
                        simulation.RefreshContainerGeometry(bottle);
                    }
                    else
                    {
                        barrel.anchoredPosition = Vector2.Lerp(barrelStart, barrelEnd, progress);
                        simulation.RefreshContainerGeometry(barrel);
                    }
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var liveUnits = 0;
                var outsideUnits = 0;
                var liveDropIds = new HashSet<int>();
                foreach (var drop in drops)
                {
                    liveDropIds.Add(drop.Id);
                    liveUnits += drop.Volume;
                    var insideBottle = simulation.ContainsContainer(bottleIndex, drop.Position);
                    var insideBarrel = simulation.ContainsContainer(barrelIndex, drop.Position);
                    if (!insideBottle && !insideBarrel)
                    {
                        outsideUnits += drop.Volume;
                    }

                    var sourceLocal =
                        GetSourceLocalPosition(root, sourceContainer, drop.Position);
                    if (!initialOffsets.TryGetValue(drop.Id, out var initialLocal))
                    {
                        initialLocal = sourceLocal;
                        initialOffsets[drop.Id] = initialLocal;
                    }
                    var frameMovement = previousPositions.TryGetValue(drop.Id, out var previous)
                        ? Vector2.Distance(previous, drop.Position)
                        : 0f;
                    var sourceDrift = Vector2.Distance(initialLocal, sourceLocal);
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumSourceDrift = Mathf.Max(maximumSourceDrift, sourceDrift);
                    maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);
                    previousPositions[drop.Id] = drop.Position;

                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} "
                        + $"insideBottle={insideBottle} insideBarrel={insideBarrel} "
                        + $"accountingOwner={drop.ContainerAssignment} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + $"frameMove={frameMovement:F3} sourceDrift={sourceDrift:F3} "
                        + "removed=false.");
                }

                foreach (var previousDrop in previousDrops)
                {
                    if (liveDropIds.Contains(previousDrop.Key))
                    {
                        continue;
                    }

                    var drop = previousDrop.Value;
                    var insideBottle = simulation.ContainsContainer(bottleIndex, drop.Position);
                    var insideBarrel = simulation.ContainsContainer(barrelIndex, drop.Position);
                    var sourceLocal =
                        GetSourceLocalPosition(root, sourceContainer, drop.Position);
                    WriteLine(
                        $"trace frame={frame:D4} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} "
                        + $"insideBottle={insideBottle} insideBarrel={insideBarrel} "
                        + $"accountingOwner={drop.ContainerAssignment} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                        + "frameMove=removed sourceDrift=removed removed=true.");
                }

                previousDrops.Clear();
                foreach (var drop in drops)
                {
                    previousDrops[drop.Id] = drop;
                }

                if (outsideUnits > 0)
                {
                    outsideFrames++;
                }
                maximumUnaccounted = Mathf.Max(
                    maximumUnaccounted,
                    Mathf.Abs(WaterBottleCapacity - liveUnits));

                if (frame % 300 == 0 || frame == totalFrames)
                {
                    WriteLine(
                        $"membership frame={frame:D4} bottleOwned="
                        + $"{simulation.GetContainerLiquidAmount(0):F1}ml barrelOwned="
                        + $"{simulation.GetContainerLiquidAmount(1):F1}ml "
                        + $"outside={outsideUnits}ml live={liveUnits}/500ml "
                        + $"particles={drops.Length}.");
                }
            }

            var finalBottleAmount = simulation.GetContainerLiquidAmount(0);
            var finalBarrelAmount = simulation.GetContainerLiquidAmount(1);
            WriteLine(
                $"Observations: source={(bottleIsSource ? "bottle" : "barrel")}, "
                + $"movement={(moveBottleDown ? "bottle-down" : "barrel-up")}, "
                + $"finalBottle={finalBottleAmount:F1}ml, finalBarrel={finalBarrelAmount:F1}ml, "
                + $"outsideFrames={outsideFrames}, "
                + $"maximumUnaccounted={maximumUnaccounted:F1}ml, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px, "
                + $"maximumSourceDrift={maximumSourceDrift:F3}px, "
                + $"maximumVelocity={maximumVelocity:F3}px/s.");

            if (Mathf.Abs(finalBottleAmount + finalBarrelAmount - WaterBottleCapacity) > 0.001f
                || maximumUnaccounted > 0.001f
                || outsideFrames > 0)
            {
                throw new InvalidOperationException(
                    "Upright bottle/barrel movement lost or mislocated liquid.");
            }
            if (maximumFrameMovement > 100f
                || maximumSourceDrift > 400f
                || maximumVelocity > 1500f)
            {
                throw new InvalidOperationException(
                    "Upright bottle/barrel movement exceeded observed motion boundaries.");
            }
            if (moveBottleDown
                ? Vector2.Distance(bottle.anchoredPosition, bottleEnd) > 0.001f
                : Vector2.Distance(barrel.anchoredPosition, barrelEnd) > 0.001f)
            {
                throw new InvalidOperationException(
                    "The requested upright container did not complete its movement.");
            }

            WriteLine($"PASS: {scenarioName} completed; upright movement and accounting verified.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }
            log?.Dispose();
            log = null;
        }
        EditorApplication.Exit(exitCode);
    }

#if false
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("minibarreltop", out var barrelBoundary)
                || !bottleBoundary.HasOpening
                || !barrelBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    "Generated water-bottle or minibarrel boundaries are missing.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Scenario '{RealContainerOwnerZoneOnlyScenario}' started at {DateTime.Now:O}.");

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException($"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject("OwnerZoneOnlyDiagnosticsCanvas", typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screen = new GameObject("OwnerZoneOnlyDiagnosticsScreen", typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var root = new GameObject("OwnerZoneOnlyDiagnosticsRoot", typeof(RectTransform))
                .GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
            var barrelSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "minibarreltop.png"));
            var bottle = CreateContainer(root, "EmptyOwnerZoneBottle", bottleSpriteSize);
            bottle.anchoredPosition = new Vector2(-160f, 0f);
            var barrel = CreateContainer(root, "VolumeElevenOwnerZoneBarrel", barrelSpriteSize);
            barrel.anchoredPosition = new Vector2(160f, 0f);

            var sourceLiquids = new[]
            {
                new LiquidProfileEntry("water", 11f, new Color(0.16f, 0.5f, 0.95f))
            };
            var simulation = new LiquidSimulation(
                root,
                bottle,
                bottleBoundary.WallCenterlinePoints,
                WaterBottleCapacity,
                barrel,
                barrelBoundary.WallCenterlinePoints,
                MiniBarrelCapacity,
                0f,
                11f,
                Array.Empty<LiquidProfileEntry>(),
                sourceLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 1
                || initialDrops[0].Volume != 11
                || initialDrops[0].ContainerAssignment != 2)
            {
                throw new InvalidOperationException(
                    $"Fixture seeded {initialDrops.Length} source drops; expected one volume-11 owner-2 drop.");
            }

            var trackedId = initialDrops[0].Id;
            var sourcePosition = initialDrops[0].Position;
            var bottleZonePoint = (Vector2)root.InverseTransformPoint(
                bottle.TransformPoint(new Vector2(0f, -70f)));
            barrel.anchoredPosition += bottleZonePoint - sourcePosition;
            simulation.RefreshContainerGeometry(barrel);

            var maximumFrameMovement = 0f;
            var maximumVelocity = 0f;
            var previousPosition = bottleZonePoint;
            var sawWrongBottleSizeZone = false;
            var sawSplit = false;
            var initialSourceOffset = (Vector2)barrel.InverseTransformPoint(
                root.TransformPoint(bottleZonePoint));

            const int frameCount = 16 * GameUpdatesPerSecond;
            for (var frame = 0; frame <= frameCount; frame++)
            {
                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var trackedFound = false;
                foreach (var drop in drops)
                {
                    var insideBottle = simulation.ContainsContainer(0, drop.Position);
                    var insideBarrel = simulation.ContainsContainer(1, drop.Position);
                    var frameMovement = Vector2.Distance(previousPosition, drop.Position);
                    var barrelLocal = (Vector2)barrel.InverseTransformPoint(
                        root.TransformPoint(drop.Position));
                    var sourceDrift = Vector2.Distance(initialSourceOffset, barrelLocal);
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumVelocity = Mathf.Max(maximumVelocity, drop.Velocity.magnitude);

                    if (drop.Id == trackedId)
                    {
                        trackedFound = true;
                        previousPosition = drop.Position;
                        sawWrongBottleSizeZone |= drop.ContainerAssignment == 2
                            && insideBottle
                            && drop.Volume != 11;
                        sawSplit |= drop.ContainerAssignment == 2 && drop.Volume != 11;
                    }

                    WriteLine(
                        $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} "
                        + $"insideBottle={insideBottle} insideBarrel={insideBarrel} "
                        + $"owner={drop.ContainerAssignment} "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"sourceLocal=({barrelLocal.x:F3},{barrelLocal.y:F3}) "
                        + $"frameMove={frameMovement:F3} sourceDrift={sourceDrift:F3} "
                        + "removed=false.");
                }

                if (!trackedFound)
                {
                    WriteLine(
                        $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={trackedId} volume=0 owner=removed "
                        + "position=(0,0) velocity=(0,0) sourceLocal=(0,0) "
                        + "frameMove=0.000 sourceDrift=0.000 removed=true.");
                    break;
                }
            }

            var finalDrops = simulation.CaptureDropSnapshots();
            var finalSourceUnits = 0;
            var finalSourceAggregates = 0;
            var finalSingles = 0;
            foreach (var drop in finalDrops)
            {
                if (drop.ContainerAssignment == 2)
                {
                    finalSourceUnits += drop.Volume;
                    if (drop.Volume == 11)
                    {
                        finalSourceAggregates++;
                    }
                    if (drop.Volume == 1)
                    {
                        finalSingles++;
                    }
                }
            }

            WriteLine(
                $"Owner-zone observations: trackedId={trackedId}, "
                + $"sawWrongBottleSizeZone={sawWrongBottleSizeZone}, sawSplit={sawSplit}, "
                + $"finalSourceUnits={finalSourceUnits}, finalVolumeElevenAggregates={finalSourceAggregates}, "
                + $"finalSingles={finalSingles}, finalParticles={finalDrops.Length}, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px, "
                + $"maximumVelocity={maximumVelocity:F3}px/s, duration={16f:F1}s.");

            if (simulation.Count != 11
                || finalSourceUnits != 11
                || finalSourceAggregates != 1
                || finalSingles != 0
                || sawWrongBottleSizeZone
                || sawSplit)
            {
                throw new InvalidOperationException(
                    "A source-container drop split or changed size zone while crossing the receiver container.");
            }

            WriteLine("PASS: only the drop owner applies size/merge zones.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }
            log?.Dispose();
            log = null;
            EditorApplication.Exit(exitCode);
        }
    }

    private static void RunRealContainerCrossZoneMergeScenario()
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("minibarreltop", out var barrelBoundary)
                || !bottleBoundary.HasOpening
                || !barrelBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    "Generated water-bottle or minibarrel boundaries are missing.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Scenario '{RealContainerCrossZoneMergeScenario}' started at {DateTime.Now:O}.");

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException($"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject("RealContainerMergeDiagnosticsCanvas", typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screenGameObject = new GameObject(
                "RealContainerMergeDiagnosticsScreen",
                typeof(RectTransform));
            var screen = screenGameObject.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject("RealContainerMergeDiagnosticsRoot", typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
            var barrelSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "minibarreltop.png"));
            var receiver = CreateContainer(root, "EmptyRealWaterBottle", bottleSpriteSize);
            var source = CreateContainer(root, "TwoUnitRealMiniBarrel", barrelSpriteSize);
            receiver.anchoredPosition = new Vector2(-170f, 0f);
            receiver.localScale = Vector3.one;
            source.anchoredPosition = new Vector2(170f, 0f);
            source.localScale = Vector3.one;

            var waterColor = new Color(0.16f, 0.5f, 0.95f);
            var receiverLiquids = Array.Empty<LiquidProfileEntry>();
            var sourceLiquids = new[]
            {
                new LiquidProfileEntry("water", 2f, waterColor)
            };
            var simulation = new LiquidSimulation(
                root,
                receiver,
                bottleBoundary.WallCenterlinePoints,
                WaterBottleCapacity,
                source,
                barrelBoundary.WallCenterlinePoints,
                MiniBarrelCapacity,
                0f,
                2f,
                receiverLiquids,
                sourceLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            var initialDrops = simulation.CaptureDropSnapshots();
            if (initialDrops.Length != 1
                || initialDrops[0].Volume != 2
                || initialDrops[0].ContainerAssignment != 2)
            {
                throw new InvalidOperationException(
                    $"Fixture seeded {initialDrops.Length} source drops; expected one volume-2 drop "
                    + "owned by the minibarrel.");
            }

            var sourceDropId = initialDrops[0].Id;
            var sourcePoint = initialDrops[0].Position;
            var destinationLocal = new Vector2(0f, -70f);
            var destinationPoint = (Vector2)root.InverseTransformPoint(
                receiver.TransformPoint(destinationLocal));

            var firstTransfer = simulation.TryTransferNearestDrop(
                1,
                0,
                sourcePoint,
                LiquidSimulation.DefaultDropRadius * 3f,
                destinationPoint,
                1,
                Vector2.zero);
            var secondSource = simulation.CaptureDropSnapshots();
            var remainingSource = default(LiquidDropSnapshot);
            foreach (var drop in secondSource)
            {
                if (drop.ContainerAssignment == 2)
                {
                    remainingSource = drop;
                    break;
                }
            }
            var secondTransfer = simulation.TryTransferNearestDrop(
                1,
                0,
                remainingSource.Position,
                LiquidSimulation.DefaultDropRadius * 3f,
                destinationPoint,
                1,
                Vector2.zero);

            if (firstTransfer != 1 || secondTransfer != 1)
            {
                throw new InvalidOperationException(
                    $"Transfers moved {firstTransfer} and {secondTransfer} units; expected 1 and 1.");
            }

            var trackedIds = new HashSet<int>();
            foreach (var drop in simulation.CaptureDropSnapshots())
            {
                if (drop.ContainerAssignment == 1)
                {
                    trackedIds.Add(drop.Id);
                }
            }

            const int simulationFrames = 16 * GameUpdatesPerSecond;
            var maxTrackedDrops = trackedIds.Count;
            var observedVolumeTwoAggregate = false;
            var aggregateId = -1;
            for (var frame = 0; frame <= simulationFrames; frame++)
            {
                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var liveIds = new HashSet<int>();
                foreach (var drop in drops)
                {
                    liveIds.Add(drop.Id);
                    if (trackedIds.Contains(drop.Id)
                        || (drop.ContainerAssignment == 1 && drop.Volume == 2))
                    {
                        var insideBottle = simulation.ContainsContainer(0, drop.Position);
                        var insideBarrel = simulation.ContainsContainer(1, drop.Position);
                        var sourceLocal = (Vector2)source.InverseTransformPoint(
                            root.TransformPoint(drop.Position));
                        WriteLine(
                            $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                            + $"id={drop.Id} volume={drop.Volume} "
                            + $"insideBottle={insideBottle} insideBarrel={insideBarrel} "
                            + $"owner={drop.ContainerAssignment} "
                            + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                            + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                            + $"sourceLocal=({sourceLocal.x:F3},{sourceLocal.y:F3}) "
                            + "removed=false.");

                        if (drop.ContainerAssignment == 1 && drop.Volume == 2)
                        {
                            observedVolumeTwoAggregate = true;
                            aggregateId = drop.Id;
                        }
                    }
                }

                foreach (var id in trackedIds)
                {
                    if (!liveIds.Contains(id))
                    {
                        WriteLine(
                            $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                            + $"id={id} volume=0 owner=removed "
                            + "position=(0,0) velocity=(0,0) sourceLocal=(0,0) removed=true.");
                    }
                }

                maxTrackedDrops = Mathf.Max(
                    maxTrackedDrops,
                    trackedIds.Count);
            }

            var finalDrops = simulation.CaptureDropSnapshots();
            var finalOwnerUnits = 0;
            var finalBottleAggregates = 0;
            foreach (var drop in finalDrops)
            {
                if (drop.ContainerAssignment == 1)
                {
                    finalOwnerUnits += drop.Volume;
                    if (drop.Volume == 2)
                    {
                        finalBottleAggregates++;
                    }
                }
            }

            WriteLine(
                $"Merge observations: sourceInitialDrop={sourceDropId}, "
                + $"transfers={firstTransfer}/{secondTransfer}, observedAggregate={observedVolumeTwoAggregate}, "
                + $"aggregateId={aggregateId}, finalBottleUnits={finalOwnerUnits}, "
                + $"finalVolumeTwoAggregates={finalBottleAggregates}, finalParticles={finalDrops.Length}, "
                + $"initialUnits=2, finalUnits={simulation.Count}, duration={16f:F1}s.");

            if (!observedVolumeTwoAggregate
                || aggregateId < 0
                || finalOwnerUnits != 2
                || finalBottleAggregates != 1
                || simulation.Count != 2)
            {
                throw new InvalidOperationException(
                    "The real-container fixture did not merge the two transferred single drops "
                    + "into one volume-2 drop owned by the water bottle.");
            }

            WriteLine("PASS: real-container cross-zone fixture merged two transferred units.");
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }
            log?.Dispose();
            log = null;
            EditorApplication.Exit(exitCode);
        }
    }

    private static void RunWaterBottleIntoMiniBarrelScenario(string scenarioName)
    {
        GameObject screenObject = null;
        var exitCode = 0;
        try
        {
            var logPath = GetArgument("-diagnosticLog");
            var repositoryRoot = GetArgument("-repositoryRoot");
            if (string.IsNullOrWhiteSpace(logPath) || string.IsNullOrWhiteSpace(repositoryRoot))
            {
                throw new ArgumentException("Expected diagnostic-log and repository-root arguments.");
            }

            if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var referenceBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                || !GeneratedContainerBoundaryCatalog.TryGet("minibarreltop", out var barrelBoundary)
                || !bottleBoundary.HasOpening
                || !barrelBoundary.HasOpening)
            {
                throw new InvalidOperationException(
                    "Generated coffee, water-bottle, or minibarrel boundaries are missing.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(logPath));
            log = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(false))
            {
                AutoFlush = true
            };
            DebugLog.Sink = WriteLine;
            Plugin.LogSink = WriteLine;
            WriteLine($"Scenario '{scenarioName}' started at {DateTime.Now:O}.");

            var referenceArea = EstimateArea(referenceBoundary.WallCenterlinePoints);
            var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
            var barrelArea = EstimateArea(barrelBoundary.WallCenterlinePoints);
            if (referenceArea <= 0d || bottleArea <= 0d || barrelArea <= 0d)
            {
                throw new InvalidOperationException("Could not calculate gameplay container areas.");
            }

            var screenPixelSize = new Vector2(Screen.width, Screen.height);
            var uiScale = screenPixelSize.y / 1080f;
            if (screenPixelSize.x <= 0f || screenPixelSize.y <= 0f || uiScale <= 0f)
            {
                throw new InvalidOperationException($"Invalid Unity screen dimensions: {screenPixelSize}.");
            }

            var viewportSize = screenPixelSize / uiScale;
            screenObject = new GameObject("BottleIntoMiniBarrelDiagnosticsCanvas", typeof(RectTransform));
            var canvasRoot = screenObject.GetComponent<RectTransform>();
            ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);
            canvasRoot.localScale = Vector3.one * uiScale;
            var screenGameObject = new GameObject(
                "BottleIntoMiniBarrelDiagnosticsScreen",
                typeof(RectTransform));
            var screen = screenGameObject.GetComponent<RectTransform>();
            ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);
            var rootObject = new GameObject("BottleIntoMiniBarrelDiagnosticsRoot", typeof(RectTransform));
            var root = rootObject.GetComponent<RectTransform>();
            ConfigureRect(root, screen, viewportSize, Vector2.zero);

            var bottleSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
            var barrelSpriteSize = LoadVisibleSpriteSize(
                Path.Combine(repositoryRoot, "resources", "sprites", "containers", "minibarreltop.png"));
            var bottleIsSource = scenarioName == WaterBottleSourceIntoEmptyMiniBarrelScenario;
            var bottleIsReceiverWithLiquid =
                scenarioName == WaterBottleReceiverWithLiquidIntoEmptyMiniBarrelScenario;
            var bottleHasLiquid = bottleIsSource || bottleIsReceiverWithLiquid;
            var bottlePassesUpright = bottleHasLiquid;
            var bottle = CreateContainer(
                root,
                bottleHasLiquid ? "FullWaterBottle" : "EmptyWaterBottle",
                bottleSpriteSize);
            var barrel = CreateContainer(
                root,
                bottleHasLiquid ? "EmptyMiniBarrel" : "FullMiniBarrel",
                barrelSpriteSize);
            var bottleScale = LiquidContainerLayout.TryGetAreaScaledScale(
                WaterBottleCapacity,
                ReferenceCapacity,
                referenceArea,
                bottleArea,
                out var calculatedBottleScale)
                ? calculatedBottleScale
                : throw new InvalidOperationException("Could not calculate the water-bottle scale.");
            var barrelScale = LiquidContainerLayout.TryGetAreaScaledScale(
                MiniBarrelCapacity,
                ReferenceCapacity,
                referenceArea,
                barrelArea,
                out var calculatedBarrelScale)
                ? calculatedBarrelScale
                : throw new InvalidOperationException("Could not calculate the minibarrel scale.");
            bottle.localScale = Vector3.one * bottleScale;
            var bottleRotation = bottlePassesUpright ? 0f : 180f;
            bottle.localRotation = Quaternion.Euler(0f, 0f, bottleRotation);
            barrel.localScale = Vector3.one * barrelScale;
            barrel.anchoredPosition = Vector2.zero;

            var barrelOpening = (Vector2)root.InverseTransformPoint(
                barrel.TransformPoint(barrelBoundary.OpeningPosition));
            var bottleMinimumY = float.PositiveInfinity;
            foreach (var point in bottleBoundary.WallCenterlinePoints)
            {
                bottleMinimumY = Mathf.Min(bottleMinimumY, point.y);
            }

            var bottleEntryLocalPosition = bottlePassesUpright
                ? new Vector2(0f, bottleMinimumY)
                : bottleBoundary.OpeningPosition;
            var bottleEntryPosition = (Vector2)root.InverseTransformPoint(
                bottle.TransformPoint(bottleEntryLocalPosition));
            var bottleEntryOffsetY = bottleEntryPosition.y - bottle.anchoredPosition.y;
            var startEntry = barrelOpening
                + Vector2.up * LiquidSimulation.DefaultDropRadius * 2f;
            bottle.anchoredPosition += startEntry - bottleEntryPosition;
            var fitScale = LiquidContainerLayout.GetFitScale(screen, root, bottle, barrel);
            root.localScale = Vector3.one * fitScale;

            var barrelMinimumY = float.PositiveInfinity;
            foreach (var point in barrelBoundary.WallCenterlinePoints)
            {
                barrelMinimumY = Mathf.Min(barrelMinimumY, point.y);
            }

            var barrelBottom = (Vector2)root.InverseTransformPoint(
                barrel.TransformPoint(new Vector2(0f, barrelMinimumY)));
            var endEntryY = bottlePassesUpright
                ? barrel.anchoredPosition.y + bottleEntryOffsetY
                : barrelBottom.y + LiquidSimulation.DefaultDropRadius * 2f;
            if (endEntryY >= startEntry.y)
            {
                throw new InvalidOperationException(
                    $"Bottle entry path is invalid: start={startEntry.y:F2}, end={endEntryY:F2}.");
            }

            var receiverContainer = bottleIsSource ? barrel : bottle;
            var receiverBoundary = bottleIsSource ? barrelBoundary : bottleBoundary;
            var receiverCapacity = bottleIsSource ? MiniBarrelCapacity : WaterBottleCapacity;
            var sourceContainer = bottleIsSource ? bottle : barrel;
            var sourceBoundary = bottleIsSource ? bottleBoundary : barrelBoundary;
            var sourceCapacity = bottleIsSource ? WaterBottleCapacity : MiniBarrelCapacity;
            var initialBottleAmount = bottleHasLiquid ? WaterBottleCapacity : 0f;
            var initialBarrelAmount = bottleHasLiquid ? 0f : MiniBarrelCapacity;
            var receiverAmount = bottleIsSource
                ? initialBarrelAmount
                : initialBottleAmount;
            var sourceAmount = bottleIsSource
                ? initialBottleAmount
                : initialBarrelAmount;
            var waterColor = new Color(0.16f, 0.5f, 0.95f);
            var receiverLiquids = receiverAmount > 0f
                ? new[] { new LiquidProfileEntry("water", receiverAmount, waterColor) }
                : Array.Empty<LiquidProfileEntry>();
            var sourceLiquids = sourceAmount > 0f
                ? new[] { new LiquidProfileEntry("water", sourceAmount, waterColor) }
                : Array.Empty<LiquidProfileEntry>();
            var simulation = new LiquidSimulation(
                root,
                receiverContainer,
                receiverBoundary.WallCenterlinePoints,
                receiverCapacity,
                sourceContainer,
                sourceBoundary.WallCenterlinePoints,
                sourceCapacity,
                receiverAmount,
                sourceAmount,
                receiverLiquids,
                sourceLiquids,
                LiquidSimulation.DefaultPackingTenths / 100f,
                headless: true);
            simulation.ConfigureForMinigame(false);

            const int receiverContainerIndex = 0;
            const int sourceContainerIndex = 1;
            var bottleContainerIndex = bottleIsSource
                ? sourceContainerIndex
                : receiverContainerIndex;
            var barrelContainerIndex = bottleIsSource
                ? receiverContainerIndex
                : sourceContainerIndex;
            var liquidOwnerContainer = bottleHasLiquid ? bottle : barrel;
            var liquidOwnerContainerIndex = bottleHasLiquid
                ? bottleContainerIndex
                : barrelContainerIndex;
            var initialDrops = simulation.CaptureDropSnapshots();
            if (simulation.GetInitialContainerDropCount(bottleContainerIndex)
                    != initialBottleAmount
                || simulation.GetInitialContainerDropCount(barrelContainerIndex)
                    != initialBarrelAmount
                || initialDrops.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Fixture did not seed the requested liquid amounts: bottle="
                    + $"{simulation.GetInitialContainerDropCount(bottleContainerIndex)}"
                    + $"/{initialBottleAmount:F0}ml, barrel="
                    + $"{simulation.GetInitialContainerDropCount(barrelContainerIndex)}"
                    + $"/{initialBarrelAmount:F0}ml, "
                    + $"particles={initialDrops.Length}.");
            }

            const int destinationContainerIndex = receiverContainerIndex;
            var trackedDrop = initialDrops[0];
            var trackedInitialOwnerOffset = liquidOwnerContainer.InverseTransformPoint(
                root.TransformPoint(trackedDrop.Position));
            var trackedStartDistance = float.PositiveInfinity;
            foreach (var drop in initialDrops)
            {
                var distance = Vector2.Distance(drop.Position, startEntry);
                if (distance < trackedStartDistance)
                {
                    trackedDrop = drop;
                    trackedStartDistance = distance;
                }
            }

            trackedInitialOwnerOffset = liquidOwnerContainer.InverseTransformPoint(
                root.TransformPoint(trackedDrop.Position));
            var trackedDropId = trackedDrop.Id;
            var trackedPosition = trackedDrop.Position;
            var trackedVelocity = trackedDrop.Velocity;
            var previousTrackedPosition = trackedPosition;
            var trackedOwnerLocal = (Vector2)trackedInitialOwnerOffset;
            var maximumFrameMovement = 0f;
            var maximumOwnerRelativeDrift = 0f;
            var maximumTrackedSpeed = 0f;
            var framesWithUnassignedLiquid = 0;
            var maximumUnassignedUnits = 0;
            var maximumUnaccountedUnits = 0;
            var trackedDropRemoved = false;
            var firstTrackedDropMissingFrame = -1;
            var trackedDropEnteredDestination = false;
            var trackedOwner = (byte)(liquidOwnerContainerIndex + 1);
            var expectedUnits = simulation.Count;
            var movementFrames = Mathf.CeilToInt(
                BottleMovementDurationSeconds * GameUpdatesPerSecond);
            var movementDistance = startEntry.y - endEntryY;
            WriteLine(
                $"Fixture: water bottle={bottleSpriteSize.x:F0}x{bottleSpriteSize.y:F0}, "
                + $"initial={initialBottleAmount:F0}ml, "
                + $"scale={bottleScale:F3}; minibarrel={barrelSpriteSize.x:F0}x"
                + $"{barrelSpriteSize.y:F0}, capacity={MiniBarrelCapacity:F0}ml, "
                + $"initial={initialBarrelAmount:F0}ml, "
                + $"scale={barrelScale:F3}; bottle rotated={bottle.localEulerAngles.z:F0}deg; "
                + $"source={(bottleIsSource ? "waterbottle" : "minibarrel")}.");
            WriteLine(
                $"Motion: updates={GameUpdatesPerSecond}Hz, duration={SimulationDurationSeconds}s, "
                + $"movementDuration={BottleMovementDurationSeconds:F1}s, "
                + $"entryY={startEntry.y:F2}->{endEntryY:F2}, "
                + $"distance={movementDistance:F2}px, "
                + $"initialBottleAmount={initialBottleAmount:F1}ml, "
                + $"initialBarrelAmount={initialBarrelAmount:F1}ml, "
                + $"particles={initialDrops.Length}, trackedDrop={trackedDropId}, "
                + $"trackedDropVolume={trackedDrop.Volume}ml, "
                + $"trackedInitialOwnerLocal=({trackedInitialOwnerOffset.x:F3},"
                + $"{trackedInitialOwnerOffset.y:F3}), trackedStartDistance={trackedStartDistance:F3}px, "
                + $"source={(bottleIsSource ? "waterbottle" : "minibarrel")}.");

            for (var frame = 0; frame <= SimulationFrames; frame++)
            {
                var movementProgress = Mathf.Clamp01((float)frame / movementFrames);
                if (frame > 0 && frame <= movementFrames)
                {
                    var targetEntryY = Mathf.Lerp(startEntry.y, endEntryY, movementProgress);
                    var currentEntryY = root.InverseTransformPoint(
                        bottle.TransformPoint(bottleEntryLocalPosition)).y;
                    bottle.anchoredPosition += Vector2.up * (targetEntryY - currentEntryY);
                    simulation.RefreshContainerGeometry(bottle);
                }

                if (frame > 0)
                {
                    simulation.Tick(UpdateDeltaTime);
                }

                var drops = simulation.CaptureDropSnapshots();
                var bottleOwnedUnits = 0;
                var barrelOwnedUnits = 0;
                var unassignedUnits = 0;
                var liveUnits = 0;
                var trackedDropFound = false;
                foreach (var drop in drops)
                {
                    liveUnits += drop.Volume;
                    if (drop.ContainerAssignment == bottleContainerIndex + 1)
                    {
                        bottleOwnedUnits += drop.Volume;
                    }
                    else if (drop.ContainerAssignment == barrelContainerIndex + 1)
                    {
                        barrelOwnedUnits += drop.Volume;
                    }
                    else
                    {
                        unassignedUnits += drop.Volume;
                    }

                    if (drop.Id != trackedDropId)
                    {
                        continue;
                    }

                    trackedDropFound = true;
                    var insideBottle = simulation.ContainsContainer(bottleContainerIndex, drop.Position);
                    var insideBarrel = simulation.ContainsContainer(barrelContainerIndex, drop.Position);
                    var ownerLocal = (Vector2)liquidOwnerContainer.InverseTransformPoint(
                        root.TransformPoint(drop.Position));

                    var frameMovement = Vector2.Distance(previousTrackedPosition, drop.Position);
                    var ownerRelativeDrift = Vector2.Distance(trackedInitialOwnerOffset, ownerLocal);
                    var ownerName = drop.ContainerAssignment == bottleContainerIndex + 1
                        ? "waterbottle"
                        : drop.ContainerAssignment == barrelContainerIndex + 1
                            ? "minibarrel"
                            : "unassigned";
                    maximumFrameMovement = Mathf.Max(maximumFrameMovement, frameMovement);
                    maximumOwnerRelativeDrift = Mathf.Max(
                        maximumOwnerRelativeDrift,
                        ownerRelativeDrift);
                    maximumTrackedSpeed = Mathf.Max(maximumTrackedSpeed, drop.Velocity.magnitude);
                    trackedDropEnteredDestination |=
                        simulation.ContainsContainer(destinationContainerIndex, drop.Position);
                    trackedOwner = drop.ContainerAssignment;
                    WriteLine(
                        $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={drop.Id} volume={drop.Volume} insideBottle={insideBottle} "
                        + $"insideBarrel={insideBarrel} owner={ownerName}({drop.ContainerAssignment}) "
                        + $"position=({drop.Position.x:F3},{drop.Position.y:F3}) "
                        + $"velocity=({drop.Velocity.x:F3},{drop.Velocity.y:F3}) "
                        + $"ownerLocal=({ownerLocal.x:F3},{ownerLocal.y:F3}) "
                        + $"frameMove={frameMovement:F3} ownerDrift={ownerRelativeDrift:F3} "
                        + "removed=false.");
                    trackedPosition = drop.Position;
                    trackedVelocity = drop.Velocity;
                    trackedOwnerLocal = ownerLocal;
                    previousTrackedPosition = drop.Position;
                }

                if (!trackedDropFound)
                {
                    trackedDropRemoved = true;
                    if (firstTrackedDropMissingFrame < 0)
                    {
                        firstTrackedDropMissingFrame = frame;
                    }

                    WriteLine(
                        $"trace frame={frame} t={frame * UpdateDeltaTime:F3}s "
                        + $"id={trackedDropId} insideBottle=false insideBarrel=false "
                        + $"owner=removed position=({trackedPosition.x:F3},{trackedPosition.y:F3}) "
                        + $"velocity=({trackedVelocity.x:F3},{trackedVelocity.y:F3}) "
                        + $"ownerLocal=({trackedOwnerLocal.x:F3},{trackedOwnerLocal.y:F3}) "
                        + "frameMove=0.000 ownerDrift=0.000 removed=true.");
                }

                framesWithUnassignedLiquid += unassignedUnits > 0 ? 1 : 0;
                maximumUnassignedUnits = Mathf.Max(maximumUnassignedUnits, unassignedUnits);
                var unaccountedUnits = Mathf.Abs(expectedUnits - liveUnits);
                maximumUnaccountedUnits = Mathf.Max(maximumUnaccountedUnits, unaccountedUnits);
                WriteLine(
                    $"membership frame={frame} t={frame * UpdateDeltaTime:F3}s "
                    + $"bottleOwned={bottleOwnedUnits}ml barrelOwned={barrelOwnedUnits}ml "
                    + $"unassigned={unassignedUnits}ml live={liveUnits}/{expectedUnits}ml "
                    + $"unaccounted={unaccountedUnits}ml particles={drops.Length}.");
            }

            var finalBottleAmount = simulation.GetContainerLiquidAmount(bottleContainerIndex);
            var finalBarrelAmount = simulation.GetContainerLiquidAmount(barrelContainerIndex);
            WriteLine(
                $"{scenarioName} observations: finalBottle="
                + $"{finalBottleAmount:F1}ml, "
                + $"finalBarrel={finalBarrelAmount:F1}ml, "
                + $"liveUnits={simulation.Count}/{expectedUnits}ml, "
                + $"trackedDropEnteredDestination={trackedDropEnteredDestination}, "
                + $"trackedDropOwner={trackedOwner}, trackedDropRemoved={trackedDropRemoved} "
                + $"atFrame={firstTrackedDropMissingFrame}, "
                + $"unassignedFrames={framesWithUnassignedLiquid}, "
                + $"maximumUnassigned={maximumUnassignedUnits}ml, "
                + $"maximumUnaccounted={maximumUnaccountedUnits}ml, "
                + $"maximumFrameMovement={maximumFrameMovement:F3}px/frame, "
                + $"maximumOwnerRelativeDrift={maximumOwnerRelativeDrift:F3}px, "
                + $"maximumTrackedSpeed={maximumTrackedSpeed:F3}px/s.");
            if (finalBottleAmount <= 0f)
            {
                throw new InvalidOperationException(
                    bottleIsSource || bottleIsReceiverWithLiquid
                        ? $"The upright bottle lost all liquid during passage; "
                            + $"barrel contains {finalBarrelAmount:F1}ml."
                        : bottlePassesUpright
                            ? "No liquid entered the upright receiver bottle."
                            : "No liquid entered the lowered water bottle.");
            }

            WriteLine(
                $"PASS: {scenarioName} diagnostic completed; "
                + (bottleHasLiquid
                    ? $"upright passage retained {finalBottleAmount:F1}ml in the bottle."
                    : bottlePassesUpright
                        ? "upright receiver passage completed."
                        : "liquid loss is logged for observation."));
        }
        catch (Exception exception)
        {
            WriteLine($"FAIL: {exception}");
            exitCode = 1;
        }
        finally
        {
            DebugLog.Sink = null;
            Plugin.LogSink = null;
            if (screenObject)
            {
                UnityEngine.Object.DestroyImmediate(screenObject);
            }

            if (log != null)
            {
                log.Flush();
                log.Dispose();
                log = null;
            }
        }

        EditorApplication.Exit(exitCode);
    }

#endif
    private static double EstimateArea(Vector2[] centerWall)
    {
        return EstimatePolygonArea(centerWall);
    }

    private static float GetFunnelWallClearance(
        Vector2 position,
        float radius,
        Vector2[] wallPoints)
    {
        var minimumDistanceSquared = float.PositiveInfinity;
        for (var index = 0; index < wallPoints.Length; index += 2)
        {
            var start = wallPoints[index];
            var direction = wallPoints[index + 1] - start;
            var lengthSquared = direction.sqrMagnitude;
            if (lengthSquared <= 0.0001f)
            {
                continue;
            }

            var ratio = Mathf.Clamp01(Vector2.Dot(position - start, direction) / lengthSquared);
            var nearestPoint = start + direction * ratio;
            minimumDistanceSquared = Mathf.Min(
                minimumDistanceSquared,
                (position - nearestPoint).sqrMagnitude);
        }

        return Mathf.Sqrt(minimumDistanceSquared) - radius;
    }

    private static float GetContainerWallClearance(
        RectTransform root,
        RectTransform container,
        Vector2[] wallPoints,
        Vector2 position,
        float radius)
    {
        var minimumDistanceSquared = float.PositiveInfinity;
        for (var index = 0; index < wallPoints.Length - 1; index++)
        {
            var start = (Vector2)root.InverseTransformPoint(
                container.TransformPoint(wallPoints[index]));
            var end = (Vector2)root.InverseTransformPoint(
                container.TransformPoint(wallPoints[index + 1]));
            var direction = end - start;
            var lengthSquared = direction.sqrMagnitude;
            if (lengthSquared <= 0.0001f)
            {
                continue;
            }

            var ratio = Mathf.Clamp01(Vector2.Dot(position - start, direction) / lengthSquared);
            var nearestPoint = start + direction * ratio;
            minimumDistanceSquared = Mathf.Min(
                minimumDistanceSquared,
                (position - nearestPoint).sqrMagnitude);
        }

        return Mathf.Sqrt(minimumDistanceSquared) - radius;
    }

    private static double EstimatePolygonArea(Vector2[] points)
    {
        if (points == null || points.Length < 3)
        {
            return 0d;
        }

        var area = 0d;
        for (var index = 0; index < points.Length; index++)
        {
            var next = points[(index + 1) % points.Length];
            area += points[index].x * next.y - next.x * points[index].y;
        }

        return Math.Abs(area) * 0.5d;
    }

    private static RectTransform CreateContainer(RectTransform parent, string name, Vector2 size)
    {
        var containerObject = new GameObject(name, typeof(RectTransform));
        var container = containerObject.GetComponent<RectTransform>();
        ConfigureRect(container, parent, size, Vector2.zero);
        return container;
    }

    private static Vector2 LoadVisibleSpriteSize(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException("Required game container sprite was not found.", path);
        }

        var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        try
        {
            if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path)))
            {
                throw new InvalidDataException($"Could not decode game container sprite '{path}'.");
            }

            var pixels = texture.GetPixels32();
            var minimumX = texture.width;
            var minimumY = texture.height;
            var maximumX = -1;
            var maximumY = -1;
            for (var y = 0; y < texture.height; y++)
            {
                var rowStart = y * texture.width;
                for (var x = 0; x < texture.width; x++)
                {
                    if (pixels[rowStart + x].a < MinimumVisibleAlpha)
                    {
                        continue;
                    }

                    minimumX = Math.Min(minimumX, x);
                    minimumY = Math.Min(minimumY, y);
                    maximumX = Math.Max(maximumX, x);
                    maximumY = Math.Max(maximumY, y);
                }
            }

            if (maximumX < minimumX || maximumY < minimumY)
            {
                throw new InvalidDataException($"Game container sprite '{path}' is fully transparent.");
            }

            return new Vector2(maximumX - minimumX + 1, maximumY - minimumY + 1);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(texture);
        }
    }

    private static Vector2 GetSourceLocalPosition(
        RectTransform root,
        RectTransform source,
        Vector2 rootPosition)
    {
        return source.InverseTransformPoint(root.TransformPoint(rootPosition));
    }

    private static Vector2 GetRootPosition(RectTransform root, Vector3 worldPosition)
    {
        var rootPosition = root.InverseTransformPoint(worldPosition);
        return new Vector2(rootPosition.x, rootPosition.y);
    }

    private static void ConfigureRect(
        RectTransform rect,
        RectTransform parent,
        Vector2 size,
        Vector2 position)
    {
        if (parent)
        {
            rect.SetParent(parent, false);
        }

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        rect.localRotation = Quaternion.identity;
        rect.localScale = Vector3.one;
    }

    private static string GetArgument(string name)
    {
        var args = Environment.GetCommandLineArgs();
        for (var index = 0; index < args.Length - 1; index++)
        {
            if (args[index] == name)
            {
                return args[index + 1];
            }
        }

        return null;
    }

    private static void WriteLine(string message)
    {
        if (log == null)
        {
            Debug.Log(message);
            return;
        }

        log.WriteLine(message);
    }
}

internal static class DebugLog
{
    internal static Action<string> Sink { get; set; }
    internal static bool IsFileEnabled => false;

    internal static void Write(string message)
    {
        Sink?.Invoke(message);
    }
}

internal static class Plugin
{
    internal static Action<string> LogSink { get; set; }

    internal static void LogWarning(string message)
    {
        LogSink?.Invoke(message);
    }
}

internal static class LiquidShaderAssets
{
    internal static Material SurfaceMaterial => null;
    internal static ComputeShader DensityComputeShader => null;
}
}
