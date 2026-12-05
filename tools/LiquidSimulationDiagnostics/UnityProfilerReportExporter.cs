using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Profiling;
using UnityEditorInternal;
using UnityEngine;

namespace RealisticLiquidTransfer
{
    public static class UnityProfilerReportExporter
    {
        public static void Run()
        {
            try
            {
                var capturePath = GetArgument("-profileCapture");
                var outputPath = GetArgument("-profileCsv");
                var modIdentifier = GetArgument("-modIdentifier");
                if (string.IsNullOrWhiteSpace(capturePath)
                    || string.IsNullOrWhiteSpace(outputPath)
                    || string.IsNullOrWhiteSpace(modIdentifier))
                {
                    throw new ArgumentException(
                        "Expected -profileCapture, -profileCsv, and -modIdentifier arguments.");
                }

                if (!File.Exists(capturePath))
                {
                    throw new FileNotFoundException("Profiler capture was not found.", capturePath);
                }

                if (!ProfilerDriver.LoadProfile(capturePath, false))
                {
                    throw new InvalidOperationException(
                        "Unity could not load the profiler capture: " + capturePath);
                }

                var firstFrame = ProfilerDriver.firstFrameIndex;
                var lastFrame = ProfilerDriver.lastFrameIndex;
                if (firstFrame < 0 || lastFrame < firstFrame)
                {
                    throw new InvalidDataException(
                        "The profiler capture contains no readable frames: " + capturePath);
                }

                var csv = new StringBuilder();
                csv.AppendLine(
                    "Frame,Thread,Method,CallPath,Calls,TotalTimeMs,SelfTimeMs,AllocatedBytes");
                var matchingRows = 0;
                var framesWithMatches = 0;
                for (var frameIndex = firstFrame; frameIndex <= lastFrame; frameIndex++)
                {
                    using (var view = ProfilerDriver.GetHierarchyFrameDataView(
                               frameIndex,
                               0,
                               HierarchyFrameDataView.ViewModes.MergeSamplesWithTheSameName,
                               HierarchyFrameDataView.columnSelfTime,
                               false))
                    {
                        if (!view.valid)
                        {
                            continue;
                        }

                        var frameRows = 0;
                        var pendingItems = new Stack<int>();
                        var children = new List<int>();
                        view.GetItemChildren(view.GetRootItemID(), children);
                        for (var index = children.Count - 1; index >= 0; index--)
                        {
                            pendingItems.Push(children[index]);
                        }

                        while (pendingItems.Count > 0)
                        {
                            var itemId = pendingItems.Pop();
                            var method = view.GetItemName(itemId) ?? string.Empty;
                            var callPath = view.GetItemPath(itemId) ?? method;
                            if (method.IndexOf(
                                    modIdentifier,
                                    StringComparison.OrdinalIgnoreCase) >= 0
                                || callPath.IndexOf(
                                    modIdentifier,
                                    StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                var calls = view.GetItemColumnDataAsDouble(
                                    itemId,
                                    HierarchyFrameDataView.columnCalls);
                                var totalTimeMs = view.GetItemColumnDataAsDouble(
                                    itemId,
                                    HierarchyFrameDataView.columnTotalTime);
                                var selfTimeMs = view.GetItemColumnDataAsDouble(
                                    itemId,
                                    HierarchyFrameDataView.columnSelfTime);
                                var allocatedBytes = view.GetItemColumnDataAsDouble(
                                    itemId,
                                    HierarchyFrameDataView.columnGcMemory);
                                if (calls > 0 || totalTimeMs > 0 || selfTimeMs > 0)
                                {
                                    AppendCsvRow(
                                        csv,
                                        frameIndex.ToString(CultureInfo.InvariantCulture),
                                        view.threadName ?? "Main Thread",
                                        method,
                                        callPath,
                                        calls,
                                        totalTimeMs,
                                        selfTimeMs,
                                        allocatedBytes);
                                    matchingRows++;
                                    frameRows++;
                                }
                            }

                            children.Clear();
                            view.GetItemChildren(itemId, children);
                            for (var index = children.Count - 1; index >= 0; index--)
                            {
                                pendingItems.Push(children[index]);
                            }
                        }

                        if (frameRows > 0)
                        {
                            framesWithMatches++;
                        }
                    }
                }

                if (matchingRows == 0)
                {
                    throw new InvalidDataException(
                        "No samples matched '" + modIdentifier
                        + "'. Record the run with Deep Profile enabled and verify the filter.");
                }

                var outputDirectory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
                if (!Directory.Exists(outputDirectory))
                {
                    Directory.CreateDirectory(outputDirectory);
                }

                File.WriteAllText(outputPath, csv.ToString(), new UTF8Encoding(false));
                Debug.Log(
                    "Exported " + matchingRows.ToString(CultureInfo.InvariantCulture)
                    + " method samples across "
                    + framesWithMatches.ToString(CultureInfo.InvariantCulture)
                    + " frames to " + outputPath);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorApplication.Exit(1);
            }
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

        private static void AppendCsvRow(
            StringBuilder output,
            string frame,
            string thread,
            string method,
            string callPath,
            double calls,
            double totalTimeMs,
            double selfTimeMs,
            double allocatedBytes)
        {
            output.Append(EscapeCsv(frame)).Append(',')
                .Append(EscapeCsv(thread)).Append(',')
                .Append(EscapeCsv(method)).Append(',')
                .Append(EscapeCsv(callPath)).Append(',')
                .Append(calls.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(totalTimeMs.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(selfTimeMs.ToString("R", CultureInfo.InvariantCulture)).Append(',')
                .Append(allocatedBytes.ToString("R", CultureInfo.InvariantCulture))
                .AppendLine();
        }

        private static string EscapeCsv(string value)
        {
            return "\"" + (value ?? string.Empty).Replace("\"", "\"\"") + "\"";
        }
    }
}
