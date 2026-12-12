using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace RealisticLiquidTransfer;

[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.TryCraft))]
[HarmonyBefore("org.bepinex.plugins.qol.bulkcrafting")]
[HarmonyPriority(Priority.First)]
internal static class GlowfruitCraftingPatch
{
    private const string GlowfruitItemId = "glowplantfruit";
    private const string BiochemLiquidId = "biochem";
    private const int MaximumGlowfruitCount = 5;

    [HarmonyPrefix]
    private static bool Prefix(PlayerCamera __instance)
    {
        var recipe = GetSelectedRecipe(__instance);
        if (!IsGlowfruitRecipe(recipe))
        {
            return true;
        }

        if (MultiplayerTransferBridge.GetRoute() != TransferCommitRoute.Local
            || !__instance
            || !MinigameBase.main
            || MinigameBase.main.currentMinigame)
        {
            return true;
        }

        var manager = MinigameBase.main;
        var outputContainer = FindBiochemOutputContainer(
            __instance.body,
            recipe.result.resultCondition,
            out var containerFruitLimit);
        if (outputContainer && containerFruitLimit == 0)
        {
            __instance.PlayUISound(PlayerCamera.UISoundType.Deny);
            return false;
        }

        var glowfruits = FindEligibleGlowfruits(
            __instance.body,
            recipe.items[0],
            outputContainer ? containerFruitLimit : MaximumGlowfruitCount);
        if (glowfruits.Count == 0)
        {
            return true;
        }

        var session = glowfruits.ToArray();
        var minigame = new LiquidTransferMinigame(
            session.Length,
            outputContainer,
            usedSources => CommitGlowfruitCraft(
                __instance,
                recipe,
                session,
                usedSources));
        try
        {
            manager.StartMinigame(minigame, null);
            return manager.currentMinigame != minigame;
        }
        catch (Exception exception)
        {
            if (manager && manager.currentMinigame == minigame)
            {
                manager.EndMinigame();
            }

            Plugin.ReportError($"Could not start the Glowfruit crafting minigame: {exception}");
            return true;
        }
    }

    private static Recipe GetSelectedRecipe(PlayerCamera camera)
    {
        return camera
            && Recipes.recipes != null
            && camera.selectedRecipe >= 0
            && camera.selectedRecipe < Recipes.recipes.Count
            ? Recipes.recipes[camera.selectedRecipe]
            : null;
    }

    private static bool IsGlowfruitRecipe(Recipe recipe)
    {
        if (recipe?.result == null
            || !recipe.result.isLiquid
            || !string.Equals(recipe.result.id, BiochemLiquidId, StringComparison.Ordinal)
            || !Mathf.Approximately(recipe.result.resultCondition, 10f)
            || recipe.result.amount != 1
            || recipe.INT != 4
            || recipe.items == null
            || recipe.items.Count != 1)
        {
            return false;
        }

        var ingredient = recipe.items[0];
        return ingredient != null
            && !ingredient.isLiquid
            && string.Equals(ingredient.specificId, GlowfruitItemId, StringComparison.Ordinal);
    }

    private static List<Item> FindEligibleGlowfruits(
        Body body,
        RecipeItem ingredient,
        int maximumCount = MaximumGlowfruitCount)
    {
        var fruits = new List<Item>(Math.Min(maximumCount, MaximumGlowfruitCount));
        if (!body || ingredient == null)
        {
            return fruits;
        }

        var candidates = new List<Item>();
        var seenInstanceIds = new HashSet<int>();
        AddCandidates(body.GetAllItemsThorough(), candidates, seenInstanceIds);
        var nearbyItems = Physics2D.OverlapCircleAll(
            body.transform.position,
            10f,
            LayerMask.GetMask("Item"));
        foreach (var collider in nearbyItems)
        {
            if (collider
                && collider.TryGetComponent<Item>(out var item)
                && body.DoPickupCheck(item, noAlerts: true)
                && seenInstanceIds.Add(item.GetInstanceID()))
            {
                candidates.Add(item);
            }
        }

        foreach (var item in candidates)
        {
            if (!IsEligibleGlowfruit(item, ingredient))
            {
                continue;
            }

            fruits.Add(item);
            if (fruits.Count == maximumCount)
            {
                break;
            }
        }

        return fruits;
    }

    private static WaterContainerItem FindBiochemOutputContainer(
        Body body,
        float liquidPerFruit,
        out int maximumFruitCount)
    {
        maximumFruitCount = 0;
        if (!body)
        {
            return null;
        }

        WaterContainerItem containerWithoutEnoughSpace = null;
        foreach (var item in body.GetAllItemsThorough())
        {
            if (!item
                || !item.TryGetComponent<WaterContainerItem>(out var container)
                || container.stack == null
                || container.stack.Count != 1
                || container.stack[0] == null
                || !string.Equals(
                    container.stack[0].liquidId,
                    BiochemLiquidId,
                    StringComparison.Ordinal)
                || container.stack[0].amount <= 0f
                || float.IsNaN(container.stack[0].amount)
                || float.IsInfinity(container.stack[0].amount))
            {
                continue;
            }

            if (!containerWithoutEnoughSpace)
            {
                containerWithoutEnoughSpace = container;
            }

            var spaceLeft = container.SpaceLeft;
            if (float.IsNaN(spaceLeft) || spaceLeft <= 0f)
            {
                continue;
            }

            maximumFruitCount = float.IsInfinity(spaceLeft)
                || spaceLeft >= liquidPerFruit * MaximumGlowfruitCount
                ? MaximumGlowfruitCount
                : Mathf.FloorToInt(spaceLeft / liquidPerFruit);
            if (maximumFruitCount > 0)
            {
                return container;
            }
        }

        return containerWithoutEnoughSpace;
    }

    private static void AddCandidates(
        List<Item> source,
        List<Item> destination,
        HashSet<int> seenInstanceIds)
    {
        if (source == null)
        {
            return;
        }

        foreach (var item in source)
        {
            if (item && seenInstanceIds.Add(item.GetInstanceID()))
            {
                destination.Add(item);
            }
        }
    }

    private static bool IsEligibleGlowfruit(Item item, RecipeItem ingredient)
    {
        return item
            && string.Equals(item.id, ingredient.specificId, StringComparison.Ordinal)
            && !item.favourited
            && item.condition >= ingredient.minimumCondition
            && (!ingredient.noMaxCondition || item.condition < 0.991f)
            && (!item.Stats.destroyAtZeroCondition || item.condition > 0f)
            && (!item.TryGetComponent<Container>(out var container) || container.itemCount == 0);
    }

    private static void CommitGlowfruitCraft(
        PlayerCamera camera,
        Recipe recipe,
        Item[] shownGlowfruits,
        bool[] usedSources)
    {
        if (!camera || !IsGlowfruitRecipe(recipe))
        {
            return;
        }

        var currentlyEligible = FindEligibleGlowfruits(
            camera.body,
            recipe.items[0],
            int.MaxValue);
        var eligibleIds = new HashSet<int>();
        foreach (var item in currentlyEligible)
        {
            eligibleIds.Add(item.GetInstanceID());
        }

        var usedGlowfruits = new List<Item>();
        for (var index = 0; index < shownGlowfruits.Length; index++)
        {
            if (index < usedSources.Length
                && usedSources[index]
                && shownGlowfruits[index]
                && eligibleIds.Contains(shownGlowfruits[index].GetInstanceID()))
            {
                usedGlowfruits.Add(shownGlowfruits[index]);
            }
        }

        if (usedGlowfruits.Count == 0)
        {
            camera.PlayUISound(PlayerCamera.UISoundType.Deny);
            return;
        }

        var ingredient = recipe.items[0];
        foreach (var item in usedGlowfruits)
        {
            if (ingredient.specific)
            {
                ingredient.UseItem(item);
            }
            else
            {
                item.condition -= ingredient.minimumCondition;
                if (ingredient.destroyItem)
                {
                    camera.body.DropItem(item);
                    UnityEngine.Object.Destroy(item.gameObject);
                }
            }
        }

        for (var index = 0; index < usedGlowfruits.Count; index++)
        {
            recipe.result.SpawnResult(recipe.INT);
        }

        Sound.Play("combine", camera.body.transform.position);
        if (!recipe.hasMadeBefore)
        {
            recipe.hasMadeBefore = true;
            camera.body.happiness++;
            camera.body.skills.AddExp(2, 10f);
        }

        camera.PlayUISound(PlayerCamera.UISoundType.Click);
        Plugin.LogDiagnostic(
            $"Glowfruit crafting completed: used={usedGlowfruits.Count}; "
            + $"vanilla SpawnResult calls={usedGlowfruits.Count}.");
    }
}
