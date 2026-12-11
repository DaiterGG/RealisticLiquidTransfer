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
    private const float CerealCraftMilkCostMl = 500f;
    private const float CerealBowlCapacityMl = 500f;
    private const float MaximumCerealOutputMl = 1500f;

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

        if (!TryGetIngredients(recipe, out var ingredients))
        {
            return true;
        }

        var requestedAmount = GetRequestedAmount(__instance.selectedRecipe);
        if (!TryStartCerealCraftingMinigame(
            __instance,
            recipe,
            requestedAmount,
            ingredients))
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

    internal static bool TryStartCerealCraftingMinigame(
        PlayerCamera camera,
        Recipe recipe,
        int requestedAmount,
        List<Item> ingredients = null)
    {
        if (!camera
            || !MinigameBase.main
            || MinigameBase.main.currentMinigame
            || !IsCerealCraftRecipe(recipe))
        {
            return false;
        }

        if (ingredients == null && !TryGetIngredients(recipe, out ingredients))
        {
            return false;
        }

        return new CerealCraftingSession(camera, recipe, requestedAmount).TryStart(ingredients);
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

    internal static int GetRequestedAmount(int recipeIndex)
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
                StartLiquidTransferPatch.GetContainerComposition(milkContainer, "cereal craft milk"),
                milkRequirement.specificId,
                CerealCraftMilkCostMl,
                (craftAttempted, bowlMilkAmount, bowlCerealAmount) =>
                    OnMinigameCommitted(craftAttempted, bowlMilkAmount, bowlCerealAmount, ingredients));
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

        private void OnMinigameCommitted(
            bool craftAttempted,
            float bowlMilkAmount,
            float bowlCerealAmount,
            List<Item> ingredients)
        {
            if (!craftAttempted)
            {
                return;
            }

            if (!TryCraftOne(ingredients, bowlMilkAmount, bowlCerealAmount))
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

        private bool TryCraftOne(List<Item> ingredients, float bowlMilkAmount, float bowlCerealAmount)
        {
            if (!TryValidateIngredients(ingredients))
            {
                return false;
            }

            var milkIndex = GetMilkIngredientIndex(recipe);
            var cerealIndex = GetCerealIngredientIndex(recipe);
            if (milkIndex < 0
                || cerealIndex < 0
                || !ingredients[milkIndex].TryGetComponent<WaterContainerItem>(out var milkContainer)
                || GetLiquidAmount(milkContainer, MilkLiquidId) + 0.001f < CerealCraftMilkCostMl)
            {
                return false;
            }

            var outputAmount = Mathf.Min(
                MaximumCerealOutputMl,
                3f * Mathf.Min(Mathf.Max(0f, bowlMilkAmount), Mathf.Max(0f, bowlCerealAmount)));
            GameObject cerealBowlPrefab = null;
            if (outputAmount > 0.001f)
            {
                cerealBowlPrefab = Resources.Load<GameObject>(CerealBowlItemId);
                if (!cerealBowlPrefab
                    || !cerealBowlPrefab.GetComponent<Item>()
                    || !cerealBowlPrefab.TryGetComponent<WaterContainerItem>(out var prefabContainer))
                {
                    Plugin.ReportError(
                        $"Could not load a valid '{CerealBowlItemId}' item prefab for cereal crafting.");
                    return false;
                }

                if (prefabContainer.Capacity + 0.001f < Mathf.Min(CerealBowlCapacityMl, outputAmount))
                {
                    Plugin.ReportError(
                        $"The '{CerealBowlItemId}' container capacity is too small for cereal crafting.");
                    return false;
                }
            }

            var milkIngredient = recipe.items[milkIndex];
            var cerealIngredient = recipe.items[cerealIndex];
            var originalMilkCost = milkIngredient.minimumCondition;
            var originalCerealDestroySetting = cerealIngredient.destroyItem;
            milkIngredient.minimumCondition = CerealCraftMilkCostMl;
            cerealIngredient.destroyItem = true;
            try
            {
                for (var index = 0; index < ingredients.Count; index++)
                {
                    recipe.items[index].UseItem(ingredients[index]);
                }
            }
            finally
            {
                milkIngredient.minimumCondition = originalMilkCost;
                cerealIngredient.destroyItem = originalCerealDestroySetting;
            }

            if (outputAmount > 0.001f)
            {
                if (!TrySpawnCerealBowls(cerealBowlPrefab, outputAmount))
                {
                    return false;
                }

                Sound.Play("combine", camera.body.transform.position);
                if (!recipe.hasMadeBefore)
                {
                    recipe.hasMadeBefore = true;
                    camera.body.happiness++;
                    camera.body.skills.AddExp(2, 10f);
                }

                camera.PlayUISound(PlayerCamera.UISoundType.Click);
            }

            return true;
        }

        private bool TrySpawnCerealBowls(GameObject prefab, float outputAmount)
        {
            var body = camera.body;
            var prefabItem = prefab.GetComponent<Item>();
            var remainingAmount = outputAmount;
            var outputIndex = 0;
            while (remainingAmount > 0.001f)
            {
                var fillAmount = Mathf.Min(CerealBowlCapacityMl, remainingAmount);
                var slotIndex = FindEmptySlot(body, prefabItem.Stats.onlyHoldInHands);
                var position = slotIndex >= 0
                    ? body.transform.position
                    : body.transform.position + Vector3.up * (1f + outputIndex * 0.6f);
                var instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
                var item = instance.GetComponent<Item>();
                if (!item || !instance.TryGetComponent<WaterContainerItem>(out var container))
                {
                    UnityEngine.Object.Destroy(instance);
                    Plugin.ReportError(
                        $"Spawned '{CerealBowlItemId}' item is missing its item or liquid-container component.");
                    return false;
                }

                container.DrainAll();
                var addedAmount = container.AddLiquid("cereal", fillAmount);
                if (Mathf.Abs(addedAmount - fillAmount) > 0.001f)
                {
                    UnityEngine.Object.Destroy(instance);
                    Plugin.ReportError(
                        $"The '{CerealBowlItemId}' container accepted {addedAmount:F3} of "
                        + $"{fillAmount:F3} ml of cereal.");
                    return false;
                }

                if (slotIndex >= 0)
                {
                    body.PickUpItem(item, slotIndex, force: true);
                    if (body.GetItem(slotIndex) != item)
                    {
                        UnityEngine.Object.Destroy(instance);
                        Plugin.ReportError($"Could not place a crafted '{CerealBowlItemId}' in the inventory.");
                        return false;
                    }
                }

                remainingAmount -= fillAmount;
                outputIndex++;
            }

            return true;
        }

        private static int FindEmptySlot(Body body, bool handsOnly)
        {
            for (var index = 0; index < body.slots.Length; index++)
            {
                var slot = body.slots[index];
                if (slot && slot.canPickUp && !body.HoldingItem(index) && (!handsOnly || slot.isHand))
                {
                    return index;
                }
            }

            return -1;
        }

        private static int GetCerealIngredientIndex(Recipe recipe)
        {
            for (var index = 0; index < recipe.items.Count; index++)
            {
                var ingredient = recipe.items[index];
                if (!ingredient.isLiquid
                    && string.Equals(ingredient.specificId, CerealItemId, StringComparison.Ordinal))
                {
                    return index;
                }
            }

            return -1;
        }

        private static float GetLiquidAmount(WaterContainerItem container, string liquidId)
        {
            if (!container || container.stack == null)
            {
                return 0f;
            }

            var amount = 0f;
            foreach (var stack in container.stack)
            {
                if (stack != null
                    && string.Equals(stack.liquidId, liquidId, StringComparison.Ordinal)
                    && stack.amount > 0f
                    && !float.IsNaN(stack.amount)
                    && !float.IsInfinity(stack.amount))
                {
                    amount += stack.amount;
                }
            }

            return amount;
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

[HarmonyPatch(typeof(Recipe), nameof(Recipe.TryMake))]
[HarmonyPriority(Priority.First)]
internal static class QolCerealFinalRecipePatch
{
    [HarmonyPrefix]
    private static bool Prefix(Recipe __instance)
    {
        return !QolCraftingCompatibility.TryInterceptFinalCerealRecipe(__instance);
    }
}

internal static class QolCraftingCompatibility
{
    private const string QolPluginGuid = "org.bepinex.plugins.qol_unknown";
    private const string CraftRunnerTypeName = "QoL_Unknown.CraftRunner";
    private const string CraftRunnerMethodName = "Run";

    private sealed class PendingCerealCraft
    {
        internal PendingCerealCraft(PlayerCamera camera, Recipe recipe, int requestedAmount)
        {
            Camera = camera;
            Recipe = recipe;
            RequestedAmount = requestedAmount;
        }

        internal PlayerCamera Camera { get; }
        internal Recipe Recipe { get; }
        internal int RequestedAmount { get; }
        internal bool MinigameAttempted { get; set; }
    }

    private static MethodInfo patchedRunner;
    private static MethodInfo failedRunner;
    private static bool warnedMissingRunner;
    private static PlayerCamera markedCamera;
    private static int markedFrame = -1;
    private static PendingCerealCraft pendingCerealCraft;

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
            var cleanup = typeof(QolCraftingCompatibility).GetMethod(
                nameof(CleanupCraftRunner),
                BindingFlags.NonPublic | BindingFlags.Static);
            harmony.Patch(
                target,
                prefix: new HarmonyMethod(guard),
                finalizer: new HarmonyMethod(cleanup));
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

    internal static bool TryInterceptFinalCerealRecipe(Recipe recipe)
    {
        var pending = pendingCerealCraft;
        if (pending == null || !ReferenceEquals(recipe, pending.Recipe))
        {
            return false;
        }

        if (!pending.MinigameAttempted)
        {
            pending.MinigameAttempted = true;
            if (!CerealCraftingPatch.TryStartCerealCraftingMinigame(
                pending.Camera,
                pending.Recipe,
                pending.RequestedAmount))
            {
                Plugin.ReportWarning(
                    "QoL's cereal craft plan reached its final recipe, but the minigame could not start; "
                    + "the cereal craft was skipped.");
                if (pending.Camera)
                {
                    pending.Camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                }
            }
        }

        return true;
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

    private static bool GuardCraftRunner(
        PlayerCamera camera,
        object plan,
        ref bool __result,
        out object __state)
    {
        __state = null;
        if (camera == markedCamera
            && Time.frameCount == markedFrame
            && CerealCraftingPatch.IsCerealCraftSelected(camera))
        {
            markedCamera = null;
            markedFrame = -1;
            __result = true;
            return false;
        }

        if (!camera
            || MultiplayerTransferBridge.GetRoute() != TransferCommitRoute.Local
            || !CerealCraftingPatch.IsCerealCraftSelected(camera))
        {
            return true;
        }

        var selectedRecipe = Recipes.recipes[camera.selectedRecipe];
        var finalRecipe = GetPlanRecipe(plan);
        if (finalRecipe != null && !ReferenceEquals(finalRecipe, selectedRecipe))
        {
            return true;
        }

        var request = new PendingCerealCraft(
            camera,
            selectedRecipe,
            GetPlanRequestedAmount(plan, camera.selectedRecipe));
        pendingCerealCraft = request;
        __state = request;
        return true;
    }

    private static Recipe GetPlanRecipe(object plan)
    {
        if (plan == null)
        {
            return null;
        }

        try
        {
            var finalRecipeField = plan.GetType().GetField(
                "FinalRecipe",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            return finalRecipeField?.GetValue(plan) as Recipe;
        }
        catch (Exception exception)
        {
            Plugin.ReportWarning($"Could not inspect QoL's final craft recipe: {exception}");
            return null;
        }
    }

    private static int GetPlanRequestedAmount(object plan, int recipeIndex)
    {
        try
        {
            var amountField = plan?.GetType().GetField(
                "RequestedAmount",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
            if (amountField?.GetValue(plan) is int amount)
            {
                return Mathf.Clamp(amount, 1, 99);
            }
        }
        catch (Exception exception)
        {
            Plugin.ReportWarning($"Could not inspect QoL's planned craft amount: {exception}");
        }

        return CerealCraftingPatch.GetRequestedAmount(recipeIndex);
    }

    private static Exception CleanupCraftRunner(
        Exception __exception,
        object __state)
    {
        if (__state is PendingCerealCraft request && pendingCerealCraft == request)
        {
            pendingCerealCraft = null;
        }

        return __exception;
    }
}
