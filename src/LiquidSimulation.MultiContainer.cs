using System;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal readonly struct LiquidSimulationContainerSetup
{
    internal LiquidSimulationContainerSetup(
        RectTransform transform,
        Vector2[] centerWall,
        float capacity,
        LiquidProfileEntry[] composition,
        float openingWidth = 0f,
        Vector2 openingLeft = default,
        Vector2 openingRight = default,
        Vector2[][] interiorWalls = null,
        LiquidProfileEntry[] registeredLiquidTypes = null)
    {
        Transform = transform;
        CenterWall = centerWall;
        Capacity = capacity;
        Composition = composition;
        OpeningWidth = openingWidth;
        OpeningLeft = openingLeft;
        OpeningRight = openingRight;
        InteriorWalls = interiorWalls;
        RegisteredLiquidTypes = registeredLiquidTypes ?? Array.Empty<LiquidProfileEntry>();
    }

    internal RectTransform Transform { get; }
    internal Vector2[] CenterWall { get; }
    internal float Capacity { get; }
    internal LiquidProfileEntry[] Composition { get; }
    internal float OpeningWidth { get; }
    internal Vector2 OpeningLeft { get; }
    internal Vector2 OpeningRight { get; }
    internal Vector2[][] InteriorWalls { get; }
    internal LiquidProfileEntry[] RegisteredLiquidTypes { get; }
}

internal sealed partial class LiquidSimulation
{
    private LiquidProfileEntry[][] registeredLiquidTypes;

    internal LiquidSimulation(
        RectTransform root,
        LiquidSimulationContainerSetup[] containerSetups,
        float initialPacking = 1.75f,
        bool headless = false,
        Vector2[] funnelWallPoints = null,
        float funnelWallHalfWidth = 0f,
        bool neverMixLiquidsWithSameDensity = DefaultNeverMixLiquidsWithSameDensity)
    {
        if (containerSetups == null
            || containerSetups.Length < 2
            || containerSetups.Length > 8)
        {
            throw new ArgumentOutOfRangeException(
                nameof(containerSetups),
                "The liquid simulation requires between two and eight containers.");
        }

        if (!root)
        {
            throw new ArgumentNullException(nameof(root));
        }

        this.root = root;
        this.headless = headless;
        this.neverMixLiquidsWithSameDensity = neverMixLiquidsWithSameDensity;
        if (funnelWallPoints != null && funnelWallPoints.Length != FunnelGeometry.WallPointCount)
        {
            throw new ArgumentException(
                $"Funnel wall points must contain exactly {FunnelGeometry.WallPointCount} endpoints.",
                nameof(funnelWallPoints));
        }

        this.funnelWallPoints = funnelWallPoints;
        this.funnelWallHalfWidth = ClampNonNegativeFinite(funnelWallHalfWidth);
        var containerCount = containerSetups.Length;
        containers = new ContainerShape[containerCount];
        liquidProfiles = new LiquidProfileEntry[containerCount][];
        registeredLiquidTypes = new LiquidProfileEntry[containerCount][];
        liquidProfileTypeIndices = new int[containerCount][];
        liquidProfileOrders = new int[containerCount][];
        liquidProfileEntryOffsets = new int[containerCount];
        containerDropSizes = new int[containerCount];
        syringePistonLocalY = new float[containerCount];
        for (var index = 0; index < syringePistonLocalY.Length; index++)
        {
            syringePistonLocalY[index] = float.NaN;
        }

        var profileEntryCapacity = 0;
        for (var index = 0; index < containerCount; index++)
        {
            var setup = containerSetups[index];
            if (!setup.Transform)
            {
                throw new ArgumentException(
                    $"Container setup {index} has no transform.",
                    nameof(containerSetups));
            }

            if (setup.Composition == null)
            {
                throw new ArgumentException(
                    $"Container setup {index} has no liquid composition.",
                    nameof(containerSetups));
            }

            liquidProfiles[index] = SanitizeLiquidProfile(setup.Composition);
            registeredLiquidTypes[index] = setup.RegisteredLiquidTypes;
            liquidProfileTypeIndices[index] = new int[liquidProfiles[index].Length];
            liquidProfileOrders[index] = new int[liquidProfiles[index].Length];
            liquidProfileEntryOffsets[index] = profileEntryCapacity;
            profileEntryCapacity += liquidProfiles[index].Length
                + setup.RegisteredLiquidTypes.Length;
            containers[index] = new ContainerShape(
                root,
                setup.Transform,
                setup.CenterWall,
                ClampNonNegativeFinite(setup.OpeningWidth),
                setup.OpeningLeft,
                setup.OpeningRight,
                setup.InteriorWalls);
            containerDropSizes[index] = GetDropSizeForCapacity(setup.Capacity);
        }

        var maskCount = 1 << containerCount;
        dropCollisionGroupByMembership = new byte[maskCount];
        dropCollisionGroupCounts = new int[containerCount + 1];
        dropCollisionGroupOffsets = new int[containerCount + 2];
        dropCollisionGroupCursors = new int[containerCount + 1];
        wallSegmentStartIndices = new int[MaximumDrops * containerCount];

        liquidTypeCapacity = profileEntryCapacity;
        liquidIds = new string[liquidTypeCapacity];
        liquidTypeColors = new Vector4[liquidTypeCapacity];
        liquidTypeDensities = new float[liquidTypeCapacity];
        initialSimulatedLiquidAmounts = new float[containerCount * liquidTypeCapacity];
        liquidTypeDeltaBuffer = new float[liquidTypeCapacity];
        remainingProfileAmounts = new float[profileEntryCapacity];
        spawnWeightTotals = new float[containerCount + 1];
        spawnWeightPrefixes = new float[(containerCount + 1) * liquidTypeCapacity];
        componentTypeIndices = new int[MaximumDrops + profileEntryCapacity];
        componentAmounts = new float[componentTypeIndices.Length];
        componentNext = new int[componentTypeIndices.Length];
        remainingSimulatedAmounts = new float[containerCount];
        liquidProfileCursors = new int[containerCount];
        InitializeLiquidProfiles();
        InitializeLiquidNodePools();

        var screen = root ? root.parent as RectTransform : null;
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

        containerAmountState = new ContainerAmountState(containerCount, liquidTypeCapacity);
        if (!headless)
        {
            CreateGraphics();
        }

        for (var index = 0; index < containerCount; index++)
        {
            SeedContainer(containers[index], GetInitialSeedUnitCount(index));
        }

        var initialDropCounts = new int[containerCount];
        var initialMilliliterAmounts = new float[containerCount];
        var initialLiquidTypeAmounts = new float[containerCount * liquidTypeCapacity];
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

    private void InitializeLiquidProfiles()
    {
        var profileTotals = new float[containers.Length];
        for (var container = 0; container < containers.Length; container++)
        {
            foreach (var liquid in registeredLiquidTypes[container])
            {
                RegisterLiquidType(liquid.LiquidId, liquid.Color);
            }

            var profile = liquidProfiles[container];
            var profileTypeIndexes = liquidProfileTypeIndices[container];
            var profileOffset = liquidProfileEntryOffsets[container];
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

                var typeIndex = RegisterLiquidType(liquid.LiquidId, liquid.Color);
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

        var previousCumulativeByContainer = new float[containers.Length];
        for (var container = 0; container < containers.Length; container++)
        {
            remainingSimulatedAmounts[container] = Mathf.Min(
                profileTotals[container],
                GetInitialSeedUnitCount(container));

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
        for (var type = 0; type < liquidTypeCount; type++)
        {
            for (var container = 0; container < containers.Length; container++)
            {
                var profileCumulative =
                    spawnWeightPrefixes[container * liquidTypeCapacity + type];
                allCumulative = SaturatingAdd(
                    allCumulative,
                    Mathf.Max(0f, profileCumulative - previousCumulativeByContainer[container]));
                previousCumulativeByContainer[container] = profileCumulative;
            }

            spawnWeightPrefixes[containers.Length * liquidTypeCapacity + type] = allCumulative;
        }

        spawnWeightTotals[containers.Length] = allCumulative;
    }

    private int RegisterLiquidType(string liquidId, Color color)
    {
        var typeIndex = FindLiquidType(liquidId);
        if (typeIndex >= 0)
        {
            return typeIndex;
        }

        if (liquidTypeCount >= liquidTypeCapacity)
        {
            throw new InvalidOperationException(
                $"The liquid type capacity is too small to register '{liquidId}'.");
        }

        typeIndex = liquidTypeCount++;
        liquidIds[typeIndex] = liquidId;
        if (string.Equals(liquidId, "mold", StringComparison.OrdinalIgnoreCase))
        {
            color = new Color(0.5f, 0.21f, 0.045f, color.a);
        }

        liquidTypeColors[typeIndex] = new Vector4(
            color.r,
            color.g,
            color.b,
            GetLiquidAlpha(liquidId));
        if (!LiquidDensityCatalog.TryGetDensity(liquidId, out liquidTypeDensities[typeIndex]))
        {
            liquidTypeDensities[typeIndex] = LiquidDensityCatalog.DefaultDensity;
            Plugin.LogWarning(
                $"No density is defined for liquid '{liquidId}'; "
                + $"using {LiquidDensityCatalog.DefaultDensity:F2} g/ml.");
        }

        return typeIndex;
    }
}
