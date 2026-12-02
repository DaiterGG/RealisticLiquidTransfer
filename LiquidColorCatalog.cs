using System.Collections.Generic;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal static class LiquidColorCatalog
{
    private static readonly Dictionary<string, Color> ColorByLiquidId = CreateColorMap();

    internal static bool TryGetColor(string liquidId, out Color color)
    {
        color = Color.white;
        if (string.IsNullOrWhiteSpace(liquidId))
        {
            return false;
        }

        var normalizedId = LiquidDensityCatalog.NormalizeIdentifier(liquidId);
        return ColorByLiquidId.TryGetValue(normalizedId, out color)
            || (normalizedId == "cleanwater"
                && ColorByLiquidId.TryGetValue("water", out color));
    }

    private static Dictionary<string, Color> CreateColorMap()
    {
        var definitions = new (string LiquidId, float R, float G, float B)[]
        {
            ("alcohol", 0.462745f, 0.901961f, 0.403922f),
            ("alienblood", 1.000000f, 0.921569f, 0.070588f),
            ("amiodarone", 1.000000f, 0.862745f, 0.831373f),
            ("antirad", 0.984314f, 0.756863f, 0.023529f),
            ("antibiotics", 0.619608f, 0.364706f, 0.925490f),
            ("antidepressants", 0.392157f, 0.631373f, 0.521569f),
            ("disinfectant", 0.784314f, 1.000000f, 1.000000f),
            ("antiserum", 0.458824f, 0.243137f, 0.364706f),
            ("antivenom", 0.301961f, 1.000000f, 0.439216f),
            ("applejuice", 0.772549f, 1.000000f, 0.380392f),
            ("biochem", 0.702000f, 1.000000f, 0.145000f),
            ("bleach", 1.000000f, 1.000000f, 1.000000f),
            ("blood", 1.000000f, 0.788235f, 0.000000f),
            ("braingrow", 0.752941f, 0.325490f, 0.368627f),
            ("carbonatedwater", 0.400000f, 0.650980f, 1.000000f),
            ("ceftriaxone", 0.275000f, 0.812000f, 0.188000f),
            ("cereal", 1.000000f, 0.858824f, 0.611765f),
            ("chloroform", 0.729412f, 0.819608f, 0.654902f),
            ("chocolatemilk", 0.560784f, 0.360784f, 0.215686f),
            ("water", 0.458824f, 0.819608f, 1.000000f),
            ("coffee", 0.313725f, 0.196078f, 0.117647f),
            ("dirtywater", 0.600000f, 0.494118f, 0.262745f),
            ("energydrink", 0.733333f, 0.000000f, 1.000000f),
            ("epinephrine", 0.631373f, 1.000000f, 0.913725f),
            ("fat", 0.819608f, 0.745098f, 0.247059f),
            ("fentanyl", 0.341000f, 0.949000f, 1.000000f),
            ("groundwater", 0.349020f, 0.541176f, 0.831373f),
            ("highgradestimulant", 1.000000f, 1.000000f, 1.000000f),
            ("heroin", 0.920000f, 0.920000f, 0.920000f),
            ("hotsauce", 1.000000f, 0.000000f, 0.000000f),
            ("icecream", 0.929412f, 1.000000f, 0.741176f),
            ("icetea", 0.980392f, 0.529412f, 0.203922f),
            ("keratinbooster", 1.000000f, 0.819608f, 0.329412f),
            ("ketchup", 1.000000f, 0.168627f, 0.168627f),
            ("lrdserum", 0.831373f, 0.796078f, 0.529412f),
            ("lemonade", 1.000000f, 0.968627f, 0.380392f),
            ("localanesthetic", 0.807843f, 0.729412f, 1.000000f),
            ("lumalgae", 0.129412f, 0.600000f, 0.000000f),
            ("midgradestimulant", 0.819608f, 0.819608f, 0.819608f),
            ("mercury", 0.301961f, 0.301961f, 0.301961f),
            ("milk", 1.000000f, 1.000000f, 1.000000f),
            ("mindwipe", 0.129412f, 0.282353f, 0.368627f),
            ("mold", 0.247059f, 0.309804f, 0.196078f),
            ("morphine", 0.588000f, 0.482000f, 0.373000f),
            ("naloxone", 0.910000f, 0.847000f, 0.745000f),
            ("naltrexone", 1.000000f, 1.000000f, 1.000000f),
            ("lowgradestimulant", 0.564706f, 0.564706f, 0.564706f),
            ("oil", 0.278431f, 0.196078f, 0.082353f),
            ("oliveoil", 0.505882f, 0.529412f, 0.027451f),
            ("opium", 1.000000f, 0.922000f, 0.318000f),
            ("orangejuice", 1.000000f, 0.537255f, 0.160784f),
            ("oxyline", 0.301961f, 1.000000f, 0.870588f),
            ("painkillers", 1.000000f, 1.000000f, 1.000000f),
            ("powderedmilk", 0.949020f, 0.949020f, 0.949020f),
            ("procoagulant", 0.741176f, 0.337255f, 0.376471f),
            ("producejuice", 1.000000f, 0.996078f, 0.709804f),
            ("radwater", 0.474510f, 0.878431f, 0.866667f),
            ("redblood", 0.780392f, 0.039216f, 0.039216f),
            ("redsludge", 0.788235f, 0.180392f, 0.109804f),
            ("refinedjuice", 1.000000f, 0.882353f, 0.450980f),
            ("reliefcream", 0.741176f, 0.356863f, 0.788235f),
            ("ringersolution", 0.929000f, 0.929000f, 0.929000f),
            ("saline", 0.768627f, 0.768627f, 0.768627f),
            ("sleepingpills", 0.549020f, 0.658824f, 0.576471f),
            ("soap", 0.631373f, 1.000000f, 0.729412f),
            ("soda", 0.439216f, 0.368627f, 0.286275f),
            ("sodiumnitroprusside", 0.811765f, 0.345098f, 0.160784f),
            ("soup", 0.490196f, 0.317647f, 0.000000f),
            ("sportsdrink", 0.039216f, 0.231373f, 1.000000f),
            ("streptokinase", 0.258824f, 0.494118f, 0.509804f),
            ("sap", 0.968627f, 0.741176f, 0.203922f),
            ("urine", 1.000000f, 0.854902f, 0.329412f),
            ("vasopressin", 1.000000f, 1.000000f, 1.000000f),
            ("woundglue", 0.788235f, 0.788235f, 0.788235f),
            ("yogurt", 0.835294f, 0.921569f, 0.941176f)
        };

        var colors = new Dictionary<string, Color>(definitions.Length);
        foreach (var definition in definitions)
        {
            colors.Add(
                LiquidDensityCatalog.NormalizeIdentifier(definition.LiquidId),
                new Color(definition.R, definition.G, definition.B, 1f));
        }

        return colors;
    }
}
