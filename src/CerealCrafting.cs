using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace RealisticLiquidTransfer;

[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.TryCraft))]
[HarmonyBefore("org.bepinex.plugins.qol.bulkcrafting")]
[HarmonyPriority(Priority.First)]
internal static class CerealCraftingPatch
{
    private const string QolPluginGuid = "org.bepinex.plugins.qol_unknown";
    private const string QolCraftingModuleTypeName = "QoL_Unknown.CraftingModule";
    private const string CerealItemId = "cereal";
    private const string MilkLiquidId = "milk";
    private const string CerealBowlItemId = "bowlofcereal";

    [HarmonyPrefix]
    private static bool Prefix(PlayerCamera __instance)
    {
        if (!__instance
            || Recipes.recipes == null
            || __instance.selectedRecipe < 0
            || __instance.selectedRecipe >= Recipes.recipes.Count)
        {
            return true;
        }

        var recipe = Recipes.recipes[__instance.selectedRecipe];
        if (!IsCerealCraftRecipe(recipe))
        {
            return true;
        }

        if (MultiplayerTransferBridge.GetRoute() != TransferCommitRoute.Local)
        {
            return true;
        }

        if (!MinigameBase.main)
        {
            Plugin.ReportError("Cannot start cereal crafting minigame because MinigameBase is unavailable.");
            return SuppressOtherCraftPrefixes(__instance);
        }

        if (MinigameBase.main.currentMinigame)
        {
            Plugin.ReportWarning("Cannot start cereal crafting while another minigame is active.");
            __instance.PlayUISound(PlayerCamera.UISoundType.Deny);
            return SuppressOtherCraftPrefixes(__instance);
        }

        if (!TryGetIngredients(recipe, out var ingredients))
        {
            return true;
        }

        var session = new CerealCraftingSession(
            __instance,
            recipe,
            GetRequestedAmount(__instance.selectedRecipe));
        if (!session.TryStart(ingredients))
        {
            Plugin.ReportError("Could not start the cereal crafting minigame.");
            __instance.PlayUISound(PlayerCamera.UISoundType.Deny);
            return SuppressOtherCraftPrefixes(__instance);
        }

        return SuppressOtherCraftPrefixes(__instance);
    }

    internal static bool IsCerealCraftSelected(PlayerCamera camera)
    {
        return camera
            && Recipes.recipes != null
            && camera.selectedRecipe >= 0
            && camera.selectedRecipe < Recipes.recipes.Count
            && IsCerealCraftRecipe(Recipes.recipes[camera.selectedRecipe]);
    }

    private static bool SuppressOtherCraftPrefixes(PlayerCamera camera)
    {
        QolCraftingCompatibility.MarkCerealCraftHandled(camera);
        return false;
    }

    internal static bool IsCerealCraftRecipe(Recipe recipe)
    {
        if (recipe?.result == null
            || recipe.result.isLiquid
            || !string.Equals(recipe.result.id, CerealBowlItemId, StringComparison.Ordinal)
            || recipe.items == null
            || recipe.items.Count != 2)
        {
            return false;
        }

        var hasCereal = false;
        var hasMilk = false;
        foreach (var ingredient in recipe.items)
        {
            if (ingredient == null || !ingredient.specific)
            {
                return false;
            }

            if (!ingredient.isLiquid
                && string.Equals(ingredient.specificId, CerealItemId, StringComparison.Ordinal))
            {
                hasCereal = true;
            }
            else if (ingredient.isLiquid
                && string.Equals(ingredient.specificId, MilkLiquidId, StringComparison.Ordinal)
                && ingredient.minimumCondition > 0f)
            {
                hasMilk = true;
            }
            else
            {
                return false;
            }
        }

        return hasCereal && hasMilk;
    }

    private static bool TryGetIngredients(Recipe recipe, out List<Item> matchedItems)
    {
        matchedItems = null;
        var items = recipe.GetItemsForRecipe();
        if (items == null || items.Count != recipe.items.Count)
        {
            return false;
        }

        foreach (var item in items)
        {
            if (!item)
            {
                return false;
            }
        }

        matchedItems = items;
        return true;
    }

    private static int GetMilkIngredientIndex(Recipe recipe)
    {
        for (var index = 0; index < recipe.items.Count; index++)
        {
            var ingredient = recipe.items[index];
            if (ingredient.isLiquid
                && string.Equals(ingredient.specificId, MilkLiquidId, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return -1;
    }

    private static int GetRequestedAmount(int recipeIndex)
    {
        if (!Chainloader.PluginInfos.ContainsKey(QolPluginGuid))
        {
            return 1;
        }

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var moduleType = assembly.GetType(QolCraftingModuleTypeName, false);
            var amountField = moduleType?.GetField(
                "selectedAmount",
                BindingFlags.NonPublic | BindingFlags.Static);
            var selectedRecipeField = moduleType?.GetField(
                "selectedAmountRecipeIndex",
                BindingFlags.NonPublic | BindingFlags.Static);
            if (amountField == null || selectedRecipeField == null)
            {
                continue;
            }

            try
            {
                var selectedRecipe = (int)selectedRecipeField.GetValue(null);
                var selectedAmount = (int)amountField.GetValue(null);
                return selectedRecipe == recipeIndex ? Mathf.Clamp(selectedAmount, 1, 99) : 1;
            }
            catch (Exception exception)
            {
                Plugin.ReportWarning($"Could not read QoL Unknown's selected craft amount: {exception}");
                return 1;
            }
        }

        Plugin.ReportWarning("QoL Unknown is loaded, but its bulk-crafting amount could not be found; using one craft.");
        return 1;
    }

    private sealed class CerealCraftingSession
    {
        private readonly PlayerCamera camera;
        private readonly Recipe recipe;
        private int remainingCrafts;

        internal CerealCraftingSession(PlayerCamera camera, Recipe recipe, int requestedAmount)
        {
            this.camera = camera;
            this.recipe = recipe;
            remainingCrafts = Mathf.Max(1, requestedAmount);
        }

        internal bool TryStart(List<Item> ingredients)
        {
            return StartMinigame(ingredients);
        }

        private bool StartMinigame(List<Item> ingredients)
        {
            var milkIndex = GetMilkIngredientIndex(recipe);
            if (milkIndex < 0
                || milkIndex >= ingredients.Count
                || !ingredients[milkIndex].TryGetComponent<WaterContainerItem>(out var milkContainer))
            {
                Plugin.ReportError("Could not resolve the milk container for the cereal crafting minigame.");
                return false;
            }

            var milkRequirement = recipe.items[milkIndex];
            var minigame = new LiquidTransferMinigame(
                milkContainer,
                StartLiquidTransferPatch.GetContainerSpriteName(milkContainer, "cereal craft milk"),
                StartLiquidTransferPatch.GetContainerCapacity(milkContainer, "cereal craft milk"),
                StartLiquidTransferPatch.GetContainerAmount(milkContainer, "cereal craft milk"),
                StartLiquidTransferPatch.GetContainerComposition(milkContainer, "cereal craft milk"),
                milkRequirement.specificId,
                milkRequirement.minimumCondition,
                accepted => OnMinigameCommitted(accepted, ingredients));
            try
            {
                MinigameBase.main.StartMinigame(minigame, null);
                return MinigameBase.main.currentMinigame == minigame;
            }
            catch (Exception exception)
            {
                if (MinigameBase.main && MinigameBase.main.currentMinigame == minigame)
                {
                    MinigameBase.main.EndMinigame();
                }

                Plugin.ReportError($"Could not initialize the cereal crafting minigame: {exception}");
                return false;
            }
        }

        private void OnMinigameCommitted(bool accepted, List<Item> ingredients)
        {
            if (!accepted || !TryCraftOne(ingredients))
            {
                camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                return;
            }

            remainingCrafts--;
            if (remainingCrafts > 0)
            {
                camera.StartCoroutine(StartNextCraft());
            }
        }

        private IEnumerator StartNextCraft()
        {
            yield return null;

            if (!camera
                || !MinigameBase.main
                || MinigameBase.main.currentMinigame
                || !TryGetIngredients(recipe, out var ingredients))
            {
                if (camera)
                {
                    camera.DoAlert("Bulk cereal crafting stopped because the next craft's ingredients are unavailable.");
                    camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                }

                yield break;
            }

            if (!StartMinigame(ingredients))
            {
                camera.DoAlert("Bulk cereal crafting stopped because the next minigame could not start.");
                camera.PlayUISound(PlayerCamera.UISoundType.Deny);
            }
        }

        private bool TryCraftOne(List<Item> ingredients)
        {
            if (!TryValidateIngredients(ingredients))
            {
                return false;
            }

            for (var index = 0; index < ingredients.Count; index++)
            {
                recipe.items[index].UseItem(ingredients[index]);
            }

            recipe.result.SpawnResult(recipe.INT);
            Sound.Play("combine", camera.body.transform.position);
            if (!recipe.hasMadeBefore)
            {
                recipe.hasMadeBefore = true;
                camera.body.happiness++;
                camera.body.skills.AddExp(2, 10f);
            }

            camera.PlayUISound(PlayerCamera.UISoundType.Click);
            return true;
        }

        private bool TryValidateIngredients(List<Item> ingredients)
        {
            if (!TryGetIngredients(recipe, out var currentIngredients)
                || ingredients == null
                || ingredients.Count != currentIngredients.Count)
            {
                return false;
            }

            for (var index = 0; index < ingredients.Count; index++)
            {
                if (ingredients[index] != currentIngredients[index])
                {
                    return false;
                }
            }

            return true;
        }
    }
}

internal static class QolCraftingCompatibility
{
    private const string QolPluginGuid = "org.bepinex.plugins.qol_unknown";
    private const string CraftRunnerTypeName = "QoL_Unknown.CraftRunner";
    private const string CraftRunnerMethodName = "Run";

    private static MethodInfo patchedRunner;
    private static MethodInfo failedRunner;
    private static bool warnedMissingRunner;
    private static PlayerCamera markedCamera;
    private static int markedFrame = -1;

    internal static void PatchIfAvailable(Harmony harmony)
    {
        if (harmony == null || !Chainloader.PluginInfos.ContainsKey(QolPluginGuid))
        {
            return;
        }

        var target = FindCraftRunner();
        if (target == null)
        {
            if (!warnedMissingRunner)
            {
                warnedMissingRunner = true;
                Plugin.ReportWarning(
                    "QoL Unknown is loaded, but its craft runner could not be located; "
                    + "cereal crafting compatibility may be incomplete.");
            }

            return;
        }

        if (target == patchedRunner || target == failedRunner)
        {
            return;
        }

        try
        {
            var guard = typeof(QolCraftingCompatibility).GetMethod(
                nameof(GuardCraftRunner),
                BindingFlags.NonPublic | BindingFlags.Static);
            harmony.Patch(target, prefix: new HarmonyMethod(guard));
            patchedRunner = target;
        }
        catch (Exception exception)
        {
            failedRunner = target;
            Plugin.ReportError(
                $"Could not install QoL Unknown cereal-crafting compatibility: {exception}");
        }
    }

    internal static void MarkCerealCraftHandled(PlayerCamera camera)
    {
        markedCamera = camera;
        markedFrame = Time.frameCount;
    }

    private static MethodInfo FindCraftRunner()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var runnerType = assembly.GetType(CraftRunnerTypeName, false);
            var planType = assembly.GetType("QoL_Unknown.CraftPlan", false);
            if (runnerType == null || planType == null)
            {
                continue;
            }

            var method = runnerType.GetMethod(
                CraftRunnerMethodName,
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[] { typeof(PlayerCamera), planType },
                null);
            if (method != null)
            {
                return method;
            }
        }

        return null;
    }

    private static bool GuardCraftRunner(PlayerCamera camera, ref bool __result)
    {
        if (camera == markedCamera
            && Time.frameCount == markedFrame
            && CerealCraftingPatch.IsCerealCraftSelected(camera))
        {
            markedCamera = null;
            markedFrame = -1;
            __result = true;
            return false;
        }

        return true;
    }
}
