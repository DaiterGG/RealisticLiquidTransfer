using System;
using System.Collections;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace RealisticLiquidTransfer;

internal readonly struct GlowfruitMinigameOutcome
{
    internal GlowfruitMinigameOutcome(int spawnedMilliliters, float retainedMilliliters)
    {
        SpawnedMilliliters = Mathf.Clamp(spawnedMilliliters, 0, 10);
        RetainedMilliliters = Mathf.Clamp(retainedMilliliters, 0f, SpawnedMilliliters);
    }

    internal int SpawnedMilliliters { get; }
    internal float RetainedMilliliters { get; }
    internal float LostMilliliters => SpawnedMilliliters - RetainedMilliliters;
}

[HarmonyPatch(typeof(PlayerCamera), nameof(PlayerCamera.TryCraft))]
[HarmonyBefore("org.bepinex.plugins.qol.bulkcrafting", "CasualtiesMP")]
[HarmonyPriority(Priority.First)]
internal static class GlowfruitCraftingPatch
{
    private const string GlowfruitItemId = "glowplantfruit";
    private const string BiochemLiquidId = "biochem";
    private const int MaximumGlowfruitCount = 5;
    private static bool nativeCraftCommitInProgress;

    internal static bool ShouldAllowNativeRecipeCraft(Recipe recipe)
    {
        return nativeCraftCommitInProgress
            || !IsGlowfruitRecipe(recipe)
            || !MinigameBase.main
            || !(MinigameBase.main.currentMinigame is LiquidTransferMinigame);
    }

    [HarmonyPrefix]
    private static bool Prefix(PlayerCamera __instance)
    {
        var recipe = GetSelectedRecipe(__instance);
        if (!IsGlowfruitRecipe(recipe))
        {
            return true;
        }

        if (DisableRealisticCraftingSetting.IsEnabled)
        {
            Plugin.LogInfo("Blocked Glowfruit Biochem crafting because realistic crafting is disabled.");
            __instance.PlayUISound(PlayerCamera.UISoundType.Deny);
            return false;
        }

        var route = MultiplayerTransferBridge.GetRoute();
        if ((route != TransferCommitRoute.Local
                && route != TransferCommitRoute.Host
                && route != TransferCommitRoute.Client)
            || !__instance
            || !MinigameBase.main
            || MinigameBase.main.currentMinigame)
        {
            return true;
        }

        if (!MultiplayerTransferBridge.CanSubmitGlowfruitCraft(route))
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

        var minigame = new LiquidTransferMinigame(
            glowfruits.Count,
            outputContainer,
            outcomes => CommitGlowfruitCraft(
                __instance,
                recipe,
                outcomes));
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

    internal static bool IsGlowfruitRecipe(Recipe recipe)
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

    private const float MultiplayerCraftSyncTimeoutSeconds = 15f;
    private const float GlowfruitCraftAmountTolerance = 0.02f;

    private sealed class GlowfruitOutputSnapshot
    {
        internal readonly Dictionary<int, GlowfruitOutputState> Items =
            new Dictionary<int, GlowfruitOutputState>();
    }

    private readonly struct GlowfruitOutputState
    {
        internal GlowfruitOutputState(Item item, WaterContainerItem container, float amount)
        {
            Item = item;
            Container = container;
            Amount = amount;
        }

        internal Item Item { get; }
        internal WaterContainerItem Container { get; }
        internal float Amount { get; }
    }

    private readonly struct GlowfruitOutputDelta
    {
        internal GlowfruitOutputDelta(WaterContainerItem container, float amount)
        {
            Container = container;
            Amount = amount;
        }

        internal WaterContainerItem Container { get; }
        internal float Amount { get; }
    }

    private static void CommitGlowfruitCraft(
        PlayerCamera camera,
        Recipe recipe,
        GlowfruitMinigameOutcome[] outcomes)
    {
        if (!camera || !IsGlowfruitRecipe(recipe) || outcomes == null)
        {
            return;
        }

        var route = MultiplayerTransferBridge.GetRoute();
        if (route == TransferCommitRoute.Local)
        {
            CommitGlowfruitCraftLocally(camera, recipe, outcomes);
            return;
        }

        if ((route == TransferCommitRoute.Host || route == TransferCommitRoute.Client)
            && MultiplayerTransferBridge.CanSubmitGlowfruitCraft(route))
        {
            camera.StartCoroutine(CommitGlowfruitCraftMultiplayer(camera, recipe, outcomes, route));
            return;
        }

        Plugin.ReportNetworkError(
            $"Glowfruit crafting could not commit on multiplayer route {route}; no result was applied.");
    }

    private static void CommitGlowfruitCraftLocally(
        PlayerCamera camera,
        Recipe recipe,
        GlowfruitMinigameOutcome[] outcomes)
    {
        if (camera != PlayerCamera.main)
        {
            throw new InvalidOperationException(
                "The local Glowfruit craft is not running on PlayerCamera.main.");
        }

        for (var index = 0; index < outcomes.Length; index++)
        {
            var outcome = outcomes[index];
            if (outcome.SpawnedMilliliters == 0 || !GameCanFindGlowfruit(recipe))
            {
                Plugin.LogDiagnostic(
                    $"Skipping Glowfruit source {index + 1}: spawned={outcome.SpawnedMilliliters} ml, "
                    + "next eligible fruit unavailable.");
                continue;
            }

            var before = CaptureGlowfruitOutputSnapshot(camera.body);
            var wasCommitting = nativeCraftCommitInProgress;
            nativeCraftCommitInProgress = true;
            try
            {
                recipe.TryMake();
            }
            finally
            {
                nativeCraftCommitInProgress = wasCommitting;
            }

            var outputs = FindGlowfruitOutputDeltas(camera.body, before);
            var produced = SumGlowfruitOutput(outputs);
            var requestedDrain = Mathf.Min(10f, outcome.LostMilliliters);
            var drained = DrainGlowfruitOutputs(outputs, requestedDrain);
            Plugin.LogDiagnostic(
                $"Glowfruit source {index + 1}: spawned={outcome.SpawnedMilliliters} ml, "
                + $"retained={outcome.RetainedMilliliters:F3} ml, minigameLoss="
                + $"{outcome.LostMilliliters:F3} ml, gameYield={produced:F3} ml, "
                + $"drained={drained:F3} ml.");
        }
    }

    private static IEnumerator CommitGlowfruitCraftMultiplayer(
        PlayerCamera camera,
        Recipe recipe,
        GlowfruitMinigameOutcome[] outcomes,
        TransferCommitRoute route)
    {
        for (var index = 0; index < outcomes.Length; index++)
        {
            var outcome = outcomes[index];
            if (outcome.SpawnedMilliliters == 0 || !GameCanFindGlowfruit(recipe))
            {
                Plugin.LogDiagnostic(
                    $"Skipping multiplayer Glowfruit source {index + 1}: "
                    + $"spawned={outcome.SpawnedMilliliters} ml, next eligible fruit unavailable.");
                continue;
            }

            var before = CaptureGlowfruitOutputSnapshot(camera.body);
            if (!MultiplayerTransferBridge.TrySubmitGlowfruitCraft(
                    camera,
                    recipe,
                    out var resultKey))
            {
                if (route == TransferCommitRoute.Host
                    && TryRecoverHostGlowfruitOutput(camera, before, outcome, index))
                {
                    continue;
                }

                Plugin.LogDiagnostic(
                    $"Skipping multiplayer Glowfruit source {index + 1}: "
                    + "Together did not submit a craft attempt.");
                ReportMultiplayerGlowfruitFailure(
                    camera,
                    $"The {route} could not submit Glowfruit craft {index + 1}.");
                yield break;
            }

            var deadline = Time.unscaledTime + MultiplayerCraftSyncTimeoutSeconds;
            NativeCraftCommitResult craftResult;
            while (!MultiplayerTransferBridge.TryGetGlowfruitCraftResult(resultKey, out craftResult))
            {
                if (Time.unscaledTime >= deadline)
                {
                    ReportMultiplayerGlowfruitFailure(
                        camera,
                        $"The {route} did not confirm Glowfruit craft {index + 1} in time.");
                    yield break;
                }

                yield return null;
            }

            if (!craftResult.Accepted)
            {
                Plugin.LogDiagnostic(
                    $"Skipping multiplayer Glowfruit source {index + 1}: "
                    + "Together rejected the craft attempt.");
                continue;
            }

            if (craftResult.ResultSyncId == 0)
            {
                Plugin.LogDiagnostic(
                    $"Glowfruit source {index + 1} produced no liquid through the game's skill check.");
                continue;
            }

            WaterContainerItem output = null;
            float actualOutput = 0f;
            if (route == TransferCommitRoute.Host)
            {
                var outputs = FindGlowfruitOutputDeltas(camera.body, before);
                if (outputs.Count != 1)
                {
                    ReportMultiplayerGlowfruitFailure(
                        camera,
                        $"The host could not identify the output for Glowfruit craft {index + 1}.");
                    yield break;
                }

                output = outputs[0].Container;
                actualOutput = outputs[0].Amount;
            }
            else
            {
                while (!TryFindGlowfruitOutputBySyncId(
                    camera.body,
                    before,
                    craftResult.ResultSyncId,
                    out output,
                    out actualOutput))
                {
                    if (Time.unscaledTime >= deadline)
                    {
                        ReportMultiplayerGlowfruitFailure(
                            camera,
                            $"The {route} did not synchronize the output for Glowfruit craft {index + 1}.");
                        yield break;
                    }

                    yield return null;
                }
            }

            var drainAmount = Mathf.Min(
                10f,
                Mathf.Min(outcome.LostMilliliters, actualOutput));
            if (drainAmount > 0.001f)
            {
                if (route == TransferCommitRoute.Host)
                {
                    DrainBiochemExactly(output, drainAmount);
                }
                else
                {
                    var amountBeforeDrain = GetBiochemAmount(output);
                    if (!MultiplayerTransferBridge.TrySendClientContainerLiquidDrain(
                            output,
                            BiochemLiquidId,
                            drainAmount))
                    {
                        ReportMultiplayerGlowfruitFailure(
                            camera,
                            $"The {route} could not submit the drain for Glowfruit craft {index + 1}.");
                        yield break;
                    }

                    var expectedMaximum = amountBeforeDrain - drainAmount + GlowfruitCraftAmountTolerance;
                    deadline = Time.unscaledTime + MultiplayerCraftSyncTimeoutSeconds;
                    while (GetBiochemAmount(output) > expectedMaximum)
                    {
                        if (Time.unscaledTime >= deadline)
                        {
                            ReportMultiplayerGlowfruitFailure(
                                camera,
                                $"The {route} did not synchronize the drain for Glowfruit craft {index + 1}.");
                            yield break;
                        }

                        yield return null;
                    }
                }
            }

            Plugin.LogDiagnostic(
                $"Multiplayer Glowfruit source {index + 1}: gameYield={actualOutput:F3} ml, "
                + $"minigameLoss={outcome.LostMilliliters:F3} ml, "
                + $"drained={drainAmount:F3} ml, route={route}.");
        }
    }

    private static bool TryRecoverHostGlowfruitOutput(
        PlayerCamera camera,
        GlowfruitOutputSnapshot before,
        GlowfruitMinigameOutcome outcome,
        int index)
    {
        var outputs = FindGlowfruitOutputDeltas(camera.body, before);
        if (outputs.Count != 1)
        {
            return false;
        }

        var output = outputs[0];
        var drainAmount = Mathf.Min(
            10f,
            Mathf.Min(outcome.LostMilliliters, output.Amount));
        var drained = DrainBiochemExactly(output.Container, drainAmount);
        Plugin.LogDiagnostic(
            $"Multiplayer Glowfruit source {index + 1}: gameYield={output.Amount:F3} ml, "
            + $"minigameLoss={outcome.LostMilliliters:F3} ml, "
            + $"drained={drained:F3} ml, route=Host (recovered committed output).");
        return true;
    }

    private static bool GameCanFindGlowfruit(Recipe recipe)
    {
        var ingredients = recipe.GetItemsForRecipe();
        return ingredients != null
            && ingredients.Count == recipe.items.Count
            && ingredients.Count > 0
            && IsEligibleGlowfruit(ingredients[0], recipe.items[0]);
    }

    private static GlowfruitOutputSnapshot CaptureGlowfruitOutputSnapshot(Body body)
    {
        var snapshot = new GlowfruitOutputSnapshot();
        foreach (var item in GetGlowfruitOutputItems(body))
        {
            if (item
                && item.TryGetComponent<WaterContainerItem>(out var container)
                && container.stack != null)
            {
                snapshot.Items[item.GetInstanceID()] = new GlowfruitOutputState(
                    item,
                    container,
                    GetBiochemAmount(container));
            }
        }

        return snapshot;
    }

    private static List<GlowfruitOutputDelta> FindGlowfruitOutputDeltas(
        Body body,
        GlowfruitOutputSnapshot before)
    {
        var outputs = new List<GlowfruitOutputDelta>();
        foreach (var item in GetGlowfruitOutputItems(body, before))
        {
            if (!item
                || !item.TryGetComponent<WaterContainerItem>(out var container)
                || container.stack == null)
            {
                continue;
            }

            var amount = GetBiochemAmount(container);
            var instanceId = item.GetInstanceID();
            var addedAmount = 0f;
            if (before.Items.TryGetValue(instanceId, out var oldState))
            {
                addedAmount = amount - oldState.Amount;
            }
            else if (string.Equals(item.id, "craftingbottle", StringComparison.Ordinal))
            {
                addedAmount = amount;
            }

            if (addedAmount > 0.001f)
            {
                outputs.Add(new GlowfruitOutputDelta(container, addedAmount));
            }
        }

        return outputs;
    }

    private static List<Item> GetGlowfruitOutputItems(
        Body body,
        GlowfruitOutputSnapshot knownOutputs = null)
    {
        var items = new List<Item>();
        var seenInstanceIds = new HashSet<int>();
        AddCandidates(body ? body.GetAllItemsThorough() : null, items, seenInstanceIds);
        if (knownOutputs != null)
        {
            foreach (var state in knownOutputs.Items.Values)
            {
                if (state.Item && seenInstanceIds.Add(state.Item.GetInstanceID()))
                {
                    items.Add(state.Item);
                }
            }
        }

        if (!body)
        {
            return items;
        }

        foreach (var item in UnityEngine.Object.FindObjectsOfType<Item>())
        {
            if (item
                && string.Equals(item.id, "craftingbottle", StringComparison.Ordinal)
                && (item.transform.position - body.transform.position).sqrMagnitude <= 100f
                && seenInstanceIds.Add(item.GetInstanceID()))
            {
                items.Add(item);
            }
        }

        return items;
    }

    private static bool TryFindGlowfruitOutputBySyncId(
        Body body,
        GlowfruitOutputSnapshot before,
        ushort syncId,
        out WaterContainerItem output,
        out float addedAmount)
    {
        output = null;
        addedAmount = 0f;
        if (syncId == 0)
        {
            return false;
        }

        foreach (var item in GetGlowfruitOutputItems(body, before))
        {
            if (!item
                || !item.TryGetComponent<WaterContainerItem>(out var container)
                || container.stack == null
                || !MultiplayerTransferBridge.TryCaptureClientSyncIdentity(
                    container,
                    out var itemSyncId,
                    out _)
                || itemSyncId != syncId)
            {
                continue;
            }

            var beforeAmount = before.Items.TryGetValue(item.GetInstanceID(), out var oldState)
                ? oldState.Amount
                : 0f;
            addedAmount = GetBiochemAmount(container) - beforeAmount;
            if (addedAmount <= 0.001f)
            {
                return false;
            }

            output = container;
            return true;
        }

        return false;
    }

    private static float SumGlowfruitOutput(List<GlowfruitOutputDelta> outputs)
    {
        var total = 0f;
        foreach (var output in outputs)
        {
            total += output.Amount;
        }

        return total;
    }

    private static float DrainGlowfruitOutputs(
        List<GlowfruitOutputDelta> outputs,
        float requestedAmount)
    {
        var remaining = Mathf.Clamp(requestedAmount, 0f, 10f);
        var drained = 0f;
        foreach (var output in outputs)
        {
            if (remaining <= 0.001f)
            {
                break;
            }

            var drain = Mathf.Min(remaining, output.Amount);
            var actualDrain = DrainBiochemExactly(output.Container, drain);
            remaining = Mathf.Max(0f, remaining - actualDrain);
            drained += actualDrain;
        }

        return drained;
    }

    private static float DrainBiochemExactly(WaterContainerItem container, float amount)
    {
        if (!container || container.stack == null || amount <= 0.001f)
        {
            return 0f;
        }

        var initialAmount = GetBiochemAmount(container);
        var remaining = Mathf.Min(initialAmount, amount);
        foreach (var stack in container.stack)
        {
            if (stack == null
                || !string.Equals(stack.liquidId, BiochemLiquidId, StringComparison.Ordinal)
                || remaining <= 0.001f)
            {
                continue;
            }

            var removed = Mathf.Min(stack.amount, remaining);
            stack.amount -= removed;
            remaining -= removed;
        }

        if (remaining > 0.001f)
        {
            throw new InvalidOperationException(
                $"Could not drain {amount:F3} ml of biochem from the crafted output.");
        }

        container.stack.RemoveAll(stack => stack == null || stack.amount <= 0.001f);
        container.UpdateCondition();
        return initialAmount - GetBiochemAmount(container);
    }

    private static float GetBiochemAmount(WaterContainerItem container)
    {
        if (!container || container.stack == null)
        {
            return 0f;
        }

        var amount = 0f;
        foreach (var stack in container.stack)
        {
            if (stack != null
                && string.Equals(stack.liquidId, BiochemLiquidId, StringComparison.Ordinal)
                && stack.amount > 0f
                && !float.IsNaN(stack.amount)
                && !float.IsInfinity(stack.amount))
            {
                amount += stack.amount;
            }
        }

        return amount;
    }

    private static void ReportMultiplayerGlowfruitFailure(PlayerCamera camera, string message)
    {
        Plugin.ReportNetworkError(message);
        if (camera)
        {
            camera.DoAlert(message);
            camera.PlayUISound(PlayerCamera.UISoundType.Deny);
        }
    }
}

[HarmonyPatch(typeof(Recipe), nameof(Recipe.TryMake))]
internal static class GlowfruitNativeRecipeCraftGuardPatch
{
    [HarmonyPrefix]
    private static bool Prefix(Recipe __instance)
    {
        if (GlowfruitCraftingPatch.ShouldAllowNativeRecipeCraft(__instance))
        {
            return true;
        }

        Plugin.LogDiagnostic(
            "Blocked an external native Glowfruit craft while the liquid-transfer minigame was active.");
        return false;
    }
}
