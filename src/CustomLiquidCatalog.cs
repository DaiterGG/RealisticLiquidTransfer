using System;
using System.Collections.Generic;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal static class CustomLiquidCatalog
{
    internal static void Register()
    {
        var registry = Liquids.Registry;
        if (registry == null)
        {
            throw new InvalidOperationException(
                "The game's liquid registry is unavailable; cereal particles cannot be registered.");
        }

        if (registry.ContainsKey(LiquidDensityCatalog.CerealParticleLiquidId))
        {
            return;
        }

        registry.Add(
            LiquidDensityCatalog.CerealParticleLiquidId,
            new LiquidType
            {
                localeName = "cereal",
                color = new Color32(255, 219, 156, 255),
                valuePerLiter = 20f,
                healthUsable = false,
                injectable = false,
                localeFromItem = false,
                injectionSickness = 0f,
                qualities = new List<CraftingQuality>()
            });
    }
}
