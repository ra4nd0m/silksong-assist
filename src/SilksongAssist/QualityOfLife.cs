using System;
using HarmonyLib;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Quality-of-life hooks that remove busywork rather than difficulty: healing
    /// that scales with how hurt you are, free one-silk abilities, tool swapping
    /// away from a bench, delivery timers, and map updates on open.
    /// </summary>
    [HarmonyPatch(typeof(PlayerData), nameof(PlayerData.TakeSilk))]
    internal static class SilkCostPatch
    {
        private static bool Prefix(ref int amount, PlayerData __instance)
        {
            if (amount <= 0)
            {
                return true;
            }

            if (amount <= 1)
            {
                // Clawline, Swift Step and similar single-silk moves.
                return !AssistPlugin.FreeOneSilk.Value;
            }

            if (AssistPlugin.CheapHealing.Value && __instance != null)
            {
                int missing = __instance.maxHealth - __instance.health;
                if (missing > 0 && missing < 3)
                {
                    amount = Mathf.Max(1, Mathf.RoundToInt(amount * (missing / 3f)));
                }
            }

            return true;
        }
    }

    [HarmonyPatch(typeof(InventoryItemToolManager), "CanChangeEquips", new Type[0])]
    internal static class EquipAnywherePatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!AssistPlugin.EquipAnywhere.Value)
            {
                return true;
            }

            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryItemToolManager), "CanChangeEquips",
        new[]
        {
            typeof(ToolItemType),
            typeof(InventoryItemToolManager.CanChangeEquipsTypes),
            typeof(TeamCherry.Localization.LocalisedString)
        })]
    internal static class EquipAnywhereTypedPatch
    {
        private static bool Prefix(ref bool __result)
        {
            if (!AssistPlugin.EquipAnywhere.Value)
            {
                return true;
            }

            __result = true;
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryPaneList), nameof(InventoryPaneList.OnClosingInventory))]
    internal static class EquipAnywhereRefreshPatch
    {
        private static void Postfix()
        {
            if (AssistPlugin.EquipAnywhere.Value)
            {
                // The game normally sends this when leaving a bench.
                ToolItemManager.SendEquippedChangedEvent(false);
            }
        }
    }

    [HarmonyPatch(typeof(HeroController), "TickDeliveryItems")]
    internal static class NoDeliveryTimersPatch
    {
        private static bool Prefix()
        {
            return !AssistPlugin.NoDeliveryTimers.Value;
        }
    }

    [HarmonyPatch(typeof(GameMap), "TryOpenQuickMap")]
    internal static class InstantMapPatch
    {
        private static void Postfix()
        {
            if (!AssistPlugin.InstantMapUpdates.Value)
            {
                return;
            }

            PlayerData data = PlayerData.instance;
            GameManager manager = GameManager.instance;
            if (data != null && data.hasQuill && manager != null)
            {
                manager.UpdateGameMap();
            }
        }
    }
}
