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
    private const byte FirstContainerMembership = 1;
    private const byte SecondContainerMembership = 2;
    private const byte BothContainerMemberships =
        FirstContainerMembership | SecondContainerMembership;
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
    private readonly float[] syringePistonLocalY = { float.NaN, float.NaN };
    private readonly int[] containerDropSizes;
    private readonly int[] initialContainerDropCounts;
    private readonly ContainerAmountState containerAmountState;
    private readonly LiquidProfileEntry[][] liquidProfiles;
    private readonly int[][] liquidProfileTypeIndices;
    private readonly int[][] liquidProfileOrders;
    private readonly int liquidTypeCapacity;
    private readonly string[] liquidIds;
    private readonly Vector4[] liquidTypeColors;
    private readonly float[] liquidTypeDensities;
    private readonly float[] initialSimulatedLiquidAmounts;
    private readonly float[] liquidTypeDeltaBuffer;
    private readonly float[] remainingProfileAmounts;
    private readonly int[] liquidProfileCursors = new int[2];
    private int liquidTypeCount;
    private Vector2[] positions = new Vector2[MaximumDrops];
    private Vector2[] previousPositions = new Vector2[MaximumDrops];
    private Vector2[] velocities = new Vector2[MaximumDrops];
    private int[] dropIds = new int[MaximumDrops];
    private byte[] dropVolumes = new byte[MaximumDrops];
    // Radius cache invariant: dropRadii[i] == GetDropRadiusForVolume(dropVolumes[i]).
    // Route every volume write through SetDropVolume; if dropRadius changes at runtime,
    // recalculate the cached radius for every active drop as well.
    private float[] dropRadii = new float[MaximumDrops];
    private byte[] containerMemberships = new byte[MaximumDrops];
    private Vector4[] dropColors = new Vector4[MaximumDrops];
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
    // Largest seeded drop radius (not diameter), computed from both containers' capacities.
    private float biggestDropSize;
    private static float opacityTransitionWidth = DefaultOpacityTransitionWidth;
    private static float sludgeParticleSize = DefaultSludgeParticleSize;
    private static float sludgeParticleOpacity = DefaultSludgeParticleOpacity;
    private static float sludgeWaveOpacity = DefaultSludgeWaveOpacity;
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
    {
        this.root = root;
        this.headless = headless;
        this.neverMixLiquidsWithSameDensity = neverMixLiquidsWithSameDensity;
        firstOpeningWidth = ClampNonNegativeFinite(firstOpeningWidth);
        secondOpeningWidth = ClampNonNegativeFinite(secondOpeningWidth);
        if (funnelWallPoints != null && funnelWallPoints.Length != FunnelGeometry.WallPointCount)
        {
            throw new ArgumentException(
                $"Funnel wall points must contain exactly {FunnelGeometry.WallPointCount} endpoints.",
                nameof(funnelWallPoints));
        }
        funnelWallHalfWidth = ClampNonNegativeFinite(funnelWallHalfWidth);

        this.funnelWallPoints = funnelWallPoints;
        this.funnelWallHalfWidth = funnelWallHalfWidth;
        liquidProfiles = new[]
        {
            SanitizeLiquidProfile(firstLiquidComposition),
            SanitizeLiquidProfile(secondLiquidComposition)
        };
        liquidTypeCapacity = liquidProfiles[0].Length + liquidProfiles[1].Length;
        liquidProfileTypeIndices = new[]
        {
            new int[liquidProfiles[0].Length],
            new int[liquidProfiles[1].Length]
        };
        liquidProfileOrders = new[]
        {
            new int[liquidProfiles[0].Length],
            new int[liquidProfiles[1].Length]
        };
        var profileEntryCapacity = liquidProfiles[0].Length + liquidProfiles[1].Length;
        liquidIds = new string[liquidTypeCapacity];
        liquidTypeColors = new Vector4[liquidTypeCapacity];
        liquidTypeDensities = new float[liquidTypeCapacity];
        initialSimulatedLiquidAmounts = new float[2 * liquidTypeCapacity];
        liquidTypeDeltaBuffer = new float[liquidTypeCapacity];
        remainingProfileAmounts = new float[profileEntryCapacity];
        spawnWeightTotals = new float[3];
        spawnWeightPrefixes = new float[3 * liquidTypeCapacity];
        componentTypeIndices = new int[MaximumDrops + profileEntryCapacity];
        componentAmounts = new float[componentTypeIndices.Length];
        componentNext = new int[componentTypeIndices.Length];
        remainingSimulatedAmounts = new float[2];
        InitializeLiquidProfiles(firstAmount, secondAmount);
        InitializeLiquidNodePools();
        var screen = root.parent as RectTransform;
        if (!screen)
        {
            throw new InvalidOperationException("The liquid simulation root must be parented to a RectTransform.");
        }

        var screenCorners = new Vector3[4];
        screen.GetWorldCorners(screenCorners);
        var firstCorner = root.InverseTransformPoint(screenCorners[0]);
        minimumScreenX = firstCorner.x;
        maximumScreenX = firstCorner.x;
        minimumScreenY = firstCorner.y;
        maximumScreenY = firstCorner.y;
        foreach (var corner in screenCorners)
        {
            var localCorner = root.InverseTransformPoint(corner);
            minimumScreenX = Mathf.Min(minimumScreenX, localCorner.x);
            maximumScreenX = Mathf.Max(maximumScreenX, localCorner.x);
            minimumScreenY = Mathf.Min(minimumScreenY, localCorner.y);
            maximumScreenY = Mathf.Max(maximumScreenY, localCorner.y);
        }

        dropRadius = Mathf.Clamp(
            DefaultDropRadiusTenths / 10f,
            MinimumDropRadiusTenths / 10f,
            MaximumDropRadiusTenths / 10f);
        this.initialPacking = Mathf.Clamp(
            float.IsNaN(initialPacking) || float.IsInfinity(initialPacking)
                ? DefaultPackingTenths / 100f
                : initialPacking,
            MinimumPackingTenths / 100f,
            MaximumPackingTenths / 100f);
        containers = new[]
        {
            new ContainerShape(
                root,
                firstContainer,
                firstCenterWall,
                firstOpeningWidth,
                firstOpeningLeft,
                firstOpeningRight,
                firstInteriorWalls),
            new ContainerShape(
                root,
                secondContainer,
                secondCenterWall,
                secondOpeningWidth,
                secondOpeningLeft,
                secondOpeningRight,
                secondInteriorWalls)
        };
        containerAmountState = new ContainerAmountState(
            containers.Length,
            liquidTypeCapacity);
        containerDropSizes = new[]
        {
            GetDropSizeForCapacity(firstCapacity),
            GetDropSizeForCapacity(secondCapacity)
        };
        if (!headless)
        {
            CreateGraphics();
        }
        SeedContainer(containers[0], GetInitialSeedUnitCount(0));
        SeedContainer(containers[1], GetInitialSeedUnitCount(1));
        var initialDropCounts = new int[containers.Length];
        var initialMilliliterAmounts = new float[containers.Length];
        var initialLiquidTypeAmounts = new float[containers.Length * liquidTypeCapacity];
        for (var drop = 0; drop < count; drop++)
        {
            var containerIndex = GetContainingContainerIndex(drop);
            if (containerIndex < 0)
            {
                continue;
            }

            initialDropCounts[containerIndex] += dropVolumes[drop];
            initialMilliliterAmounts[containerIndex] += AccumulateLiquidTypeAmounts(
                dropUnitHeads[drop],
                dropVolumes[drop],
                initialLiquidTypeAmounts,
                containerIndex * liquidTypeCapacity);
        }

        containerAmountState.Init(
            initialDropCounts,
            initialMilliliterAmounts,
            initialLiquidTypeAmounts);
        initialContainerDropCounts = (int[])initialDropCounts.Clone();
        LogSimulationInitialized();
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

    private void InitializeLiquidProfiles(float firstAmount, float secondAmount)
    {
        var profileTotals = new float[2];
        for (var container = 0; container < liquidProfiles.Length; container++)
        {
            var profile = liquidProfiles[container];
            var profileTypeIndexes = liquidProfileTypeIndices[container];
            var profileOffset = container == 0 ? 0 : liquidProfiles[0].Length;
            for (var entry = 0; entry < profile.Length; entry++)
            {
                var liquid = profile[entry];
                if (string.IsNullOrWhiteSpace(liquid.LiquidId)
                    || liquid.Amount <= 0f
                    || float.IsNaN(liquid.Amount)
                    || float.IsInfinity(liquid.Amount))
                {
                    throw new InvalidOperationException(
                        $"Container {container + 1} has an invalid liquid profile entry at index {entry}.");
                }

                var typeIndex = FindLiquidType(liquid.LiquidId);
                if (typeIndex < 0)
                {
                    typeIndex = liquidTypeCount++;
                    liquidIds[typeIndex] = liquid.LiquidId;
                    var color = liquid.Color;
                    // Preserve silver when rendering falls back to individual drops.
                    if (string.Equals(
                            liquid.LiquidId,
                            "mercury",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        color = new Color(0.72f, 0.75f, 0.80f, color.a);
                    }
                    else if (string.Equals(
                            liquid.LiquidId,
                            "mold",
                            StringComparison.OrdinalIgnoreCase))
                    {
                        color = new Color(0.5f, 0.21f, 0.045f, color.a);
                    }

                    liquidTypeColors[typeIndex] = new Vector4(
                        color.r,
                        color.g,
                        color.b,
                        GetLiquidAlpha(liquid.LiquidId));
                    if (!LiquidDensityCatalog.TryGetDensity(liquid.LiquidId, out liquidTypeDensities[typeIndex]))
                    {
                        liquidTypeDensities[typeIndex] = LiquidDensityCatalog.DefaultDensity;
                        Plugin.LogWarning(
                            $"No density is defined for liquid '{liquid.LiquidId}'; "
                            + $"using {LiquidDensityCatalog.DefaultDensity:F2} g/ml.");
                    }
                }

                profileTypeIndexes[entry] = typeIndex;
                liquidProfileOrders[container][entry] = entry;
                remainingProfileAmounts[profileOffset + entry] = liquid.Amount;
                var weightIndex = container * liquidTypeCapacity + typeIndex;
                spawnWeightPrefixes[weightIndex] = SaturatingAdd(
                    spawnWeightPrefixes[weightIndex],
                    liquid.Amount);
                profileTotals[container] = SaturatingAdd(
                    profileTotals[container],
                    liquid.Amount);
            }

            SortLiquidProfileByDensity(container);
        }

        for (var container = 0; container < 2; container++)
        {
            remainingSimulatedAmounts[container] = Mathf.Min(
                profileTotals[container],
                GetInitialSeedUnitCount(container));
        }

        for (var container = 0; container < 2; container++)
        {
            var cumulative = 0f;
            var offset = container * liquidTypeCapacity;
            for (var type = 0; type < liquidTypeCount; type++)
            {
                cumulative = SaturatingAdd(cumulative, spawnWeightPrefixes[offset + type]);
                spawnWeightPrefixes[offset + type] = cumulative;
            }

            spawnWeightTotals[container] = cumulative;
        }

        var allCumulative = 0f;
        var previousReceiverCumulative = 0f;
        var previousSourceCumulative = 0f;
        for (var type = 0; type < liquidTypeCount; type++)
        {
            var receiverCumulative = spawnWeightPrefixes[type];
            var sourceCumulative = spawnWeightPrefixes[liquidTypeCapacity + type];
            allCumulative = SaturatingAdd(
                allCumulative,
                Mathf.Max(0f, receiverCumulative - previousReceiverCumulative)
                    + Mathf.Max(0f, sourceCumulative - previousSourceCumulative));
            spawnWeightPrefixes[2 * liquidTypeCapacity + type] = allCumulative;
            previousReceiverCumulative = receiverCumulative;
            previousSourceCumulative = sourceCumulative;
        }
        spawnWeightTotals[2] = allCumulative;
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
        var profile = liquidProfiles[containerIndex];
        var order = liquidProfileOrders[containerIndex];
        var typeIndices = liquidProfileTypeIndices[containerIndex];
        var profileOffset = containerIndex == 0 ? 0 : liquidProfiles[0].Length;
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
        var profileOffset = containerIndex == 0 ? 0 : liquidProfiles[0].Length;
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
        var profileIndex = assignment is 1 or 2 && spawnWeightTotals[assignment - 1] > 0f
            ? assignment - 1
            : 2;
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
            dropIds[transferredDrop] = nextDropId++;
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

    private void AddDrop(Vector2 position, Vector2 velocity, byte containerAssignment = 0)
    {
        AddDrop(position, velocity, containerAssignment, 1);
    }

    private void AddDrop(
        Vector2 position,
        Vector2 velocity,
        byte containerAssignment,
        int volume,
        bool seedFromProfile = false)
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
        dropIds[count] = nextDropId++;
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
        else
        {
            CreateSpawnDropUnits(count, assignment, volume);
        }
        count++;
        totalLiquidUnits += volume;
    }

    private float NextRandom()
    {
        randomState ^= randomState << 13;
        randomState ^= randomState >> 17;
        randomState ^= randomState << 5;
        return (randomState & 0x00FFFFFFu) / 16777216f;
    }
}
