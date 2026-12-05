using System;
using System.IO;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.Profiling;

namespace RealisticLiquidTransfer
{
    public static class LiquidSimulationProfilerRunner
    {
        public static void Run()
        {
            try
            {
                var profilePath = GetArgument("-profileCapture");
                if (string.IsNullOrWhiteSpace(profilePath))
                {
                    throw new ArgumentException("Expected a -profileCapture path.");
                }

                var profileDirectory = Path.GetDirectoryName(Path.GetFullPath(profilePath));
                if (!Directory.Exists(profileDirectory))
                {
                    Directory.CreateDirectory(profileDirectory);
                }

                ProfilerDriver.deepProfiling = true;
                ProfilerDriver.enabled = true;
                Profiler.logFile = profilePath;
                Profiler.enableBinaryLog = true;
                Profiler.enabled = true;
                if (!ProfilerDriver.deepProfiling || !Profiler.enabled)
                {
                    throw new InvalidOperationException("Unity Deep Profile could not be enabled.");
                }

                Debug.Log("Starting one-second liquid simulation Deep Profile capture: " + profilePath);
                LiquidSimulationDiagnosticsRunner.Run();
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
    }
}
