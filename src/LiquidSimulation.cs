using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace RealisticLiquidTransfer;

internal readonly struct LiquidProfileEntry
{
    internal LiquidProfileEntry(string liquidId, float amount, Color color)
    {
        LiquidId = liquidId;
        Amount = amount;
        Color = color;
    }

    internal string LiquidId { get; }
    internal float Amount { get; }
    internal Color Color { get; }
}

internal sealed partial class LiquidSimulation
{
    internal const float GlowfruitDropRadiusMultiplier = 1f;
    internal const float GlowfruitFruitContainerCapacity = 200f;
    internal const float GlowfruitDefaultReceiverCapacity = 500f;
    internal const int GlowfruitSequenceMilliliters = 10;
    internal const int GlowfruitDropMilliliters = 2;
    internal const int GlowfruitSequenceDropCount =
        GlowfruitSequenceMilliliters / GlowfruitDropMilliliters;
    internal const float GlowfruitSequenceDurationSeconds = 1f;
    internal const float GlowfruitDropSpawnHeightFraction = 0.3f;
    internal const float GlowfruitDropContainerIgnoreDelaySeconds = 1f;
    private const int MaximumDrops = 20000;
    internal const bool DefaultNeverMixLiquidsWithSameDensity = false;
    internal const float DefaultDropRadius = 12f * 0.7368063f;
    internal const int MinimumDropRadiusTenths = 40;
    internal const int MaximumDropRadiusTenths = 160;
    internal const int DefaultDropRadiusTenths = 95;
    internal const int MinimumPackingTenths = 120;
    internal const int MaximumPackingTenths = 220;
    internal const int DefaultPackingTenths = 185;
    internal const int DefaultDropCollisionPasses = 6;
    internal const int MinimumDropCollisionPasses = 1;
    internal const int MaximumDropCollisionPasses = 6;
    private const float DensityTexturePixelsPerUnit = 0.5f;
    private const int MaximumDensityTextureDimension = 1024;
    private const float DensityContribution = 1.2f;
    internal const float DefaultOpacityTransitionWidth = 3f;
    internal const float MinimumOpacityTransitionWidth = 0.001f;
    internal const float MaximumOpacityTransitionWidth = 1000f;
    internal const float DefaultSludgeParticleSize = 0.1f;
    internal const float MinimumSludgeParticleSize = 0.05f;
    internal const float MaximumSludgeParticleSize = 20f;
    internal const float DefaultSludgeParticleOpacity = 1f;
    internal const float DefaultSludgeWaveOpacity = 1f;
    private const float TailSpeedForMaximumLength = 600f;
    private const float MaximumEncodedVelocity = 800f;
    private readonly bool neverMixLiquidsWithSameDensity;
    private const int DropsPerGraphic = 4096;
    private const byte BothContainerMemberships = 3;
    private const float Gravity = 420f;
    private const float GravityMultiplier = 2f;
    internal const float FixedStep = 1f / 30f;
    internal Action<float> HighSpeedDropCollisionDetected;
    internal const float DefaultWallContactOffset = 0.01f;
    internal const float MinimumWallContactOffset = 0.01f;
    internal const float MaximumWallContactOffset = 0.5f;
    private const float DropRestitution = 0.08f;
    private const float DropDamping = 0.998f;
    internal const float DefaultWallRecoveryPushSpeed = 8f;
    internal const float MaximumWallRecoveryPushSpeed = 1000f;
    private const float VelocityRampDuration = 2f;
    private readonly bool headless;
    private readonly RectTransform root;
    private readonly ContainerShape[] containers;
    private readonly Vector2[] funnelWallPoints;
    private readonly float funnelWallHalfWidth;
    private readonly float[] syringePistonLocalY;
    private readonly int[] containerDropSizes;
    private readonly int[] initialContainerDropCounts;
    private readonly ContainerAmountState containerAmountState;
    private readonly LiquidProfileEntry[][] liquidProfiles;
    private readonly int[][] liquidProfileTypeIndices;
    private readonly int[][] liquidProfileOrders;
    private readonly int[] liquidProfileEntryOffsets;
    private readonly int liquidTypeCapacity;
    private readonly string[] liquidIds;
    private readonly Vector4[] liquidTypeColors;
    private readonly float[] liquidTypeDensities;
    private readonly float[] initialSimulatedLiquidAmounts;
    private readonly float[] liquidTypeDeltaBuffer;
    private readonly float[] remainingProfileAmounts;
    private readonly int[] liquidProfileCursors;
    private int liquidTypeCount;
    private Vector2[] positions = new Vector2[MaximumDrops];
    private Vector2[] previousPositions = new Vector2[MaximumDrops];
    private Vector2[] velocities = new Vector2[MaximumDrops];
    private int[] dropIds = new int[MaximumDrops];
    private int[] dropIgnoredContainerIndices = new int[MaximumDrops];
    private float[] dropIgnoreContainerAfterSeconds = new float[MaximumDrops];
    private bool[] dropIgnoredContainerAssignmentReleased = new bool[MaximumDrops];
    private byte[] dropVolumes = new byte[MaximumDrops];
    // Drop radii normally follow integer volume; fixed-amount spawned drops can be smaller.
    // Route every volume write through SetDropVolume to refresh the cached radius.
    private float[] dropRadii = new float[MaximumDrops];
    private byte[] containerMemberships = new byte[MaximumDrops];
    private Vector4[] dropColors = new Vector4[MaximumDrops];
    private readonly bool[] dropIsCerealParticle = new bool[MaximumDrops];
    private int[] dropUnitHeads = new int[MaximumDrops];
    private int[] dropUnitTails = new int[MaximumDrops];
    private readonly float[] dropDensityCache = new float[MaximumDrops];
    private readonly float[] dropInverseDensityCache = new float[MaximumDrops];
    private readonly bool[] dropDensityCacheValid = new bool[MaximumDrops];
    private int[] unitNext = new int[MaximumDrops];
    private int[] unitComponentHeads = new int[MaximumDrops];
    private int[] unitComponentTails = new int[MaximumDrops];
    private int[] componentTypeIndices;
    private float[] componentAmounts;
    private int[] componentNext;
    private float[] remainingSimulatedAmounts;
    private float[] spawnWeightTotals;
    private float[] spawnWeightPrefixes;
    private int freeUnitHead;
    private int freeComponentHead;
    private float dropRadius = DefaultDropRadius;
    // Largest seeded drop radius (not diameter), computed from all participant capacities.
    private float biggestDropSize;
    private static float opacityTransitionWidth = DefaultOpacityTransitionWidth;
    private static float sludgeParticleSize = DefaultSludgeParticleSize;
    private static float sludgeParticleOpacity = DefaultSludgeParticleOpacity;
    private static float sludgeWaveOpacity = DefaultSludgeWaveOpacity;
    internal int ContainerCount => containers.Length;
    internal float BiggestDropSize => biggestDropSize;
    internal static float OpacityTransitionWidth => opacityTransitionWidth;
    internal static float SludgeParticleSize => sludgeParticleSize;
    internal static float SludgeParticleOpacity => sludgeParticleOpacity;
    internal static float SludgeWaveOpacity => sludgeWaveOpacity;

    internal static void SetOpacityTransitionWidth(float width)
    {
        opacityTransitionWidth = Mathf.Clamp(
            width,
            MinimumOpacityTransitionWidth,
            MaximumOpacityTransitionWidth);
    }

    internal void ApplyOpacityTransitionWidth(float width)
    {
        SetOpacityTransitionWidth(width);
        surfaceGraphic?.SetOpacityTransitionWidth(OpacityTransitionWidth);
    }

    internal static void SetLiquidSurfaceEffectSettings(
        float particleSize,
        float particleOpacity,
        float waveOpacity)
    {
        sludgeParticleSize = Mathf.Clamp(
            particleSize,
            MinimumSludgeParticleSize,
            MaximumSludgeParticleSize);
        sludgeParticleOpacity = Mathf.Clamp01(particleOpacity);
        sludgeWaveOpacity = Mathf.Clamp01(waveOpacity);
    }

    internal void ApplyLiquidSurfaceEffectSettings(
        float particleSize,
        float particleOpacity,
        float waveOpacity)
    {
        SetLiquidSurfaceEffectSettings(particleSize, particleOpacity, waveOpacity);
        surfaceGraphic?.SetLiquidSurfaceEffectSettings(
            SludgeParticleSize,
            SludgeParticleOpacity,
            SludgeWaveOpacity);
    }

    private float initialPacking = DefaultPackingTenths / 100f;
    private float wallRecoveryPushSpeed = DefaultWallRecoveryPushSpeed;
    private int count;
    private int totalLiquidUnits;
    private int nextDropId = 1;
    private int dropCollisionPasses = DefaultDropCollisionPasses;
    private float wallContactOffset = DefaultWallContactOffset;
    private float simulationTime;
    private float elapsedSimulationSeconds;
    private float velocityRampElapsed;
    private uint randomState = 0xA341316Cu;
    private bool surfaceShaderRequested;
    private bool surfaceShaderEnabled;
    private readonly float minimumScreenX;
    private readonly float maximumScreenX;
    private readonly float minimumScreenY;
    private readonly float maximumScreenY;

    partial void ApplyDebugDropColor(int drop, ref Vector4 color);
    partial void RefreshDebugDropColor(int drop);
    partial void ApplyDebugSurfaceShaderOverride(ref bool enabled);
    partial void ConfigureDebugForMinigame(bool frozen);
    partial void ReportDebugSimulation(float deltaTime);
    partial void RecordDebugOffscreenRemoval(
        int id,
        Vector2 position,
        Vector2 velocity,
        byte memberships,
        byte owner);
    partial void HandleDebugFrozenTick(ref bool shouldReturn);
    partial void LogSimulationInitialized();
    partial void LogSurfaceShaderMode();

    private sealed class ContainerAmountState
    {
        private const float InflowDecayRate = 4f;
        private const float MinimumInflowAmount = 0.01f;
        private readonly int[] dropCounts;
        private readonly float[] milliliterAmounts;
        private readonly int liquidTypeCapacity;
        private readonly float[] liquidTypeAmounts;
        private readonly float[] inflowAmounts;
        private bool initialized;

        internal ContainerAmountState(int containerCount, int typeCapacity)
        {
            dropCounts = new int[containerCount];
            milliliterAmounts = new float[containerCount];
            liquidTypeCapacity = typeCapacity;
            liquidTypeAmounts = new float[containerCount * typeCapacity];
            inflowAmounts = new float[containerCount];
        }

        internal void Init(
            int[] initialDropCounts,
            float[] initialMilliliterAmounts,
            float[] initialLiquidTypeAmounts)
        {
            if (initialized)
            {
                throw new InvalidOperationException("Container amount state was already initialized.");
            }

            if (initialDropCounts == null
                || initialDropCounts.Length < dropCounts.Length
                || initialMilliliterAmounts == null
                || initialMilliliterAmounts.Length < milliliterAmounts.Length
                || initialLiquidTypeAmounts == null
                || initialLiquidTypeAmounts.Length < liquidTypeAmounts.Length)
            {
                throw new ArgumentException("Initial container amount data is incomplete.");
            }

            for (var container = 0; container < dropCounts.Length; container++)
            {
                dropCounts[container] = Mathf.Max(0, initialDropCounts[container]);
                milliliterAmounts[container] =
                    ClampNonNegativeFinite(initialMilliliterAmounts[container]);

                var typeOffset = container * liquidTypeCapacity;
                for (var type = 0; type < liquidTypeCapacity; type++)
                {
                    liquidTypeAmounts[typeOffset + type] = ClampNonNegativeFinite(
                        initialLiquidTypeAmounts[typeOffset + type]);
                }
            }

            initialized = true;
        }

        internal void Update(
            int containerIndex,
            int dropCountDelta,
            float milliliterDelta,
            float[] liquidTypeDeltas,
            float liquidTypeDeltaSign)
        {
            if (!initialized)
            {
                throw new InvalidOperationException("Container amount state is not initialized.");
            }

            if ((uint)containerIndex >= dropCounts.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(containerIndex));
            }

            if (liquidTypeDeltas == null || liquidTypeDeltas.Length < liquidTypeCapacity)
            {
                throw new ArgumentException(
                    "Liquid type amount deltas are incomplete.",
                    nameof(liquidTypeDeltas));
            }

            liquidTypeDeltaSign = liquidTypeDeltaSign == -1f ? -1f : 1f;

            var updatedDropCount = (int)Math.Max(
                0L,
                Math.Min(int.MaxValue, (long)dropCounts[containerIndex] + dropCountDelta));
            var safeMilliliterDelta = IsFinite(milliliterDelta) ? milliliterDelta : 0f;
            var updatedMilliliters = ClampNonNegativeFinite(
                (double)milliliterAmounts[containerIndex] + safeMilliliterDelta);

            var typeOffset = containerIndex * liquidTypeCapacity;
            for (var type = 0; type < liquidTypeCapacity; type++)
            {
                var typeDelta = ClampNonNegativeFinite(liquidTypeDeltas[type]);
                var updatedTypeAmount = ClampNonNegativeFinite(
                    (double)liquidTypeAmounts[typeOffset + type]
                        + liquidTypeDeltaSign * typeDelta);
                liquidTypeAmounts[typeOffset + type] = updatedTypeAmount;
            }

            dropCounts[containerIndex] = updatedDropCount;
            milliliterAmounts[containerIndex] = updatedMilliliters;
        }

        internal int GetDropCount(int containerIndex)
        {
            return dropCounts[containerIndex];
        }

        internal float GetMilliliters(int containerIndex)
        {
            return milliliterAmounts[containerIndex];
        }

        internal void CopyDropCounts(int[] destination)
        {
            Array.Copy(dropCounts, destination, dropCounts.Length);
        }

        internal void CopyMilliliterAmounts(float[] destination)
        {
            Array.Copy(milliliterAmounts, destination, milliliterAmounts.Length);
        }

        internal void CopyLiquidTypeAmounts(float[] destination)
        {
            Array.Copy(liquidTypeAmounts, destination, liquidTypeAmounts.Length);
        }

        internal void RecordInflow(int containerIndex, float milliliters)
        {
            if (!initialized)
            {
                throw new InvalidOperationException("Container amount state is not initialized.");
            }

            if ((uint)containerIndex >= inflowAmounts.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(containerIndex));
            }

            inflowAmounts[containerIndex] = ClampNonNegativeFinite(
                (double)inflowAmounts[containerIndex]
                    + ClampNonNegativeFinite(milliliters));
        }

        internal void DecayInflow(float deltaTime)
        {
            if (!initialized)
            {
                throw new InvalidOperationException("Container amount state is not initialized.");
            }

            var decayFactor = Mathf.Exp(-InflowDecayRate * Mathf.Max(0f, deltaTime));
            for (var container = 0; container < inflowAmounts.Length; container++)
            {
                var decayedAmount = inflowAmounts[container] * decayFactor;
                inflowAmounts[container] = decayedAmount > MinimumInflowAmount
                    ? decayedAmount
                    : 0f;
            }
        }

        internal void ResetInflow()
        {
            Array.Clear(inflowAmounts, 0, inflowAmounts.Length);
        }

        internal void CopyInflowAmounts(float[] destination)
        {
            Array.Copy(inflowAmounts, destination, inflowAmounts.Length);
        }
    }

    private static LiquidProfileEntry[] SanitizeLiquidProfile(LiquidProfileEntry[] profile)
    {
        if (profile == null || profile.Length == 0)
        {
            return Array.Empty<LiquidProfileEntry>();
        }

        var sanitized = new List<LiquidProfileEntry>(profile.Length);
        foreach (var entry in profile)
        {
            if (string.IsNullOrWhiteSpace(entry.LiquidId)
                || float.IsNaN(entry.Amount)
                || float.IsInfinity(entry.Amount)
                || entry.Amount <= 0f)
            {
                continue;
            }

            var color = entry.Color;
            color.r = ClampColorChannel(color.r);
            color.g = ClampColorChannel(color.g);
            color.b = ClampColorChannel(color.b);
            color.a = ClampColorChannel(color.a);
            sanitized.Add(new LiquidProfileEntry(entry.LiquidId, entry.Amount, color));
        }

        return sanitized.ToArray();
    }

    private static float ClampColorChannel(float value)
    {
        return float.IsNaN(value) || float.IsInfinity(value)
            ? 0f
            : Mathf.Clamp01(value);
    }

    private static bool IsFinite(float value)
    {
        return !float.IsNaN(value) && !float.IsInfinity(value);
    }

    private static float ClampNonNegativeFinite(double value)
    {
        return double.IsNaN(value) || double.IsInfinity(value)
            ? 0f
            : (float)Math.Min(float.MaxValue, Math.Max(0d, value));
    }

    private static float SaturatingAdd(float first, float second)
    {
        first = ClampNonNegativeFinite(first);
        second = ClampNonNegativeFinite(second);
        return ClampNonNegativeFinite((double)first + second);
    }

    internal LiquidSimulation(
        RectTransform root,
        RectTransform firstContainer,
        Vector2[] firstCenterWall,
        float firstCapacity,
        RectTransform secondContainer,
        Vector2[] secondCenterWall,
        float secondCapacity,
        float firstAmount,
        float secondAmount,
        LiquidProfileEntry[] firstLiquidComposition,
        LiquidProfileEntry[] secondLiquidComposition,
        float initialPacking = 1.75f,
        bool headless = false,
        Vector2[] funnelWallPoints = null,
        float firstOpeningWidth = 0f,
        float secondOpeningWidth = 0f,
        Vector2 firstOpeningLeft = default,
        Vector2 firstOpeningRight = default,
        Vector2 secondOpeningLeft = default,
        Vector2 secondOpeningRight = default,
        float funnelWallHalfWidth = 0f,
        bool neverMixLiquidsWithSameDensity = DefaultNeverMixLiquidsWithSameDensity,
        Vector2[][] firstInteriorWalls = null,
        Vector2[][] secondInteriorWalls = null)
        : this(
            root,
            new[]
            {
                new LiquidSimulationContainerSetup(
                    firstContainer,
                    firstCenterWall,
                    firstCapacity,
                    firstLiquidComposition,
                    firstOpeningWidth,
                    firstOpeningLeft,
                    firstOpeningRight,
                    firstInteriorWalls),
                new LiquidSimulationContainerSetup(
                    secondContainer,
                    secondCenterWall,
                    secondCapacity,
                    secondLiquidComposition,
                    secondOpeningWidth,
                    secondOpeningLeft,
                    secondOpeningRight,
                    secondInteriorWalls)
            },
            initialPacking,
            headless,
            funnelWallPoints,
            funnelWallHalfWidth,
            neverMixLiquidsWithSameDensity)
    {
    }

    internal int Count => totalLiquidUnits;
    internal int LiquidTypeCount => liquidTypeCount;
    internal int LiquidTypeBufferLength => liquidTypeCapacity;

    internal string GetLiquidId(int typeIndex)
    {
        if ((uint)typeIndex >= liquidTypeCount)
        {
            throw new ArgumentOutOfRangeException(nameof(typeIndex));
        }

        return liquidIds[typeIndex];
    }

    internal void GetInitialSimulatedLiquidAmounts(float[] amounts)
    {
        CopyLiquidAmounts(initialSimulatedLiquidAmounts, amounts);
    }

    internal void GetFinalSimulatedLiquidAmounts(float[] amounts)
    {
        if (amounts == null || amounts.Length < initialSimulatedLiquidAmounts.Length)
        {
            throw new ArgumentException("The liquid amount buffer is too small.", nameof(amounts));
        }

        containerAmountState.CopyLiquidTypeAmounts(amounts);
    }

    internal float GetHighestContainedDropLiquidAmounts(
        int containerIndex,
        float maximumAmount,
        float[] amounts)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        if (amounts == null || amounts.Length < liquidTypeCapacity)
        {
            throw new ArgumentException("The liquid amount buffer is too small.", nameof(amounts));
        }

        Array.Clear(amounts, 0, amounts.Length);
        if (maximumAmount <= 0f || float.IsNaN(maximumAmount) || float.IsInfinity(maximumAmount))
        {
            return 0f;
        }

        var candidates = new List<int>();
        for (var drop = 0; drop < count; drop++)
        {
            if (dropVolumes[drop] > 0
                && GetContainingContainerIndex(drop) == containerIndex
                && containers[containerIndex].Contains(positions[drop]))
            {
                candidates.Add(drop);
            }
        }

        candidates.Sort((first, second) =>
        {
            var heightOrder = positions[second].y.CompareTo(positions[first].y);
            return heightOrder != 0
                ? heightOrder
                : dropIds[first].CompareTo(dropIds[second]);
        });

        var dropAmounts = new float[liquidTypeCapacity];
        var selectedAmount = 0f;
        foreach (var drop in candidates)
        {
            Array.Clear(dropAmounts, 0, dropAmounts.Length);
            var dropAmount = AccumulateLiquidTypeAmounts(
                dropUnitHeads[drop],
                dropVolumes[drop],
                dropAmounts,
                0);
            if (dropAmount <= 0f || float.IsNaN(dropAmount) || float.IsInfinity(dropAmount))
            {
                continue;
            }

            var amountToTake = Mathf.Min(maximumAmount - selectedAmount, dropAmount);
            var ratio = amountToTake / dropAmount;
            for (var type = 0; type < liquidTypeCount; type++)
            {
                amounts[type] += dropAmounts[type] * ratio;
            }

            selectedAmount += amountToTake;
            if (selectedAmount >= maximumAmount)
            {
                break;
            }
        }

        return selectedAmount;
    }

    internal float GetContainerLiquidAmount(int containerIndex)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        return containerAmountState.GetMilliliters(containerIndex);
    }

    internal void GetContainerLiquidAmounts(float[] amounts)
    {
        if (amounts == null || amounts.Length < containers.Length)
        {
            throw new ArgumentException(
                "The container liquid amount buffer is too small.",
                nameof(amounts));
        }

        Array.Clear(amounts, 0, containers.Length);
        containerAmountState.CopyMilliliterAmounts(amounts);
    }

    internal void GetContainerInflowAmounts(float[] amounts)
    {
        if (amounts == null || amounts.Length < containers.Length)
        {
            throw new ArgumentException(
                "The container inflow buffer is too small.",
                nameof(amounts));
        }

        containerAmountState.CopyInflowAmounts(amounts);
    }

#if LIQUID_TRANSFER_PREVIEW
    private bool previewDropDiagnosticsEnabled;

    internal void SetPreviewDropDiagnosticsEnabled(bool enabled)
    {
        previewDropDiagnosticsEnabled = enabled;
    }

    internal void LogPreviewDropDiagnostics(int frame)
    {
        if (!previewDropDiagnosticsEnabled || count == 0)
        {
            return;
        }

        var message = new System.Text.StringBuilder(128 + count * 112);
        message.Append("[TruePreview.DropDiag] frame=")
            .Append(frame)
            .Append(" simulationTime=")
            .Append(elapsedSimulationSeconds.ToString("F3"))
            .Append("s ");
        for (var drop = 0; drop < count; drop++)
        {
            if (drop > 0)
            {
                message.Append(" | ");
            }

            var position = positions[drop];
            var velocity = velocities[drop];
            message.Append("id=")
                .Append(dropIds[drop])
                .Append(" posRoot=(")
                .Append(position.x.ToString("F3"))
                .Append(',')
                .Append(position.y.ToString("F3"))
                .Append(") velocity=(")
                .Append(velocity.x.ToString("F3"))
                .Append(',')
                .Append(velocity.y.ToString("F3"))
                .Append(") assignment=")
                .Append(GetContainerAssignment(containerMemberships[drop]))
                .Append(" cachedMembership=")
                .Append(containerMemberships[drop])
                .Append(" actualMembership=")
                .Append(GetContainerMemberships(position));
        }

        Debug.Log(message.ToString());
    }

    internal void LogPreviewDropRemoval(int drop)
    {
        if (!previewDropDiagnosticsEnabled)
        {
            return;
        }

        var position = positions[drop];
        var velocity = velocities[drop];
        Debug.Log(
            $"[TruePreview.DropDiag] frame={Time.frameCount} "
            + $"simulationTime={elapsedSimulationSeconds:F3}s state=removed "
            + $"id={dropIds[drop]} posRoot=({position.x:F3},{position.y:F3}) "
            + $"velocity=({velocity.x:F3},{velocity.y:F3}) "
            + $"assignment={GetContainerAssignment(containerMemberships[drop])} "
            + $"cachedMembership={containerMemberships[drop]} "
            + $"actualMembership={GetContainerMemberships(position)}");
    }
#endif

    internal bool TrySpawnLiquidDropInLowerHeight(
        int containerIndex,
        string liquidId,
        float amount,
        float heightFraction,
        float ignoreContainerAfterSeconds)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }

        if (string.IsNullOrWhiteSpace(liquidId))
        {
            throw new ArgumentException("A liquid ID is required.", nameof(liquidId));
        }

        if (!IsFinite(amount) || amount <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(amount));
        }

        if (!IsFinite(heightFraction) || heightFraction <= 0f || heightFraction > 1f)
        {
            throw new ArgumentOutOfRangeException(nameof(heightFraction));
        }

        if (!IsFinite(ignoreContainerAfterSeconds) || ignoreContainerAfterSeconds < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(ignoreContainerAfterSeconds));
        }

        var typeIndex = FindLiquidType(liquidId);
        if (typeIndex < 0)
        {
            throw new InvalidOperationException(
                $"The liquid simulation does not contain a type for '{liquidId}'.");
        }

        var volume = Mathf.CeilToInt(amount - 0.00001f);
        if (volume < 1 || volume > MaximumDropVolume || count >= MaximumDrops)
        {
            return false;
        }

        var container = containers[containerIndex];
        if (container.CenterWall == null || container.CenterWall.Length < 3)
        {
            return false;
        }

        var firstPoint = container.ToRootPoint(container.CenterWall[0]);
        var minimum = firstPoint;
        var maximum = firstPoint;
        foreach (var centerWallPoint in container.CenterWall)
        {
            var point = container.ToRootPoint(centerWallPoint);
            minimum = Vector2.Min(minimum, point);
            maximum = Vector2.Max(maximum, point);
        }

        var maximumLowerHeightY = Mathf.Lerp(minimum.y, maximum.y, heightFraction);
        var radius = dropRadius * Mathf.Sqrt(amount);
        var fallbackPosition = Vector2.zero;
        var fallbackSeparationRatio = -1f;
        var spawnPosition = Vector2.zero;
        var foundNonOverlappingPosition = false;
        for (var attempt = 0; attempt < 64; attempt++)
        {
            var position = new Vector2(
                Mathf.Lerp(minimum.x, maximum.x, NextRandom()),
                Mathf.Lerp(minimum.y, maximumLowerHeightY, NextRandom()));
            var classification = container.Classify(position);
            if (!classification.IsInside
                || classification.DistanceSquared < radius * radius)
            {
                continue;
            }

            if (IsPositionEmpty(position, radius, excludedIndex: -1))
            {
                spawnPosition = position;
                foundNonOverlappingPosition = true;
                break;
            }

            // Keep the drop inside the walls, but let a crowded seed zone overlap drops.
            var separationRatio = GetMinimumDropSeparationRatio(position, radius);
            if (separationRatio > fallbackSeparationRatio)
            {
                fallbackPosition = position;
                fallbackSeparationRatio = separationRatio;
            }
        }

        if (!foundNonOverlappingPosition)
        {
            if (fallbackSeparationRatio < 0f)
            {
                return false;
            }

            spawnPosition = fallbackPosition;
        }

        var previousCount = count;
        AddDrop(
            spawnPosition,
            Vector2.zero,
            (byte)(containerIndex + 1),
            volume,
            fixedLiquidTypeIndex: typeIndex,
            fixedLiquidAmount: amount);
        if (count == previousCount)
        {
            return false;
        }

        dropRadii[previousCount] = radius;
        dropIgnoredContainerIndices[previousCount] = containerIndex;
        dropIgnoreContainerAfterSeconds[previousCount] =
            elapsedSimulationSeconds + ignoreContainerAfterSeconds;
        Array.Clear(liquidTypeDeltaBuffer, 0, liquidTypeDeltaBuffer.Length);
        liquidTypeDeltaBuffer[typeIndex] = amount;
        containerAmountState.Update(
            containerIndex,
            volume,
            amount,
            liquidTypeDeltaBuffer,
            liquidTypeDeltaSign: 1f);
        return true;
    }

    private float AccumulateLiquidTypeAmounts(
        int firstUnit,
        int unitCount,
        float[] amounts,
        int amountOffset)
    {
        var amount = 0f;
        var unit = firstUnit;
        for (var member = 0; member < unitCount; member++)
        {
            if (unit < 0)
            {
                throw new InvalidOperationException(
                    "A liquid drop has fewer constituent units than its recorded volume.");
            }

            for (var component = unitComponentHeads[unit];
                component >= 0;
                component = componentNext[component])
            {
                var type = componentTypeIndices[component];
                var componentAmount = componentAmounts[component];
                amounts[amountOffset + type] += componentAmount;
                amount += componentAmount;
            }

            unit = unitNext[unit];
        }

        return amount;
    }

    private int GetContainingContainerIndex(int drop)
    {
        var assignment = GetContainerAssignment(containerMemberships[drop]);
        return assignment > 0
            ? assignment - 1
            : -1;
    }

    private void CopyLiquidAmounts(float[] source, float[] destination)
    {
        if (destination == null || destination.Length < source.Length)
        {
            throw new ArgumentException("The liquid amount buffer is too small.", nameof(destination));
        }

        Array.Copy(source, destination, source.Length);
    }

    private void SortLiquidProfileByDensity(int containerIndex)
    {
        // Initial seeding traverses from the container bottom upward.
        var order = liquidProfileOrders[containerIndex];
        var typeIndices = liquidProfileTypeIndices[containerIndex];
        for (var index = 1; index < order.Length; index++)
        {
            var entry = order[index];
            var density = liquidTypeDensities[typeIndices[entry]];
            var insertion = index - 1;
            while (insertion >= 0
                && liquidTypeDensities[typeIndices[order[insertion]]] < density)
            {
                order[insertion + 1] = order[insertion];
                insertion--;
            }

            order[insertion + 1] = entry;
        }
    }

    private int FindLiquidType(string liquidId)
    {
        for (var type = 0; type < liquidTypeCount; type++)
        {
            if (string.Equals(liquidIds[type], liquidId, StringComparison.Ordinal))
            {
                return type;
            }
        }

        return -1;
    }

    private void InitializeLiquidNodePools()
    {
        for (var unit = 0; unit < MaximumDrops; unit++)
        {
            unitNext[unit] = unit + 1 < MaximumDrops ? unit + 1 : -1;
            dropUnitHeads[unit] = -1;
            dropUnitTails[unit] = -1;
        }

        freeUnitHead = MaximumDrops > 0 ? 0 : -1;
        for (var component = 0; component < componentNext.Length; component++)
        {
            componentNext[component] = component + 1 < componentNext.Length
                ? component + 1
                : -1;
        }

        freeComponentHead = componentNext.Length > 0 ? 0 : -1;
    }

    private void CreateInitialDropUnits(int dropIndex, int containerIndex, int volume)
    {
        var head = -1;
        var tail = -1;
        var cerealParticleTypeIndex = GetCerealParticleTypeIndex();
        var profile = liquidProfiles[containerIndex];
        var order = liquidProfileOrders[containerIndex];
        var typeIndices = liquidProfileTypeIndices[containerIndex];
        var profileOffset = liquidProfileEntryOffsets[containerIndex];
        for (var member = 0; member < volume; member++)
        {
            var layerAmount = GetRemainingDensityLayerAmount(containerIndex);
            var unitAmount = Mathf.Min(
                1f,
                Mathf.Min(remainingSimulatedAmounts[containerIndex], layerAmount));
            if (unitAmount <= 0.00001f)
            {
                throw new InvalidOperationException(
                    $"Container {containerIndex + 1} has no remaining liquid for an initial drop.");
            }

            var cursor = liquidProfileCursors[containerIndex];
            var layerDensity = liquidTypeDensities[typeIndices[order[cursor]]];
            var groupEnd = cursor;
            var lastAvailableEntry = -1;
            while (groupEnd < profile.Length
                && liquidTypeDensities[typeIndices[order[groupEnd]]] == layerDensity
                && (!neverMixLiquidsWithSameDensity || groupEnd == cursor))
            {
                var amountIndex = profileOffset + order[groupEnd];
                if (remainingProfileAmounts[amountIndex] > 0.00001f)
                {
                    lastAvailableEntry = groupEnd;
                }

                groupEnd++;
            }

            if (lastAvailableEntry < 0)
            {
                throw new InvalidOperationException(
                    $"Container {containerIndex + 1} has an empty density layer during seeding.");
            }

            var unit = AllocateLiquidUnit();
            var assignedAmount = 0f;
            for (var index = cursor; index < groupEnd; index++)
            {
                var entry = order[index];
                var amountIndex = profileOffset + entry;
                var available = remainingProfileAmounts[amountIndex];
                if (available <= 0.00001f)
                {
                    continue;
                }

                var amount = index == lastAvailableEntry
                    ? unitAmount - assignedAmount
                    : unitAmount * (available / layerAmount);
                var typeIndex = typeIndices[entry];
                if (cerealParticleTypeIndex >= 0
                    && typeIndex == cerealParticleTypeIndex
                    && amount > 0.001f)
                {
                    dropIsCerealParticle[dropIndex] = true;
                }

                AppendComponentToUnit(unit, typeIndex, amount);
                initialSimulatedLiquidAmounts[containerIndex * liquidTypeCapacity + typeIndex]
                    += amount;
                remainingProfileAmounts[amountIndex] = Mathf.Max(0f, available - amount);
                remainingSimulatedAmounts[containerIndex] = Mathf.Max(
                    0f,
                    remainingSimulatedAmounts[containerIndex] - amount);
                assignedAmount += amount;
            }

            if (unitAmount - assignedAmount > 0.0001f)
            {
                throw new InvalidOperationException(
                    $"Container {containerIndex + 1} has simulated liquid without a valid liquid ID.");
            }

            AppendUnit(ref head, ref tail, unit);
        }

        dropUnitHeads[dropIndex] = head;
        dropUnitTails[dropIndex] = tail;
        dropColors[dropIndex] = GetDropColor(dropIndex);
    }

    private float GetRemainingDensityLayerAmount(int containerIndex)
    {
        var profile = liquidProfiles[containerIndex];
        var order = liquidProfileOrders[containerIndex];
        var typeIndices = liquidProfileTypeIndices[containerIndex];
        var profileOffset = liquidProfileEntryOffsets[containerIndex];
        var cursor = liquidProfileCursors[containerIndex];
        while (cursor < profile.Length
            && remainingProfileAmounts[profileOffset + order[cursor]] <= 0.00001f)
        {
            cursor++;
        }

        liquidProfileCursors[containerIndex] = cursor;
        if (cursor >= profile.Length)
        {
            return 0f;
        }

        if (neverMixLiquidsWithSameDensity)
        {
            return Mathf.Max(
                0f,
                remainingProfileAmounts[profileOffset + order[cursor]]);
        }

        var density = liquidTypeDensities[typeIndices[order[cursor]]];
        var layerAmount = 0f;
        for (var index = cursor; index < profile.Length
            && liquidTypeDensities[typeIndices[order[index]]] == density;
            index++)
        {
            layerAmount = SaturatingAdd(
                layerAmount,
                remainingProfileAmounts[profileOffset + order[index]]);
        }

        return layerAmount;
    }

    private void CreateSpawnDropUnits(int dropIndex, int assignment, int volume)
    {
        var head = -1;
        var tail = -1;
        for (var member = 0; member < volume; member++)
        {
            var typeIndex = SelectSpawnLiquidType(assignment);
            if (typeIndex < 0)
            {
                throw new InvalidOperationException(
                    "Cannot spawn simulated liquid because neither container has a liquid ID.");
            }

            var unit = AllocateLiquidUnit();
            AppendComponentToUnit(unit, typeIndex, 1f);
            AppendUnit(ref head, ref tail, unit);
        }

        dropUnitHeads[dropIndex] = head;
        dropUnitTails[dropIndex] = tail;
        dropColors[dropIndex] = GetDropColor(dropIndex);
    }

    private int SelectSpawnLiquidType(int assignment)
    {
        var profileIndex = assignment > 0
            && assignment <= containers.Length
            && spawnWeightTotals[assignment - 1] > 0f
            ? assignment - 1
            : containers.Length;
        var total = spawnWeightTotals[profileIndex];
        if (total <= 0f)
        {
            return -1;
        }

        var randomWeight = NextRandom() * total;
        var offset = profileIndex * liquidTypeCapacity;
        var low = 0;
        var high = liquidTypeCount;
        while (low < high)
        {
            var middle = low + (high - low) / 2;
            if (spawnWeightPrefixes[offset + middle] <= randomWeight)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return Mathf.Min(low, liquidTypeCount - 1);
    }

    private int AllocateLiquidUnit()
    {
        if (freeUnitHead < 0)
        {
            throw new InvalidOperationException("The simulated liquid-unit pool is exhausted.");
        }

        var unit = freeUnitHead;
        freeUnitHead = unitNext[unit];
        unitNext[unit] = -1;
        unitComponentHeads[unit] = -1;
        unitComponentTails[unit] = -1;
        return unit;
    }

    private void AppendComponentToUnit(int unit, int typeIndex, float amount)
    {
        if (freeComponentHead < 0)
        {
            ExpandLiquidComponentPool();
        }

        var component = freeComponentHead;
        freeComponentHead = componentNext[component];
        componentTypeIndices[component] = typeIndex;
        componentAmounts[component] = amount;
        componentNext[component] = -1;
        if (unitComponentHeads[unit] < 0)
        {
            unitComponentHeads[unit] = component;
        }
        else
        {
            componentNext[unitComponentTails[unit]] = component;
        }

        unitComponentTails[unit] = component;
    }

    private void ExpandLiquidComponentPool()
    {
        var oldLength = componentNext.Length;
        var newLength = oldLength > 0 ? oldLength * 2 : 16;
        Array.Resize(ref componentTypeIndices, newLength);
        Array.Resize(ref componentAmounts, newLength);
        Array.Resize(ref componentNext, newLength);
        for (var component = oldLength; component < newLength; component++)
        {
            componentNext[component] =
                component + 1 < newLength ? component + 1 : -1;
        }

        freeComponentHead = oldLength;
    }

    private void AppendUnit(ref int head, ref int tail, int unit)
    {
        if (head < 0)
        {
            head = unit;
        }
        else
        {
            unitNext[tail] = unit;
        }

        tail = unit;
    }

    private Vector4 GetColorForUnits(int head)
    {
        var color = Vector4.zero;
        var amountTotal = 0f;
        for (var unit = head; unit >= 0; unit = unitNext[unit])
        {
            for (var component = unitComponentHeads[unit];
                component >= 0;
                component = componentNext[component])
            {
                var amount = componentAmounts[component];
                color += liquidTypeColors[componentTypeIndices[component]] * amount;
                amountTotal += amount;
            }
        }

        return amountTotal > 0f
            ? new Vector4(
                color.x / amountTotal,
                color.y / amountTotal,
                color.z / amountTotal,
                color.w / amountTotal)
            : new Vector4(0.16f, 0.5f, 0.95f, 1f);
    }

    private Vector4 GetDropColor(int drop)
    {
        var color = GetColorForUnits(dropUnitHeads[drop]);
        ApplyDebugDropColor(drop, ref color);
        return color;
    }

    private static float GetLiquidAlpha(string liquidId)
    {
        if (LiquidOpacityCatalog.TryGetAlpha(liquidId, out var alpha))
        {
            return alpha;
        }

        Plugin.LogWarning(
            $"No opacity is defined for liquid '{liquidId}'; using alpha 1.00.");
        return 1f;
    }

    private void ReleaseDropLiquidUnits(int dropIndex)
    {
        dropDensityCacheValid[dropIndex] = false;
        var unit = dropUnitHeads[dropIndex];
        while (unit >= 0)
        {
            var nextUnit = unitNext[unit];
            var component = unitComponentHeads[unit];
            while (component >= 0)
            {
                var nextComponent = componentNext[component];
                componentNext[component] = freeComponentHead;
                freeComponentHead = component;
                component = nextComponent;
            }

            unitNext[unit] = freeUnitHead;
            freeUnitHead = unit;
            unit = nextUnit;
        }

        dropUnitHeads[dropIndex] = -1;
        dropUnitTails[dropIndex] = -1;
    }

    internal void ConfigureForMinigame(bool frozen)
    {
        containerAmountState.ResetInflow();
        SetSurfaceShaderEnabled(true);
        ConfigureDebugForMinigame(frozen);
    }

    internal void SetDropRadiusMultiplier(float multiplier)
    {
        if (!IsFinite(multiplier) || multiplier <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(multiplier));
        }

        var newDropRadius = DefaultDropRadiusTenths / 10f * multiplier;
        if (!IsFinite(newDropRadius) || newDropRadius <= 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(multiplier));
        }

        var radiusRatio = newDropRadius / dropRadius;
        if (Mathf.Approximately(radiusRatio, 1f))
        {
            return;
        }

        dropRadius = newDropRadius;
        biggestDropSize *= radiusRatio;
        for (var drop = 0; drop < count; drop++)
        {
            dropRadii[drop] *= radiusRatio;
        }

        graphicsDirty = true;
        if (!headless)
        {
            UpdateGraphics();
        }
    }

    internal void SetSurfaceShaderEnabled(bool enabled)
    {
        surfaceShaderRequested = enabled;
        UpdateSurfaceShaderMode();
    }

    internal bool SurfaceShaderEnabled => surfaceShaderEnabled;
    internal bool SurfaceShaderAvailable => useComputeRendering && LiquidShaderAssets.SurfaceMaterial;

    private void UpdateSurfaceShaderMode()
    {
        surfaceShaderEnabled = surfaceShaderRequested
            && useComputeRendering
            && LiquidShaderAssets.SurfaceMaterial;
        ApplyDebugSurfaceShaderOverride(ref surfaceShaderEnabled);
        graphicsDirty = true;
        if (!headless)
        {
            surfaceGraphic.enabled = surfaceShaderEnabled;
            foreach (var graphic in individualDropGraphics)
            {
                graphic.enabled = !surfaceShaderEnabled;
            }
        }

        LogSurfaceShaderMode();
    }

    internal int TryTransferNearestDrop(
        int sourceContainerIndex,
        int destinationContainerIndex,
        Vector2 sourcePoint,
        float maximumSourceDistance,
        Vector2 destinationPoint,
        int maximumVolume,
        Vector2 outsideVelocity,
        bool forceDestination = false)
    {
        if (sourceContainerIndex < -1 || sourceContainerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(sourceContainerIndex));
        }

        if (destinationContainerIndex < -1 || destinationContainerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(destinationContainerIndex));
        }

        if (sourceContainerIndex == destinationContainerIndex
            || maximumVolume <= 0
            || maximumSourceDistance < 0f
            || float.IsNaN(maximumSourceDistance))
        {
            return 0;
        }

        var sourceAssignment = (byte)(sourceContainerIndex + 1);
        var closestDistanceSquared = float.PositiveInfinity;
        var closestDrop = -1;
        for (var drop = 0; drop < count; drop++)
        {
            if (GetContainerAssignment(containerMemberships[drop]) != sourceAssignment
                || dropVolumes[drop] == 0
                || IsDensitySwapActive(drop))
            {
                continue;
            }

            var distanceSquared = (positions[drop] - sourcePoint).sqrMagnitude;
            var radius = dropRadii[drop];
            var maximumContactDistance = maximumSourceDistance + radius;
            if (distanceSquared > maximumContactDistance * maximumContactDistance
                || distanceSquared >= closestDistanceSquared)
            {
                continue;
            }

            closestDistanceSquared = distanceSquared;
            closestDrop = drop;
        }

        if (closestDrop < 0)
        {
            return 0;
        }

        var sourceVolume = dropVolumes[closestDrop];
        var transferVolume = Mathf.Min(sourceVolume, maximumVolume);
        var isPartialTransfer = transferVolume < sourceVolume;
        Array.Clear(liquidTypeDeltaBuffer, 0, liquidTypeDeltaBuffer.Length);
        var transferredAmount = AccumulateLiquidTypeAmounts(
            dropUnitHeads[closestDrop],
            sourceVolume,
            liquidTypeDeltaBuffer,
            0);
        if (isPartialTransfer && count >= MaximumDrops)
        {
            return 0;
        }

        var destinationPosition = destinationPoint;
        if (destinationContainerIndex >= 0)
        {
            if (!forceDestination)
            {
                var radius = GetDropRadiusForVolume(transferVolume);

                if (!TryFindTransferPosition(
                        destinationContainerIndex,
                        destinationPoint,
                        radius,
                        closestDrop,
                        out destinationPosition))
                {
                    return 0;
                }
            }
        }

        if (isPartialTransfer)
        {
            var movedHead = dropUnitHeads[closestDrop];
            if (movedHead < 0)
            {
                throw new InvalidOperationException("A merged liquid drop has no constituent units.");
            }

            var movedTail = movedHead;
            for (var member = 1; member < transferVolume; member++)
            {
                movedTail = unitNext[movedTail];
                if (movedTail < 0)
                {
                    throw new InvalidOperationException(
                        "A merged liquid drop has fewer constituent units than its volume.");
                }
            }

            var remainingHead = unitNext[movedTail];
            var remainingTail = dropUnitTails[closestDrop];
            if (remainingHead < 0)
            {
                throw new InvalidOperationException(
                    "A partial liquid transfer did not leave any source units.");
            }

            unitNext[movedTail] = -1;
            RedistributePartialTransferComposition(
                movedHead,
                transferVolume,
                remainingHead,
                sourceVolume - transferVolume,
                sourceVolume,
                liquidTypeDeltaBuffer);
            dropUnitHeads[closestDrop] = remainingHead;
            dropUnitTails[closestDrop] = remainingTail;
            dropDensityCacheValid[closestDrop] = false;
            SetDropVolume(closestDrop, sourceVolume - transferVolume);
            dropColors[closestDrop] = GetDropColor(closestDrop);

            Array.Clear(liquidTypeDeltaBuffer, 0, liquidTypeDeltaBuffer.Length);
            transferredAmount = AccumulateLiquidTypeAmounts(
                movedHead,
                transferVolume,
                liquidTypeDeltaBuffer,
                0);

            var transferredDrop = count++;
            positions[transferredDrop] = destinationPosition;
            previousPositions[transferredDrop] = destinationPosition;
            velocities[transferredDrop] = outsideVelocity;
            dropIsCerealParticle[transferredDrop] = false;
            dropIds[transferredDrop] = nextDropId++;
            dropIgnoredContainerIndices[transferredDrop] =
                dropIgnoredContainerIndices[closestDrop];
            dropIgnoreContainerAfterSeconds[transferredDrop] =
                dropIgnoreContainerAfterSeconds[closestDrop];
            dropIgnoredContainerAssignmentReleased[transferredDrop] =
                dropIgnoredContainerAssignmentReleased[closestDrop];
            ResetDensitySwapState(transferredDrop);
            ResetWallSegmentStartIndices(transferredDrop);
            SetDropVolume(transferredDrop, transferVolume);
            UpdateDropContainerMembership(transferredDrop);
            dropUnitHeads[transferredDrop] = movedHead;
            dropUnitTails[transferredDrop] = movedTail;
            dropDensityCacheValid[transferredDrop] = false;
            dropColors[transferredDrop] = GetDropColor(transferredDrop);
        }
        else
        {
            positions[closestDrop] = destinationPosition;
            previousPositions[closestDrop] = destinationPosition;
            velocities[closestDrop] = outsideVelocity;
            UpdateDropContainerMembership(closestDrop);
            dropColors[closestDrop] = GetDropColor(closestDrop);
        }

        if (!isPartialTransfer)
        {
            ResetWallSegmentStartIndices(closestDrop);
        }

        var accountedDropIndex = isPartialTransfer ? count - 1 : closestDrop;
        var assignedDestinationIndex = GetContainingContainerIndex(accountedDropIndex);
        if (sourceContainerIndex >= 0)
        {
            containerAmountState.Update(
                sourceContainerIndex,
                -transferVolume,
                -transferredAmount,
                liquidTypeDeltaBuffer,
                -1f);
        }

        if (assignedDestinationIndex >= 0)
        {
            containerAmountState.Update(
                assignedDestinationIndex,
                transferVolume,
                transferredAmount,
                liquidTypeDeltaBuffer,
                1f);
        }

        if (assignedDestinationIndex >= 0)
        {
            containerAmountState.RecordInflow(assignedDestinationIndex, transferredAmount);
        }

        return transferVolume;
    }

    private void RedistributePartialTransferComposition(
        int transferredHead,
        int transferredVolume,
        int remainingHead,
        int remainingVolume,
        int sourceVolume,
        float[] sourceTypeAmounts)
    {
        ClearUnitComponents(transferredHead);
        ClearUnitComponents(remainingHead);

        var transferredRatio = transferredVolume / (float)sourceVolume;
        RedistributeCompositionAcrossUnits(
            transferredHead,
            transferredVolume,
            transferredRatio,
            sourceTypeAmounts);
        RedistributeCompositionAcrossUnits(
            remainingHead,
            remainingVolume,
            1f - transferredRatio,
            sourceTypeAmounts);
    }

    private void ClearUnitComponents(int unitHead)
    {
        for (var unit = unitHead; unit >= 0; unit = unitNext[unit])
        {
            var componentHead = unitComponentHeads[unit];
            if (componentHead < 0)
            {
                continue;
            }

            var componentTail = unitComponentTails[unit];
            componentNext[componentTail] = freeComponentHead;
            freeComponentHead = componentHead;
            unitComponentHeads[unit] = -1;
            unitComponentTails[unit] = -1;
        }
    }

    private void RedistributeCompositionAcrossUnits(
        int unitHead,
        int unitCount,
        float ratio,
        float[] sourceTypeAmounts)
    {
        var lastLiquidType = -1;
        for (var type = 0; type < liquidTypeCount; type++)
        {
            if (sourceTypeAmounts[type] > 0f)
            {
                lastLiquidType = type;
            }
        }

        if (lastLiquidType < 0)
        {
            throw new InvalidOperationException(
                "Cannot proportionally split a drop without liquid components.");
        }

        var unit = unitHead;
        var unitAmountRemaining = 1f;
        var totalAmountRemaining = 0f;
        for (var type = 0; type < liquidTypeCount; type++)
        {
            totalAmountRemaining += sourceTypeAmounts[type] * ratio;
        }

        for (var type = 0; type <= lastLiquidType; type++)
        {
            var typeAmountRemaining = type == lastLiquidType
                ? totalAmountRemaining
                : Mathf.Min(
                    totalAmountRemaining,
                    sourceTypeAmounts[type] * ratio);
            while (typeAmountRemaining > 0.00001f)
            {
                if (unit < 0)
                {
                    throw new InvalidOperationException(
                        "A proportional liquid split exceeded its available units.");
                }

                var componentAmount = Mathf.Min(
                    typeAmountRemaining,
                    unitAmountRemaining);
                AppendComponentToUnit(unit, type, componentAmount);
                typeAmountRemaining -= componentAmount;
                totalAmountRemaining -= componentAmount;
                unitAmountRemaining -= componentAmount;
                if (unitAmountRemaining <= 0.00001f)
                {
                    unit = unitNext[unit];
                    unitAmountRemaining = 1f;
                }
            }
        }

        if (totalAmountRemaining > 0.001f)
        {
            throw new InvalidOperationException(
                "A proportional liquid split did not fill all available units.");
        }
    }

    private bool TryFindTransferPosition(
        int containerIndex,
        Vector2 requestedPosition,
        float radius,
        int excludedDrop,
        out Vector2 position)
    {
        var container = containers[containerIndex];
        var classification = container.Classify(requestedPosition);
        if (classification.IsInside
            && classification.DistanceSquared >= radius * radius
            && IsPositionEmpty(requestedPosition, radius, excludedDrop))
        {
            position = requestedPosition;
            return true;
        }

        var step = Mathf.Max(1f, radius * 0.75f);
        for (var ring = 1; ring <= 16; ring++)
        {
            var distance = ring * step;
            for (var direction = 0; direction < 12; direction++)
            {
                var angle = direction * Mathf.PI / 6f;
                var candidate = requestedPosition + new Vector2(
                    Mathf.Cos(angle),
                    Mathf.Sin(angle)) * distance;
                classification = container.Classify(candidate);
                if (!classification.IsInside
                    || classification.DistanceSquared < radius * radius
                    || !IsPositionEmpty(candidate, radius, excludedDrop))
                {
                    continue;
                }

                position = candidate;
                return true;
            }
        }

        position = Vector2.zero;
        return false;
    }

    private int GetInitialSeedUnitCount(int containerIndex)
    {
        var profile = liquidProfiles[containerIndex];
        var order = liquidProfileOrders[containerIndex];
        var typeIndices = liquidProfileTypeIndices[containerIndex];
        var count = 0;
        var cursor = 0;
        while (cursor < profile.Length)
        {
            if (neverMixLiquidsWithSameDensity)
            {
                count = ClampDropCount(
                    (long)count
                        + Mathf.Max(
                            0,
                            Mathf.CeilToInt(profile[order[cursor]].Amount - 0.00001f)));
                if (count >= MaximumDrops)
                {
                    return MaximumDrops;
                }

                cursor++;
                continue;
            }

            var density = liquidTypeDensities[typeIndices[order[cursor]]];
            var layerAmount = 0f;
            while (cursor < profile.Length
                && liquidTypeDensities[typeIndices[order[cursor]]] == density)
            {
                layerAmount = SaturatingAdd(layerAmount, profile[order[cursor]].Amount);
                cursor++;
            }

            count = ClampDropCount(
                (long)count
                    + Mathf.Max(0, Mathf.CeilToInt(layerAmount - 0.00001f)));
            if (count >= MaximumDrops)
            {
                return MaximumDrops;
            }
        }

        return count;
    }

    private static int ClampDropCount(long count)
    {
        return (int)Math.Max(0L, Math.Min(MaximumDrops, count));
    }

    private bool IsPositionEmpty(
        Vector2 position,
        float radius,
        int excludedIndex)
    {
        foreach (var container in containers)
        {
            var classification = container.Classify(position);
            if (!classification.IsInside)
            {
                continue;
            }

            if (classification.DistanceSquared >= radius * radius)
            {
                for (var i = 0; i < count; i++)
                {
                    if (i == excludedIndex)
                    {
                        continue;
                    }

                    var minimumDistance = radius + dropRadii[i];
                    if ((positions[i] - position).sqrMagnitude < minimumDistance * minimumDistance)
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        return false;
    }

    private float GetMinimumDropSeparationRatio(Vector2 position, float radius)
    {
        var minimumRatio = float.PositiveInfinity;
        for (var i = 0; i < count; i++)
        {
            var minimumDistance = radius + dropRadii[i];
            var ratio = Vector2.Distance(position, positions[i]) / minimumDistance;
            minimumRatio = Mathf.Min(minimumRatio, ratio);
        }

        return minimumRatio;
    }

    private void AddDrop(Vector2 position, Vector2 velocity, byte containerAssignment = 0)
    {
        AddDrop(position, velocity, containerAssignment, 1);
    }

    private void AddDrop(
        Vector2 position,
        Vector2 velocity,
        byte containerAssignment,
        int volume,
        bool seedFromProfile = false,
        int fixedLiquidTypeIndex = -1,
        float fixedLiquidAmount = 0f)
    {
        if (count >= MaximumDrops)
        {
            return;
        }

        volume = Mathf.Clamp(volume, 1, MaximumDropVolume);
        if (totalLiquidUnits + volume > MaximumDrops)
        {
            volume = MaximumDrops - totalLiquidUnits;
            if (volume <= 0)
            {
                return;
            }
        }

        positions[count] = position;
        previousPositions[count] = position;
        velocities[count] = velocity;
        dropIsCerealParticle[count] = false;
        dropIds[count] = nextDropId++;
        dropIgnoredContainerIndices[count] = -1;
        dropIgnoreContainerAfterSeconds[count] = 0f;
        dropIgnoredContainerAssignmentReleased[count] = false;
        ResetWallSegmentStartIndices(count);
        dropDensityCacheValid[count] = false;
        ResetDensitySwapState(count);
        SetDropVolume(count, volume);
        var assignment = containerAssignment == 0
            ? GetContainerAssignment(position, dropRadius)
            : containerAssignment;
        containerMemberships[count] = GetContainerMemberships(position);
        if (seedFromProfile)
        {
            CreateInitialDropUnits(count, assignment - 1, volume);
        }
        else if (fixedLiquidTypeIndex >= 0)
        {
            CreateFixedLiquidDropUnits(
                count,
                fixedLiquidTypeIndex,
                fixedLiquidAmount);
        }
        else
        {
            CreateSpawnDropUnits(count, assignment, volume);
        }
        count++;
        totalLiquidUnits += volume;
    }

    private void CreateFixedLiquidDropUnits(
        int dropIndex,
        int liquidTypeIndex,
        float amount)
    {
        var head = -1;
        var tail = -1;
        var remaining = amount;
        for (var member = 0; member < dropVolumes[dropIndex]; member++)
        {
            var unit = AllocateLiquidUnit();
            var unitAmount = Mathf.Min(1f, remaining);
            AppendComponentToUnit(unit, liquidTypeIndex, unitAmount);
            AppendUnit(ref head, ref tail, unit);
            remaining -= unitAmount;
        }

        if (remaining > 0.00001f)
        {
            throw new InvalidOperationException(
                "The fixed liquid drop volume is too small for its amount.");
        }

        dropUnitHeads[dropIndex] = head;
        dropUnitTails[dropIndex] = tail;
        dropColors[dropIndex] = GetDropColor(dropIndex);
    }

    private float NextRandom()
    {
        randomState ^= randomState << 13;
        randomState ^= randomState >> 17;
        randomState ^= randomState << 5;
        return (randomState & 0x00FFFFFFu) / 16777216f;
    }
}
