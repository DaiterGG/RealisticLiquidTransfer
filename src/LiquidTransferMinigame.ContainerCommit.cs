using System.Collections.Generic;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal sealed partial class LiquidTransferMinigame : Minigame
{
    private const string ReferenceSpriteName = "coffee";
    private const float ReferenceCapacity = 250f;
    private const float CerealParticleContainerCapacity = 1000f;
    private const float CerealParticleVisualVolumeMultiplier = 0.5f;
    private const float GlowfruitFruitContainerCapacity = 200f;
    private const float MinimumCommittedLiquidTypeAmount = 1f;
    private const float GlowfruitCraftOutputMl = 10f;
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
    private readonly System.Action<bool, float, float> customCraftCommit;
    private readonly string customCraftLiquidId;
    private readonly float customCraftLiquidAmount;
    private readonly string customCraftSecondaryLiquidId;
    private readonly float customCraftSecondaryLiquidAmount;
    private readonly System.Action<GlowfruitMinigameOutcome[]> glowfruitCraftCommit;
    private readonly string[] glowfruitBiochemLiquidIds;
    private float simulatedCerealParticleAmount;

    private bool transferCommitted;
    private static int escapeHandledFrame = -1;

    internal bool HasCustomCraftCommit =>
        customCraftCommit != null || glowfruitCraftCommit != null;
    internal static bool ShouldSuppressPause =>
        escapeHandledFrame == Time.frameCount
        || (MinigameBase.main
            && MinigameBase.main.currentMinigame is LiquidTransferMinigame);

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

    internal LiquidTransferMinigame(
        WaterContainerItem sourceGameContainer,
        string sourceSpriteName,
        float sourceCapacity,
        LiquidProfileEntry[] sourceComposition,
        string requiredLiquidId,
        float requiredLiquidAmount,
        System.Action<bool, float, float> customCraftCommit,
        float cerealParticleAmount = 1000f)
    {
        receivingGameContainer = null;
        this.sourceGameContainer = sourceGameContainer;
        receivingDrainPlan = CreateDrainPlan(null);
        sourceDrainPlan = CreateDrainPlan(sourceGameContainer);
        firstOriginalContainerSpriteName = "bowlofcereal";
        secondOriginalContainerSpriteName = sourceSpriteName;
        firstOriginalContainerCapacity = requiredLiquidAmount + cerealParticleAmount;
        secondOriginalContainerCapacity = sourceCapacity;
        firstOriginalContainerAmount = 0f;
        secondOriginalContainerAmount = requiredLiquidAmount;
        firstOriginalLiquidComposition = System.Array.Empty<LiquidProfileEntry>();
        secondOriginalLiquidComposition = CreateRequiredLiquidProfile(
            requiredLiquidId,
            requiredLiquidAmount,
            sourceComposition);
        customCraftLiquidId = requiredLiquidId;
        customCraftLiquidAmount = requiredLiquidAmount;
        customCraftSecondaryLiquidId = LiquidDensityCatalog.CerealParticleLiquidId;
        simulatedCerealParticleAmount =
            cerealParticleAmount * CerealParticleVisualVolumeMultiplier;
        customCraftSecondaryLiquidAmount = simulatedCerealParticleAmount;
        this.customCraftCommit = customCraftCommit
            ?? throw new System.ArgumentNullException(nameof(customCraftCommit));
    }

    internal LiquidTransferMinigame(
        int glowfruitCount,
        WaterContainerItem glowfruitOutputContainer,
        System.Action<GlowfruitMinigameOutcome[]> craftCommit)
    {
        if (glowfruitCount < 1 || glowfruitCount > 5)
        {
            throw new System.ArgumentOutOfRangeException(nameof(glowfruitCount));
        }

        receivingGameContainer = glowfruitOutputContainer;
        sourceGameContainer = null;
        receivingDrainPlan = CreateDrainPlan(null);
        sourceDrainPlan = CreateDrainPlan(null);
        firstOriginalContainerSpriteName = glowfruitOutputContainer
            ? StartLiquidTransferPatch.GetContainerSpriteName(glowfruitOutputContainer, "Glowfruit output")
            : "coffee";
        secondOriginalContainerSpriteName = "glow1";
        firstOriginalContainerCapacity = glowfruitOutputContainer
            ? StartLiquidTransferPatch.GetContainerCapacity(glowfruitOutputContainer, "Glowfruit output")
            : glowfruitCount * GlowfruitCraftOutputMl;
        secondOriginalContainerCapacity = GlowfruitFruitContainerCapacity;
        firstOriginalContainerAmount = glowfruitOutputContainer
            ? StartLiquidTransferPatch.GetContainerAmount(glowfruitOutputContainer, "Glowfruit output")
            : 0f;
        secondOriginalContainerAmount = 0f;
        firstOriginalLiquidComposition = glowfruitOutputContainer
            ? StartLiquidTransferPatch.GetContainerComposition(glowfruitOutputContainer, "Glowfruit output")
            : System.Array.Empty<LiquidProfileEntry>();
        glowfruitBiochemLiquidIds = new string[glowfruitCount];
        for (var index = 0; index < glowfruitBiochemLiquidIds.Length; index++)
        {
            glowfruitBiochemLiquidIds[index] =
                $"{LiquidDensityCatalog.GlowfruitBiochemSimulationLiquidPrefix}{index}";
        }

        secondOriginalLiquidComposition = System.Array.Empty<LiquidProfileEntry>();
        glowfruitCraftCommit = craftCommit
            ?? throw new System.ArgumentNullException(nameof(craftCommit));
    }

    private GlowfruitMinigameOutcome[] CaptureGlowfruitOutcomes()
    {
        if (liquidSimulation == null || glowfruitSequences == null)
        {
            throw new System.InvalidOperationException(
                "The Glowfruit minigame is missing its simulation or source sequence state.");
        }

        liquidSimulation.GetFinalSimulatedLiquidAmounts(finalSimulatedLiquidAmounts);
        var stride = liquidSimulation.LiquidTypeBufferLength;
        var outcomes = new GlowfruitMinigameOutcome[glowfruitBiochemLiquidIds.Length];
        for (var index = 0; index < glowfruitBiochemLiquidIds.Length; index++)
        {
            var liquidType = FindLiquidType(glowfruitBiochemLiquidIds[index]);
            var spawnedMilliliters = glowfruitSequences[index]?.SpawnedMilliliters ?? 0;
            if (spawnedMilliliters == 0)
            {
                outcomes[index] = new GlowfruitMinigameOutcome(0, 0f);
                continue;
            }

            if (liquidType < 0)
            {
                throw new System.InvalidOperationException(
                    $"The simulation is missing Glowfruit source liquid '{glowfruitBiochemLiquidIds[index]}'.");
            }

            var retainedMilliliters = GetSimulatedAmount(
                finalSimulatedLiquidAmounts,
                0,
                liquidType,
                stride);
            outcomes[index] = new GlowfruitMinigameOutcome(
                spawnedMilliliters,
                retainedMilliliters);
        }

        return outcomes;
    }

    private static LiquidProfileEntry[] CreateRequiredLiquidProfile(
        string liquidId,
        float amount,
        LiquidProfileEntry[] sourceComposition)
    {
        var color = Color.white;
        if (sourceComposition != null)
        {
            foreach (var entry in sourceComposition)
            {
                if (string.Equals(entry.LiquidId, liquidId, System.StringComparison.Ordinal))
                {
                    color = entry.Color;
                    break;
                }
            }
        }

        return new[] { new LiquidProfileEntry(liquidId, amount, color) };
    }

    internal void CommitTransfer()
    {
        Plugin.LogDiagnostic(
            $"CommitTransfer entered: alreadyCommitted={transferCommitted}, "
            + $"simulationReady={liquidSimulation != null}, customCraft={customCraftCommit != null}.");
        if (transferCommitted)
        {
            Plugin.LogDiagnostic("CommitTransfer ignored because this minigame was already committed.");
            return;
        }

        if (liquidSimulation == null)
        {
            Plugin.LogDiagnostic("CommitTransfer cannot continue because liquidSimulation is null.");
            LogMissingSimulation();
            throw new System.InvalidOperationException(
                "The liquid simulation did not initialize; the transfer was not applied.");
        }

        if (customCraftCommit != null)
        {
            Plugin.LogDiagnostic(
                $"CommitTransfer reading cereal state: liquidTypes={liquidSimulation.LiquidTypeCount}, "
                + $"bufferStride={liquidSimulation.LiquidTypeBufferLength}, "
                + $"containers={liquidSimulation.ContainerCount}.");
            liquidSimulation.GetInitialSimulatedLiquidAmounts(initialSimulatedLiquidAmounts);
            liquidSimulation.GetFinalSimulatedLiquidAmounts(finalSimulatedLiquidAmounts);
            var customStride = liquidSimulation.LiquidTypeBufferLength;
            var milkType = FindLiquidType(customCraftLiquidId);
            var cerealType = FindLiquidType(customCraftSecondaryLiquidId);
            if (milkType < 0 || cerealType < 0)
            {
                Plugin.LogDiagnostic(
                    $"CommitTransfer failed to find ingredient types: milkType={milkType}, cerealType={cerealType}.");
                throw new System.InvalidOperationException(
                    "The cereal crafting simulation is missing one of its ingredient liquid types.");
            }

            var bowlMilkAmount = GetSimulatedAmount(finalSimulatedLiquidAmounts, 0, milkType, customStride);
            var bowlCerealAmount = GetSimulatedAmount(finalSimulatedLiquidAmounts, 0, cerealType, customStride);
            var initialMilkSourceAmount =
                GetSimulatedAmount(initialSimulatedLiquidAmounts, 1, milkType, customStride);
            var finalMilkSourceAmount =
                GetSimulatedAmount(finalSimulatedLiquidAmounts, 1, milkType, customStride);
            var initialCerealBoxAmount =
                GetSimulatedAmount(initialSimulatedLiquidAmounts, 2, cerealType, customStride);
            var finalCerealBoxAmount =
                GetSimulatedAmount(finalSimulatedLiquidAmounts, 2, cerealType, customStride);
            var craftAttempted =
                System.Math.Abs(finalMilkSourceAmount - initialMilkSourceAmount) > 0.001f
                || System.Math.Abs(finalCerealBoxAmount - initialCerealBoxAmount) > 0.001f
                || bowlMilkAmount > 0.001f
                || bowlCerealAmount > 0.001f;
            Plugin.LogDiagnostic(
                $"CommitTransfer calculated bowl milk={bowlMilkAmount:F3} ml, "
                + $"bowl fake cereal={bowlCerealAmount:F3} ml, source milk="
                + $"{finalMilkSourceAmount:F3}/{initialMilkSourceAmount:F3} ml, box fake cereal="
                + $"{finalCerealBoxAmount:F3}/{initialCerealBoxAmount:F3} ml, "
                + $"craftAttempted={craftAttempted}.");
            transferCommitted = true;
            Plugin.LogDiagnostic("CommitTransfer invoking cereal callback.");
            customCraftCommit(craftAttempted, bowlMilkAmount, bowlCerealAmount);
            Plugin.LogDiagnostic("CommitTransfer cereal callback returned.");
            DebugLog.Write(
                $"Committed cereal crafting minigame: bowl={bowlMilkAmount:F2} ml "
                + $"{customCraftLiquidId} and {bowlCerealAmount:F2} ml "
                + $"{customCraftSecondaryLiquidId}, source milk="
                + $"{finalMilkSourceAmount:F2}/{initialMilkSourceAmount:F2} ml, cereal box="
                + $"{finalCerealBoxAmount:F2}/{initialCerealBoxAmount:F2} ml, "
                + $"attempted={craftAttempted}.");
            return;
        }

        if (glowfruitCraftCommit != null)
        {
            var outcomes = CaptureGlowfruitOutcomes();
            transferCommitted = true;
            Plugin.LogDiagnostic(
                $"Committing Glowfruit minigame: shown={outcomes.Length}, "
                + $"started={System.Array.FindAll(outcomes, outcome => outcome.SpawnedMilliliters > 0).Length}, "
                + $"retained={System.Array.FindAll(outcomes, outcome => outcome.RetainedMilliliters > 0.001f).Length}.");
            glowfruitCraftCommit(outcomes);
            return;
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

        var receiverCapacity = ClampCapacity(useOriginalSnapshot
            ? firstOriginalContainerCapacity
            : receivingGameContainer.Capacity);
        var discardedOverflow = 0f;
        var sourceCapacity = 0f;
        var receiverWasOverCapacity = SumLiquidAmounts(
            targetLiquidAmounts,
            0,
            typeCount) > receiverCapacity;
        var sourceWasOverCapacity = false;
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
            sourceCapacity = ClampCapacity(useOriginalSnapshot
                ? secondOriginalContainerCapacity
                : sourceGameContainer.Capacity);
            sourceWasOverCapacity = SumLiquidAmounts(
                targetLiquidAmounts,
                stride,
                typeCount) > sourceCapacity;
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

        discardedOverflow = ClampNonNegativeFinite(
            (double)discardedOverflow
                + ClampSmallLiquidAmounts(
                    targetLiquidAmounts,
                    typeCount,
                    stride,
                    receiverWasOverCapacity,
                    sourceWasOverCapacity));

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
            var initialTotal = ClampNonNegativeFinite(
                (double)initialSimulatedLiquidAmounts[type]
                    + initialSimulatedLiquidAmounts[stride + type]);
            var targetTotal = ClampNonNegativeFinite(
                (double)targetLiquidAmounts[type]
                    + (drainOnly ? 0f : targetLiquidAmounts[stride + type]));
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
                targetLiquidAmounts[stride + type] = ClampNonNegativeFinite(
                    (double)targetLiquidAmounts[stride + type] + amount);
                unreturnedLiquidByType[type] = ClampNonNegativeFinite(
                    (double)unreturnedLiquidByType[type] - amount);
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
                targetLiquidAmounts[type] = ClampNonNegativeFinite(
                    (double)targetLiquidAmounts[type] + amount);
                unreturnedLiquidByType[type] = ClampNonNegativeFinite(
                    (double)unreturnedLiquidByType[type] - amount);
            }
        }

        return SumLiquidAmounts(unreturnedLiquidByType, 0, typeCount);
    }

    private float ClampSmallLiquidAmounts(
        float[] amounts,
        int typeCount,
        int stride,
        bool preserveReceiverCapacity,
        bool preserveSourceCapacity)
    {
        var discarded = 0d;
        var containerCount = drainOnly ? 1 : 2;
        for (var container = 0; container < containerCount; container++)
        {
            var offset = container * stride;
            var preserveCapacity = container == 0
                ? preserveReceiverCapacity
                : preserveSourceCapacity;
            for (var type = 0; type < typeCount; type++)
            {
                var index = offset + type;
                var amount = ClampNonNegativeFinite(amounts[index]);
                if (!preserveCapacity && amount < MinimumCommittedLiquidTypeAmount)
                {
                    discarded += amount;
                    amounts[index] = 0f;
                }
                else
                {
                    amounts[index] = amount;
                }
            }
        }

        return ClampNonNegativeFinite(discarded);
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
        currentTotal = ClampNonNegativeFinite(currentTotal);
        var offset = containerIndex * stride;
        for (var type = 0; type < typeCount; type++)
        {
            var liquidId = liquidSimulation.GetLiquidId(type);
            var currentAmount = useOriginalSnapshot
                ? GetLiquidAmount(originalComposition, liquidId)
                : GetLiquidAmount(container, liquidId);
            var initialAmount = ClampNonNegativeFinite(initialSimulatedLiquidAmounts[offset + type]);
            var finalAmount = ClampNonNegativeFinite(finalSimulatedLiquidAmounts[offset + type]);
            targetLiquidAmounts[offset + type] = ClampNonNegativeFinite(
                (double)currentAmount + finalAmount - initialAmount);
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
        if (!container || container.stack == null)
        {
            return amount;
        }

        foreach (var stack in container.stack)
        {
            if (stack != null && string.Equals(stack.liquidId, liquidId, System.StringComparison.Ordinal))
            {
                amount = ClampNonNegativeFinite(
                    (double)amount + ClampNonNegativeFinite(stack.amount));
            }
        }

        return amount;
    }

    private int FindLiquidType(string liquidId)
    {
        for (var type = 0; type < liquidSimulation.LiquidTypeCount; type++)
        {
            if (string.Equals(
                    liquidSimulation.GetLiquidId(type),
                    liquidId,
                    System.StringComparison.Ordinal))
            {
                return type;
            }
        }

        return -1;
    }

    private static float GetSimulatedAmount(float[] amounts, int containerIndex, int typeIndex, int stride)
    {
        return amounts[containerIndex * stride + typeIndex];
    }

    private static float GetLiquidAmount(LiquidProfileEntry[] composition, string liquidId)
    {
        var amount = 0f;
        foreach (var entry in composition)
        {
            if (string.Equals(entry.LiquidId, liquidId, System.StringComparison.Ordinal))
            {
                amount = ClampNonNegativeFinite(
                    (double)amount + ClampNonNegativeFinite(entry.Amount));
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
        var selectedDropAmounts = new float[stride];
        var discarded = RouteDropCapacityOverflow(
            amounts,
            0,
            stride,
            typeCount,
            0,
            1,
            receiverCapacity,
            sourceCapacity,
            selectedDropAmounts);
        discarded += RouteDropCapacityOverflow(
            amounts,
            stride,
            0,
            typeCount,
            1,
            0,
            sourceCapacity,
            receiverCapacity,
            selectedDropAmounts);
        return discarded;
    }

    private float RouteDropCapacityOverflow(
        float[] amounts,
        int sourceOffset,
        int destinationOffset,
        int typeCount,
        int sourceContainerIndex,
        int destinationContainerIndex,
        float sourceCapacity,
        float destinationCapacity,
        float[] selectedDropAmounts)
    {
        var sourceTotal = SumLiquidAmounts(amounts, sourceOffset, typeCount);
        var overflow = Mathf.Max(0f, sourceTotal - sourceCapacity);
        if (overflow <= 0f)
        {
            return 0f;
        }

        var destinationTotal = SumLiquidAmounts(amounts, destinationOffset, typeCount);
        var requestedTransfer = Mathf.Min(
            overflow,
            Mathf.Max(0f, destinationCapacity - destinationTotal));
        liquidSimulation.GetHighestContainedDropLiquidAmounts(
            sourceContainerIndex,
            requestedTransfer,
            selectedDropAmounts);

        var moved = 0f;
        for (var type = 0; type < typeCount; type++)
        {
            selectedDropAmounts[type] = Mathf.Min(
                selectedDropAmounts[type],
                amounts[sourceOffset + type]);
            moved += selectedDropAmounts[type];
        }

        if (moved > requestedTransfer)
        {
            var ratio = requestedTransfer / moved;
            for (var type = 0; type < typeCount; type++)
            {
                selectedDropAmounts[type] *= ratio;
            }

            moved = requestedTransfer;
        }

        for (var type = 0; type < typeCount; type++)
        {
            var amount = selectedDropAmounts[type];
            amounts[sourceOffset + type] = ClampNonNegativeFinite(
                (double)amounts[sourceOffset + type] - amount);
            amounts[destinationOffset + type] = ClampNonNegativeFinite(
                (double)amounts[destinationOffset + type] + amount);
        }

        var discarded = Mathf.Max(0f, overflow - moved);
        RemoveLiquidProportionally(
            amounts,
            sourceOffset,
            typeCount,
            discarded,
            sourceTotal - moved);
        return discarded;
    }

    private static float SumLiquidAmounts(float[] amounts, int offset, int typeCount)
    {
        var total = 0d;
        for (var type = 0; type < typeCount; type++)
        {
            total += ClampNonNegativeFinite(amounts[offset + type]);
        }

        return ClampNonNegativeFinite(total);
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

                var available = ClampNonNegativeFinite(
                    (double)ClampNonNegativeFinite(stack.amount) - drainPlan[stackIndex]);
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

    private static float ClampNonNegativeFinite(double amount)
    {
        return double.IsNaN(amount) || double.IsInfinity(amount)
            ? 0f
            : (float)System.Math.Min(float.MaxValue, System.Math.Max(0d, amount));
    }

    private static float ClampCapacity(float capacity)
    {
        return ClampNonNegativeFinite(capacity);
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
}
