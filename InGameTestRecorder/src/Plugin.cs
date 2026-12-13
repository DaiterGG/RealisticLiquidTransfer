using BepInEx;
using UnityEngine;

namespace InGameTestRecorder;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class Plugin : BaseUnityPlugin
{
    public const string PluginGuid = "com.liquidtransfer.ingametestrecorder";
    public const string PluginName = "In-game Test Recorder";
    public const string PluginVersion = "0.1.0";

    private GameObject controllerObject;

    private void Awake()
    {
        controllerObject = new GameObject("InGameTestRecorder");
        DontDestroyOnLoad(controllerObject);
        controllerObject.AddComponent<InputRecorderController>().Initialize(Logger);
        Logger.LogInfo($"{PluginName} {PluginVersion} loaded.");
    }

    private void OnDestroy()
    {
        if (controllerObject)
        {
            Destroy(controllerObject);
        }
    }
}
