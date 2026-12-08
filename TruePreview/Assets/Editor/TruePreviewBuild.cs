using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace RealisticLiquidTransfer.TruePreview.Editor
{

internal static class TruePreviewBuild
{
    private const string ScenePath = "Assets/Scenes/TruePreview.unity";

    public static void BuildWindowsPlayer()
    {
        if (File.Exists(ScenePath))
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        else
        {
            Directory.CreateDirectory("Assets/Scenes");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new IOException($"Could not save player startup scene to '{ScenePath}'.");
            }
        }

        var buildScenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        EditorBuildSettings.scenes = buildScenes;

        var outputPath = GetOutputPath();
        var outputDirectory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = buildScenes.Where(buildScene => buildScene.enabled)
                .Select(buildScene => buildScene.path)
                .ToArray(),
            locationPathName = outputPath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Standalone player build failed with result '{report.summary.result}'.");
        }
    }

    private static string GetOutputPath()
    {
        var arguments = Environment.GetCommandLineArgs();
        var outputIndex = Array.IndexOf(arguments, "-buildOutput");
        if (outputIndex >= 0 && outputIndex + 1 < arguments.Length)
        {
            return Path.GetFullPath(arguments[outputIndex + 1]);
        }

        return Path.GetFullPath("Build/TruePreview.exe");
    }
}
}
