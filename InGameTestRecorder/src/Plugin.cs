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
    private int nextUpdateDiagnosticFrame;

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

    private void Update()
    {
        EnableBackgroundExecution();
        controller?.Tick();
        if (Time.frameCount >= nextUpdateDiagnosticFrame)
        {
            nextUpdateDiagnosticFrame = Time.frameCount + 60;
            controller?.LogUpdateCount(Time.frameCount);
            Logger.LogInfo($"Test loop state: {controller.GetDiagnosticState()}.");
        }
    }

    private void LateUpdate()
    {
        if (string.IsNullOrWhiteSpace(autoRunScenario.Value))
        {
            return;
        }

        EnableBackgroundExecution();
        controller?.MaintainUnattendedTestMode();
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

    private void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus)
        {
            return;
        }

        EnableBackgroundExecution();
        Logger.LogInfo("Game was suspended by the operating system; restoring unattended test mode.");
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
