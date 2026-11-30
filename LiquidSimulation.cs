using System;
using System.Collections.Generic;
using UnityEngine;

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
    internal const int MaximumDrops = 20000;
    internal const int MillilitersPerDropTier = 500;
    internal const float DefaultDropRadius = 12f * 0.7368063f;
    internal const int MinimumDropRadiusTenths = 40;
    internal const int MaximumDropRadiusTenths = 160;
    internal const int DefaultDropRadiusTenths = 95;
    internal const int MinimumPackingTenths = 120;
    internal const int MaximumPackingTenths = 220;
    internal const int DefaultPackingTenths = 185;
    internal const float FixedStep = 1f / 30f;
    internal const float MinimumDensitySwapSpeed = 60f;
    internal const float MaximumDensitySwapSpeed = 300f;
    internal const int MinimumDensitySwapPairsPerStep = 1;
    internal const int MaximumDensitySwapPairsPerStep = 96;
    internal const int DefaultDensitySwapPairsPerStep = 1;
    private const float MaximumReportedCollisionSpeed = 1000f;
    private const float ContainerSurfaceTangentialRetention = 0.9f;
    private const float DropCollisionTangentialRetention = 0.75f;

    private sealed class Drop
    {
        internal int Id;
        internal byte Volume;
        internal byte Owner;
        internal Vector2 Position;
        internal Vector2 PreviousPosition;
        internal Vector2 Velocity;
        internal int UnitHead = -1;
        internal int UnitTail = -1;
        internal float Density;
        internal Vector4 Color;
    }

    private sealed class ContainerShape
    {
        private readonly RectTransform root;
        private readonly RectTransform transform;
        private readonly Vector2[] outline;
        private readonly bool hasOpening;
        private readonly Vector2[][] interiorWalls;
        private Vector2[] rootOutline;
        private Vector2[][] rootInteriorWalls;

        internal ContainerShape(RectTransform root, RectTransform transform,
            Vector2[] outline, Vector2[][] interiorWalls)
        {
            this.root = root;
            this.transform = transform;
            this.outline = outline ?? Array.Empty<Vector2>();
            hasOpening = this.outline.Length >= 3
                && Mathf.Abs(this.outline[0].y - this.outline[this.outline.Length - 1].y) < 0.01f
                && Mathf.Abs(this.outline[0].x - this.outline[this.outline.Length - 1].x) > 0.01f;
            this.interiorWalls = interiorWalls ?? Array.Empty<Vector2[]>();
            rootOutline = Array.Empty<Vector2>();
            RefreshBoundaries();
        }

        internal RectTransform Transform => transform;
        internal Vector2 Minimum => minimum;
        internal Vector2 Maximum => maximum;
        internal float Area { get; private set; }
        internal bool HasOpening => hasOpening;
        internal bool OpeningFacesDown
        {
            get
            {
                if (!hasOpening)
                {
                    return false;
                }

                var outward = OpeningCenter - (minimum + maximum) * 0.5f;
                return outward.sqrMagnitude > 0.0001f
                    && Vector2.Dot(outward.normalized, Vector2.down) > 0.05f;
            }
        }
        internal Vector2 OpeningCenter =>
            hasOpening ? (rootOutline[0] + rootOutline[rootOutline.Length - 1]) * 0.5f : Vector2.zero;

        internal bool IsSafeInterior(Vector2 point, float radius)
        {
            return Contains(point) && NearestBoundary(point).DistanceSquared >= radius * radius;
        }

        internal bool TryConstrainOutside(
            Vector2 previous,
            Vector2 point,
            float radius,
            out Vector2 constrained)
        {
            constrained = point;
            if (!Contains(point)
                || (hasOpening
                    && (IsNearOpening(point, radius * 2f)
                        || IsNearOpening(previous, radius * 2f))))
            {
                return false;
            }

            var nearest = NearestBoundary(point);
            constrained = nearest.Point - nearest.Normal * radius;
            return true;
        }

        internal void RefreshBoundaries()
        {
            rootOutline = new Vector2[outline.Length];
            rootInteriorWalls = new Vector2[interiorWalls.Length][];
            minimum = Vector2.positiveInfinity;
            maximum = Vector2.negativeInfinity;
            for (var i = 0; i < outline.Length; i++)
            {
                rootOutline[i] = root.InverseTransformPoint(
                    transform.TransformPoint(outline[i]));
                minimum = Vector2.Min(minimum, rootOutline[i]);
                maximum = Vector2.Max(maximum, rootOutline[i]);
            }
            Area = 0f;
            for (var i = 0; i < rootOutline.Length; i++)
            {
                var next = (i + 1) % rootOutline.Length;
                Area += rootOutline[i].x * rootOutline[next].y
                    - rootOutline[next].x * rootOutline[i].y;
            }
            Area = Mathf.Abs(Area) * 0.5f;
            for (var wallIndex = 0; wallIndex < interiorWalls.Length; wallIndex++)
            {
                var wall = interiorWalls[wallIndex];
                if (wall == null || wall.Length < 2)
                {
                    rootInteriorWalls[wallIndex] = Array.Empty<Vector2>();
                    continue;
                }
                var points = new Vector2[wall.Length];
                for (var pointIndex = 0; pointIndex < wall.Length; pointIndex++)
                {
                    points[pointIndex] = root.InverseTransformPoint(
                        transform.TransformPoint(wall[pointIndex]));
                }
                rootInteriorWalls[wallIndex] = points;
            }
        }

        internal bool Contains(Vector2 point)
        {
            if (rootOutline.Length < 3)
            {
                return false;
            }

            var inside = false;
            var j = rootOutline.Length - 1;
            for (var i = 0; i < rootOutline.Length; j = i++)
            {
                var a = rootOutline[i];
                var b = rootOutline[j];
                if ((a.y > point.y) != (b.y > point.y)
                    && point.x < (b.x - a.x) * (point.y - a.y) / ((b.y - a.y) + 0.00001f) + a.x)
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        internal bool TryConstrain(
            Vector2 previous,
            Vector2 point,
            float radius,
            out Vector2 constrained)
        {
            constrained = point;
            if (rootOutline.Length < 3)
            {
                return false;
            }

            var wasInside = Contains(previous);
            var isInside = Contains(point);
            if (wasInside && !isInside)
            {
                if (OpeningFacesDown && IsNearOpening(point, radius * 2f))
                {
                    return false;
                }
                constrained = previous;
                return true;
            }
            if (!wasInside && isInside && hasOpening
                && !IsNearOpening(previous, radius * 2f))
            {
                constrained = previous;
                return true;
            }

            if (Contains(point))
            {
                var nearest = NearestBoundary(point);
                if (nearest.DistanceSquared >= radius * radius)
                {
                    return false;
                }

                constrained = point + nearest.Normal * (radius - Mathf.Sqrt(nearest.DistanceSquared));
                return true;
            }
            if (TryConstrainInteriorWall(point, radius, out constrained))
            {
                return true;
            }
            if (rootOutline.Length == 4
                && point.x >= minimum.x - radius
                && point.x <= maximum.x + radius
                && point.y >= minimum.y - radius
                && point.y <= maximum.y + radius)
            {
                var clamped = new Vector2(
                    Mathf.Clamp(point.x, minimum.x + radius, maximum.x - radius),
                    Mathf.Clamp(point.y, minimum.y + radius, maximum.y - radius));
                if (clamped != point)
                {
                    constrained = clamped;
                    return true;
                }
            }
            return false;
        }

        internal bool IsNearOpening(Vector2 point, float margin)
        {
            if (!hasOpening)
            {
                return false;
            }
            var start = rootOutline[0];
            var end = rootOutline[rootOutline.Length - 1];
            return PointSegmentDistanceSquared(point, start, end) <= margin * margin;
        }

        private bool TryConstrainInteriorWall(Vector2 point, float radius, out Vector2 constrained)
        {
            constrained = point;
            var radiusSquared = radius * radius;
            foreach (var wall in rootInteriorWalls)
            {
                if (wall == null)
                {
                    continue;
                }
                for (var i = 0; i + 1 < wall.Length; i++)
                {
                    var nearest = ClosestPointOnSegment(point, wall[i], wall[i + 1]);
                    var difference = point - nearest;
                    var distanceSquared = difference.sqrMagnitude;
                    if (distanceSquared >= radiusSquared)
                    {
                        continue;
                    }
                    var normal = difference.sqrMagnitude > 0.0001f
                        ? difference.normalized
                        : Vector2.up;
                    constrained = nearest + normal * radius;
                    return true;
                }
            }
            return false;
        }

        internal Vector2 FindInteriorPosition(Vector2 desired, float radius)
        {
            if (Contains(desired))
            {
                var boundary = NearestBoundary(desired);
                if (boundary.DistanceSquared >= radius * radius)
                {
                    return desired;
                }
            }

            var minimum = Vector2.positiveInfinity;
            var maximum = Vector2.negativeInfinity;
            foreach (var point in rootOutline)
            {
                minimum = Vector2.Min(minimum, point);
                maximum = Vector2.Max(maximum, point);
            }

            var step = Mathf.Max(4f, radius);
            for (var ring = 0; ring <= 12; ring++)
            {
                for (var y = minimum.y + radius; y <= maximum.y - radius; y += step)
                {
                    for (var x = minimum.x + radius; x <= maximum.x - radius; x += step)
                    {
                        var candidate = new Vector2(x, y);
                        if (!Contains(candidate))
                        {
                            continue;
                        }
                        var nearest = NearestBoundary(candidate);
                        if (nearest.DistanceSquared >= radius * radius)
                        {
                            return candidate;
                        }
                    }
                }
            }

            return (minimum + maximum) * 0.5f;
        }

        private BoundaryDistance NearestBoundary(Vector2 point)
        {
            var best = float.PositiveInfinity;
            var bestNormal = Vector2.zero;
            var bestPoint = point;
            var segmentCount = hasOpening ? rootOutline.Length - 1 : rootOutline.Length;
            for (var i = 0; i < segmentCount; i++)
            {
                var a = rootOutline[i];
                var b = rootOutline[(i + 1) % rootOutline.Length];
                var closest = ClosestPointOnSegment(point, a, b);
                var distanceSquared = (point - closest).sqrMagnitude;
                if (distanceSquared >= best)
                {
                    continue;
                }

                best = distanceSquared;
                bestPoint = closest;
                bestNormal = point - closest;
                if (bestNormal.sqrMagnitude > 0.0001f)
                {
                    bestNormal = bestNormal.normalized;
                }
                else
                {
                    bestNormal = (minimum + maximum) * 0.5f - point;
                    bestNormal.Normalize();
                }
            }
            return new BoundaryDistance(best, bestNormal, bestPoint);
        }

        private static Vector2 ClosestPointOnSegment(Vector2 point, Vector2 start, Vector2 end)
        {
            var segment = end - start;
            var lengthSquared = segment.sqrMagnitude;
            var t = lengthSquared > 0f
                ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared)
                : 0f;
            return start + segment * t;
        }

        private static float PointSegmentDistanceSquared(Vector2 point, Vector2 start, Vector2 end)
        {
            return (point - ClosestPointOnSegment(point, start, end)).sqrMagnitude;
        }

        private Vector2 minimum;
        private Vector2 maximum;
    }

    private readonly struct BoundaryDistance
    {
        internal BoundaryDistance(float distanceSquared, Vector2 normal, Vector2 point)
        {
            DistanceSquared = distanceSquared;
            Normal = normal;
            Point = point;
        }

        internal float DistanceSquared { get; }
        internal Vector2 Normal { get; }
        internal Vector2 Point { get; }
    }

    private readonly struct Unit
    {
        internal Unit(int typeIndex, float amount)
        {
            TypeIndex = typeIndex;
            Amount = amount;
        }

        internal int TypeIndex { get; }
        internal float Amount { get; }
    }

    private readonly RectTransform root;
    private readonly ContainerShape[] containers;
    private readonly bool[] containerPoseChanged;
    private readonly bool headless;
    private readonly float[] containerInflowTotals = new float[2];
    private readonly float[] initialSimulatedLiquidAmounts;
    private readonly float[] syringePistonLocalY = { float.NaN, float.NaN };
    private readonly List<Drop> drops = new List<Drop>(MaximumDrops);
    private readonly List<Unit> units = new List<Unit>(MaximumDrops);
    private readonly List<int> unitLinks = new List<int>(MaximumDrops);
    private readonly float[] containerCapacities;
    private readonly string[] liquidIds;
    private readonly Color[] liquidColors;
    private readonly float[] liquidDensities;
    private readonly int liquidTypeCapacity;
    private readonly int[] initialContainerDropCounts;
    private readonly int[] containerDropSizes;
    private readonly float[] containerDropRadiusMultipliers;
    private readonly Vector2 minimumScreen;
    private readonly Vector2 maximumScreen;

    private int liquidTypeCount;
    private int count;
    private int totalLiquidUnits;
    private int activeDropCount;
    private int activeDensitySwapCount;
    private int nextDropId = 1;
    private float dropRadius = DefaultDropRadiusTenths / 10f;
    private float initialPacking = DefaultPackingTenths / 100f;
    private float simulationTime;
    private float spawnAccumulator;
    private bool simulationFrozen;
    private bool surfaceShaderEnabled;
    private float densitySwapMinimumSpeed = MinimumDensitySwapSpeed;
    private float densitySwapMaximumSpeed = MaximumDensitySwapSpeed;
    private int maximumDensitySwapPairsPerStep = DefaultDensitySwapPairsPerStep;
    private float highSpeedCollisionSpeedThresholdSquared = float.PositiveInfinity;
    private int[] highSpeedCollisionCounts = new int[30];
    private int highSpeedCollisionIndex;

    // Fields consumed by the diagnostic partial implementation.
    private Vector2[] positions = new Vector2[MaximumDrops];
    private Vector2[] previousPositions = new Vector2[MaximumDrops];
    private Vector2[] velocities = new Vector2[MaximumDrops];
    private float[] mergeDelayRemaining = new float[MaximumDrops];
    private int[] dropIds = new int[MaximumDrops];
    private byte[] dropVolumes = new byte[MaximumDrops];
    private byte[] containerAssignments = new byte[MaximumDrops];
    private Vector4[] dropColors = new Vector4[MaximumDrops];
    private int[] dropUnitHeads = new int[MaximumDrops];
    private int[] dropUnitTails = new int[MaximumDrops];
    private int[] unitNext = new int[MaximumDrops];
    private int[] unitComponentHeads = new int[MaximumDrops];
    private int[] unitComponentTails = new int[MaximumDrops];
    private int[] componentTypeIndices = new int[MaximumDrops];
    private float[] componentAmounts = new float[MaximumDrops];
    private int[] componentNext = new int[MaximumDrops];
    private bool graphicsDirty;

    private LiquidProfileEntry[][] liquidProfiles;

    internal LiquidSimulation(
        RectTransform root,
        RectTransform firstContainer,
        Vector2[] firstOutline,
        Vector2[][] firstInteriorWalls,
        float firstCapacity,
        RectTransform secondContainer,
        Vector2[] secondOutline,
        Vector2[][] secondInteriorWalls,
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
        float densitySwapMinimumSpeed = MinimumDensitySwapSpeed,
        float densitySwapMaximumSpeed = MaximumDensitySwapSpeed,
        int maximumDensitySwapPairsPerStep = DefaultDensitySwapPairsPerStep)
    {
        this.root = root;
        this.headless = headless;
        SetDensitySwapSpeeds(densitySwapMinimumSpeed, densitySwapMaximumSpeed);
        SetMaximumDensitySwapPairsPerStep(maximumDensitySwapPairsPerStep);
        ValidateDropRadiusMultiplier(firstContainerDropRadiusMultiplier, nameof(firstContainerDropRadiusMultiplier));
        ValidateDropRadiusMultiplier(secondContainerDropRadiusMultiplier, nameof(secondContainerDropRadiusMultiplier));
        containerDropRadiusMultipliers = new[]
        {
            firstContainerDropRadiusMultiplier,
            secondContainerDropRadiusMultiplier
        };

        liquidProfiles = new[]
        {
            firstLiquidComposition ?? Array.Empty<LiquidProfileEntry>(),
            secondLiquidComposition ?? Array.Empty<LiquidProfileEntry>()
        };
        liquidTypeCapacity = liquidProfiles[0].Length + liquidProfiles[1].Length;
        liquidIds = new string[Mathf.Max(1, liquidTypeCapacity)];
        liquidColors = new Color[Mathf.Max(1, liquidTypeCapacity)];
        liquidDensities = new float[Mathf.Max(1, liquidTypeCapacity)];
        InitializeLiquidTypes();

        containers = new[]
        {
            new ContainerShape(root, firstContainer, firstOutline, firstInteriorWalls),
            new ContainerShape(root, secondContainer, secondOutline, secondInteriorWalls)
        };
        containerCapacities = new[] { firstCapacity, secondCapacity };
        containerDropSizes = new[]
        {
            GetDropSizeForCapacity(firstCapacity),
            GetDropSizeForCapacity(secondCapacity)
        };
        containerPoseChanged = new bool[2];
        initialSimulatedLiquidAmounts = new float[2 * liquidTypeCapacity];
        minimumScreen = root.rect.min;
        maximumScreen = root.rect.max;

        SetInitialPacking(initialPacking);
        SeedContainer(0, firstAmount);
        SeedContainer(1, secondAmount);
        InitializeInitialAmounts();
        initialContainerDropCounts = new[]
        {
            GetContainerDropCount(0),
            GetContainerDropCount(1)
        };
        InitializeDropGraphics();
    }

    internal int Count => totalLiquidUnits;
    internal int LiquidTypeCount => liquidTypeCount;
    internal int LiquidTypeBufferLength => liquidTypeCapacity;
    internal Action<float> HighSpeedDropCollisionDetected;
    internal event Action<int, int, float> DensitySwapStarted;

    internal int HighSpeedDropCollisionsLastSecond
    {
        get
        {
            var total = 0;
            for (var i = 0; i < highSpeedCollisionCounts.Length; i++)
            {
                total += highSpeedCollisionCounts[i];
            }

            return total;
        }
    }

    internal void SetHighSpeedCollisionThreshold(float speed)
    {
        highSpeedCollisionSpeedThresholdSquared = Mathf.Max(0f, speed) * Mathf.Max(0f, speed);
    }

    internal void SetDensitySwapSpeeds(float minimumSpeed, float maximumSpeed)
    {
        densitySwapMinimumSpeed = Mathf.Clamp(minimumSpeed, MinimumDensitySwapSpeed, MaximumDensitySwapSpeed);
        densitySwapMaximumSpeed = Mathf.Clamp(maximumSpeed, densitySwapMinimumSpeed, MaximumDensitySwapSpeed);
    }

    internal void SetMaximumDensitySwapPairsPerStep(int maximumPairs)
    {
        maximumDensitySwapPairsPerStep = Mathf.Clamp(
            maximumPairs, MinimumDensitySwapPairsPerStep, MaximumDensitySwapPairsPerStep);
    }

    private void InitializeLiquidTypes()
    {
        var typeIndex = 0;
        for (var container = 0; container < 2; container++)
        {
            foreach (var entry in liquidProfiles[container])
            {
                if (entry.Amount <= 0f)
                {
                    continue;
                }
                var existing = FindLiquidType(entry.LiquidId);
                if (existing < 0)
                {
                    if (typeIndex >= liquidIds.Length)
                    {
                        break;
                    }
                    existing = typeIndex++;
                    liquidIds[existing] = entry.LiquidId;
                    liquidColors[existing] = entry.Color;
                    liquidDensities[existing] = GetLiquidDensity(entry.LiquidId);
                }
            }
        }
        liquidTypeCount = typeIndex;
    }

    private int FindLiquidType(string id)
    {
        for (var i = 0; i < liquidTypeCount; i++)
        {
            if (string.Equals(liquidIds[i], id, StringComparison.Ordinal))
            {
                return i;
            }
        }
        return -1;
    }

    private static float GetLiquidDensity(string id)
    {
        if (string.Equals(id, "mercury", StringComparison.OrdinalIgnoreCase))
        {
            return 13.6f;
        }
        if (string.Equals(id, "oil", StringComparison.OrdinalIgnoreCase))
        {
            return 0.8f;
        }
        return 1f;
    }

    private void InitializeInitialAmounts()
    {
        Array.Clear(initialSimulatedLiquidAmounts, 0, initialSimulatedLiquidAmounts.Length);
        for (var container = 0; container < containers.Length; container++)
        {
            foreach (var entry in liquidProfiles[container])
            {
                var type = FindLiquidType(entry.LiquidId);
                if (type >= 0)
                {
                    initialSimulatedLiquidAmounts[container * liquidTypeCapacity + type] += entry.Amount;
                }
            }
        }
    }

    private float GetDropLiquidAmount(int index)
    {
        var amount = 0f;
        for (var unit = dropUnitHeads[index]; unit >= 0 && unit < units.Count; unit = unitLinks[unit])
        {
            amount += units[unit].Amount;
        }
        return amount > 0f ? amount : dropVolumes[index];
    }

    private void SeedContainer(int containerIndex, float amount)
    {
        if (amount <= 0f)
        {
            return;
        }
        var roundedAmount = Mathf.RoundToInt(amount);
        if (roundedAmount <= 0)
        {
            return;
        }

        var targetVolume = containerDropSizes[containerIndex];
        var profile = liquidProfiles[containerIndex];
        var seedTypes = new List<int>(roundedAmount);
        foreach (var entry in profile)
        {
            var type = FindLiquidType(entry.LiquidId);
            var typeAmount = Mathf.Clamp(
                Mathf.RoundToInt(entry.Amount),
                0,
                roundedAmount - seedTypes.Count);
            for (var unit = 0; unit < typeAmount; unit++)
            {
                seedTypes.Add(type);
            }
        }

        while (seedTypes.Count < roundedAmount)
        {
            seedTypes.Add(-1);
        }

        var radius = dropRadius * Mathf.Sqrt(targetVolume)
            * containerDropRadiusMultipliers[containerIndex];
        var positions = new List<Vector2>();
        var bounds = containers[containerIndex];
        var spacing = radius * initialPacking;
        var rowSpacing = spacing * 0.8660254f;
        var row = 0;
        for (var y = bounds.Minimum.y + radius;
            y <= bounds.Maximum.y - radius && positions.Count < MaximumDrops;
            y += rowSpacing, row++)
        {
            var xOffset = (row & 1) == 0 ? 0f : spacing * 0.5f;
            for (var x = bounds.Minimum.x + radius + xOffset;
                x <= bounds.Maximum.x - radius && positions.Count < MaximumDrops;
                x += spacing)
            {
                var candidate = new Vector2(x, y);
                if (bounds.IsSafeInterior(candidate, radius))
                {
                    positions.Add(candidate);
                }
            }
        }

        var consumed = 0;
        var dropIndex = 0;
        while (consumed < roundedAmount && count < MaximumDrops)
        {
            var volume = Mathf.Min(targetVolume, roundedAmount - consumed);
            var particleRadius = dropRadius * Mathf.Sqrt(volume)
                * containerDropRadiusMultipliers[containerIndex];
            var position = dropIndex < positions.Count
                ? positions[dropIndex]
                : bounds.FindInteriorPosition(
                    root.InverseTransformPoint(bounds.Transform.TransformPoint(Vector2.zero)),
                    particleRadius);
            AddDrop(containerIndex, volume, position, seedTypes, consumed);
            consumed += volume;
            dropIndex++;
        }
    }

    private int FindSeedType(int containerIndex, LiquidProfileEntry[] composition)
    {
        if (composition.Length == 0)
        {
            return -1;
        }
        foreach (var entry in composition)
        {
            var type = FindLiquidType(entry.LiquidId);
            if (type >= 0)
            {
                return type;
            }
        }
        return -1;
    }

    private void AddDrop(
        int containerIndex,
        int volume,
        Vector2 position,
        IList<int> seedTypes,
        int firstUnit)
    {
        if (volume <= 0 || count >= MaximumDrops)
        {
            return;
        }

        var typeIndex = firstUnit < seedTypes.Count ? seedTypes[firstUnit] : -1;

        var drop = new Drop
        {
            Id = nextDropId++,
            Volume = (byte)volume,
            Owner = (byte)(containerIndex + 1),
            Position = position,
            PreviousPosition = position,
            Velocity = Vector2.zero,
            Density = typeIndex >= 0 ? liquidDensities[typeIndex] : 1f,
            Color = typeIndex >= 0 ? liquidColors[typeIndex] : Color.white
        };

        var head = -1;
        var tail = -1;
        for (var unitIndex = 0; unitIndex < volume; unitIndex++)
        {
            var unit = units.Count;
            var seedType = firstUnit + unitIndex < seedTypes.Count
                ? seedTypes[firstUnit + unitIndex]
                : -1;
            units.Add(seedType >= 0 ? new Unit(seedType, 1f) : new Unit(-1, 0f));
            unitLinks.Add(-1);
            unitNext[unit] = -1;
            if (head < 0)
            {
                head = unit;
            }
            if (tail >= 0)
            {
                unitLinks[tail] = unit;
                unitNext[tail] = unit;
            }
            tail = unit;
        }
        drop.UnitHead = head;
        drop.UnitTail = tail;
        drops.Add(drop);

        var arrayIndex = count++;
        totalLiquidUnits += volume;
        positions[arrayIndex] = drop.Position;
        previousPositions[arrayIndex] = drop.Position;
        velocities[arrayIndex] = drop.Velocity;
        dropVolumes[arrayIndex] = drop.Volume;
        containerAssignments[arrayIndex] = drop.Owner;
        dropIds[arrayIndex] = drop.Id;
        dropColors[arrayIndex] = drop.Color;
        dropUnitHeads[arrayIndex] = head;
        dropUnitTails[arrayIndex] = tail;
        SetArrayComposition(arrayIndex);
        graphicsDirty = true;
    }

    private static void ValidateDropRadiusMultiplier(float multiplier, string parameterName)
    {
        if (float.IsNaN(multiplier) || float.IsInfinity(multiplier) || multiplier <= 0f)
        {
            throw new ArgumentOutOfRangeException(parameterName);
        }
    }

    private static int GetDropSizeForCapacity(float capacity)
    {
        if (float.IsNaN(capacity) || float.IsInfinity(capacity) || capacity < 0f)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }
        return Mathf.Clamp(
            Mathf.FloorToInt(capacity / MillilitersPerDropTier) + 1,
            1,
            40);
    }

    private void SetArrayComposition(int index)
    {
        dropUnitHeads[index] = drops[index].UnitHead;
        dropUnitTails[index] = drops[index].UnitTail;
        var head = dropUnitHeads[index];
        unitComponentHeads[index] = head;
        unitComponentTails[index] = head;
        for (var unit = head; unit >= 0 && unit < units.Count; unit = unitLinks[unit])
        {
            unitComponentHeads[unit] = unit;
            componentTypeIndices[unit] = units[unit].TypeIndex;
            componentAmounts[unit] = units[unit].Amount;
            componentNext[unit] = -1;
        }
    }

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
        if (amounts == null || amounts.Length < liquidTypeCapacity * 2)
        {
            throw new ArgumentException("The liquid amount buffer is too small.", nameof(amounts));
        }
        Array.Clear(amounts, 0, liquidTypeCapacity * 2);
        for (var i = 0; i < count; i++)
        {
            var owner = containerAssignments[i] == 2 ? 1 : containerAssignments[i] == 1 ? 0 : -1;
            if (owner < 0)
            {
                continue;
            }
            for (var unit = dropUnitHeads[i]; unit >= 0 && unit < units.Count; unit = unitLinks[unit])
            {
                var type = units[unit].TypeIndex;
                if (type >= 0)
                {
                    amounts[owner * liquidTypeCapacity + type] += units[unit].Amount;
                }
            }
        }
    }

    private static void CopyLiquidAmounts(float[] source, float[] destination)
    {
        if (destination == null || destination.Length < source.Length)
        {
            throw new ArgumentException("The liquid amount buffer is too small.");
        }
        Array.Copy(source, destination, source.Length);
    }

    internal float GetContainerLiquidAmount(int containerIndex)
    {
        var amounts = new float[2];
        GetContainerLiquidAmounts(amounts);
        return (uint)containerIndex < 2 ? amounts[containerIndex] : 0f;
    }

    internal void GetContainerLiquidAmounts(float[] amounts)
    {
        if (amounts == null || amounts.Length < 2)
        {
            throw new ArgumentException("The container amount buffer is too small.", nameof(amounts));
        }
        Array.Clear(amounts, 0, 2);
        for (var i = 0; i < count; i++)
        {
            var owner = containerAssignments[i];
            if (owner == 1 || owner == 2)
            {
                amounts[owner - 1] += dropVolumes[i];
            }
        }
    }

    internal void GetContainerInflowTotals(float[] totals)
    {
        if (totals == null || totals.Length < 2)
        {
            throw new ArgumentException("The container inflow buffer is too small.", nameof(totals));
        }
        Array.Copy(containerInflowTotals, totals, 2);
    }

    internal void SetDropRadius(float radius)
    {
        dropRadius = Mathf.Clamp(radius, MinimumDropRadiusTenths / 10f, MaximumDropRadiusTenths / 10f);
        graphicsDirty = true;
    }

    internal void SetInitialPacking(float packing)
    {
        initialPacking = Mathf.Clamp(
            packing,
            MinimumPackingTenths / 100f,
            MaximumPackingTenths / 100f);
    }

    internal void ConfigureForMinigame(bool frozen)
    {
        Array.Clear(containerInflowTotals, 0, 2);
        surfaceShaderEnabled = true;
        SetSimulationFrozen(frozen);
    }

    internal void SetSimulationFrozen(bool frozen)
    {
        simulationFrozen = frozen;
        if (frozen)
        {
            Array.Clear(velocities, 0, velocities.Length);
        }
    }

    internal void SetSurfaceShaderEnabled(bool enabled)
    {
        surfaceShaderEnabled = enabled;
    }

    internal void SetColorTransitionSharpness(float sharpness) { }

    internal int GetContainerDropCount(int containerIndex)
    {
        if ((uint)containerIndex >= 2)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }
        var total = 0;
        for (var i = 0; i < count; i++)
        {
            if (containerAssignments[i] == containerIndex + 1)
            {
                total += dropVolumes[i];
            }
        }
        return total;
    }

    internal int[] GetFinalContainerDropCounts()
    {
        var totals = new int[2];
        for (var i = 0; i < count; i++)
        {
            if (containerAssignments[i] == 1)
            {
                totals[0] += dropVolumes[i];
            }
            else if (containerAssignments[i] == 2)
            {
                totals[1] += dropVolumes[i];
            }
        }
        return totals;
    }

    internal bool IsInsideContainer(Vector2 point)
    {
        return containers[0].Contains(point) || containers[1].Contains(point);
    }

    internal bool ContainsContainer(int containerIndex, Vector2 point)
    {
        if ((uint)containerIndex >= containers.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }
        return containers[containerIndex].Contains(point);
    }

    internal void SetSyringePistonPosition(int containerIndex, float localY)
    {
        if ((uint)containerIndex >= 2)
        {
            throw new ArgumentOutOfRangeException(nameof(containerIndex));
        }
        syringePistonLocalY[containerIndex] = localY;
    }

    internal bool HasContainerDropNear(int containerIndex, Vector2 point, float maximumDistance)
    {
        var squared = (maximumDistance + dropRadius) * (maximumDistance + dropRadius);
        for (var i = 0; i < count; i++)
        {
            if (containerAssignments[i] == containerIndex + 1
                && (positions[i] - point).sqrMagnitude <= squared)
            {
                return true;
            }
        }
        return false;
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
        if (sourceContainerIndex < 0 || destinationContainerIndex < 0
            || sourceContainerIndex == destinationContainerIndex
            || maximumVolume <= 0)
        {
            return 0;
        }

        var sourceOwner = (byte)(sourceContainerIndex + 1);
        var closest = -1;
        var closestDistance = float.PositiveInfinity;
        var limit = (maximumSourceDistance + dropRadius) * (maximumSourceDistance + dropRadius);
        for (var i = 0; i < count; i++)
        {
            if (containerAssignments[i] != sourceOwner)
            {
                continue;
            }
            var distance = (positions[i] - sourcePoint).sqrMagnitude;
            if (distance <= limit && distance < closestDistance)
            {
                closestDistance = distance;
                closest = i;
            }
        }
        if (closest < 0)
        {
            return 0;
        }

        var sourceVolume = dropVolumes[closest];
        var volume = (byte)Mathf.Min(sourceVolume, maximumVolume);
        if (volume < sourceVolume)
        {
            dropVolumes[closest] = (byte)(sourceVolume - volume);
            positions[closest] = containers[sourceContainerIndex].FindInteriorPosition(
                positions[closest], dropRadius);
            previousPositions[closest] = positions[closest];
            if (count < MaximumDrops)
            {
                var transferred = new Drop
                {
                    Id = nextDropId++,
                    Volume = volume,
                    Owner = (byte)(destinationContainerIndex + 1),
                    Position = containers[destinationContainerIndex].FindInteriorPosition(
                        destinationPoint, dropRadius),
                    PreviousPosition = destinationPoint,
                    Velocity = outsideVelocity,
                    Density = GetDropDensity(closest),
                    Color = dropColors[closest]
                };
                transferred.PreviousPosition = transferred.Position;
                drops.Add(transferred);
                var index = count++;
                positions[index] = transferred.Position;
                previousPositions[index] = transferred.Position;
                velocities[index] = outsideVelocity;
                dropIds[index] = transferred.Id;
                dropVolumes[index] = transferred.Volume;
                containerAssignments[index] = transferred.Owner;
                dropColors[index] = transferred.Color;
                dropUnitHeads[index] = -1;
                dropUnitTails[index] = -1;
            }
        }
        else
        {
            containerAssignments[closest] = (byte)(destinationContainerIndex + 1);
            positions[closest] = containers[destinationContainerIndex].FindInteriorPosition(
                destinationPoint, dropRadius);
            previousPositions[closest] = positions[closest];
            velocities[closest] = outsideVelocity;
        }
        containerInflowTotals[destinationContainerIndex] += volume;
        graphicsDirty = true;
        return volume;
    }

    internal void TranslateContainerDrops(
        RectTransform transform,
        Vector2 translation,
        Vector2 movementInfluence)
    {
        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            if (containers[containerIndex].Transform != transform)
            {
                continue;
            }
            translation = Vector2.Scale(translation, movementInfluence);
            var owner = (byte)(containerIndex + 1);
            for (var i = 0; i < count; i++)
            {
                if (containerAssignments[i] == owner)
                {
                    positions[i] += translation;
                    previousPositions[i] += translation;
                    velocities[i] = Vector2.zero;
                }
            }
            containers[containerIndex].RefreshBoundaries();
            ConstrainDropsToContainers();
            containerPoseChanged[containerIndex] = true;
            graphicsDirty = true;
            return;
        }
    }

    internal void ApplyContainerPoseChange(
        RectTransform transform,
        Vector2 previousPosition,
        float previousAngle,
        Vector2 currentPosition,
        float currentAngle,
        Vector2 movementInfluence)
    {
        for (var containerIndex = 0; containerIndex < containers.Length; containerIndex++)
        {
            if (containers[containerIndex].Transform != transform)
            {
                continue;
            }
            var owner = (byte)(containerIndex + 1);
            var influence = new Vector2(Mathf.Clamp01(movementInfluence.x), Mathf.Clamp01(movementInfluence.y));
            var angleDelta = (currentAngle - previousAngle) * Mathf.Deg2Rad;
            var cosine = Mathf.Cos(angleDelta);
            var sine = Mathf.Sin(angleDelta);
            for (var i = 0; i < count; i++)
            {
                if (containerAssignments[i] != owner)
                {
                    continue;
                }
                var offset = positions[i] - previousPosition;
                var target = currentPosition + new Vector2(
                    offset.x * cosine - offset.y * sine,
                    offset.x * sine + offset.y * cosine);
                var applied = Vector2.Scale(target - positions[i], influence);
                positions[i] += applied;
                previousPositions[i] += applied;
                velocities[i] = Vector2.zero;
            }
            containers[containerIndex].RefreshBoundaries();
            ConstrainDropsToContainers();
            containerPoseChanged[containerIndex] = true;
            graphicsDirty = true;
            return;
        }
    }

    internal void Tick(float deltaTime, bool spawn, Vector2 spawnPosition)
    {
        deltaTime = Mathf.Clamp(deltaTime, 0f, 0.1f);
        if (simulationFrozen)
        {
            return;
        }
        if (spawn)
        {
            spawnAccumulator += deltaTime * 1000f;
            var spawnCount = Mathf.Min(Mathf.FloorToInt(spawnAccumulator), MaximumDrops - count);
            spawnAccumulator -= spawnCount;
            var spawnTypes = new[] { FindSeedType(1, liquidProfiles[1]) };
            for (var i = 0; i < spawnCount; i++)
            {
                AddDrop(1, 1, spawnPosition, spawnTypes, 0);
            }
        }
        else
        {
            spawnAccumulator = 0f;
        }

        simulationTime += deltaTime;
        while (simulationTime >= FixedStep)
        {
            simulationTime -= FixedStep;
            Step(FixedStep);
        }
        if (graphicsDirty)
        {
            RefreshDropGraphics();
            graphicsDirty = false;
        }
    }

    private void Step(float deltaTime)
    {
        highSpeedCollisionIndex = (highSpeedCollisionIndex + 1) % highSpeedCollisionCounts.Length;
        highSpeedCollisionCounts[highSpeedCollisionIndex] = 0;
        var removed = false;
        for (var i = 0; i < count; i++)
        {
            previousPositions[i] = positions[i];
            velocities[i] += Vector2.down * 420f * deltaTime;
            positions[i] += velocities[i] * deltaTime;

            var owner = containerAssignments[i];
            if (owner > 0 && owner <= containers.Length)
            {
                var container = containers[owner - 1];
                Vector2 constrained;
                if (container.TryConstrain(
                        previousPositions[i],
                        positions[i],
                        GetDropRadius(i),
                        out constrained))
                {
                    var correction = constrained - positions[i];
                    positions[i] = constrained;
                    var correctionNormal = correction.normalized;
                    var inwardSpeed = Vector2.Dot(velocities[i], correctionNormal);
                    if (inwardSpeed < 0f)
                    {
                        velocities[i] -= correctionNormal * inwardSpeed;
                    }
                }
            }

            if (positions[i].x < -2000f
                || positions[i].x > 2000f
                || positions[i].y < -2000f
                || positions[i].y > 2000f)
            {
                totalLiquidUnits -= dropVolumes[i];
                RemoveDrop(i);
                i--;
                removed = true;
            }
        }

        ResolveDropCollisions();
        ConstrainDropsToContainers();
        ResolveDensitySwaps();
        RebuildDiagnosticArrays();
        graphicsDirty = true;
        if (removed)
        {
            graphicsDirty = true;
        }
    }

    private void ConstrainDropsToContainers()
    {
        for (var i = 0; i < count; i++)
        {
            var owner = containerAssignments[i];
            if (owner > 0 && owner <= containers.Length)
            {
                var container = containers[owner - 1];
                if (container.TryConstrain(
                        previousPositions[i],
                        positions[i],
                        GetDropRadius(i),
                        out var constrained))
                {
                    ConstrainDrop(i, constrained);
                }

                var otherContainerIndex = 1 - (owner - 1);
                if (IsSmallerContainer(otherContainerIndex, owner - 1)
                    && !IsNestedOpeningSubmerged(otherContainerIndex, owner - 1)
                    && containers[otherContainerIndex].TryConstrainOutside(
                        previousPositions[i],
                        positions[i],
                        GetDropRadius(i),
                        out constrained))
                {
                    ConstrainDrop(i, constrained);
                }
            }
        }

        for (var i = 0; i < count; i++)
        {
            UpdateDropOwner(i);
        }
    }

    private void ConstrainDrop(int index, Vector2 constrained)
    {
        var correction = constrained - positions[index];
        positions[index] = constrained;
        var correctionNormal = correction.normalized;
        var velocity = velocities[index];
        var inwardSpeed = Vector2.Dot(velocity, correctionNormal);
        if (inwardSpeed < 0f)
        {
            velocity -= correctionNormal * inwardSpeed;
        }
        var normalSpeed = Vector2.Dot(velocity, correctionNormal);
        var normalVelocity = correctionNormal * normalSpeed;
        velocities[index] = normalVelocity
            + (velocity - normalVelocity) * ContainerSurfaceTangentialRetention;
    }

    private bool IsNestedOpeningSubmerged(int destinationIndex, int sourceIndex)
    {
        var source = containers[sourceIndex];
        var destination = containers[destinationIndex];
        var opening = destination.OpeningCenter;
        return source.HasOpening
            && destination.HasOpening
            && source.Contains(opening);
    }

    private bool IsSmallerContainer(int firstIndex, int secondIndex)
    {
        return containerCapacities[firstIndex] < containerCapacities[secondIndex]
            && containers[firstIndex].Area < containers[secondIndex].Area;
    }

    private void UpdateDropOwner(int index)
    {
        var oldOwner = containerAssignments[index];
        var inFirst = containers[0].Contains(positions[index]);
        var inSecond = containers[1].Contains(positions[index]);
        var newOwner = oldOwner;

        if (inFirst && inSecond)
        {
            if (oldOwner == 1
                && IsSmallerContainer(1, 0)
                && IsNestedOpeningSubmerged(1, 0))
            {
                newOwner = 2;
            }
            else if (oldOwner == 2
                && IsSmallerContainer(0, 1)
                && IsNestedOpeningSubmerged(0, 1))
            {
                newOwner = 1;
            }
            else if (oldOwner == 0)
            {
                newOwner = IsSmallerContainer(0, 1) ? (byte)1 : (byte)2;
            }
        }
        else if (oldOwner == 1 && inSecond)
        {
            newOwner = 2;
        }
        else if (oldOwner == 2 && inFirst)
        {
            newOwner = 1;
        }
        else if (oldOwner == 1
            && containers[0].OpeningFacesDown
            && (containers[0].IsNearOpening(previousPositions[index], GetDropRadius(index) * 2f)
                || containers[0].IsNearOpening(positions[index], GetDropRadius(index) * 2f)))
        {
            newOwner = 0;
        }
        else if (oldOwner == 2
            && containers[1].OpeningFacesDown
            && (containers[1].IsNearOpening(previousPositions[index], GetDropRadius(index) * 2f)
                || containers[1].IsNearOpening(positions[index], GetDropRadius(index) * 2f)))
        {
            newOwner = 0;
        }
        else if (oldOwner == 0)
        {
            if (inFirst)
            {
                newOwner = 1;
            }
            else if (inSecond)
            {
                newOwner = 2;
            }
        }

        if (newOwner == oldOwner)
        {
            return;
        }

        containerAssignments[index] = newOwner;
        drops[index].Owner = newOwner;
        if (newOwner > 0)
        {
            containerInflowTotals[newOwner - 1] += GetDropLiquidAmount(index);
        }
    }

    private float GetDropRadius(int index)
    {
        var assignment = containerAssignments[index];
        var multiplier = assignment > 0 && assignment <= containerDropRadiusMultipliers.Length
            ? containerDropRadiusMultipliers[assignment - 1]
            : 1f;
        return dropRadius * Mathf.Sqrt(Mathf.Max(1, dropVolumes[index])) * multiplier;
    }

    private void ResolveDropCollisions()
    {
        for (var i = 0; i < count; i++)
        {
            for (var j = i + 1; j < count; j++)
            {
                var minimumDistance = GetDropRadius(i) + GetDropRadius(j);
                var minimumDistanceSquared = minimumDistance * minimumDistance;
                var relativeStart = previousPositions[j] - previousPositions[i];
                var relativeEnd = positions[j] - positions[i];
                var relativeTravel = relativeEnd - relativeStart;
                var travelSquared = relativeTravel.sqrMagnitude;
                var impactTime = travelSquared > 0f
                    ? Mathf.Clamp01(-Vector2.Dot(relativeStart, relativeTravel) / travelSquared)
                    : 1f;
                var closestRelativePosition = relativeStart + relativeTravel * impactTime;
                if (closestRelativePosition.sqrMagnitude > minimumDistanceSquared)
                {
                    continue;
                }

                var relative = velocities[j] - velocities[i];
                var normal = closestRelativePosition.sqrMagnitude > 0.0001f
                    ? closestRelativePosition.normalized
                    : (relative.sqrMagnitude > 0.0001f ? -relative.normalized : Vector2.right);

                if (relative.sqrMagnitude >= highSpeedCollisionSpeedThresholdSquared)
                {
                    highSpeedCollisionCounts[highSpeedCollisionIndex]++;
                    if (HighSpeedDropCollisionDetected != null)
                    {
                        HighSpeedDropCollisionDetected(
                            Mathf.Min(Mathf.Sqrt(relative.sqrMagnitude), MaximumReportedCollisionSpeed));
                    }
                }

                var endDistanceSquared = relativeEnd.sqrMagnitude;
                if (endDistanceSquared < minimumDistanceSquared)
                {
                    var endNormal = endDistanceSquared > 0.0001f
                        ? relativeEnd.normalized
                        : normal;
                    var overlap = minimumDistance - Mathf.Sqrt(endDistanceSquared);
                    positions[i] -= endNormal * (overlap * 0.5f);
                    positions[j] += endNormal * (overlap * 0.5f);
                }
                else if (impactTime < 1f)
                {
                    positions[i] = Vector2.Lerp(previousPositions[i], positions[i], impactTime);
                    positions[j] = Vector2.Lerp(previousPositions[j], positions[j], impactTime);
                    positions[i] -= normal * (minimumDistance * 0.5f);
                    positions[j] += normal * (minimumDistance * 0.5f);
                }

                var normalSpeed = Vector2.Dot(relative, normal);
                if (normalSpeed < 0f)
                {
                    velocities[i] -= normal * Vector2.Dot(velocities[i], normal);
                    velocities[j] -= normal * Vector2.Dot(velocities[j], normal);
                }

                var tangentialVelocity = relative - normal * normalSpeed;
                var tangentialChange = tangentialVelocity
                    * ((1f - DropCollisionTangentialRetention) * 0.5f);
                velocities[i] += tangentialChange;
                velocities[j] -= tangentialChange;
            }
        }
    }

    private void ResolveDensitySwaps()
    {
        var swaps = 0;
        for (var i = 0; i < count && swaps < maximumDensitySwapPairsPerStep; i++)
        {
            for (var j = i + 1; j < count && swaps < maximumDensitySwapPairsPerStep; j++)
            {
                if (containerAssignments[i] != containerAssignments[j])
                {
                    continue;
                }
                var firstDensity = GetDropDensity(i);
                var secondDensity = GetDropDensity(j);
                if (Mathf.Abs(firstDensity - secondDensity) < 0.01f)
                {
                    continue;
                }
                var distance = (positions[i] - positions[j]).sqrMagnitude;
                if (distance > 16f * dropRadius * dropRadius)
                {
                    continue;
                }
                var denserIsFirst = firstDensity > secondDensity;
                var denserPosition = denserIsFirst ? positions[i] : positions[j];
                var lighterPosition = denserIsFirst ? positions[j] : positions[i];
                if (denserPosition.y <= lighterPosition.y)
                {
                    continue;
                }

                if (denserIsFirst)
                {
                    var exchange = positions[i];
                    positions[i] = positions[j];
                    positions[j] = exchange;
                }
                else
                {
                    var exchange = positions[i];
                    positions[i] = positions[j];
                    positions[j] = exchange;
                }
                if (DensitySwapStarted != null)
                {
                    var effectiveSpeed = densitySwapMaximumSpeed
                        * GetDropRadius(i) / (DefaultDropRadiusTenths / 10f);
                    DensitySwapStarted(dropIds[i], dropIds[j], effectiveSpeed);
                }
                swaps++;
            }
        }
        activeDensitySwapCount = swaps;
    }

    private float GetDropDensity(int index)
    {
        if (index < 0 || index >= count)
        {
            return 1f;
        }
        var head = dropUnitHeads[index];
        if (head >= 0 && head < units.Count)
        {
            var type = units[head].TypeIndex;
            if (type >= 0)
            {
                return liquidDensities[type];
            }
        }
        return 1f;
    }

    private void RemoveDrop(int index)
    {
        drops.RemoveAt(index);
        count--;
        for (var i = index; i < count; i++)
        {
            positions[i] = positions[i + 1];
            previousPositions[i] = previousPositions[i + 1];
            velocities[i] = velocities[i + 1];
            dropIds[i] = dropIds[i + 1];
            dropVolumes[i] = dropVolumes[i + 1];
            containerAssignments[i] = containerAssignments[i + 1];
            dropColors[i] = dropColors[i + 1];
            dropUnitHeads[i] = dropUnitHeads[i + 1];
            dropUnitTails[i] = dropUnitTails[i + 1];
        }
    }

    private void RebuildDiagnosticArrays()
    {
        activeDropCount = count;
        for (var i = 0; i < count; i++)
        {
            positions[i] = positions[i];
            previousPositions[i] = previousPositions[i];
            velocities[i] = velocities[i];
        }
    }
}
