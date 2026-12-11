using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// The map only shows Hornet when the Compass tool is equipped, which costs a
    /// tool slot just to know where you are. This keeps the marker visible on the
    /// world map without the tool, leaving the game's own positioning to move it.
    /// </summary>
    [HarmonyPatch(typeof(GameMap), nameof(GameMap.PositionCompassAndCorpse))]
    internal static class MapCompassPatch
    {
        private static readonly AccessTools.FieldRef<GameMap, GameObject> Icon =
            AccessTools.FieldRefAccess<GameMap, GameObject>("compassIcon");

        private static readonly AccessTools.FieldRef<GameMap, bool> Displaying =
            AccessTools.FieldRefAccess<GameMap, bool>("displayingCompass");

        private static void Postfix(GameMap __instance)
        {
            if (!AssistPlugin.ShowPlayerWithoutCompass.Value || HeroController.instance == null)
            {
                return;
            }

            GameObject icon = Icon(__instance);
            if (icon == null)
            {
                return;
            }

            if (!icon.activeSelf)
            {
                icon.SetActive(true);
            }

            Displaying(__instance) = true;
        }
    }

    /// <summary>
    /// The quick map (InventoryWideMap) keeps its own compass icon and hides it
    /// unless the Compass tool is equipped. Reuse the class's own positioning
    /// helper so the marker lands on the same map node as the real compass.
    /// </summary>
    [HarmonyPatch(typeof(InventoryWideMap), "UpdatePositions")]
    internal static class QuickMapCompassPatch
    {
        private static readonly FieldInfo IconField =
            typeof(InventoryWideMap).GetField("compassIcon",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo PositionIconMethod =
            typeof(InventoryWideMap).GetMethod("PositionIcon",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static void Postfix(InventoryWideMap __instance)
        {
            if (!AssistPlugin.ShowPlayerWithoutCompass.Value || HeroController.instance == null)
            {
                return;
            }

            GameManager manager = GameManager.instance;
            GameMap map = manager == null ? null : manager.gameMap;
            if (map == null || map.IsLostInAbyssPreMap())
            {
                return;
            }

            Transform icon = IconField == null ? null : IconField.GetValue(__instance) as Transform;
            if (icon == null || PositionIconMethod == null)
            {
                return;
            }

            Vector2 bounds = map.GetCompassPositionLocalBounds(out var zone);
            PositionIconMethod.Invoke(__instance, new object[] { icon, bounds, true, zone });
        }
    }
}
