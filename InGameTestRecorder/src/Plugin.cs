using BepInEx;
using BepInEx.Configuration;
using UnityEngine;

namespace InGameTestRecorder;

[DefaultExecutionOrder(32000)]
[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.liquidtransfer.ingametestrecorder";
    public const string PluginName = "In-game Test Recorder";
    public const string PluginVersion = "0.1.0";

    private InputRecorderController controller;
    private ConfigEntry<string> autoRunScenario;

    private void Awake()
    {
        autoRunScenario = Config.Bind(
            "Playback",
            "Auto Run Scenario",
            "",
            "Scenario name to run automatically after the game starts. Leave empty to disable.");
        EnableBackgroundExecution();
        DontDestroyOnLoad(gameObject);
        controller = gameObject.AddComponent<InputRecorderController>();
        controller.Initialize(Logger, autoRunScenario);
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        EnableBackgroundExecution();
        if (hasFocus)
        {
            return;
        }

        Logger.LogInfo("Game window lost focus; background testing remains enabled.");
        controller?.OnApplicationFocus(false);
    }

    private static void EnableBackgroundExecution()
    {
        Application.runInBackground = true;
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
    }

    private void OnDestroy()
    {
        controller?.Shutdown();
        if (controller)
        {
            Destroy(controller);
        }

        controller = null;
    }
}
