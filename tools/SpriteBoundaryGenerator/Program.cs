using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace SpriteBoundaryGenerator;

internal static class Program
{
    private const byte MinimumVisibleAlpha = 32;
    private const float WallWidthScanStep = 0.25f;
    private const float MaximumWallWidthScanDistance = 8f;
    private const float DiagonalCost = 1.41421356f;
    private static readonly Dictionary<string, string> PreferredBoundaryNames =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["bowlofcereal"] = "soup",
            ["liquidcentrifuge"] = "makeshiftlrd"
        };

    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "--edit")
        {
            var editSpriteDirectory = Path.GetFullPath(args[1]);
            var editDefinitionDirectory = Path.GetFullPath(args[2]);
            if (!Directory.Exists(editSpriteDirectory))
            {
                Console.Error.WriteLine($"Sprite directory not found: {editSpriteDirectory}");
                return 2;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new BoundaryEditorForm(editSpriteDirectory, editDefinitionDirectory));
            return 0;
        }

        if (args.Length < 2 || args.Length > 3)
        {
            Console.Error.WriteLine(
                "Usage: SpriteBoundaryGenerator <sprite-directory> <generated-csharp-file> "
                + "[<definition-directory>]");
            Console.Error.WriteLine(
                "       SpriteBoundaryGenerator --edit <sprite-directory> <definition-directory>");
            return 2;
        }

        var spriteDirectory = Path.GetFullPath(args[0]);
        var outputPath = Path.GetFullPath(args[1]);
        var definitionDirectory = args.Length == 3
            ? Path.GetFullPath(args[2])
            : Path.Combine(spriteDirectory, "boundaries");
        if (!Directory.Exists(spriteDirectory))
        {
            Console.Error.WriteLine($"Sprite directory not found: {spriteDirectory}");
            return 2;
        }

        try
        {
            var spritePaths = Directory.GetFiles(spriteDirectory, "*.png")
                .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
                .ToArray();
            var canonicalSpriteNames = BuildCanonicalSpriteNames(spritePaths);
            var sprites = spritePaths
                .Select(path => Generate(path, definitionDirectory, canonicalSpriteNames))
                .ToArray();
            if (sprites.Length == 0)
            {
                throw new InvalidDataException($"No PNG sprites found in '{spriteDirectory}'.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            var catalog = WriteCatalog(sprites).Replace("\r\n", "\n");
            File.WriteAllText(outputPath, catalog, new UTF8Encoding(false));
            Console.WriteLine(
                $"Generated boundaries for {sprites.Length} sprites: {outputPath}");
            foreach (var sprite in sprites)
            {
                Console.WriteLine(
                    $"  {sprite.Name}: opening={(sprite.HasOpening ? "yes" : "no")}, "
                    + $"center-wall points={sprite.Centerline.Length}");
            }

            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception);
            return 1;
        }
    }

    private static SpriteBoundary Generate(string path)
    {
        using var bitmap = new Bitmap(path);
        var bounds = GetVisibleBounds(bitmap);
        if (bounds.Width == 0 || bounds.Height == 0)
        {
            throw new InvalidDataException($"Sprite contains no visible pixels: {path}");
        }

        var width = bounds.Width;
        var height = bounds.Height;
        var pivot = new Vec2(width * 0.5f, height * 0.5f);
        var opaque = new bool[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                opaque[y * width + x] =
                    bitmap.GetPixel(bounds.X + x, bounds.Bottom - 1 - y).A >= MinimumVisibleAlpha;
            }
        }

        var name = Path.GetFileNameWithoutExtension(path);
        if (!TryFindOpening(opaque, width, height, pivot, out var opening, out var openingWidth))
        {
            return new SpriteBoundary(
                name,
                false,
                Vec2.Zero,
                0f,
                Array.Empty<Vec2>(),
                Array.Empty<Vec2[]>());
        }

        if (!TryFindCenterline(
                opaque,
                width,
                height,
                pivot,
                opening,
                openingWidth,
                out var centerline))
        {
            return new SpriteBoundary(
                name,
                true,
                opening,
                openingWidth,
                Array.Empty<Vec2>(),
                Array.Empty<Vec2[]>());
        }

        return new SpriteBoundary(
            name,
            true,
            opening,
            openingWidth,
            centerline,
            Array.Empty<Vec2[]>());
    }

    private static SpriteBoundary Generate(
        string path,
        string definitionDirectory,
        IReadOnlyDictionary<string, string> canonicalSpriteNames)
    {
        var automatic = Generate(path);
        var canonicalName = canonicalSpriteNames[automatic.Name];
        var definitionPath = Path.Combine(definitionDirectory, canonicalName + ".json");
        if (!File.Exists(definitionPath))
        {
            definitionPath = canonicalSpriteNames
                .Where(sprite => string.Equals(
                    sprite.Value,
                    canonicalName,
                    StringComparison.OrdinalIgnoreCase))
                .OrderBy(sprite => sprite.Key, StringComparer.OrdinalIgnoreCase)
                .Select(sprite => Path.Combine(definitionDirectory, sprite.Key + ".json"))
                .FirstOrDefault(File.Exists);
        }

        if (!File.Exists(definitionPath))
        {
            return automatic;
        }

        var definition = BoundaryDocument.Load(definitionPath);
        using var bitmap = new Bitmap(path);
        if (definition.ImageWidth != bitmap.Width || definition.ImageHeight != bitmap.Height)
        {
            throw new InvalidDataException(
                $"Boundary file '{definitionPath}' was authored for a "
                + $"{definition.ImageWidth}x{definition.ImageHeight} sprite, but the sprite is "
                + $"{bitmap.Width}x{bitmap.Height}. Reopen and save it in the boundary editor.");
        }

        var bounds = GetVisibleBounds(bitmap);
        definition.Validate(definitionPath);
        var points = definition.Points
            .Select(point => ToLocal(point.X, point.Y, bounds))
            .ToArray();
        var innerWalls = definition.InnerWalls
            .Select(wall => wall
                .Select(point => ToLocal(point.X, point.Y, bounds))
                .ToArray())
            .ToArray();
        var opening = ToLocal(definition.OpeningX, definition.OpeningY, bounds);
        definition.SynchronizeOpeningEndpoints();
        points = definition.Points
            .Select(point => ToLocal(point.X, point.Y, bounds))
            .ToArray();
        return new SpriteBoundary(
            automatic.Name,
            definition.HasOpening,
            opening,
            definition.OpeningWidth,
            points,
            innerWalls);
    }

    internal static Dictionary<string, string> BuildCanonicalSpriteNames(string[] spritePaths)
    {
        var canonicalNamesByHash = new Dictionary<string, string>(StringComparer.Ordinal);
        var spriteNamesByHash = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var canonicalNameBySprite = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);
        using var sha256 = SHA256.Create();
        foreach (var spritePath in spritePaths.OrderBy(
                     Path.GetFileName,
                     StringComparer.OrdinalIgnoreCase))
        {
            var spriteName = Path.GetFileNameWithoutExtension(spritePath);
            using var stream = File.OpenRead(spritePath);
            var hash = Convert.ToBase64String(sha256.ComputeHash(stream));
            if (!canonicalNamesByHash.TryGetValue(hash, out var canonicalName))
            {
                canonicalName = spriteName;
                canonicalNamesByHash.Add(hash, canonicalName);
                spriteNamesByHash.Add(hash, new List<string>());
            }

            spriteNamesByHash[hash].Add(spriteName);
        }

        foreach (var group in spriteNamesByHash)
        {
            var sharedBoundaryName = canonicalNamesByHash[group.Key];
            if (PreferredBoundaryNames.TryGetValue(sharedBoundaryName, out var preferredName)
                && group.Value.Contains(preferredName, StringComparer.OrdinalIgnoreCase))
            {
                sharedBoundaryName = preferredName;
            }

            foreach (var spriteName in group.Value)
            {
                canonicalNameBySprite.Add(spriteName, sharedBoundaryName);
            }
        }

        return canonicalNameBySprite;
    }

    internal static BoundaryDocument CreateEditorDocument(string spritePath)
    {
        var boundary = Generate(spritePath);
        using var bitmap = new Bitmap(spritePath);
        var bounds = GetVisibleBounds(bitmap);
        return new BoundaryDocument
        {
            ImageWidth = bitmap.Width,
            ImageHeight = bitmap.Height,
            HasOpening = boundary.HasOpening,
            OpeningX = bounds.X + bounds.Width * 0.5f + boundary.Opening.X,
            OpeningY = bounds.Y + bounds.Height * 0.5f - boundary.Opening.Y,
            OpeningWidth = boundary.OpeningWidth,
            Points = boundary.Centerline
                .Select(point => ToImage(point, bounds))
                .ToArray(),
            InnerWalls = boundary.InnerWalls
                .Select(wall => wall.Select(point => ToImage(point, bounds)).ToArray())
                .ToArray()
        };
    }

    private static Vec2 ToLocal(float imageX, float imageY, Rectangle visibleBounds)
    {
        return new Vec2(
            imageX - visibleBounds.X - visibleBounds.Width * 0.5f,
            visibleBounds.Y + visibleBounds.Height * 0.5f - imageY);
    }

    private static BoundaryPoint ToImage(Vec2 point, Rectangle visibleBounds)
    {
        return new BoundaryPoint
        {
            X = visibleBounds.X + visibleBounds.Width * 0.5f + point.X,
            Y = visibleBounds.Y + visibleBounds.Height * 0.5f - point.Y
        };
    }

    private static Rectangle GetVisibleBounds(Bitmap bitmap)
    {
        var minimumX = bitmap.Width;
        var minimumY = bitmap.Height;
        var maximumX = -1;
        var maximumY = -1;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).A < MinimumVisibleAlpha)
                {
                    continue;
                }

                minimumX = Math.Min(minimumX, x);
                minimumY = Math.Min(minimumY, y);
                maximumX = Math.Max(maximumX, x);
                maximumY = Math.Max(maximumY, y);
            }
        }

        return maximumX < minimumX || maximumY < minimumY
            ? Rectangle.Empty
            : Rectangle.FromLTRB(minimumX, minimumY, maximumX + 1, maximumY + 1);
    }

    private static bool TryFindOpening(
        bool[] opaque,
        int width,
        int height,
        Vec2 pivot,
        out Vec2 opening,
        out float openingWidth)
    {
        opening = Vec2.Zero;
        openingWidth = 0f;
        var runs = new List<AlphaRun>();
        var stableRuns = new List<AlphaRun>();
        var searchBottom = Math.Max(0, height - (int)Math.Ceiling(height * 0.4f));
        var minimumGap = (int)Math.Ceiling(width * 0.1f);
        var tolerance = Math.Max(3f, width * 0.06f);
        for (var y = height - 1; y >= searchBottom; y--)
        {
            FindRuns(opaque, width, y, runs);
            for (var leftIndex = 0; leftIndex < runs.Count; leftIndex++)
            {
                for (var rightIndex = leftIndex + 1; rightIndex < runs.Count; rightIndex++)
                {
                    var left = runs[leftIndex];
                    var right = runs[rightIndex];
                    if (right.Start - left.End - 1 < minimumGap
                        || !IsStablePair(
                            opaque,
                            width,
                            height,
                            y,
                            left,
                            right,
                            minimumGap,
                            tolerance,
                            stableRuns))
                    {
                        continue;
                    }

                    openingWidth = right.Start - left.End - 1;
                    opening = new Vec2(
                        (left.End + right.Start) * 0.5f - pivot.X,
                        y + 0.5f - pivot.Y);
                    return openingWidth > 0f;
                }
            }
        }

        return false;
    }

    private static void FindRuns(bool[] opaque, int width, int y, List<AlphaRun> runs)
    {
        runs.Clear();
        var runStart = -1;
        var rowStart = y * width;
        for (var x = 0; x < width; x++)
        {
            if (opaque[rowStart + x] && runStart < 0)
            {
                runStart = x;
            }
            else if (!opaque[rowStart + x] && runStart >= 0)
            {
                runs.Add(new AlphaRun(runStart, x - 1));
                runStart = -1;
            }
        }

        if (runStart >= 0)
        {
            runs.Add(new AlphaRun(runStart, width - 1));
        }
    }

    private static bool IsStablePair(
        bool[] opaque,
        int width,
        int height,
        int y,
        AlphaRun left,
        AlphaRun right,
        int minimumGap,
        float tolerance,
        List<AlphaRun> runs)
    {
        var leftCenter = (left.Start + left.End) * 0.5f;
        var rightCenter = (right.Start + right.End) * 0.5f;
        for (var offset = 1; offset <= 3; offset++)
        {
            var row = y - offset;
            if (row < 0 || row >= height)
            {
                return false;
            }

            FindRuns(opaque, width, row, runs);
            var foundLeft = false;
            var foundRight = false;
            var leftRun = default(AlphaRun);
            var rightRun = default(AlphaRun);
            foreach (var run in runs)
            {
                var center = (run.Start + run.End) * 0.5f;
                if (Math.Abs(center - leftCenter) <= tolerance)
                {
                    leftRun = run;
                    foundLeft = true;
                }

                if (Math.Abs(center - rightCenter) <= tolerance)
                {
                    rightRun = run;
                    foundRight = true;
                }
            }

            if (!foundLeft || !foundRight || rightRun.Start - leftRun.End - 1 < minimumGap)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryFindCenterline(
        bool[] opaque,
        int width,
        int height,
        Vec2 pivot,
        Vec2 opening,
        float openingWidth,
        out Vec2[] centerline)
    {
        centerline = Array.Empty<Vec2>();
        var leftOpening = opening - new Vec2(openingWidth * 0.5f, 0f);
        var rightOpening = opening + new Vec2(openingWidth * 0.5f, 0f);
        var start = FindNearestOpaquePixel(opaque, width, height, leftOpening + pivot);
        var end = FindNearestOpaquePixel(opaque, width, height, rightOpening + pivot);
        if (start < 0
            || end < 0
            || !TryFindPixelPath(opaque, width, height, start, end, out var pixelPath))
        {
            return false;
        }

        var rawPoints = new List<Vec2>(pixelPath.Count + 2) { leftOpening };
        for (var index = 0; index < pixelPath.Count; index++)
        {
            var pixel = pixelPath[index];
            var center = PixelCenter(pixel, width);
            if (index > 0 && index < pixelPath.Count - 1)
            {
                var tangent = PixelCenter(pixelPath[index + 1], width)
                    - PixelCenter(pixelPath[index - 1], width);
                if (tangent.LengthSquared > 0.000001f)
                {
                    var normal = new Vec2(-tangent.Y, tangent.X).Normalized;
                    var positiveWidth = DistanceToVisibleEdge(opaque, width, height, center, normal);
                    var negativeWidth = DistanceToVisibleEdge(opaque, width, height, center, -normal);
                    center += normal * ((positiveWidth - negativeWidth) * 0.5f);
                }
            }

            rawPoints.Add(center - pivot);
        }

        rawPoints.Add(rightOpening);
        var tolerance = Math.Max(1f, width * 0.012f);
        centerline = SimplifyToMinimumSegments(rawPoints, tolerance);
        return centerline.Length >= 2;
    }

    private static float DistanceToVisibleEdge(
        bool[] opaque,
        int width,
        int height,
        Vec2 center,
        Vec2 direction)
    {
        var lastVisibleDistance = 0f;
        for (var distance = WallWidthScanStep;
             distance <= MaximumWallWidthScanDistance;
             distance += WallWidthScanStep)
        {
            var sample = center + direction * distance;
            var x = (int)Math.Floor(sample.X);
            var y = (int)Math.Floor(sample.Y);
            if (x < 0 || x >= width || y < 0 || y >= height || !opaque[y * width + x])
            {
                return (lastVisibleDistance + distance) * 0.5f;
            }

            lastVisibleDistance = distance;
        }

        return lastVisibleDistance;
    }

    private static Vec2[] SimplifyToMinimumSegments(List<Vec2> points, float tolerance)
    {
        if (points.Count <= 2)
        {
            return points.ToArray();
        }

        var segmentCounts = Enumerable.Repeat(int.MaxValue, points.Count).ToArray();
        var parents = Enumerable.Repeat(-1, points.Count).ToArray();
        segmentCounts[0] = 0;
        var toleranceSquared = tolerance * tolerance;
        for (var end = 1; end < points.Count; end++)
        {
            for (var start = 0; start < end; start++)
            {
                if (segmentCounts[start] == int.MaxValue
                    || segmentCounts[start] + 1 >= segmentCounts[end]
                    || !CanReplaceWithSegment(points, start, end, toleranceSquared))
                {
                    continue;
                }

                segmentCounts[end] = segmentCounts[start] + 1;
                parents[end] = start;
            }
        }

        var result = new List<Vec2>();
        for (var index = points.Count - 1; index >= 0; index = parents[index])
        {
            result.Add(points[index]);
            if (index == 0)
            {
                break;
            }
        }

        result.Reverse();
        return result.ToArray();
    }

    private static bool CanReplaceWithSegment(
        List<Vec2> points,
        int start,
        int end,
        float toleranceSquared)
    {
        for (var index = start + 1; index < end; index++)
        {
            if (DistanceToSegmentSquared(points[index], points[start], points[end]) > toleranceSquared)
            {
                return false;
            }
        }

        return true;
    }

    private static float DistanceToSegmentSquared(Vec2 point, Vec2 start, Vec2 end)
    {
        var segment = end - start;
        if (segment.LengthSquared <= 0.000001f)
        {
            return (point - start).LengthSquared;
        }

        var along = Math.Max(0f, Math.Min(
            1f,
            Vec2.Dot(point - start, segment) / segment.LengthSquared));
        return (point - (start + segment * along)).LengthSquared;
    }

    private static int FindNearestOpaquePixel(bool[] opaque, int width, int height, Vec2 point)
    {
        var nearest = -1;
        var nearestDistance = float.PositiveInfinity;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * width + x;
                if (!opaque[index])
                {
                    continue;
                }

                var distance = (new Vec2(x + 0.5f, y + 0.5f) - point).LengthSquared;
                if (distance < nearestDistance)
                {
                    nearest = index;
                    nearestDistance = distance;
                }
            }
        }

        return nearest;
    }

    private static bool TryFindPixelPath(
        bool[] opaque,
        int width,
        int height,
        int start,
        int end,
        out List<int> path)
    {
        path = null!;
        var distances = Enumerable.Repeat(float.PositiveInfinity, opaque.Length).ToArray();
        var parents = Enumerable.Repeat(-1, opaque.Length).ToArray();
        var closed = new bool[opaque.Length];
        var frontier = new MinPriorityQueue();
        distances[start] = 0f;
        frontier.Enqueue(start, PixelDistance(start, end, width));
        while (frontier.Count > 0)
        {
            var current = frontier.Dequeue();
            if (closed[current])
            {
                continue;
            }

            if (current == end)
            {
                path = new List<int>();
                for (var pixel = end; pixel >= 0; pixel = parents[pixel])
                {
                    path.Add(pixel);
                    if (pixel == start)
                    {
                        path.Reverse();
                        return true;
                    }
                }

                return false;
            }

            closed[current] = true;
            var currentX = current % width;
            var currentY = current / width;
            for (var offsetY = -1; offsetY <= 1; offsetY++)
            {
                var nextY = currentY + offsetY;
                if (nextY < 0 || nextY >= height)
                {
                    continue;
                }

                for (var offsetX = -1; offsetX <= 1; offsetX++)
                {
                    if (offsetX == 0 && offsetY == 0)
                    {
                        continue;
                    }

                    var nextX = currentX + offsetX;
                    if (nextX < 0 || nextX >= width)
                    {
                        continue;
                    }

                    var next = nextY * width + nextX;
                    if (!opaque[next] || closed[next])
                    {
                        continue;
                    }

                    var stepCost = offsetX != 0 && offsetY != 0 ? DiagonalCost : 1f;
                    var candidateDistance = distances[current] + stepCost;
                    if (candidateDistance >= distances[next])
                    {
                        continue;
                    }

                    distances[next] = candidateDistance;
                    parents[next] = current;
                    frontier.Enqueue(next, candidateDistance + PixelDistance(next, end, width));
                }
            }
        }

        return false;
    }

    private static float PixelDistance(int first, int second, int width)
    {
        var deltaX = first % width - second % width;
        var deltaY = first / width - second / width;
        return (float)Math.Sqrt(deltaX * deltaX + deltaY * deltaY);
    }

    private static Vec2 PixelCenter(int index, int width)
    {
        return new Vec2(index % width + 0.5f, index / width + 0.5f);
    }

    private static string WriteCatalog(SpriteBoundary[] sprites)
    {
        var builder = new StringBuilder();
        builder.AppendLine("// <auto-generated />");
        builder.AppendLine("using System.Collections.Generic;");
        builder.AppendLine("using UnityEngine;");
        builder.AppendLine();
        builder.AppendLine("namespace RealisticLiquidTransfer;");
        builder.AppendLine();
        builder.AppendLine("internal static class GeneratedContainerBoundaryCatalog");
        builder.AppendLine("{");
        builder.AppendLine("    private static readonly Dictionary<string, ContainerBoundaryData> Boundaries =");
        builder.AppendLine("        new Dictionary<string, ContainerBoundaryData>(System.StringComparer.OrdinalIgnoreCase)");
        builder.AppendLine("        {");
        foreach (var sprite in sprites)
        {
            builder.Append("            [")
                .Append(ToLiteral(sprite.Name))
                .Append("] = new ContainerBoundaryData(")
                .Append(sprite.HasOpening ? "true" : "false")
                .Append(", ")
                .Append(Format(sprite.Opening.X))
                .Append("f, ")
                .Append(Format(sprite.Opening.Y))
                .Append("f, ")
                .Append(Format(sprite.OpeningWidth))
                .Append("f, ")
                .Append(FormatPoints(sprite.Centerline))
                .Append(", ")
                .Append(FormatWallArrays(sprite.InnerWalls))
                .AppendLine("),");
        }

        builder.AppendLine("        };");
        builder.AppendLine();
        builder.AppendLine("    internal static bool TryGet(string spriteName, out ContainerBoundaryData boundary)");
        builder.AppendLine("    {");
        builder.AppendLine("        return Boundaries.TryGetValue(spriteName, out boundary);");
        builder.AppendLine("    }");
        builder.AppendLine("}");
        return builder.ToString();
    }

    private static string FormatPoints(Vec2[] points)
    {
        return "new Vector2[] { "
            + string.Join(", ", points.Select(point =>
                $"new Vector2({Format(point.X)}f, {Format(point.Y)}f)"))
            + " }";
    }

    private static string FormatWallArrays(Vec2[][] walls)
    {
        return "new Vector2[][] { "
            + string.Join(", ", walls.Select(FormatPoints))
            + " }";
    }

    private static string Format(float value)
    {
        if (Math.Abs(value) < 0.0000005f)
        {
            value = 0f;
        }

        return value.ToString("R", CultureInfo.InvariantCulture);
    }

    private static string ToLiteral(string value)
    {
        return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
    }

    private readonly struct SpriteBoundary
    {
        internal SpriteBoundary(
            string name,
            bool hasOpening,
            Vec2 opening,
            float openingWidth,
            Vec2[] centerline,
            Vec2[][] innerWalls)
        {
            Name = name;
            HasOpening = hasOpening;
            Opening = opening;
            OpeningWidth = openingWidth;
            Centerline = centerline;
            InnerWalls = innerWalls;
        }

        internal string Name { get; }
        internal bool HasOpening { get; }
        internal Vec2 Opening { get; }
        internal float OpeningWidth { get; }
        internal Vec2[] Centerline { get; }
        internal Vec2[][] InnerWalls { get; }
    }

    private readonly struct AlphaRun
    {
        internal AlphaRun(int start, int end)
        {
            Start = start;
            End = end;
        }

        internal int Start { get; }
        internal int End { get; }
    }

    private sealed class MinPriorityQueue
    {
        private readonly List<QueueEntry> entries = new List<QueueEntry>();

        internal int Count => entries.Count;

        internal void Enqueue(int pixel, float priority)
        {
            var index = entries.Count;
            entries.Add(new QueueEntry(pixel, priority));
            while (index > 0)
            {
                var parent = (index - 1) / 2;
                if (entries[parent].Priority <= priority)
                {
                    break;
                }

                entries[index] = entries[parent];
                index = parent;
            }

            entries[index] = new QueueEntry(pixel, priority);
        }

        internal int Dequeue()
        {
            var result = entries[0].Pixel;
            var last = entries[entries.Count - 1];
            entries.RemoveAt(entries.Count - 1);
            if (entries.Count == 0)
            {
                return result;
            }

            var index = 0;
            while (true)
            {
                var left = index * 2 + 1;
                if (left >= entries.Count)
                {
                    break;
                }

                var right = left + 1;
                var child = right < entries.Count && entries[right].Priority < entries[left].Priority
                    ? right
                    : left;
                if (entries[child].Priority >= last.Priority)
                {
                    break;
                }

                entries[index] = entries[child];
                index = child;
            }

            entries[index] = last;
            return result;
        }

        private readonly struct QueueEntry
        {
            internal QueueEntry(int pixel, float priority)
            {
                Pixel = pixel;
                Priority = priority;
            }

            internal int Pixel { get; }
            internal float Priority { get; }
        }
    }

    private readonly struct Vec2
    {
        internal Vec2(float x, float y)
        {
            X = x;
            Y = y;
        }

        internal static Vec2 Zero => new Vec2(0f, 0f);
        internal float X { get; }
        internal float Y { get; }
        internal float LengthSquared => X * X + Y * Y;
        internal Vec2 Normalized
        {
            get
            {
                var length = (float)Math.Sqrt(LengthSquared);
                return length > 0.000001f ? this * (1f / length) : Zero;
            }
        }

        internal static float Dot(Vec2 first, Vec2 second)
        {
            return first.X * second.X + first.Y * second.Y;
        }

        public static Vec2 operator +(Vec2 first, Vec2 second)
        {
            return new Vec2(first.X + second.X, first.Y + second.Y);
        }

        public static Vec2 operator -(Vec2 first, Vec2 second)
        {
            return new Vec2(first.X - second.X, first.Y - second.Y);
        }

        public static Vec2 operator -(Vec2 value)
        {
            return new Vec2(-value.X, -value.Y);
        }

        public static Vec2 operator *(Vec2 value, float scalar)
        {
            return new Vec2(value.X * scalar, value.Y * scalar);
        }
    }
}
