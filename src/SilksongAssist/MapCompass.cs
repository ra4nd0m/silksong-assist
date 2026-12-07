using HarmonyLib;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// The map only shows Hornet when the Compass tool is equipped, which costs a
    /// tool slot just to know where you are. This keeps the marker visible on the
    /// world map and the quick map without the tool, while leaving the game's own
    /// positioning logic (GameMap.Update) to move it.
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
}
