using UnityEngine;

namespace RealisticLiquidTransfer
{

internal static class Plugin
{
    internal static void LogWarning(string message)
    {
        Debug.LogWarning($"[TruePreview] {message}");
    }
}

internal static class DebugLog
{
    internal static bool IsFileEnabled => false;

    internal static void Write(string message)
    {
        Debug.Log($"[TruePreview] {message}");
    }
}

}
