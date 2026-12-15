#if LIQUID_TRANSFER_DEBUG_LOGGING
using HarmonyLib;
using System;
using Object = UnityEngine.Object;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RealisticLiquidTransfer;

[HarmonyPatch(typeof(PreRunScript), "Start")]
internal static class DebugLaunchMenuPatch
{
    private static bool launchStarted;
    internal static bool BasicTrainingSetupPending { get; private set; }

    [HarmonyPostfix]
    private static void AfterStart(PreRunScript __instance)
    {
        if (launchStarted || !__instance)
        {
            return;
        }

        launchStarted = true;
        if (MultiplayerTransferBridge.IsMultiplayerSessionRunning
            || IsMultiplayerHostLaunchRequested()
            || IsMultiplayerClientLaunchRequested())
        {
            Plugin.LogInfo("Debug startup: skipped tutorial for a multiplayer launch.");
            return;
        }

        if (__instance.contentWarning)
        {
            __instance.contentWarning.SetActive(false);
        }

        if (__instance.tutorialWarning)
        {
            __instance.tutorialWarning.SetActive(false);
        }

        BasicTrainingSetupPending = true;
        SaveSystem.loadedRun = false;
        PlayerPrefs.SetInt("tutorial", 1);
        PlayerPrefs.SetInt("radlinedisable", 0);
        WorldGeneration.runSettings = null;
        __instance.StartCoroutine(__instance.WaitLoad());
        Plugin.LogInfo("Debug startup: loading tutorial because multiplayer is not running.");
    }

    internal static bool IsMultiplayerHostLaunchRequested()
    {
        foreach (var argument in Environment.GetCommandLineArgs())
        {
            if (string.Equals(argument, "--mp-starthost", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsMultiplayerClientLaunchRequested()
    {
        foreach (var argument in Environment.GetCommandLineArgs())
        {
            if (string.Equals(argument, "--mp-startclient", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsTutorialMultiGlowfruitScenarioLaunchRequested()
    {
        foreach (var argument in Environment.GetCommandLineArgs())
        {
            if (string.Equals(argument, "--rlt-multi-glowfruit", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool IsGroundGlowfruitDeletionScenarioLaunchRequested()
    {
        foreach (var argument in Environment.GetCommandLineArgs())
        {
            if (string.Equals(
                argument,
                "--rlt-ground-glowfruit-deletion",
                StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    internal static void ConsumeBasicTrainingSetup()
    {
        BasicTrainingSetupPending = false;
    }
}

[HarmonyPatch(typeof(TutorialHandler), "Start")]
internal static class DebugLaunchTutorialPatch
{
    private static int overflowItemCount;
    private static float overflowItemNextX;

    [HarmonyPostfix]
    private static void AfterStart(TutorialHandler __instance)
    {
        if (!DebugLaunchMenuPatch.BasicTrainingSetupPending)
        {
            return;
        }

        if (!__instance)
        {
            Plugin.LogError("Debug startup: tutorial handler is unavailable.");
            return;
        }

        if (!SelectBasicTrainingCourse(__instance))
        {
            return;
        }

        var body = PlayerCamera.main ? PlayerCamera.main.body : null;
        if (!body)
        {
            return;
        }

        DebugLaunchMenuPatch.ConsumeBasicTrainingSetup();
        if (DebugLaunchMenuPatch.IsMultiplayerHostLaunchRequested())
        {
            Plugin.LogInfo("Debug startup: skipped the default loadout for the multiplayer host scenario.");
            return;
        }

        if (DebugLaunchMenuPatch.IsMultiplayerClientLaunchRequested())
        {
            Plugin.LogInfo("Debug startup: skipped the default loadout for the multiplayer client scenario.");
            return;
        }

        if (DebugLaunchMenuPatch.IsTutorialMultiGlowfruitScenarioLaunchRequested())
        {
            Plugin.LogInfo("Debug startup: skipped the default loadout for the local multi-fruit scenario.");
            return;
        }

        if (DebugLaunchMenuPatch.IsGroundGlowfruitDeletionScenarioLaunchRequested())
        {
            Plugin.LogInfo("Debug startup: skipped the default loadout for the ground-fruit deletion scenario.");
            return;
        }

        SpawnDebugLoadout(body);
    }

    internal static bool SelectBasicTrainingCourse(TutorialHandler tutorialHandler)
    {
        if (!tutorialHandler)
        {
            return false;
        }

        var alreadySelected = tutorialHandler.activeCourse is BasicCourse;
        if (!alreadySelected)
        {
            if (tutorialHandler.activeCourse)
            {
                tutorialHandler.EndCourse();
            }

            tutorialHandler.StartCourse(typeof(BasicCourse));
        }

        if (tutorialHandler.activeCourse is not BasicCourse)
        {
            Plugin.LogError("Debug startup: could not start Basic Training.");
            return false;
        }

        if (tutorialHandler.courseSelectScreen)
        {
            tutorialHandler.courseSelectScreen.SetActive(false);
        }

        if (!alreadySelected)
        {
            Plugin.LogInfo("Debug startup: selected Basic Training.");
        }

        return true;
    }

    internal static void SpawnDebugLoadout(Body body)
    {
        overflowItemCount = 0;
        overflowItemNextX = float.NaN;
        var spawnedCount = 0;
        if (GiveContainer(body, "waterbottle", new[] { LiquidMix.WithAmount("biochem", 10f) }))
        {
            spawnedCount++;
        }

        for (var index = 0; index < 5; index++)
        {
            if (GiveItem(body, "glowplantfruit"))
            {
                spawnedCount++;
            }
        }

        if (GiveContainer(body, "milk", new[] { new LiquidMix("milk", 1f) }))
        {
            spawnedCount++;
        }

        if (GiveItem(body, "cereal"))
        {
            spawnedCount++;
        }

        if (GiveContainer(body, "waterbottle", new[] { new LiquidMix("powderedmilk", 1f) }))
        {
            spawnedCount++;
        }

        if (GiveContainer(body, "waterbottle", new[] { new LiquidMix("water", 1f) }))
        {
            spawnedCount++;
        }

        Plugin.LogInfo(
            $"Debug startup: spawned {spawnedCount} requested game items "
            + $"({spawnedCount - overflowItemCount} equipped, "
            + $"{overflowItemCount} placed above the player in a horizontal line).");
    }

    internal static bool PrepareGlowfruitCraftLoadout(TutorialHandler tutorialHandler, Body body)
    {
        if (!SelectBasicTrainingCourse(tutorialHandler) || !body)
        {
            Plugin.LogError("Debug scenario: could not prepare the Basic Training player.");
            return false;
        }

        overflowItemCount = 0;
        overflowItemNextX = float.NaN;
        if (!TryResolveLiquidId("biochem", out var biochemId))
        {
            return false;
        }

        var bottlePrepared = false;
        var fruitPrepared = false;
        WaterContainerItem preparedBottle = null;
        for (var index = 0; index < body.slots.Length; index++)
        {
            var item = body.GetItem(index);
            if (!item)
            {
                continue;
            }

            if (!fruitPrepared && string.Equals(item.id, "glowplantfruit", StringComparison.Ordinal))
            {
                fruitPrepared = true;
            }

            if (!bottlePrepared
                && string.Equals(item.id, "waterbottle", StringComparison.Ordinal)
                && item.TryGetComponent<WaterContainerItem>(out var existingBottle))
            {
                existingBottle.DrainAll();
                var accepted = existingBottle.AddLiquid(biochemId, 10f);
                if (Mathf.Abs(accepted - 10f) > 0.001f)
                {
                    Plugin.LogError(
                        $"Debug scenario: existing waterbottle accepted only {accepted:0.###} mL of Biochem.");
                    return false;
                }

                bottlePrepared = true;
                preparedBottle = existingBottle;
                Plugin.LogInfo("Debug scenario: filled an existing waterbottle with 10 mL Biochem.");
            }
        }

        if (!bottlePrepared)
        {
            bottlePrepared = GiveContainer(
                body,
                "waterbottle",
                new[] { LiquidMix.WithAmount("biochem", 10f) },
                requireInventorySlot: true);
            if (bottlePrepared)
            {
                for (var index = 0; index < body.slots.Length; index++)
                {
                    var item = body.GetItem(index);
                    if (item
                        && string.Equals(item.id, "waterbottle", StringComparison.Ordinal)
                        && item.TryGetComponent<WaterContainerItem>(out var container)
                        && Mathf.Abs(container.AmountOf("biochem") - 10f) <= 0.001f)
                    {
                        preparedBottle = container;
                        break;
                    }
                }
            }
        }

        if (preparedBottle)
        {
            foreach (var item in body.GetAllItemsThorough())
            {
                if (item
                    && item.TryGetComponent<WaterContainerItem>(out var container)
                    && !ReferenceEquals(container, preparedBottle)
                    && container.AmountOf("biochem") > 0f)
                {
                    container.DrainAll();
                }
            }
        }

        if (!fruitPrepared)
        {
            if (bottlePrepared && FindEmptySlot(body, handsOnly: false) < 0)
            {
                for (var index = 0; index < body.slots.Length; index++)
                {
                    var item = body.GetItem(index);
                    if (!item
                        || string.Equals(item.id, "glowplantfruit", StringComparison.Ordinal)
                        || (preparedBottle
                            && item.TryGetComponent<WaterContainerItem>(out var container)
                            && ReferenceEquals(container, preparedBottle)))
                    {
                        continue;
                    }

                    body.DropItem(item);
                    if (!body.HoldingItem(item))
                    {
                        Plugin.LogInfo(
                            $"Debug scenario: dropped '{item.id}' to free one slot for the Glowplant fruit.");
                        break;
                    }
                }
            }

            fruitPrepared = GiveItem(body, "glowplantfruit", requireInventorySlot: true);
        }

        var bottleAdded = bottlePrepared;
        var fruitAdded = fruitPrepared;
        if (!bottleAdded || !fruitAdded)
        {
            Plugin.LogError(
                $"Debug scenario: Glowfruit crafting inventory setup failed "
                + $"(bottleAdded={bottleAdded}, fruitAdded={fruitAdded}).");
            return false;
        }

        Plugin.LogInfo(
            "Debug scenario: equipped one Glowplant fruit and a waterbottle containing 10 mL biochem.");
        return true;
    }

    internal static bool PrepareMultiGlowfruitCraftLoadout(TutorialHandler tutorialHandler, Body body)
    {
        if (!SelectBasicTrainingCourse(tutorialHandler) || !body)
        {
            Plugin.LogError("Debug scenario: could not prepare the Basic Training player.");
            return false;
        }

        var existingItems = body.GetAllItemsThorough();
        foreach (var item in existingItems)
        {
            if (!item)
            {
                continue;
            }

            if (string.Equals(item.id, "glowplantfruit", StringComparison.Ordinal))
            {
                Plugin.LogError("Debug scenario: the multi-fruit loadout requires an empty Glowplant inventory.");
                return false;
            }

            if (item.TryGetComponent<WaterContainerItem>(out var container)
                && container.stack != null
                && container.stack.Count == 1
                && container.stack[0] != null
                && string.Equals(container.stack[0].liquidId, "biochem", StringComparison.Ordinal)
                && container.stack[0].amount > 0f)
            {
                Plugin.LogError(
                    "Debug scenario: the multi-fruit loadout requires no pre-existing Biochem container.");
                return false;
            }
        }

        overflowItemCount = 0;
        overflowItemNextX = float.NaN;
        const int fruitCount = 3;
        for (var index = 0; index < fruitCount; index++)
        {
            if (!GiveItem(body, "glowplantfruit", requireInventorySlot: true))
            {
                Plugin.LogError(
                    $"Debug scenario: could not equip all {fruitCount} Glowplant fruits.");
                return false;
            }
        }

        if (body.skills != null)
        {
            body.skills.INT = 4;
            body.skills.UpdateExpBoundaries();
        }

        Plugin.LogInfo(
            $"Debug scenario: equipped {fruitCount} Glowplant fruits without a Biochem container; "
            + "set INT to 4 for full native yield.");
        return true;
    }

    internal static bool PrepareGroundGlowfruitDeletionLoadout(
        TutorialHandler tutorialHandler,
        Body body,
        bool createGroundFruit)
    {
        if (!SelectBasicTrainingCourse(tutorialHandler) || !body)
        {
            Plugin.LogError("Debug scenario: could not prepare the Basic Training player.");
            return false;
        }

        var existingItems = body.GetAllItemsThorough();
        foreach (var item in existingItems)
        {
            if (!item)
            {
                continue;
            }

            if (string.Equals(item.id, "glowplantfruit", StringComparison.Ordinal))
            {
                Plugin.LogError(
                    "Debug scenario: the ground-fruit deletion loadout requires no existing Glowplant fruits.");
                return false;
            }

            if (item.TryGetComponent<WaterContainerItem>(out var container)
                && container.stack != null
                && container.stack.Count == 1
                && container.stack[0] != null
                && string.Equals(container.stack[0].liquidId, "biochem", StringComparison.Ordinal))
            {
                container.DrainAll();
            }
        }

        overflowItemCount = 0;
        overflowItemNextX = float.NaN;
        if (!GiveContainer(
                body,
                "waterbottle",
                new[] { LiquidMix.WithAmount("biochem", 1f) },
                requireInventorySlot: true))
        {
            return false;
        }

        if (createGroundFruit)
        {
            var prefab = Resources.Load<GameObject>("glowplantfruit");
            if (!prefab)
            {
                Plugin.LogError("Debug scenario: the Glowplant fruit prefab was not found.");
                return false;
            }

            var instance = Object.Instantiate(
                prefab,
                body.transform.position + Vector3.right,
                Quaternion.identity);
            var fruit = instance.GetComponent<Item>();
            if (!fruit)
            {
                Object.Destroy(instance);
                Plugin.LogError("Debug scenario: the Glowplant fruit prefab has no Item component.");
                return false;
            }

            var slotIndex = FindEmptySlot(body, fruit.Stats.onlyHoldInHands);
            if (slotIndex < 0)
            {
                Object.Destroy(instance);
                Plugin.LogError("Debug scenario: no inventory slot is available to place the fruit on the ground.");
                return false;
            }

            body.PickUpItem(fruit, slotIndex, force: true);
            if (body.GetItem(slotIndex) != fruit)
            {
                Object.Destroy(instance);
                Plugin.LogError("Debug scenario: could not prepare the Glowplant fruit.");
                return false;
            }

            body.DropItem(fruit);
            fruit.transform.position = body.transform.position + Vector3.right;
            if (fruit.rb)
            {
                fruit.rb.velocity = Vector2.zero;
                fruit.rb.angularVelocity = 0f;
            }
        }

        if (body.skills != null)
        {
            body.skills.INT = 4;
            body.skills.UpdateExpBoundaries();
        }

        Plugin.LogInfo(createGroundFruit
            ? "Debug scenario: placed one Glowplant fruit on the ground and equipped a waterbottle with 1 mL Biochem."
            : "Debug scenario: equipped a waterbottle with 1 mL Biochem.");
        return true;
    }

    private static bool GiveItem(Body body, string itemId, bool requireInventorySlot = false)
    {
        var prefab = Resources.Load<GameObject>(itemId);
        if (!prefab)
        {
            Plugin.LogError($"Debug startup: item prefab '{itemId}' was not found.");
            return false;
        }

        var instance = Object.Instantiate(prefab, body.transform.position, Quaternion.identity);
        var item = instance.GetComponent<Item>();
        if (!item)
        {
            Object.Destroy(instance);
            Plugin.LogError($"Debug startup: '{itemId}' is missing its item component.");
            return false;
        }

        var slotIndex = FindEmptySlot(body, item.Stats.onlyHoldInHands);
        if (slotIndex < 0)
        {
            if (requireInventorySlot)
            {
                Object.Destroy(instance);
                Plugin.LogError($"Debug scenario: no inventory slot is available for '{itemId}'.");
                return false;
            }

            PlaceOverflowItem(body, instance);
            Plugin.LogWarning($"Debug startup: inventory is full; spawned '{itemId}' above the player.");
            return true;
        }

        body.PickUpItem(item, slotIndex, force: true);
        if (body.GetItem(slotIndex) != item)
        {
            Object.Destroy(instance);
            Plugin.LogError($"Debug startup: could not equip '{itemId}'.");
            return false;
        }

        Plugin.LogInfo($"Debug startup: equipped '{itemId}' in slot {slotIndex}.");
        return true;
    }

    private static bool GiveContainer(
        Body body,
        string itemId,
        LiquidMix[] mixture,
        bool requireInventorySlot = false)
    {
        var prefab = Resources.Load<GameObject>(itemId);
        if (!prefab)
        {
            Plugin.LogError($"Debug startup: item prefab '{itemId}' was not found.");
            return false;
        }

        var instance = Object.Instantiate(prefab, body.transform.position, Quaternion.identity);
        var item = instance.GetComponent<Item>();
        var container = instance.GetComponent<WaterContainerItem>();
        if (!item || !container)
        {
            Object.Destroy(instance);
            Plugin.LogError($"Debug startup: '{itemId}' is missing its item or liquid-container component.");
            return false;
        }

        var slotIndex = FindEmptySlot(body, item.Stats.onlyHoldInHands);
        var inventorySlotAvailable = slotIndex >= 0;

        container.DrainAll();
        foreach (var portion in mixture)
        {
            if (!TryResolveLiquidId(portion.LiquidName, out var liquidId))
            {
                Object.Destroy(instance);
                return false;
            }

            var amount = portion.GetAmount(container.Capacity);
            var added = container.AddLiquid(liquidId, amount);
            if (Mathf.Abs(added - amount) > 0.001f)
            {
                Object.Destroy(instance);
                Plugin.LogError(
                    $"Debug startup: '{itemId}' accepted {added:0.###} of {amount:0.###} mL "
                    + $"of '{liquidId}'.");
                return false;
            }
        }

        if (!inventorySlotAvailable)
        {
            if (requireInventorySlot)
            {
                Object.Destroy(instance);
                Plugin.LogError($"Debug scenario: no inventory slot is available for '{itemId}'.");
                return false;
            }

            PlaceOverflowItem(body, instance);
            Plugin.LogWarning(
                $"Debug startup: inventory is full; spawned '{itemId}' above the player.");
            Plugin.LogInfo(
                $"Debug startup: spawned '{itemId}' beside the player with {container.CurrentTotal:0} mL.");
            return true;
        }

        body.PickUpItem(item, slotIndex, force: true);
        if (body.GetItem(slotIndex) != item)
        {
            Object.Destroy(instance);
            Plugin.LogError($"Debug startup: could not equip '{itemId}'.");
            return false;
        }

        Plugin.LogInfo(
            $"Debug startup: equipped '{itemId}' in slot {slotIndex} with {container.CurrentTotal:0} mL.");
        return true;
    }

    private static void PlaceOverflowItem(Body body, GameObject instance)
    {
        const float DebugSpawnClearance = 1f;
        var itemBounds = GetColliderBounds(instance);
        var bodyBounds = GetColliderBounds(body.gameObject);
        var position = instance.transform.position;
        if (float.IsNaN(overflowItemNextX))
        {
            overflowItemNextX = bodyBounds.min.x;
        }

        var itemBottomOffset = Mathf.Max(position.y - itemBounds.min.y, 0f);
        position.x = overflowItemNextX - (itemBounds.min.x - position.x);
        position.y = bodyBounds.max.y + itemBottomOffset + DebugSpawnClearance;
        instance.transform.position = position;
        overflowItemNextX += Mathf.Max(itemBounds.size.x, 1f) + DebugSpawnClearance;
        overflowItemCount++;
    }

    private static Bounds GetColliderBounds(GameObject target)
    {
        var colliders = target.GetComponentsInChildren<Collider2D>(true);
        var hasBounds = false;
        var bounds = default(Bounds);
        foreach (var collider in colliders)
        {
            if (!collider.enabled || collider.isTrigger)
            {
                continue;
            }

            if (hasBounds)
            {
                bounds.Encapsulate(collider.bounds);
            }
            else
            {
                bounds = collider.bounds;
                hasBounds = true;
            }
        }

        if (hasBounds)
        {
            return bounds;
        }

        var renderer = target.GetComponentInChildren<Renderer>(true);
        return renderer ? renderer.bounds : new Bounds(target.transform.position, Vector3.zero);
    }

    private static bool TryResolveLiquidId(string liquidName, out string liquidId)
    {
        liquidId = null;
        if (Liquids.Registry == null)
        {
            Plugin.LogError("Debug startup: liquid registry is unavailable.");
            return false;
        }

        if (Liquids.Registry.ContainsKey(liquidName))
        {
            liquidId = liquidName;
            return true;
        }

        foreach (var entry in Liquids.Registry)
        {
            if (LiquidDensityCatalog.MatchesIdentifier(entry.Key, liquidName))
            {
                liquidId = entry.Key;
                return true;
            }
        }

        Plugin.LogError($"Debug startup: liquid '{liquidName}' was not found in the game registry.");
        return false;
    }

    private static int FindEmptySlot(Body body, bool handsOnly)
    {
        for (var i = 0; i < body.slots.Length; i++)
        {
            var slot = body.slots[i];
            if (slot && slot.canPickUp && !body.HoldingItem(i) && (!handsOnly || slot.isHand))
            {
                return i;
            }
        }

        return -1;
    }

    private readonly struct LiquidMix
    {
        internal LiquidMix(string liquidName, float fraction)
            : this(liquidName, fraction, scalesWithCapacity: true)
        {
        }

        private LiquidMix(string liquidName, float value, bool scalesWithCapacity)
        {
            LiquidName = liquidName;
            Value = value;
            ScalesWithCapacity = scalesWithCapacity;
        }

        internal string LiquidName { get; }
        private float Value { get; }
        private bool ScalesWithCapacity { get; }

        internal static LiquidMix WithAmount(string liquidName, float amount) =>
            new LiquidMix(liquidName, amount, scalesWithCapacity: false);

        internal float GetAmount(float capacity) =>
            ScalesWithCapacity ? capacity * Value : Value;
    }

}

[HarmonyPatch(typeof(PlayerCamera), "Update")]
internal static class DebugLaunchPlayerUpdatePatch
{
    [HarmonyPostfix]
    private static void AfterUpdate(PlayerCamera __instance)
    {
        if (!DebugLaunchMenuPatch.BasicTrainingSetupPending
            || SceneManager.GetActiveScene().name != "SampleScene")
        {
            return;
        }

        var body = __instance ? __instance.body : null;
        var tutorialHandler = TutorialHandler.main;
        if (!body || !DebugLaunchTutorialPatch.SelectBasicTrainingCourse(tutorialHandler))
        {
            return;
        }

        DebugLaunchMenuPatch.ConsumeBasicTrainingSetup();
        Plugin.LogInfo("Debug startup: gameplay player is ready; spawning the requested loadout.");
        DebugLaunchTutorialPatch.SpawnDebugLoadout(body);
    }
}
#endif
