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
    private const int MultiplayerCraftedBowlCount = 3;
    private const float MultiplayerCraftSyncTimeoutSeconds = 15f;
    private const float MinimumFullCerealOutputMl = 1490f;
    private const float MaximumCerealOutputMl = 1500f;

    private static float GetCerealOutputAmount(float bowlMilkAmount, float bowlCerealAmount)
    {
        var pairedIngredientAmount = Mathf.Min(
            Mathf.Max(0f, bowlMilkAmount),
            Mathf.Max(0f, bowlCerealAmount));
        var calculatedOutput = 3f * pairedIngredientAmount;
        return calculatedOutput >= MinimumFullCerealOutputMl
            ? MaximumCerealOutputMl
            : calculatedOutput;
    }

    [HarmonyPrefix]
    private static bool Prefix(PlayerCamera __instance)
    {
        var route = MultiplayerTransferBridge.GetRoute();
        var recipeIndex = __instance ? __instance.selectedRecipe : -1;
        var hasRecipeList = Recipes.recipes != null;
        var recipeIndexValid = hasRecipeList
            && recipeIndex >= 0
            && recipeIndex < Recipes.recipes.Count;
        var recipe = recipeIndexValid ? Recipes.recipes[recipeIndex] : null;
        Plugin.LogDiagnostic(
            $"PlayerCamera.TryCraft prefix reached: cameraPresent={__instance}, "
            + $"recipeIndex={recipeIndex}, recipeListPresent={hasRecipeList}, "
            + $"recipeIndexValid={recipeIndexValid}, result='{recipe?.result?.id ?? "<none>"}', "
            + $"route={route}, currentMinigame='{MinigameBase.main?.currentMinigame}'.");
        if (!recipeIndexValid)
        {
            Plugin.LogDiagnostic("TryCraft prefix passing through because the selected recipe index is invalid.");
            return true;
        }

        if (!IsCerealCraftRecipe(recipe))
        {
            Plugin.LogDiagnostic(
                $"TryCraft prefix passing through non-cereal recipe '{recipe?.result?.id ?? "<none>"}'.");
            return true;
        }

        Plugin.LogDiagnostic(
            $"TryCraft matched cereal recipe: recipeIndex={recipeIndex}, "
            + $"result='{recipe.result.id}', route={route}.");
        if (DisableRealisticCraftingSetting.IsEnabled)
        {
            Plugin.LogInfo("Blocked cereal crafting because realistic crafting is disabled.");
            __instance.PlayUISound(PlayerCamera.UISoundType.Deny);
            return false;
        }

        if (route == TransferCommitRoute.Unavailable)
        {
            Plugin.LogDiagnostic(
                $"Cereal minigame not started because route {route} has no local player.");
            return true;
        }

        if ((route == TransferCommitRoute.Host || route == TransferCommitRoute.Client)
            && !MultiplayerTransferBridge.IsNativeCerealCraftGuardInstalled)
        {
            Plugin.ReportNetworkError(
                "Together's native cereal craft guard is unavailable; passing the recipe through unchanged.");
            return true;
        }

        if (!TryGetIngredients(recipe, out var ingredients))
        {
            Plugin.LogDiagnostic(
                $"Cereal minigame not started because ingredient lookup failed: "
                + $"recipeItems={recipe.items?.Count ?? -1}.");
            return true;
        }

        Plugin.LogDiagnostic(
            $"Cereal ingredients resolved: {string.Join(", ", ingredients.ConvertAll(item => DescribeItem(item)))}.");
        var requestedAmount = GetRequestedAmount(recipeIndex);
        Plugin.LogDiagnostic($"Starting cereal minigame request: requestedCrafts={requestedAmount}, route={route}.");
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

        Plugin.LogDiagnostic("Cereal minigame started; suppressing the original TryCraft flow.");
        return SuppressOtherCraftPrefixes(__instance);
    }

    private static string DescribeItem(Item item)
    {
        if (!item)
        {
            return "<missing item>";
        }

        if (!item.TryGetComponent<WaterContainerItem>(out var container))
        {
            return $"'{item.id}'";
        }

        return $"'{item.id}' liquidTotal={container.CurrentTotal:F3} ml";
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
            Plugin.LogDiagnostic(
                $"Minigame start rejected by preconditions: cameraPresent={camera}, "
                + $"managerPresent={MinigameBase.main}, "
                + $"currentMinigame='{MinigameBase.main?.currentMinigame}', "
                + $"cerealRecipe={IsCerealCraftRecipe(recipe)}.");
            return false;
        }

        if (ingredients == null && !TryGetIngredients(recipe, out ingredients))
        {
            Plugin.LogDiagnostic("Minigame start rejected because ingredients could not be resolved.");
            return false;
        }

        Plugin.LogDiagnostic(
            $"Creating cereal crafting session: recipe='{recipe.result.id}', "
            + $"requestedAmount={requestedAmount}, ingredientCount={ingredients?.Count ?? -1}.");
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
            var route = MultiplayerTransferBridge.GetRoute();
            var milkIndex = GetMilkIngredientIndex(recipe);
            if (milkIndex < 0
                || milkIndex >= ingredients.Count
                || !ingredients[milkIndex].TryGetComponent<WaterContainerItem>(out var milkContainer))
            {
                Plugin.LogDiagnostic(
                    $"Cereal minigame start rejected: milkIndex={milkIndex}, "
                    + $"ingredientCount={ingredients?.Count ?? -1}.");
                Plugin.ReportError("Could not resolve the milk container for the cereal crafting minigame.");
                return false;
            }

            var milkRequirement = recipe.items[milkIndex];
            Plugin.LogDiagnostic(
                $"Starting cereal minigame: recipe='{recipe.result.id}', milkItem='{ingredients[milkIndex].id}', "
                + $"requiredMilk={CerealCraftMilkCostMl:F2} ml, actualMilk="
                + $"{GetLiquidAmount(milkContainer, MilkLiquidId):F2} ml, route={route}, "
                + $"remainingBulkCrafts={remainingCrafts}, "
                + $"ingredients=[{string.Join(", ", ingredients.ConvertAll(item => DescribeItem(item)))}].");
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
                var started = MinigameBase.main.currentMinigame == minigame;
                Plugin.LogDiagnostic(
                    $"Cereal minigame StartMinigame returned: started={started}, "
                    + $"currentMinigame='{MinigameBase.main.currentMinigame}'.");
                return started;
            }
            catch (Exception exception)
            {
                if (MinigameBase.main && MinigameBase.main.currentMinigame == minigame)
                {
                    MinigameBase.main.EndMinigame();
                }

                Plugin.LogDiagnostic($"Cereal minigame start threw: {exception}");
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
            var route = MultiplayerTransferBridge.GetRoute();
            Plugin.LogDiagnostic(
                $"Cereal commit callback: attempted={craftAttempted}, bowlMilk={bowlMilkAmount:F3} ml, "
                + $"bowlFakeCereal={bowlCerealAmount:F3} ml, ingredients={ingredients?.Count ?? -1}, "
                + $"route={route}, remainingBulkCrafts={remainingCrafts}.");
            if (!craftAttempted)
            {
                Plugin.LogDiagnostic("Cereal commit callback is a no-op; source liquid amounts were unchanged.");
                return;
            }

            if (route == TransferCommitRoute.Client || route == TransferCommitRoute.Host)
            {
                Plugin.LogDiagnostic(
                    $"Dispatching {route} cereal craft: output="
                    + $"{GetCerealOutputAmount(bowlMilkAmount, bowlCerealAmount):F3} ml.");
                if (!TryStartNetworkedCerealCraft(
                        ingredients,
                        bowlMilkAmount,
                        bowlCerealAmount,
                        route))
                {
                    Plugin.LogDiagnostic("Multiplayer cereal craft could not be submitted.");
                    camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                }

                return;
            }

            if (route != TransferCommitRoute.Local)
            {
                Plugin.LogDiagnostic(
                    $"Cereal craft cannot commit on multiplayer route {route}; no ingredients were consumed.");
                camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                return;
            }

            if (!TryCraftOne(ingredients, bowlMilkAmount, bowlCerealAmount))
            {
                Plugin.LogDiagnostic("Cereal commit callback rejected by TryCraftOne; playing deny sound.");
                camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                return;
            }

            remainingCrafts--;
            Plugin.LogDiagnostic(
                $"Cereal craft accepted: remainingBulkCrafts={remainingCrafts}, "
                + $"outputMl={GetCerealOutputAmount(bowlMilkAmount, bowlCerealAmount):F3}.");
            if (remainingCrafts > 0)
            {
                camera.StartCoroutine(StartNextCraft());
            }
        }

        private bool TryStartNetworkedCerealCraft(
            List<Item> ingredients,
            float bowlMilkAmount,
            float bowlCerealAmount,
            TransferCommitRoute route)
        {
            if (!TryValidateIngredients(ingredients))
            {
                Plugin.LogDiagnostic($"{route} cereal craft rejected by ingredient revalidation.");
                return false;
            }

            var milkIndex = GetMilkIngredientIndex(recipe);
            if (milkIndex < 0
                || milkIndex >= ingredients.Count
                || !ingredients[milkIndex].TryGetComponent<WaterContainerItem>(out var milkContainer))
            {
                Plugin.LogDiagnostic(
                    $"{route} cereal craft rejected: milk item unavailable; milkIndex={milkIndex}, "
                    + $"ingredientCount={ingredients?.Count ?? -1}.");
                return false;
            }

            var availableMilk = GetLiquidAmount(milkContainer, MilkLiquidId);
            if (availableMilk + 0.001f < CerealCraftMilkCostMl)
            {
                Plugin.LogDiagnostic(
                    $"{route} cereal craft rejected: milk={availableMilk:F3} ml, "
                    + $"required={CerealCraftMilkCostMl:F3} ml.");
                return false;
            }

            var existingBowls = CaptureCerealBowlInstanceIds();
            var outputAmount = GetCerealOutputAmount(bowlMilkAmount, bowlCerealAmount);
            Plugin.LogDiagnostic(
                $"{route} cereal craft preflight passed: milk={availableMilk:F3} ml, "
                + $"output={outputAmount:F3} ml, existingBowlInstanceIds="
                + $"[{string.Join(",", existingBowls)}], ingredients="
                + $"[{string.Join(", ", ingredients.ConvertAll(item => DescribeItem(item)))}].");
            if (!MultiplayerTransferBridge.TrySubmitNativeCerealCraft(camera))
            {
                Plugin.LogDiagnostic($"Native {route} cereal craft was not submitted.");
                return false;
            }

            Plugin.LogDiagnostic(
                $"Waiting for native {route} cereal craft: output={outputAmount:F3} ml, "
                + $"preexistingBowls={existingBowls.Count}.");
            camera.StartCoroutine(CompleteMultiplayerCerealCraft(existingBowls, outputAmount, route));
            return true;
        }

        private IEnumerator CompleteMultiplayerCerealCraft(
            HashSet<int> existingBowlInstanceIds,
            float outputAmount,
            TransferCommitRoute route)
        {
            var deadline = Time.unscaledTime + MultiplayerCraftSyncTimeoutSeconds;
            List<WaterContainerItem> craftedBowls;
            float availableAmount;
            var nextSyncTraceTime = Time.unscaledTime;
            while (true)
            {
                craftedBowls = FindNewCerealBowls(existingBowlInstanceIds);
                availableAmount = SumCerealAmount(craftedBowls);
                if (Time.unscaledTime >= nextSyncTraceTime)
                {
                    Plugin.LogDiagnostic(
                        $"Waiting for {route} cereal craft sync: elapsed="
                        + $"{MultiplayerCraftSyncTimeoutSeconds - Mathf.Max(0f, deadline - Time.unscaledTime):F1}s, "
                        + $"newBowls={craftedBowls.Count}/{MultiplayerCraftedBowlCount}, "
                        + $"cerealTotal={availableAmount:F3} ml, bowls=[{DescribeBowls(craftedBowls)}].");
                    nextSyncTraceTime = Time.unscaledTime + 1f;
                }

                if (craftedBowls.Count >= MultiplayerCraftedBowlCount
                    && availableAmount + 0.02f >= MaximumCerealOutputMl)
                {
                    break;
                }

                if (Time.unscaledTime >= deadline)
                {
                    Plugin.ReportError(
                        $"The {route} did not synchronize three full cereal bowls in time: "
                        + $"bowls={craftedBowls.Count}, cereal={availableAmount:F3} ml.");
                    camera.DoAlert($"The {route} did not synchronize the cereal craft; no liquid was drained.");
                    camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                    yield break;
                }

                yield return null;
            }

            craftedBowls.Sort((left, right) => left.GetInstanceID().CompareTo(right.GetInstanceID()));
            Plugin.LogDiagnostic(
                $"Native cereal craft synchronized: bowls={craftedBowls.Count}, "
                + $"available={availableAmount:F3} ml, requested={outputAmount:F3} ml, "
                + $"bowls=[{DescribeBowls(craftedBowls)}].");
            if (availableAmount + 0.02f < outputAmount)
            {
                Plugin.ReportError(
                    $"The {route} crafted only {availableAmount:F3} ml of cereal, below the requested "
                    + $"{outputAmount:F3} ml.");
                camera.DoAlert($"The {route}'s cereal output was below the minigame result.");
                camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                yield break;
            }

            var amountToDrain = Mathf.Max(0f, availableAmount - outputAmount);
            for (var index = craftedBowls.Count - 1; index >= 0 && amountToDrain > 0.001f; index--)
            {
                var bowlAmount = GetLiquidAmount(craftedBowls[index], "cereal");
                var drainAmount = Mathf.Min(bowlAmount, amountToDrain);
                if (drainAmount <= 0.001f)
                {
                    continue;
                }

                Plugin.LogDiagnostic(
                    $"Applying bowl drain: index={index}, object='{craftedBowls[index].name}', "
                    + $"instanceId={craftedBowls[index].GetInstanceID()}, before={bowlAmount:F3} ml, "
                    + $"drain={drainAmount:F3} ml, pendingDrain={amountToDrain:F3} ml, route={route}.");
                var drainApplied = route == TransferCommitRoute.Host
                    ? TryDrainHostCerealBowl(craftedBowls[index], drainAmount)
                    : MultiplayerTransferBridge.TrySendClientContainerDrain(
                        craftedBowls[index],
                        drainAmount);
                if (!drainApplied)
                {
                    Plugin.ReportError(
                        $"Could not apply the {route} cereal-bowl drain of {drainAmount:F3} ml.");
                    camera.DoAlert($"The {route} could not apply the requested cereal-bowl drain.");
                    camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                    yield break;
                }

                amountToDrain -= drainAmount;
                Plugin.LogDiagnostic(
                    $"Bowl drain applied: instanceId={craftedBowls[index].GetInstanceID()}, "
                    + $"remainingDrain={amountToDrain:F3} ml.");
            }

            if (amountToDrain > 0.02f)
            {
                Plugin.ReportError(
                    $"The synchronized cereal bowls could not supply the required drain of "
                    + $"{amountToDrain:F3} ml.");
                camera.DoAlert("The synchronized cereal bowls could not reach the minigame result.");
                camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                yield break;
            }

            deadline = Time.unscaledTime + MultiplayerCraftSyncTimeoutSeconds;
            nextSyncTraceTime = Time.unscaledTime;
            while (Mathf.Abs(SumCerealAmount(craftedBowls) - outputAmount) > 0.05f)
            {
                if (Time.unscaledTime >= nextSyncTraceTime)
                {
                    Plugin.LogDiagnostic(
                        $"Waiting for {route} drain sync: requested={outputAmount:F3} ml, "
                        + $"observed={SumCerealAmount(craftedBowls):F3} ml, "
                        + $"bowls=[{DescribeBowls(craftedBowls)}].");
                    nextSyncTraceTime = Time.unscaledTime + 1f;
                }

                if (Time.unscaledTime >= deadline)
                {
                    Plugin.ReportError(
                        $"The {route} did not confirm cereal drain: requested={outputAmount:F3} ml, "
                        + $"observed={SumCerealAmount(craftedBowls):F3} ml.");
                    camera.DoAlert($"The {route} did not confirm the cereal-bowl amounts.");
                    camera.PlayUISound(PlayerCamera.UISoundType.Deny);
                    yield break;
                }

                yield return null;
            }

            remainingCrafts--;
            Plugin.LogDiagnostic(
                $"Multiplayer cereal craft completed: output={outputAmount:F3} ml, "
                + $"remainingBulkCrafts={remainingCrafts}, bowls=[{DescribeBowls(craftedBowls)}].");
            if (remainingCrafts > 0)
            {
                camera.StartCoroutine(StartNextCraft());
            }
        }

        private static bool TryDrainHostCerealBowl(WaterContainerItem container, float amount)
        {
            if (!container)
            {
                return false;
            }

            if (amount <= 0.001f)
            {
                return true;
            }

            var before = GetLiquidAmount(container, "cereal");
            var requested = Mathf.Min(before, amount);
            if (requested <= 0.001f)
            {
                return false;
            }

            var drainAmounts = container.CalculateDrain(requested);
            var calculatedDrain = 0f;
            foreach (var drainAmount in drainAmounts)
            {
                calculatedDrain += drainAmount;
            }

            if (Mathf.Abs(calculatedDrain - requested) > 0.001f)
            {
                return false;
            }

            container.Drain(drainAmounts);
            var appliedDrain = before - GetLiquidAmount(container, "cereal");
            return Mathf.Abs(appliedDrain - requested) <= 0.01f;
        }

        private static HashSet<int> CaptureCerealBowlInstanceIds()
        {
            var instanceIds = new HashSet<int>();
            foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>())
            {
                if (item && string.Equals(item.id, CerealBowlItemId, StringComparison.Ordinal))
                {
                    instanceIds.Add(item.GetInstanceID());
                }
            }

            return instanceIds;
        }

        private static List<WaterContainerItem> FindNewCerealBowls(HashSet<int> existingBowlInstanceIds)
        {
            var bowls = new List<WaterContainerItem>();
            foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>())
            {
                if (item
                    && string.Equals(item.id, CerealBowlItemId, StringComparison.Ordinal)
                    && !existingBowlInstanceIds.Contains(item.GetInstanceID())
                    && item.TryGetComponent<WaterContainerItem>(out var container))
                {
                    bowls.Add(container);
                }
            }

            return bowls;
        }

        private static float SumCerealAmount(List<WaterContainerItem> bowls)
        {
            var amount = 0f;
            foreach (var bowl in bowls)
            {
                amount += GetLiquidAmount(bowl, "cereal");
            }

            return amount;
        }

        private static string DescribeBowls(List<WaterContainerItem> bowls)
        {
            return string.Join(
                ", ",
                bowls.ConvertAll(
                    bowl => bowl
                        ? $"{bowl.name}#{bowl.GetInstanceID()}={GetLiquidAmount(bowl, "cereal"):F3} ml"
                        : "<destroyed>"));
        }

        private IEnumerator StartNextCraft()
        {
            yield return null;

            var manager = MinigameBase.main;
            var ingredientsAvailable = TryGetIngredients(recipe, out var ingredients);
            if (!camera
                || !manager
                || manager.currentMinigame
                || !ingredientsAvailable)
            {
                Plugin.LogDiagnostic(
                    $"Bulk cereal craft continuation stopped: cameraPresent={camera}, "
                    + $"managerPresent={manager}, "
                    + $"currentMinigame={manager?.currentMinigame}, "
                    + $"ingredientsAvailable={ingredientsAvailable}.");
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
                Plugin.LogDiagnostic("TryCraftOne failed: selected ingredients no longer match the recipe.");
                return false;
            }

            var milkIndex = GetMilkIngredientIndex(recipe);
            var cerealIndex = GetCerealIngredientIndex(recipe);
            if (milkIndex < 0 || cerealIndex < 0)
            {
                Plugin.LogDiagnostic(
                    $"TryCraftOne failed: invalid ingredient indices milk={milkIndex}, cereal={cerealIndex}.");
                return false;
            }

            if (!ingredients[milkIndex].TryGetComponent<WaterContainerItem>(out var milkContainer))
            {
                Plugin.LogDiagnostic(
                    $"TryCraftOne failed: milk item '{ingredients[milkIndex].id}' has no WaterContainerItem.");
                return false;
            }

            var availableMilk = GetLiquidAmount(milkContainer, MilkLiquidId);
            if (availableMilk + 0.001f < CerealCraftMilkCostMl)
            {
                Plugin.LogDiagnostic(
                    $"TryCraftOne failed: milk amount {availableMilk:F3} ml is below cost "
                    + $"{CerealCraftMilkCostMl:F3} ml.");
                return false;
            }

            var outputAmount = GetCerealOutputAmount(bowlMilkAmount, bowlCerealAmount);
            Plugin.LogDiagnostic(
                $"TryCraftOne accounting: milkCost={CerealCraftMilkCostMl:F3} ml, cerealBoxCost=1, "
                + $"bowlMilk={bowlMilkAmount:F3} ml, bowlFakeCereal={bowlCerealAmount:F3} ml, "
                + $"calculatedOutput={outputAmount:F3} ml.");
            GameObject cerealBowlPrefab = null;
            if (outputAmount > 0.001f)
            {
                cerealBowlPrefab = Resources.Load<GameObject>(CerealBowlItemId);
                if (!cerealBowlPrefab
                    || !cerealBowlPrefab.GetComponent<Item>()
                    || !cerealBowlPrefab.GetComponent<WaterContainerItem>())
                {
                    Plugin.LogDiagnostic(
                        $"TryCraftOne failed: Resources.Load('{CerealBowlItemId}') or its components are missing.");
                    Plugin.ReportError(
                        $"Could not load a valid '{CerealBowlItemId}' item prefab for cereal crafting.");
                    return false;
                }
            }

            var milkIngredient = recipe.items[milkIndex];
            var cerealIngredient = recipe.items[cerealIndex];
            var originalMilkCost = milkIngredient.minimumCondition;
            var originalCerealDestroySetting = cerealIngredient.destroyItem;
            milkIngredient.minimumCondition = CerealCraftMilkCostMl;
            cerealIngredient.destroyItem = true;
            Plugin.LogDiagnostic(
                $"Consuming recipe ingredients: milkIndex={milkIndex}, milkItem='{ingredients[milkIndex].id}', "
                + $"milkCost={milkIngredient.minimumCondition:F3} ml, "
                + $"cerealIndex={cerealIndex}, cerealItem='{ingredients[cerealIndex].id}', "
                + $"destroyItem={cerealIngredient.destroyItem}.");
            try
            {
                for (var index = 0; index < ingredients.Count; index++)
                {
                    Plugin.LogDiagnostic(
                        $"Calling RecipeItem.UseItem: index={index}, item='{ingredients[index].id}', "
                        + $"isLiquid={recipe.items[index].isLiquid}, "
                        + $"minimumCondition={recipe.items[index].minimumCondition:F3}, "
                        + $"destroyItem={recipe.items[index].destroyItem}.");
                    recipe.items[index].UseItem(ingredients[index]);
                }

                Plugin.LogDiagnostic("RecipeItem.UseItem completed for all cereal recipe ingredients.");
            }
            finally
            {
                milkIngredient.minimumCondition = originalMilkCost;
                cerealIngredient.destroyItem = originalCerealDestroySetting;
                Plugin.LogDiagnostic(
                    $"Restored recipe ingredient settings: milkCost={originalMilkCost:F3}, "
                    + $"cerealDestroyItem={originalCerealDestroySetting}.");
            }

            if (outputAmount > 0.001f)
            {
                if (!TrySpawnCerealBowls(cerealBowlPrefab, outputAmount))
                {
                    return false;
                }

                Plugin.LogDiagnostic($"Spawned cereal output totaling {outputAmount:F3} ml.");
                Sound.Play("combine", camera.body.transform.position);
                if (!recipe.hasMadeBefore)
                {
                    recipe.hasMadeBefore = true;
                    camera.body.happiness++;
                    camera.body.skills.AddExp(2, 10f);
                }

                camera.PlayUISound(PlayerCamera.UISoundType.Click);
            }
            else
            {
                Plugin.LogDiagnostic("Craft attempt consumed ingredients but bowl liquid produced no cereal output.");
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
                Plugin.LogDiagnostic(
                    $"Spawning cereal bowl {outputIndex + 1}: fill={fillAmount:F3} ml, "
                    + $"inventorySlot={slotIndex}, position={position}.");
                var instance = UnityEngine.Object.Instantiate(prefab, position, Quaternion.identity);
                var item = instance.GetComponent<Item>();
                if (!item || !instance.TryGetComponent<WaterContainerItem>(out var container))
                {
                    UnityEngine.Object.Destroy(instance);
                    Plugin.LogDiagnostic("Cereal bowl spawn failed: spawned item is missing required components.");
                    Plugin.ReportError(
                        $"Spawned '{CerealBowlItemId}' item is missing its item or liquid-container component.");
                    return false;
                }

                container.DrainAll();
                var addedAmount = container.AddLiquid("cereal", fillAmount);
                if (Mathf.Abs(addedAmount - fillAmount) > 0.001f)
                {
                    UnityEngine.Object.Destroy(instance);
                    Plugin.LogDiagnostic(
                        $"Cereal bowl liquid fill failed: accepted={addedAmount:F3} ml, requested={fillAmount:F3} ml.");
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
                        Plugin.LogDiagnostic(
                            $"Cereal bowl inventory placement failed: slot={slotIndex}, "
                            + $"actualItem='{body.GetItem(slotIndex)}'.");
                        Plugin.ReportError($"Could not place a crafted '{CerealBowlItemId}' in the inventory.");
                        return false;
                    }
                }

                Plugin.LogDiagnostic(
                    $"Cereal bowl spawned successfully: item='{item.id}', contents={container.CurrentTotal:F3} ml, "
                    + $"slot={slotIndex}.");
                remainingAmount -= fillAmount;
                outputIndex++;
            }

            Plugin.LogDiagnostic(
                $"Cereal bowl spawn complete: count={outputIndex}, requestedOutput={outputAmount:F3} ml.");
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
                Plugin.LogDiagnostic(
                    $"TryValidateIngredients failed to re-resolve recipe items: "
                    + $"suppliedCount={ingredients?.Count ?? -1}, "
                    + $"currentCount={currentIngredients?.Count ?? -1}.");
                return false;
            }

            for (var index = 0; index < ingredients.Count; index++)
            {
                if (ingredients[index] != currentIngredients[index])
                {
                    Plugin.LogDiagnostic(
                        $"TryValidateIngredients mismatch at index={index}: "
                        + $"supplied='{ingredients[index]}', current='{currentIngredients[index]}'.");
                    return false;
                }
            }

            Plugin.LogDiagnostic(
                $"TryValidateIngredients succeeded for {ingredients.Count} selected items: "
                + $"{string.Join(", ", ingredients.ConvertAll(item => item ? item.id : "<null>"))}.");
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
        internal bool MultiplayerPlan { get; set; }
        internal bool InitialNativeCraftBlocked { get; set; }
        internal bool FinalStepMinigameStarted { get; set; }
        internal bool FinalStepAccepted { get; set; }
    }

    private static MethodInfo patchedRunner;
    private static MethodInfo patchedNativeCraftRequest;
    private static MethodInfo failedRunner;
    private static MethodInfo failedNativeCraftRequest;
    private static PropertyInfo multiplayerCraftRunningProperty;
    private static object nativeCraftAcceptedState;
    private static object nativeCraftDeniedState;
    private static bool warnedMissingRunner;
    private static bool warnedMissingNativeCraftRequest;
    private static bool warnedRunnerStateFailure;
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

        var nativeRequest = FindNativeCraftRequest();
        if (nativeRequest == null)
        {
            if (!warnedMissingNativeCraftRequest)
            {
                warnedMissingNativeCraftRequest = true;
                Plugin.ReportWarning(
                    "QoL Unknown's multiplayer native craft request could not be located; "
                    + "host cereal intermediate crafting compatibility is unavailable.");
            }

            return;
        }

        if (target == patchedRunner && nativeRequest == patchedNativeCraftRequest)
        {
            return;
        }

        if (target == failedRunner || nativeRequest == failedNativeCraftRequest)
        {
            return;
        }

        try
        {
            var stateType = nativeRequest.ReturnType;
            if (!stateType.IsEnum)
            {
                throw new InvalidOperationException(
                    $"QoL native craft request returned unexpected type '{stateType.FullName}'.");
            }

            nativeCraftAcceptedState = Enum.Parse(stateType, "Accepted");
            nativeCraftDeniedState = Enum.Parse(stateType, "Denied");
            multiplayerCraftRunningProperty = target.DeclaringType?.GetProperty(
                "IsMultiplayerCraftRunning",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
            if (multiplayerCraftRunningProperty?.PropertyType != typeof(bool))
            {
                throw new MissingMemberException(
                    target.DeclaringType?.FullName,
                    "IsMultiplayerCraftRunning");
            }

            var guard = typeof(QolCraftingCompatibility).GetMethod(
                nameof(GuardCraftRunner),
                BindingFlags.NonPublic | BindingFlags.Static);
            var cleanup = typeof(QolCraftingCompatibility).GetMethod(
                nameof(CleanupCraftRunner),
                BindingFlags.NonPublic | BindingFlags.Static);
            var interceptRequest = typeof(QolCraftingCompatibility).GetMethod(
                nameof(InterceptMultiplayerNativeCraftRequest),
                BindingFlags.NonPublic | BindingFlags.Static);
            harmony.Patch(
                target,
                prefix: new HarmonyMethod(guard),
                finalizer: new HarmonyMethod(cleanup));
            harmony.Patch(
                nativeRequest,
                prefix: new HarmonyMethod(interceptRequest));
            patchedRunner = target;
            patchedNativeCraftRequest = nativeRequest;
        }
        catch (Exception exception)
        {
            failedRunner = target;
            failedNativeCraftRequest = nativeRequest;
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
        if (pending == null
            || pending.MultiplayerPlan
            || !ReferenceEquals(recipe, pending.Recipe))
        {
            return false;
        }

        Plugin.LogDiagnostic(
            $"QoL final cereal recipe intercepted: recipe='{recipe?.result?.id}', "
            + $"requestedAmount={pending.RequestedAmount}, minigameAttempted={pending.MinigameAttempted}.");
        if (!pending.MinigameAttempted)
        {
            pending.MinigameAttempted = true;
            var started = CerealCraftingPatch.TryStartCerealCraftingMinigame(
                pending.Camera,
                pending.Recipe,
                pending.RequestedAmount);
            Plugin.LogDiagnostic($"QoL final cereal recipe minigame start result: started={started}.");
            if (!started)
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

    internal static bool ShouldBlockNativeCerealCraft(PlayerCamera camera)
    {
        var pending = pendingCerealCraft;
        return pending != null
            && pending.MultiplayerPlan
            && camera == pending.Camera
            && !pending.InitialNativeCraftBlocked
            && CerealCraftingPatch.IsCerealCraftSelected(camera)
            && BlockInitialNativeCerealCraft(pending);
    }

    internal static void Tick()
    {
        var pending = pendingCerealCraft;
        if (pending == null
            || !pending.MultiplayerPlan
            || IsMultiplayerCraftRunning())
        {
            return;
        }

        Plugin.LogDiagnostic("QoL multiplayer cereal plan ended; clearing pending final-recipe state.");
        pendingCerealCraft = null;
    }

    private static bool BlockInitialNativeCerealCraft(PendingCerealCraft pending)
    {
        pending.InitialNativeCraftBlocked = true;
        if (!IsMultiplayerCraftRunning() && pendingCerealCraft == pending)
        {
            pendingCerealCraft = null;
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

    private static MethodInfo FindNativeCraftRequest()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            var compatType = assembly.GetType("QoL_Unknown.MultiplayerCompat", false);
            var method = compatType?.GetMethod(
                "RequestNativeCraft",
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                null,
                new[] { typeof(PlayerCamera), typeof(Recipe) },
                null);
            if (method != null)
            {
                return method;
            }
        }

        return null;
    }

    private static bool InterceptMultiplayerNativeCraftRequest(
        PlayerCamera camera,
        Recipe recipe,
        ref object __result)
    {
        var pending = pendingCerealCraft;
        if (pending == null
            || !pending.MultiplayerPlan
            || camera != pending.Camera
            || !ReferenceEquals(recipe, pending.Recipe))
        {
            return true;
        }

        if (!pending.FinalStepMinigameStarted)
        {
            pending.FinalStepMinigameStarted = true;
            var started = CerealCraftingPatch.TryStartCerealCraftingMinigame(
                pending.Camera,
                pending.Recipe,
                pending.RequestedAmount);
            Plugin.LogDiagnostic(
                $"QoL multiplayer final cereal request intercepted: minigameStarted={started}.");
            if (!started)
            {
                Plugin.ReportWarning(
                    "QoL's multiplayer cereal plan reached its final recipe, but the minigame could not start.");
                pending.FinalStepAccepted = false;
                __result = nativeCraftDeniedState;
                return false;
            }

            pending.FinalStepAccepted = true;
        }

        __result = pending.FinalStepAccepted
            ? nativeCraftAcceptedState
            : nativeCraftDeniedState;
        Plugin.LogDiagnostic(
            $"QoL multiplayer final cereal request completed: accepted={pending.FinalStepAccepted}.");
        return false;
    }

    private static bool IsMultiplayerCraftRunning()
    {
        try
        {
            return multiplayerCraftRunningProperty?.GetValue(null, null) is bool running && running;
        }
        catch (Exception exception)
        {
            if (!warnedRunnerStateFailure)
            {
                warnedRunnerStateFailure = true;
                Plugin.ReportWarning($"Could not inspect QoL's multiplayer craft state: {exception}");
            }

            return false;
        }
    }

    private static bool GuardCraftRunner(
        PlayerCamera camera,
        object plan,
        ref bool __result,
        out object __state)
    {
        __state = null;
        var cerealCraftSelected = CerealCraftingPatch.IsCerealCraftSelected(camera);
        Plugin.LogDiagnostic(
            $"QoL craft runner entered: cameraPresent={camera}, selectedCereal={cerealCraftSelected}, "
            + $"route={MultiplayerTransferBridge.GetRoute()}, alreadyMarked="
            + $"{camera == markedCamera && Time.frameCount == markedFrame}.");
        if (camera == markedCamera
            && Time.frameCount == markedFrame
            && cerealCraftSelected)
        {
            Plugin.LogDiagnostic("QoL craft runner skipped because vanilla prefix already handled the craft.");
            markedCamera = null;
            markedFrame = -1;
            __result = true;
            return false;
        }

        var route = MultiplayerTransferBridge.GetRoute();
        if (!camera
            || (route != TransferCommitRoute.Local
                && route != TransferCommitRoute.Client
                && route != TransferCommitRoute.Host)
            || !cerealCraftSelected)
        {
            Plugin.LogDiagnostic("QoL craft runner left unmodified (not local cereal crafting).");
            return true;
        }

        var selectedRecipe = Recipes.recipes[camera.selectedRecipe];
        var finalRecipe = GetPlanRecipe(plan);
        if (finalRecipe != null && !ReferenceEquals(finalRecipe, selectedRecipe))
        {
            Plugin.LogDiagnostic(
                $"QoL craft runner left unmodified: final recipe '{finalRecipe?.result?.id}' "
                + $"does not match selected recipe '{selectedRecipe.result.id}'.");
            return true;
        }

        var request = new PendingCerealCraft(
            camera,
            selectedRecipe,
            GetPlanRequestedAmount(plan, camera.selectedRecipe));
        request.MultiplayerPlan =
            route == TransferCommitRoute.Client || route == TransferCommitRoute.Host;
        pendingCerealCraft = request;
        __state = request;
        Plugin.LogDiagnostic(
            $"QoL cereal craft plan captured: recipe='{selectedRecipe.result.id}', "
            + $"requestedAmount={request.RequestedAmount}.");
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
            if (!request.MultiplayerPlan)
            {
                pendingCerealCraft = null;
            }
        }

        return __exception;
    }
}
