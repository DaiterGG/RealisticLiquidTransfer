using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RealisticLiquidTransfer.TruePreview.Editor
{

[InitializeOnLoad]
internal sealed class TruePreviewLauncher : EditorWindow
{
    private const string ScenePath = "Assets/Scenes/TruePreview.unity";
    private const string SourceDirectory = "Assets/GeneratedPreviewSource";

    static TruePreviewLauncher()
    {
        EditorApplication.delayCall += OpenWindow;
    }

    [MenuItem("Tools/Realistic Liquid/True Preview")]
    private static void OpenWindow()
    {
        if (Application.isBatchMode)
        {
            return;
        }

        var window = GetWindow<TruePreviewLauncher>();
        window.titleContent = new GUIContent("Liquid Transfer Preview");
        window.minSize = new Vector2(420f, 250f);
        window.Show();
    }

    private void OnGUI()
    {
        EditorGUILayout.LabelField("Realistic Liquid Transfer", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "This isolated preview runs the current liquid simulation and container boundaries from src. "
            + "The game inventory and Minigame host are replaced with a small interactive test scene.",
            MessageType.Info);

        var sourcePath = Path.GetFullPath(SourceDirectory);
        if (!Directory.Exists(sourcePath)
            || !File.Exists(Path.Combine(sourcePath, "LiquidSimulation.cs")))
        {
            EditorGUILayout.HelpBox(
                "The shared source files are missing. Close this project and launch it with TruePreview\\Open.ps1.",
                MessageType.Error);
            return;
        }

        EditorGUILayout.LabelField("Controls", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Left-drag a container to move it.");
        EditorGUILayout.LabelField("Right-drag a container to rotate it.");
        EditorGUILayout.LabelField("Tilt the source over the receiver to pour.");
        EditorGUILayout.LabelField("R resets; Space pauses or resumes.");

        GUILayout.FlexibleSpace();
        using (new EditorGUILayout.HorizontalScope())
        {
            if (EditorApplication.isPlaying)
            {
                if (GUILayout.Button("Stop Preview", GUILayout.Height(36f)))
                {
                    EditorApplication.isPlaying = false;
                }
            }
            else if (GUILayout.Button("Start Fake Minigame", GUILayout.Height(36f)))
            {
                StartPreview();
            }

            if (GUILayout.Button("Sync src", GUILayout.Height(36f)))
            {
                EditorUtility.DisplayDialog(
                    "Sync src",
                    "Close the Editor and rerun TruePreview\\Open.ps1 to copy the latest source files.",
                    "OK");
            }
        }
    }

    private static void StartPreview()
    {
        EnsurePreviewScene();
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorApplication.ExecuteMenuItem("Window/General/Game");
        EditorApplication.isPlaying = true;
    }

    private static void EnsurePreviewScene()
    {
        Directory.CreateDirectory("Assets/Scenes");
        if (!File.Exists(ScenePath))
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new IOException($"Could not save preview scene to '{ScenePath}'.");
            }
        }

        if (!EditorBuildSettings.scenes.Any(scene =>
                string.Equals(scene.path, ScenePath, StringComparison.Ordinal)))
        {
            EditorBuildSettings.scenes = EditorBuildSettings.scenes
                .Concat(new[] { new EditorBuildSettingsScene(ScenePath, true) })
                .ToArray();
        }
    }
}
}
