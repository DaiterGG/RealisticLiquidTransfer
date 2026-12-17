using System;
using HarmonyLib;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal static class CraftingBottleCapacity
{
    private const float MinimumCapacity = 500f;
    private const float MaximumCapacity = 1000f;
    private const float CapacityPadding = 100f;

    internal static float GetCapacity(float liquidAmount)
    {
        if (float.IsNaN(liquidAmount))
        {
            return MinimumCapacity;
        }

        return Mathf.Clamp(
            liquidAmount + CapacityPadding,
            MinimumCapacity,
            MaximumCapacity);
    }
}

[HarmonyPatch(typeof(WaterContainerItem), nameof(WaterContainerItem.Capacity), MethodType.Getter)]
internal static class CraftingBottleCapacityPatch
{
    [HarmonyPrefix]
    private static bool Prefix(WaterContainerItem __instance, ref float __result)
    {
        if (!__instance
            || !__instance.TryGetComponent<Item>(out var item)
            || !string.Equals(item.id, "craftingbottle", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        __result = CraftingBottleCapacity.GetCapacity(__instance.CurrentTotal);
        return false;
    }
}
