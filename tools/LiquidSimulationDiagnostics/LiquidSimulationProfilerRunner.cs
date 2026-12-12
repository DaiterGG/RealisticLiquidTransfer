using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

namespace RealisticLiquidTransfer
{
    public static class LiquidSimulationProfilerRunner
    {
        private const int DropCount = 200;
        private const int LiquidUnitCount = DropCount * 2;
        private const int UpdatesPerSecond = 60;
        private const int DefaultSimulationDurationSeconds = 1;
        private const int MaximumSimulationDurationSeconds = 60;
        private const float WaterBottleCapacity = 500f;
        private const float BottleLiquidAmount = LiquidUnitCount;
        private const float BottleMoveDistance = 40f;
        private const byte MinimumVisibleAlpha = 32;

        public static void Run()
        {
            GameObject canvasObject = null;
            GameObject screenObject = null;
            GameObject rootObject = null;
            var exitCode = 0;
            try
            {
                var repositoryRoot = GetArgument("-repositoryRoot");
                var diagnosticLogPath = GetArgument("-diagnosticLog");
                var profilePath = GetArgument("-profileCapture");
                var durationArgument = GetArgument("-durationSeconds");
                var bottleMoveDistanceArgument = GetArgument("-bottleMoveDistance");
                if (string.IsNullOrWhiteSpace(repositoryRoot)
                    || string.IsNullOrWhiteSpace(diagnosticLogPath)
                    || string.IsNullOrWhiteSpace(profilePath))
                {
                    throw new ArgumentException(
                        "Expected -repositoryRoot, -diagnosticLog, and -profileCapture arguments.");
                }

                var durationSeconds = DefaultSimulationDurationSeconds;
                if (!string.IsNullOrWhiteSpace(durationArgument)
                    && (!int.TryParse(durationArgument, out durationSeconds)
                        || durationSeconds < 1
                        || durationSeconds > MaximumSimulationDurationSeconds))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(durationArgument),
                        $"Duration must be between 1 and {MaximumSimulationDurationSeconds} seconds.");
                }

                var bottleMoveDistance = BottleMoveDistance;
                if (!string.IsNullOrWhiteSpace(bottleMoveDistanceArgument)
                    && (!float.TryParse(
                            bottleMoveDistanceArgument,
                            NumberStyles.Float,
                            CultureInfo.InvariantCulture,
                            out bottleMoveDistance)
                        || bottleMoveDistance <= 0f
                        || float.IsNaN(bottleMoveDistance)
                        || float.IsInfinity(bottleMoveDistance)))
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(bottleMoveDistanceArgument),
                        "Bottle movement distance must be a finite positive number.");
                }

                var emptyBottle = HasArgument("-emptyBottle");
                var expectedDropCount = emptyBottle ? 0 : DropCount;
                var expectedLiquidUnits = expectedDropCount * 2;
                var expectedBottleAmount = emptyBottle ? 0f : BottleLiquidAmount;
                if (!GeneratedContainerBoundaryCatalog.TryGet("coffee", out var receiverBoundary)
                    || !GeneratedContainerBoundaryCatalog.TryGet("waterbottle", out var bottleBoundary)
                    || !receiverBoundary.HasOpening
                    || !bottleBoundary.HasOpening)
                {
                    throw new InvalidOperationException("Coffee or water-bottle boundaries are unavailable.");
                }

                var receiverArea = EstimateArea(receiverBoundary.WallCenterlinePoints);
                var bottleArea = EstimateArea(bottleBoundary.WallCenterlinePoints);
                if (receiverArea <= 0d || bottleArea <= 0d)
                {
                    throw new InvalidOperationException("Could not calculate container boundary areas.");
                }

                var viewportSize = new Vector2(1920f, 1080f);
                canvasObject = new GameObject("LiquidProfilerCanvas", typeof(RectTransform));
                var canvasRoot = canvasObject.GetComponent<RectTransform>();
                ConfigureRect(canvasRoot, null, viewportSize, Vector2.zero);

                screenObject = new GameObject("LiquidProfilerScreen", typeof(RectTransform));
                var screen = screenObject.GetComponent<RectTransform>();
                ConfigureRect(screen, canvasRoot, viewportSize, Vector2.zero);

                rootObject = new GameObject("LiquidProfilerRoot", typeof(RectTransform));
                var root = rootObject.GetComponent<RectTransform>();
                ConfigureRect(root, screen, viewportSize, Vector2.zero);

                var receiverSize = LoadVisibleSpriteSize(
                    Path.Combine(repositoryRoot, "resources", "sprites", "containers", "coffee.png"));
                var bottleSize = LoadVisibleSpriteSize(
                    Path.Combine(repositoryRoot, "resources", "sprites", "containers", "waterbottle.png"));
                var receiver = CreateContainer(root, "EmptyCoffeeReceiver", receiverSize);
                var bottle = CreateContainer(root, "WaterBottle", bottleSize);
                var moveBottleLeft = HasArgument("-moveBottle");

                if (!LiquidContainerLayout.TryGetAreaScaledScale(
                        250f,
                        250f,
                        receiverArea,
                        receiverArea,
                        out var receiverScale)
                    || !LiquidContainerLayout.TryGetAreaScaledScale(
                        WaterBottleCapacity,
                        250f,
                        receiverArea,
                        bottleArea,
                        out var bottleScale))
                {
                    throw new InvalidOperationException("Could not calculate container scales.");
                }

                receiver.localScale = Vector3.one * receiverScale;
                bottle.localScale = Vector3.one * bottleScale;
                LiquidContainerLayout.PositionContainersSideBySide(
                    receiver,
                    receiverBoundary.OpeningPosition,
                    bottle,
                    bottleBoundary.OpeningPosition);
                root.localScale = Vector3.one
                    * LiquidContainerLayout.GetFitScale(screen, root, receiver, bottle);

                var waterProfile = emptyBottle
                    ? Array.Empty<LiquidProfileEntry>()
                    : new[]
                    {
                        new LiquidProfileEntry(
                            "water",
                            BottleLiquidAmount,
                            new Color(0.16f, 0.5f, 0.95f))
                    };
                var simulation = new LiquidSimulation(
                    root,
                    receiver,
                    receiverBoundary.WallCenterlinePoints,
                    250f,
                    bottle,
                    bottleBoundary.WallCenterlinePoints,
                    WaterBottleCapacity,
                    0f,
                    expectedBottleAmount,
                    Array.Empty<LiquidProfileEntry>(),
                    waterProfile,
                    LiquidSimulation.DefaultPackingTenths / 100f,
                    headless: true);
                simulation.ConfigureForMinigame(false);

                var seededDrops = simulation.CaptureDropSnapshots().Length;
                var initialContainerUnits = simulation.GetInitialContainerDropCount(1);
                if (seededDrops != expectedDropCount
                    || initialContainerUnits != expectedLiquidUnits
                    || simulation.Count != expectedLiquidUnits)
                {
                    throw new InvalidOperationException(
                        $"Expected {expectedDropCount} seeded drops and "
                        + $"{expectedLiquidUnits} liquid units; "
                        + $"found {seededDrops} drops, {initialContainerUnits} initial container units, "
                        + $"and {simulation.Count} total liquid units.");
                }

                var profileDirectory = Path.GetDirectoryName(Path.GetFullPath(profilePath));
                if (!Directory.Exists(profileDirectory))
                {
                    Directory.CreateDirectory(profileDirectory);
                }

                var updateDeltaTime = 1f / UpdatesPerSecond;
                var updateCount = durationSeconds * UpdatesPerSecond;
                var initialBottlePosition = bottle.anchoredPosition;
                ProfilerDriver.deepProfiling = true;
                var profilePaths = new System.Collections.Generic.List<string>();
                for (var segmentIndex = 0; segmentIndex < durationSeconds; segmentIndex++)
                {
                    var segmentPath = GetProfileSegmentPath(
                        profilePath,
                        segmentIndex,
                        durationSeconds);
                    ProfilerDriver.enabled = true;
                    Profiler.logFile = segmentPath;
                    Profiler.enableBinaryLog = true;
                    Profiler.enabled = true;
                    if (!ProfilerDriver.deepProfiling || !Profiler.enabled)
                    {
                        throw new InvalidOperationException("Unity Deep Profile could not be enabled.");
                    }

                    var firstUpdate = segmentIndex * UpdatesPerSecond;
                    var lastUpdate = Math.Min(updateCount, firstUpdate + UpdatesPerSecond);
                    for (var update = firstUpdate; update < lastUpdate; update++)
                    {
                        if (moveBottleLeft)
                        {
                            bottle.anchoredPosition = initialBottlePosition
                                + Vector2.left
                                * (bottleMoveDistance * (update + 1f) / updateCount);
                        }

                        simulation.Tick(updateDeltaTime);
                    }

                    Profiler.enabled = false;
                    ProfilerDriver.enabled = false;
                    profilePaths.Add(segmentPath);
                }

                var remainingUnits = simulation.Count;
                var receiverAmount = simulation.GetContainerLiquidAmount(0);
                var bottleAmount = simulation.GetContainerLiquidAmount(1);
                if (remainingUnits != expectedLiquidUnits)
                {
                    throw new InvalidOperationException(
                        $"Simulation changed liquid unit count: expected {expectedLiquidUnits}, "
                        + $"found {remainingUnits}; receiver={receiverAmount:F3}ml, "
                        + $"bottle={bottleAmount:F3}ml.");
                }

                if (moveBottleLeft)
                {
                    var totalContainerAmount = receiverAmount + bottleAmount;
                    if (Mathf.Abs(totalContainerAmount - expectedBottleAmount) > 0.001f)
                    {
                        throw new InvalidOperationException(
                            $"Bottle movement changed liquid accounting: expected "
                            + $"{expectedBottleAmount:F3}ml across containers, found "
                            + $"{totalContainerAmount:F3}ml (receiver={receiverAmount:F3}ml, "
                            + $"bottle={bottleAmount:F3}ml).");
                    }

                    WriteDiagnosticLog(
                        diagnosticLogPath,
                        $"PASS: dragged the bottle {bottleMoveDistance:F1} units left over "
                        + $"{durationSeconds:F1} simulated seconds ({updateCount} updates); "
                        + $"{seededDrops} water drops ({expectedBottleAmount:F0}ml) remained "
                        + $"accounted for (receiver={receiverAmount:F3}ml, "
                        + $"bottle={bottleAmount:F3}ml).");
                    Debug.Log(
                        $"PASS: profiled a leftward bottle drag over "
                        + $"{durationSeconds} second(s): {profilePaths.Count} capture segment(s).");
                }
                else
                {
                    if (Mathf.Abs(receiverAmount) > 0.001f
                        || Mathf.Abs(bottleAmount - expectedBottleAmount) > 0.001f)
                    {
                        throw new InvalidOperationException(
                            $"Idle simulation changed liquid accounting: units={remainingUnits}, "
                            + $"receiver={receiverAmount:F3}ml, bottle={bottleAmount:F3}ml.");
                    }

                    WriteDiagnosticLog(
                        diagnosticLogPath,
                        $"PASS: {seededDrops} water drops ({expectedBottleAmount:F0}ml) remained "
                        + $"in the stationary bottle for {durationSeconds:F1} simulated "
                        + $"seconds ({updateCount} updates).");
                    Debug.Log(
                        $"PASS: profiled an idle bottle run for "
                        + $"{durationSeconds} second(s): {profilePaths.Count} capture segment(s).");
                }
            }
            catch (Exception exception)
            {
                Profiler.enabled = false;
                ProfilerDriver.enabled = false;
                Debug.LogException(exception);
                var diagnosticLogPath = GetArgument("-diagnosticLog");
                if (!string.IsNullOrWhiteSpace(diagnosticLogPath))
                {
                    WriteDiagnosticLog(diagnosticLogPath, "FAIL: " + exception);
                }

                exitCode = 1;
            }
            finally
            {
                if (rootObject)
                {
                    UnityEngine.Object.DestroyImmediate(rootObject);
                }

                if (screenObject)
                {
                    UnityEngine.Object.DestroyImmediate(screenObject);
                }

                if (canvasObject)
                {
                    UnityEngine.Object.DestroyImmediate(canvasObject);
                }

                EditorApplication.Exit(exitCode);
            }
        }

        private static string GetProfileSegmentPath(
            string profilePath,
            int segmentIndex,
            int segmentCount)
        {
            if (segmentCount == 1)
            {
                return profilePath;
            }

            const string rawExtension = ".data.raw";
            var pathWithoutExtension = profilePath.EndsWith(
                rawExtension,
                StringComparison.OrdinalIgnoreCase)
                ? profilePath.Substring(0, profilePath.Length - rawExtension.Length)
                : Path.Combine(
                    Path.GetDirectoryName(profilePath),
                    Path.GetFileNameWithoutExtension(profilePath));
            return pathWithoutExtension
                + "-segment-"
                + (segmentIndex + 1).ToString("D3")
                + rawExtension;
        }

        private static double EstimateArea(Vector2[] points)
        {
            var area = 0d;
            for (var index = 0; index < points.Length; index++)
            {
                var next = points[(index + 1) % points.Length];
                area += points[index].x * next.y - next.x * points[index].y;
            }

            return Math.Abs(area) * 0.5d;
        }

        private static Vector2 LoadVisibleSpriteSize(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("Required container sprite was not found.", path);
            }

            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path)))
                {
                    throw new InvalidDataException("Could not decode container sprite: " + path);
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
                    throw new InvalidDataException("Container sprite is fully transparent: " + path);
                }

                return new Vector2(maximumX - minimumX + 1, maximumY - minimumY + 1);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static RectTransform CreateContainer(
            RectTransform parent,
            string name,
            Vector2 size)
        {
            var containerObject = new GameObject(name, typeof(RectTransform));
            var container = containerObject.GetComponent<RectTransform>();
            ConfigureRect(container, parent, size, Vector2.zero);
            return container;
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

        private static void WriteDiagnosticLog(string path, string content)
        {
            var directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            File.WriteAllText(path, content + Environment.NewLine, new UTF8Encoding(false));
        }

        private static string GetArgument(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            for (var index = 0; index < arguments.Length - 1; index++)
            {
                if (string.Equals(arguments[index], name, StringComparison.OrdinalIgnoreCase))
                {
                    return arguments[index + 1];
                }
            }

            return null;
        }

        private static bool HasArgument(string name)
        {
            var arguments = Environment.GetCommandLineArgs();
            for (var index = 0; index < arguments.Length; index++)
            {
                if (string.Equals(arguments[index], name, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }
    }

    internal static class DebugLog
    {
        internal static bool IsFileEnabled => false;

        internal static void Write(string message)
        {
        }
    }

    internal static class Plugin
    {
        internal static void LogWarning(string message)
        {
            Debug.LogWarning(message);
        }
    }

    internal static class LiquidShaderAssets
    {
        internal static Material SurfaceMaterial => null;
        internal static ComputeShader DensityComputeShader => null;
    }
}
