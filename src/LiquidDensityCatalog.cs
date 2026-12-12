using System;
using System.Collections.Generic;
using System.Text;

namespace RealisticLiquidTransfer;

internal static class LiquidDensityCatalog
{
    internal const float DefaultDensity = 1f;
    internal const string CerealParticleLiquidId = "realliquidtransfer.cerealdrops";
    internal const string GlowfruitSimulationLiquidPrefix =
        "realliquidtransfer.glowfruit.";
    internal const string GlowfruitBiochemSimulationLiquidPrefix =
        GlowfruitSimulationLiquidPrefix + "biochem.";

    private static readonly Dictionary<string, float> DensityByLiquidName = CreateDensityMap();

    internal static bool TryGetDensity(string liquidId, out float density)
    {
        density = DefaultDensity;
        if (string.IsNullOrWhiteSpace(liquidId))
        {
            return false;
        }

        var normalizedId = NormalizeIdentifier(liquidId);
        if (normalizedId.StartsWith(
                NormalizeIdentifier(GlowfruitBiochemSimulationLiquidPrefix),
                StringComparison.Ordinal))
        {
            return DensityByLiquidName.TryGetValue("biochem", out density);
        }

        if (normalizedId.StartsWith(
                NormalizeIdentifier(GlowfruitSimulationLiquidPrefix),
                StringComparison.Ordinal))
        {
            density = 1.02f;
            return true;
        }

        return DensityByLiquidName.TryGetValue(normalizedId, out density);
    }

    internal static bool MatchesIdentifier(string liquidId, string requestedName)
    {
        if (string.IsNullOrWhiteSpace(liquidId) || string.IsNullOrWhiteSpace(requestedName))
        {
            return false;
        }

        var normalizedId = NormalizeIdentifier(liquidId);
        var normalizedName = NormalizeIdentifier(requestedName);
        return string.Equals(normalizedId, normalizedName, StringComparison.Ordinal)
            || (normalizedId == "water" && normalizedName == "cleanwater")
            || (normalizedId == "cleanwater" && normalizedName == "water");
    }

    private static Dictionary<string, float> CreateDensityMap()
    {
        var definitions = new (string Name, float Density)[]
        {
            ("Alcohol", 0.79f),
            ("Apple juice", 1.04f),
            ("Carbonated water", 1.00f),
            ("Chocolate milk", 1.05f),
            ("Clean water", 1.00f),
            ("Water", 1.00f),
            ("Coffee", 1.00f),
            ("Dirty water", 1.00f),
            ("Energy drink", 1.03f),
            ("Fat", 0.90f),
            ("Hot sauce", 1.05f),
            ("Ice cream", 0.95f),
            ("Iced tea", 1.00f),
            ("Ketchup", 1.15f),
            ("Lemonade", 1.04f),
            ("Milk", 1.03f),
            ("Olive oil", 0.91f),
            ("Oil", 0.90f),
            ("Orange juice", 1.05f),
            ("Powdered milk", 1.00f),
            ("Produce juice", 1.04f),
            ("Refined juice", 1.04f),
            ("Ringer's solution", 1.01f),
            ("Saline", 1.01f),
            ("Soap", 1.03f),
            ("Soda", 1.04f),
            ("Soup", 1.02f),
            ("Sports drink", 1.03f),
            ("Tree sap", 1.05f),
            ("Urine", 1.00f),
            ("Yogurt", 1.04f),
            ("Alien blood", 1.10f),
            ("Bio-chem fluid", 1.02f),
            ("Blood", 1.06f),
            ("Groundwater", 1.00f),
            ("Lumalgae", 0.50f),
            ("Mold", 1.10f),
            ("Red blood", 1.06f),
            ("Red sludge", 1.20f),
            ("Radwater", 1.00f),
            ("Amiodarone", 1.00f),
            ("Anti-rad", 1.00f),
            ("Antibiotics", 1.00f),
            ("Antidepressants", 1.00f),
            ("Antiseptic", 1.00f),
            ("Antiserum", 1.03f),
            ("Antivenom", 1.03f),
            ("Ceftriaxone", 1.00f),
            (CerealParticleLiquidId, 1.10f),
            ("Epinephrine", 1.00f),
            ("Heroin", 1.00f),
            ("Keratin-booster", 1.02f),
            ("L.R.D. Serum", 1.03f),
            ("Local anesthetic", 1.00f),
            ("Morphine", 1.00f),
            ("Naloxone", 1.00f),
            ("Naltrexone", 1.00f),
            ("Opium", 1.05f),
            ("Oxyline", 1.00f),
            ("Painkillers", 1.00f),
            ("Procoagulant", 1.03f),
            ("Relief cream", 0.95f),
            ("Sodium nitroprusside", 1.00f),
            ("Streptokinase", 1.00f),
            ("Vasopressin", 1.00f),
            ("Wound glue", 1.10f),
            ("Braingrow", 1.20f),
            ("Cereal mix", 1.10f),
            ("Chloroform", 1.49f),
            ("Fentanyl", 1.00f),
            ("Hard stimulant", 1.00f),
            ("Medical-grade stimulant", 1.00f),
            ("Mercury", 13.55f),
            ("Mindwipe", 1.50f),
            ("Off-brand stimulant", 1.00f),
            ("Sleeping pills", 1.00f),
            ("Bleach", 1.08f)
        };

        var densities = new Dictionary<string, float>(definitions.Length, StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            densities.Add(NormalizeIdentifier(definition.Name), definition.Density);
        }

        return densities;
    }

    internal static string NormalizeIdentifier(string value)
    {
        var normalized = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (char.IsLetterOrDigit(character))
            {
                normalized.Append(char.ToLowerInvariant(character));
            }
        }

        var result = normalized.ToString();
        if (result.Length > 6
            && result.StartsWith("liquid", StringComparison.Ordinal))
        {
            return result.Substring(6);
        }

        return result;
    }
}

internal static class LiquidOpacityCatalog
{
    private static readonly Dictionary<string, float> AlphaByLiquidId = CreateAlphaMap();

    internal static bool TryGetAlpha(string liquidId, out float alpha)
    {
        alpha = 1f;
        if (string.IsNullOrWhiteSpace(liquidId))
        {
            return false;
        }

        var normalizedId = LiquidDensityCatalog.NormalizeIdentifier(liquidId);
        if (normalizedId.StartsWith(
                LiquidDensityCatalog.NormalizeIdentifier(
                    LiquidDensityCatalog.GlowfruitBiochemSimulationLiquidPrefix),
                StringComparison.Ordinal))
        {
            return AlphaByLiquidId.TryGetValue("biochem", out alpha);
        }

        if (normalizedId.StartsWith(
                LiquidDensityCatalog.NormalizeIdentifier(
                    LiquidDensityCatalog.GlowfruitSimulationLiquidPrefix),
                StringComparison.Ordinal))
        {
            alpha = 0.88f;
            return true;
        }

        return AlphaByLiquidId.TryGetValue(normalizedId, out alpha);
    }

    private static Dictionary<string, float> CreateAlphaMap()
    {
        var definitions = new (string LiquidId, float Alpha)[]
        {
            ("water", 0.20f),
            ("cleanwater", 0.20f),
            ("carbonatedwater", 0.24f),
            ("lrdserum", 0.72f),
            ("morphine", 0.28f),
            ("biochem", 0.88f),
            ("opium", 0.96f),
            ("painkillers", 0.28f),
            ("heroin", 0.68f),
            ("naloxone", 0.24f),
            ("naltrexone", 0.24f),
            ("ceftriaxone", 0.28f),
            ("fentanyl", 0.28f),
            ("ketchup", 1.00f),
            ("milk", 0.96f),
            ("chloroform", 0.20f),
            ("highgradestimulant", 0.24f),
            ("midgradestimulant", 0.68f),
            ("lowgradestimulant", 0.28f),
            ("applejuice", 0.30f),
            ("orangejuice", 0.88f),
            ("lemonade", 0.95f),
            ("urine", 0.32f),
            ("icetea", 0.40f),
            ("soup", 0.92f),
            ("chocolatemilk", 0.96f),
            ("cereal", 1.00f),
            (LiquidDensityCatalog.CerealParticleLiquidId, 1.00f),
            ("energydrink", 0.40f),
            ("sportsdrink", 0.36f),
            ("oliveoil", 0.28f),
            ("hotsauce", 0.88f),
            ("icecream", 1.00f),
            ("yogurt", 0.96f),
            ("mold", 1.00f),
            ("powderedmilk", 1.00f),
            ("radwater", 0.48f),
            ("mercury", 1.00f),
            ("soda", 0.32f),
            ("alcohol", 0.20f),
            ("bleach", 0.24f),
            ("reliefcream", 1.00f),
            ("localanesthetic", 0.24f),
            ("woundglue", 0.84f),
            ("braingrow", 1.00f),
            ("mindwipe", 1.00f),
            ("antidepressants", 0.28f),
            ("antibiotics", 0.28f),
            ("antivenom", 0.48f),
            ("antiserum", 0.48f),
            ("keratinbooster", 0.80f),
            ("antirad", 0.76f),
            ("sleepingpills", 0.28f),
            ("procoagulant", 0.88f),
            ("epinephrine", 0.24f),
            ("oxyline", 0.24f),
            ("sodiumnitroprusside", 0.28f),
            ("vasopressin", 0.24f),
            ("amiodarone", 0.24f),
            ("streptokinase", 0.24f),
            ("saline", 0.20f),
            ("ringersolution", 0.20f),
            ("blood", 0.96f),
            ("redblood", 0.96f),
            ("alienblood", 1.00f),
            ("disinfectant", 0.28f),
            ("groundwater", 0.20f),
            ("lumalgae", 0.20f),
            ("redsludge", 1.00f),
            ("oil", 0.80f),
            ("sap", 0.72f),
            ("dirtywater", 0.92f),
            ("fat", 0.92f),
            ("soap", 0.48f),
            ("producejuice", 0.76f),
            ("refinedjuice", 0.40f),
            ("coffee", 1.00f)
        };

        var alphas = new Dictionary<string, float>(
            definitions.Length,
            StringComparer.Ordinal);
        foreach (var definition in definitions)
        {
            alphas.Add(
                LiquidDensityCatalog.NormalizeIdentifier(definition.LiquidId),
                definition.Alpha);
        }

        return alphas;
    }
}

internal static class LiquidSurfaceEffectCatalog
{
    private static readonly Dictionary<
        string,
        (float ParticleOpacity, float WaveOpacity)> OpacitiesByLiquidId =
            new Dictionary<string, (float ParticleOpacity, float WaveOpacity)>(
                StringComparer.Ordinal)
            {
                ["biochem"] = (0f, 0.5f),
                ["soup"] = (1f, 0.5f),
                ["oliveoil"] = (0f, 0.5f),
                ["icecream"] = (0f, 0.5f),
                ["mold"] = (1f, 0.5f),
                ["reliefcream"] = (0f, 0.5f),
                ["woundglue"] = (0f, 0.5f),
                ["lumalgae"] = (0f, 1f),
                ["sap"] = (0f, 1f),
                ["dirtywater"] = (0f, 0.5f),
                ["soap"] = (0f, 0.5f)
            };

    internal static bool TryGetOpacities(
        string liquidId,
        out float particleOpacity,
        out float waveOpacity)
    {
        particleOpacity = 0f;
        waveOpacity = 0f;
        if (string.IsNullOrWhiteSpace(liquidId)
            || !OpacitiesByLiquidId.TryGetValue(
                LiquidDensityCatalog.NormalizeIdentifier(liquidId),
                out var opacities))
        {
            return false;
        }

        particleOpacity = opacities.ParticleOpacity;
        waveOpacity = opacities.WaveOpacity;
        return true;
    }
}
