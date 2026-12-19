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
    private const string PreviewSpriteDirectory = "Assets/Resources/PreviewContainers";

    public static void BuildWindowsPlayer()
    {
        BuildPlayer(BuildTarget.StandaloneWindows64, "Build/TruePreview.exe");
    }

    public static void BuildLinuxPlayer()
    {
        BuildPlayer(BuildTarget.StandaloneLinux64, "Build/TruePreview.x86_64");
    }

    private static void BuildPlayer(BuildTarget target, string defaultOutputPath)
    {
        EnsurePreviewSpritesReadable();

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

        var outputPath = GetOutputPath(defaultOutputPath);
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
            target = target,
            options = BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
        {
            throw new InvalidOperationException(
                $"Standalone player build failed with result '{report.summary.result}'.");
        }
    }

    private static void EnsurePreviewSpritesReadable()
    {
        var spriteGuids = AssetDatabase.FindAssets(string.Empty, new[] { PreviewSpriteDirectory });
        var spritePaths = spriteGuids
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(path => string.Equals(
                Path.GetExtension(path),
                ".png",
                StringComparison.OrdinalIgnoreCase))
            .ToArray();
        if (spritePaths.Length == 0)
        {
            throw new InvalidOperationException(
                $"No preview sprite PNGs were found in '{PreviewSpriteDirectory}'.");
        }

        foreach (var spritePath in spritePaths)
        {
            var importer = AssetImporter.GetAtPath(spritePath) as TextureImporter;
            if (importer == null)
            {
                throw new InvalidOperationException(
                    $"Preview sprite '{spritePath}' does not have a texture importer.");
            }

            if (importer.isReadable)
            {
                continue;
            }

            importer.isReadable = true;
            importer.SaveAndReimport();
        }
    }

    private static string GetOutputPath(string defaultOutputPath)
    {
        var arguments = Environment.GetCommandLineArgs();
        var outputIndex = Array.IndexOf(arguments, "-buildOutput");
        if (outputIndex >= 0 && outputIndex + 1 < arguments.Length)
        {
            return Path.GetFullPath(arguments[outputIndex + 1]);
        }

        return Path.GetFullPath(defaultOutputPath);
    }
}
}
