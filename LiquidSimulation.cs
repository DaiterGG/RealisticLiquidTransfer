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
    internal const float DefaultDropRadius = 12f * 0.7368063f;
    internal const int MinimumDropRadiusTenths = 40;
    internal const int MaximumDropRadiusTenths = 160;
    internal const int DefaultDropRadiusTenths = 95;
    internal const int MinimumPackingTenths = 120;
    internal const int MaximumPackingTenths = 220;
    internal const int DefaultPackingTenths = 185;
    private const float DensityTexturePixelsPerUnit = 0.5f;
    private const int MaximumDensityTextureDimension = 1024;
    private const float DensityContribution = 1.2f;
    private const float TailSpeedForMaximumLength = 600f;
    private const float MaximumEncodedVelocity = 800f;
    private const int DropsPerGraphic = 4096;
    private const byte FirstContainerMembership = 1;
    private const byte SecondContainerMembership = 2;
    private const byte BothContainerMemberships =
        FirstContainerMembership | SecondContainerMembership;
    private const float Gravity = 420f;
    private const float GravityMultiplier = 2f;
    internal const float FixedStep = 1f / 30f;
    private const float VelocityRampDuration = 2f;
    private readonly bool headless;
    private readonly RectTransform root;
    private readonly ContainerShape[] containers;
    private readonly float[] containerDropRadiusMultipliers;
    private readonly Vector2[] funnelWallPoints;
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
    private byte[] containerMemberships = new byte[MaximumDrops];
    private byte[] containerAssignments = new byte[MaximumDrops];
    private Vector4[] dropColors = new Vector4[MaximumDrops];
    private int[] dropUnitHeads = new int[MaximumDrops];
    private int[] dropUnitTails = new int[MaximumDrops];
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
    private float initialPacking = DefaultPackingTenths / 100f;
    private int count;
    private int totalLiquidUnits;
    private int nextDropId = 1;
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
        private readonly int[] dropCounts;
        private readonly float[] milliliterAmounts;
        private readonly int liquidTypeCapacity;
        private readonly int liquidTypeCount;
        private readonly float[] liquidTypeAmounts;
        private readonly float[] inflowAmounts;
        private bool initialized;

        internal ContainerAmountState(int containerCount, int typeCapacity, int typeCount)
        {
            dropCounts = new int[containerCount];
            milliliterAmounts = new float[containerCount];
            liquidTypeCapacity = typeCapacity;
            liquidTypeCount = typeCount;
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
                if (initialDropCounts[container] < 0
                    || float.IsNaN(initialMilliliterAmounts[container])
                    || float.IsInfinity(initialMilliliterAmounts[container])
                    || initialMilliliterAmounts[container] < 0f)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(initialDropCounts),
                        $"Initial amount for container {container} is invalid.");
                }

                dropCounts[container] = initialDropCounts[container];
                milliliterAmounts[container] = initialMilliliterAmounts[container];

                var typeOffset = container * liquidTypeCapacity;
                var componentTotal = 0f;
                for (var type = 0; type < liquidTypeCapacity; type++)
                {
                    var typeAmount = initialLiquidTypeAmounts[typeOffset + type];
                    if (float.IsNaN(typeAmount)
                        || float.IsInfinity(typeAmount)
                        || typeAmount < 0f)
                    {
                        throw new ArgumentOutOfRangeException(
                            nameof(initialLiquidTypeAmounts),
                            $"Initial liquid type amount for container {container}, "
                            + $"type {type} is invalid.");
                    }

                    if (type < liquidTypeCount)
                    {
                        componentTotal += typeAmount;
                    }

                    liquidTypeAmounts[typeOffset + type] = typeAmount;
                }

                if (Mathf.Abs(componentTotal - initialMilliliterAmounts[container]) > 0.001f)
                {
                    throw new InvalidOperationException(
                        $"Initial liquid types for container {container} total "
                        + $"{componentTotal:F3} ml, but its amount is "
                        + $"{initialMilliliterAmounts[container]:F3} ml.");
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

            if (liquidTypeDeltaSign != -1f && liquidTypeDeltaSign != 1f)
            {
                throw new ArgumentOutOfRangeException(nameof(liquidTypeDeltaSign));
            }

            var updatedDropCount = dropCounts[containerIndex] + dropCountDelta;
            var updatedMilliliters = milliliterAmounts[containerIndex] + milliliterDelta;
            if (updatedDropCount < 0
                || float.IsNaN(updatedMilliliters)
                || float.IsInfinity(updatedMilliliters)
                || updatedMilliliters < -0.001f)
            {
                throw new InvalidOperationException(
                    $"Container {containerIndex} amount update would make its state invalid.");
            }

            var typeOffset = containerIndex * liquidTypeCapacity;
            var componentDeltaTotal = 0f;
            var updatedTypeTotal = 0f;
            for (var type = 0; type < liquidTypeCapacity; type++)
            {
                var typeDelta = liquidTypeDeltas[type];
                var updatedTypeAmount =
                    liquidTypeAmounts[typeOffset + type] + liquidTypeDeltaSign * typeDelta;
                if (float.IsNaN(typeDelta)
                    || float.IsInfinity(typeDelta)
                    || typeDelta < 0f
                    || float.IsNaN(updatedTypeAmount)
                    || float.IsInfinity(updatedTypeAmount)
                    || updatedTypeAmount < -0.001f)
                {
                    throw new InvalidOperationException(
                        $"Container {containerIndex} liquid type update would make its "
                        + $"type {type} amount invalid.");
                }

                if (type < liquidTypeCount)
                {
                    componentDeltaTotal += typeDelta;
                    updatedTypeTotal += Mathf.Max(0f, updatedTypeAmount);
                }
            }

            if (Mathf.Abs(componentDeltaTotal - Mathf.Abs(milliliterDelta)) > 0.001f
                || Mathf.Abs(updatedTypeTotal - Mathf.Max(0f, updatedMilliliters)) > 0.001f)
            {
                throw new InvalidOperationException(
                    $"Container {containerIndex} liquid type update does not match its "
                    + "aggregate mL update.");
            }

            dropCounts[containerIndex] = updatedDropCount;
            milliliterAmounts[containerIndex] = Mathf.Max(0f, updatedMilliliters);
            for (var type = 0; type < liquidTypeCapacity; type++)
            {
                var typeIndex = typeOffset + type;
                liquidTypeAmounts[typeIndex] = Mathf.Max(
                    0f,
                    liquidTypeAmounts[typeIndex] + liquidTypeDeltaSign * liquidTypeDeltas[type]);
            }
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

            if (float.IsNaN(milliliters) || float.IsInfinity(milliliters) || milliliters < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(milliliters));
            }

            var updatedInflow = inflowAmounts[containerIndex] + milliliters;
            if (float.IsNaN(updatedInflow) || float.IsInfinity(updatedInflow))
            {
                throw new InvalidOperationException(
                    $"Container {containerIndex} inflow total is invalid.");
            }

            inflowAmounts[containerIndex] = updatedInflow;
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
        float firstContainerDropRadiusMultiplier = 1f,
        float secondContainerDropRadiusMultiplier = 1f,
        float firstOpeningWidth = 0f,
        float secondOpeningWidth = 0f)
    {
        this.root = root;
        this.headless = headless;
        ValidateDropRadiusMultiplier(
            firstContainerDropRadiusMultiplier,
            nameof(firstContainerDropRadiusMultiplier));
        ValidateDropRadiusMultiplier(
            secondContainerDropRadiusMultiplier,
            nameof(secondContainerDropRadiusMultiplier));
        ValidateOpeningWidth(firstOpeningWidth, nameof(firstOpeningWidth));
        ValidateOpeningWidth(secondOpeningWidth, nameof(secondOpeningWidth));
        containerDropRadiusMultipliers = new[]
        {
            firstContainerDropRadiusMultiplier,
            secondContainerDropRadiusMultiplier
        };
        if (funnelWallPoints != null && funnelWallPoints.Length != FunnelGeometry.WallPointCount)
        {
            throw new ArgumentException(
                $"Funnel wall points must contain exactly {FunnelGeometry.WallPointCount} endpoints.",
                nameof(funnelWallPoints));
        }

        this.funnelWallPoints = funnelWallPoints;
        liquidProfiles = new[]
        {
            firstLiquidComposition ?? Array.Empty<LiquidProfileEntry>(),
            secondLiquidComposition ?? Array.Empty<LiquidProfileEntry>()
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
            initialPacking,
            MinimumPackingTenths / 100f,
            MaximumPackingTenths / 100f);
        containers = new[]
        {
            new ContainerShape(root, firstContainer, firstCenterWall, firstOpeningWidth),
            new ContainerShape(root, secondContainer, secondCenterWall, secondOpeningWidth)
        };
        containerAmountState = new ContainerAmountState(
            containers.Length,
            liquidTypeCapacity,
            liquidTypeCount);
        containerDropSizes = new[]
        {
            GetDropSizeForCapacity(firstCapacity),
            GetDropSizeForCapacity(secondCapacity)
        };
        if (!headless)
        {
            CreateGraphics();
        }
        SeedContainer(containers[0], GetInitialDropCount(firstAmount));
        SeedContainer(containers[1], GetInitialDropCount(secondAmount));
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

    internal void GetContainerInflowTotals(float[] totals)
    {
        if (totals == null || totals.Length < containers.Length)
        {
            throw new ArgumentException(
                "The container inflow buffer is too small.",
                nameof(totals));
        }

        containerAmountState.CopyInflowAmounts(totals);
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
        return containerAssignments[drop] > 0
            ? containerAssignments[drop] - 1
            : -1;
    }

    private static void ValidateOpeningWidth(float openingWidth, string parameterName)
    {
        if (float.IsNaN(openingWidth) || float.IsInfinity(openingWidth) || openingWidth < 0f)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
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
                    liquidTypeColors[typeIndex] = new Vector4(
                        liquid.Color.r,
                        liquid.Color.g,
                        liquid.Color.b,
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
                spawnWeightPrefixes[container * liquidTypeCapacity + typeIndex] += liquid.Amount;
                profileTotals[container] += liquid.Amount;
            }

            SortLiquidProfileByDensity(container);
        }

        var containerAmounts = new[] { firstAmount, secondAmount };
        for (var container = 0; container < 2; container++)
        {
            if (Mathf.Abs(profileTotals[container] - containerAmounts[container]) > 0.01f)
            {
                throw new InvalidOperationException(
                    $"Liquid stack amounts in container {container + 1} sum to {profileTotals[container]:F3} ml, "
                    + $"but the game reports {containerAmounts[container]:F3} ml.");
            }

            remainingSimulatedAmounts[container] = Mathf.Min(
                profileTotals[container],
                GetInitialDropCount(containerAmounts[container]));
        }

        for (var container = 0; container < 2; container++)
        {
            var cumulative = 0f;
            var offset = container * liquidTypeCapacity;
            for (var type = 0; type < liquidTypeCount; type++)
            {
                cumulative += spawnWeightPrefixes[offset + type];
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
            allCumulative += receiverCumulative - previousReceiverCumulative
                + sourceCumulative - previousSourceCumulative;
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
        for (var member = 0; member < volume; member++)
        {
            var unit = AllocateLiquidUnit();
            var remaining = Mathf.Min(1f, remainingSimulatedAmounts[containerIndex]);
            var profileOffset = containerIndex == 0 ? 0 : liquidProfiles[0].Length;
            var profile = liquidProfiles[containerIndex];
            var cursor = liquidProfileCursors[containerIndex];
            while (remaining > 0.00001f)
            {
                var entry = SelectInitialProfileEntry(containerIndex, ref cursor);
                if (entry < 0)
                {
                    break;
                }

                var amountIndex = profileOffset + entry;
                var available = remainingProfileAmounts[amountIndex];
                var amount = Mathf.Min(remaining, available);
                var typeIndex = liquidProfileTypeIndices[containerIndex][entry];
                AppendComponentToUnit(unit, typeIndex, amount);
                initialSimulatedLiquidAmounts[containerIndex * liquidTypeCapacity + typeIndex] += amount;
                remainingProfileAmounts[amountIndex] -= amount;
                remainingSimulatedAmounts[containerIndex] -= amount;
                remaining -= amount;
            }

            if (remaining > 0.0001f)
            {
                throw new InvalidOperationException(
                    $"Container {containerIndex + 1} has simulated liquid without a valid liquid ID.");
            }

            liquidProfileCursors[containerIndex] = cursor;
            AppendUnit(ref head, ref tail, unit);
        }

        dropUnitHeads[dropIndex] = head;
        dropUnitTails[dropIndex] = tail;
        dropColors[dropIndex] = GetDropColor(dropIndex);
    }

    private int SelectInitialProfileEntry(int containerIndex, ref int cursor)
    {
        var profile = liquidProfiles[containerIndex];
        var order = liquidProfileOrders[containerIndex];
        var typeIndices = liquidProfileTypeIndices[containerIndex];
        var profileOffset = containerIndex == 0 ? 0 : liquidProfiles[0].Length;
        while (cursor < profile.Length)
        {
            while (cursor < profile.Length
                && remainingProfileAmounts[profileOffset + order[cursor]] <= 0.00001f)
            {
                cursor++;
            }

            if (cursor >= profile.Length)
            {
                return -1;
            }

            var density = liquidTypeDensities[typeIndices[order[cursor]]];
            var groupEnd = cursor;
            var groupTotal = 0f;
            while (groupEnd < profile.Length
                && liquidTypeDensities[typeIndices[order[groupEnd]]] == density)
            {
                groupTotal += Mathf.Max(
                    0f,
                    remainingProfileAmounts[profileOffset + order[groupEnd]]);
                groupEnd++;
            }

            if (groupTotal <= 0f)
            {
                cursor = groupEnd;
                continue;
            }

            // Sampling by remaining volume interleaves liquids in the same density layer.
            var randomAmount = NextRandom() * groupTotal;
            var lastAvailableEntry = -1;
            for (var index = cursor; index < groupEnd; index++)
            {
                var entry = order[index];
                var available = remainingProfileAmounts[profileOffset + entry];
                if (available <= 0.00001f)
                {
                    continue;
                }

                lastAvailableEntry = entry;
                randomAmount -= available;
                if (randomAmount < 0f)
                {
                    return entry;
                }
            }

            return lastAvailableEntry;
        }

        return -1;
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
            throw new InvalidOperationException("The simulated liquid-component pool is exhausted.");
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

    private static void ValidateDropRadiusMultiplier(float multiplier, string parameterName)
    {
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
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
            if (containerAssignments[drop] != sourceAssignment
                || dropVolumes[drop] == 0)
            {
                continue;
            }

            var distanceSquared = (positions[drop] - sourcePoint).sqrMagnitude;
            var radius = GetDropRadius(drop);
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
            transferVolume,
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
                var radius = GetContainerDropRadius(destinationContainerIndex, transferVolume);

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
            if (remainingHead < 0)
            {
                throw new InvalidOperationException(
                    "A partial liquid transfer did not leave any source units.");
            }

            unitNext[movedTail] = -1;
            dropUnitHeads[closestDrop] = remainingHead;
            dropVolumes[closestDrop] = (byte)(sourceVolume - transferVolume);
            dropColors[closestDrop] = GetDropColor(closestDrop);

            var transferredDrop = count++;
            positions[transferredDrop] = destinationPosition;
            previousPositions[transferredDrop] = destinationPosition;
            velocities[transferredDrop] = outsideVelocity;
            dropIds[transferredDrop] = nextDropId++;
            dropVolumes[transferredDrop] = (byte)transferVolume;
            UpdateDropContainerMembership(transferredDrop);
            dropUnitHeads[transferredDrop] = movedHead;
            dropUnitTails[transferredDrop] = movedTail;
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

        if (destinationContainerIndex >= 0)
        {
            containerAmountState.RecordInflow(destinationContainerIndex, transferredAmount);
        }

        return transferVolume;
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

    internal void Tick(float deltaTime)
    {
        deltaTime = Mathf.Clamp(deltaTime, 0f, 0.1f);
        var shouldReturn = false;
        HandleDebugFrozenTick(ref shouldReturn);
        if (shouldReturn)
        {
            return;
        }
        velocityRampElapsed = Mathf.Min(
            VelocityRampDuration,
            velocityRampElapsed + deltaTime);
        simulationTime = Mathf.Min(simulationTime + deltaTime, FixedStep * 3f);
        var steps = 0;
        while (simulationTime >= FixedStep && steps < 3)
        {
            Step(FixedStep);
            simulationTime -= FixedStep;
            steps++;
        }

        ReportDebugSimulation(deltaTime);

        if (graphicsDirty && !headless)
        {
            UpdateGraphics();
        }

        if (!headless)
        {
            UpdateBubbleGraphics();
        }
    }

    private static int GetInitialDropCount(float amount)
    {
        if (float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f)
        {
            return 0;
        }

        return amount >= MaximumDrops
            ? MaximumDrops
            : Mathf.RoundToInt(amount);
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

                    var minimumDistance = radius + GetDropRadius(i);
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
        dropVolumes[count] = (byte)volume;
        var assignment = containerAssignment == 0
            ? GetContainerAssignment(position, dropRadius)
            : containerAssignment;
        containerMemberships[count] = GetContainerMemberships(position);
        containerAssignments[count] = GetContainerAssignment(containerMemberships[count]);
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

    private void Step(float deltaTime)
    {
        foreach (var container in containers)
        {
            container.RefreshBoundaries();
        }
        var velocityRampRatio = Mathf.Lerp(
            0f,
            1f,
            Mathf.Clamp01(velocityRampElapsed / VelocityRampDuration));
        for (var i = 0; i < count; i++)
        {
            previousPositions[i] = positions[i];
            velocities[i].y -= Gravity * GravityMultiplier * deltaTime;
            velocities[i] *= velocityRampRatio;
            positions[i] += velocities[i] * deltaTime;
        }
        for (var i = 0; i < count; i++)
        {
            velocities[i] = (positions[i] - previousPositions[i]) / deltaTime;
        }
        RemoveOffscreenDrops();

    }

    private void RemoveOffscreenDrops()
    {
        var removedAny = false;
        for (var drop = 0; drop < count;)
        {
            if (!IsOutsideScreen(positions[drop], GetDropRadius(drop)))
            {
                drop++;
                continue;
            }

            var memberships = GetContainerMemberships(positions[drop]);
            if (memberships != 0)
            {
                drop++;
                continue;
            }

            var containerIndex = GetContainingContainerIndex(drop);
            if (containerIndex >= 0)
            {
                Array.Clear(liquidTypeDeltaBuffer, 0, liquidTypeDeltaBuffer.Length);
                var dropAmount = AccumulateLiquidTypeAmounts(
                    dropUnitHeads[drop],
                    dropVolumes[drop],
                    liquidTypeDeltaBuffer,
                    0);
                containerAmountState.Update(
                    containerIndex,
                    -dropVolumes[drop],
                    -dropAmount,
                    liquidTypeDeltaBuffer,
                    -1f);
            }

            RecordDebugOffscreenRemoval(
                dropIds[drop],
                positions[drop],
                velocities[drop],
                memberships,
                containerAssignments[drop]);
            totalLiquidUnits -= dropVolumes[drop];
            ReleaseDropLiquidUnits(drop);
            count--;
            if (drop != count)
            {
                positions[drop] = positions[count];
                previousPositions[drop] = previousPositions[count];
                velocities[drop] = velocities[count];
                dropIds[drop] = dropIds[count];
                dropVolumes[drop] = dropVolumes[count];
                containerMemberships[drop] = containerMemberships[count];
                containerAssignments[drop] = containerAssignments[count];
                dropColors[drop] = dropColors[count];
                dropUnitHeads[drop] = dropUnitHeads[count];
                dropUnitTails[drop] = dropUnitTails[count];
            }

            removedAny = true;
        }

        if (removedAny)
        {
            graphicsDirty = true;
        }
    }

    private bool IsOutsideScreen(Vector2 position, float radius)
    {
        return position.x < minimumScreenX - radius
            || position.x > maximumScreenX + radius
            || position.y < minimumScreenY - radius
            || position.y > maximumScreenY + radius;
    }

    private static float Cross(Vector2 first, Vector2 second)
    {
        return first.x * second.y - first.y * second.x;
    }

    private float GetDropRadius(int index)
    {
        var assignment = containerAssignments[index];
        return GetContainerDropRadius(
            assignment > 0 ? assignment - 1 : -1,
            dropVolumes[index]);
    }

    private float GetContainerDropRadius(int containerIndex, int volume)
    {
        var multiplier = (uint)containerIndex < containerDropRadiusMultipliers.Length
            ? containerDropRadiusMultipliers[containerIndex]
            : 1f;
        return dropRadius
            * Mathf.Sqrt(Mathf.Max(1, volume))
            * multiplier;
    }

    private byte GetContainerMemberships(Vector2 position)
    {
        var memberships = (byte)0;
        if (containers[0].Contains(position))
        {
            memberships |= FirstContainerMembership;
        }

        if (containers[1].Contains(position))
        {
            memberships |= SecondContainerMembership;
        }

        return memberships;
    }

    private byte GetContainerAssignment(byte memberships)
    {
        if (memberships == BothContainerMemberships)
        {
            var subContainerIndex = GetSubContainerIndex();
            return (byte)((subContainerIndex >= 0 ? subContainerIndex : 0) + 1);
        }

        return memberships == FirstContainerMembership
            ? (byte)1
            : memberships == SecondContainerMembership
                ? (byte)2
                : (byte)0;
    }

    private int GetSubContainerIndex()
    {
        if (containers[0].IsSubContainerOf(containers[1]))
        {
            return 0;
        }

        return containers[1].IsSubContainerOf(containers[0]) ? 1 : -1;
    }

    private void UpdateDropContainerMembership(int drop)
    {
        var memberships = GetContainerMemberships(positions[drop]);
        containerMemberships[drop] = memberships;
        containerAssignments[drop] = GetContainerAssignment(memberships);
        RefreshDebugDropColor(drop);
    }

    private float NextRandom()
    {
        randomState ^= randomState << 13;
        randomState ^= randomState >> 17;
        randomState ^= randomState << 5;
        return (randomState & 0x00FFFFFFu) / 16777216f;
    }
    private sealed class ContainerShape
    {
        private readonly RectTransform root;
        private readonly RectTransform transform;
        private readonly Vector2[] transformedCenterWall;
        private readonly float openingWidth;
        private Rect paddedInteriorRectangle;
        private float maximumDropRadius;

        internal ContainerShape(
            RectTransform root,
            RectTransform transform,
            Vector2[] centerWall,
            float openingWidth)
        {
            this.root = root;
            this.transform = transform;
            this.openingWidth = openingWidth;
            CenterWall = centerWall ?? Array.Empty<Vector2>();
            transformedCenterWall = new Vector2[CenterWall.Length];
            RefreshBoundaries();
        }

        internal Vector2[] CenterWall { get; }
        internal RectTransform Transform => transform;
        internal Vector2 Minimum { get; private set; }
        internal Vector2 Maximum { get; private set; }
        internal Vector2 Center { get; private set; }

        internal Vector2 ToRootPoint(Vector2 localPoint)
        {
            return root.InverseTransformPoint(transform.TransformPoint(localPoint));
        }

        internal void SetMaximumDropRadius(float radius)
        {
            maximumDropRadius = radius;
        }

        internal void RefreshBoundaries()
        {
            Center = ToRootPoint(Vector2.zero);

            Minimum = Vector2.zero;
            Maximum = Vector2.zero;
            for (var i = 0; i < transformedCenterWall.Length; i++)
            {
                transformedCenterWall[i] = ToRootPoint(CenterWall[i]);
                if (i == 0)
                {
                    Minimum = transformedCenterWall[i];
                    Maximum = transformedCenterWall[i];
                }
                else
                {
                    Minimum = Vector2.Min(Minimum, transformedCenterWall[i]);
                    Maximum = Vector2.Max(Maximum, transformedCenterWall[i]);
                }
            }

            paddedInteriorRectangle = Rect.MinMaxRect(
                Minimum.x + maximumDropRadius,
                Minimum.y + maximumDropRadius,
                Maximum.x - maximumDropRadius,
                Maximum.y - maximumDropRadius);
        }

        internal bool IsInsidePaddedRectangle(Vector2 rootPoint)
        {
            return paddedInteriorRectangle.Contains(rootPoint);
        }

        internal bool IsSubContainerOf(ContainerShape other)
        {
            return ContainerShapeCollision.IsSubContainer(
                CenterWall,
                transform.anchoredPosition,
                transform.localScale.x,
                transform.localEulerAngles.z,
                openingWidth * Mathf.Abs(transform.localScale.x),
                other.openingWidth * Mathf.Abs(other.transform.localScale.x));
        }

        internal PointClassification Classify(Vector2 point)
        {
            var inside = Contains(point);
            return new PointClassification(
                inside,
                GetNearestDistanceSquared(point, transformedCenterWall));
        }

        private float GetNearestDistanceSquared(Vector2 point, Vector2[] points)
        {
            if (points.Length < 2)
            {
                return float.PositiveInfinity;
            }

            var nearest = float.PositiveInfinity;
            for (var i = 0; i < points.Length - 1; i++)
            {
                var start = points[i];
                var end = points[i + 1];
                var segment = end - start;
                var lengthSquared = segment.sqrMagnitude;
                if (lengthSquared <= Mathf.Epsilon)
                {
                    continue;
                }

                var amount = Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared);
                var nearestPoint = start + segment * amount;
                nearest = Mathf.Min(nearest, (point - nearestPoint).sqrMagnitude);
            }

            return nearest;
        }

        internal bool Contains(Vector2 rootPoint)
        {
            if (transformedCenterWall.Length < 3)
            {
                return false;
            }

            return IsInsidePolygon(rootPoint, transformedCenterWall);
        }

        private static bool IsInsidePolygon(Vector2 point, Vector2[] outline)
        {
            var inside = false;
            for (int i = 0, previous = outline.Length - 1;
                i < outline.Length;
                previous = i++)
            {
                var current = outline[i];
                var previousPoint = outline[previous];
                if ((current.y > point.y) != (previousPoint.y > point.y)
                    && point.x < (previousPoint.x - current.x)
                        * (point.y - current.y)
                        / (previousPoint.y - current.y) + current.x)
                {
                    inside = !inside;
                }
            }

            return inside;
        }
    }

    private readonly struct PointClassification
    {
        internal PointClassification(bool isInside, float distanceSquared)
        {
            IsInside = isInside;
            DistanceSquared = distanceSquared;
        }

        internal bool IsInside { get; }
        internal float DistanceSquared { get; }
    }

}
