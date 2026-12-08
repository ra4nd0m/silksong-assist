using HarmonyLib;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Caps the brightness of sprite flashers, which the game uses for hit flashes,
    /// pickups and a good number of effect cues. Amounts are scaled rather than
    /// removed, so a flash still reads as feedback instead of a strobe.
    /// </summary>
    internal static class FlashControl
    {
        internal static float Strength => Mathf.Clamp01(AssistPlugin.FlashStrength.Value);

        internal static bool Active => AssistPlugin.ReduceFlashes.Value && Strength < 1f;
    }

    [HarmonyPatch(typeof(SpriteFlash), "SetParams")]
    internal static class SpriteFlashAmountPatch
    {
        private static void Prefix(ref float flashAmount)
        {
            if (FlashControl.Active)
            {
                flashAmount *= FlashControl.Strength;
            }
        }
    }

    [HarmonyPatch(typeof(FlashMaterialGroup), "Update")]
    internal static class FlashMaterialGroupPatch
    {
        private static readonly AccessTools.FieldRef<FlashMaterialGroup, Material> MaterialRef =
            AccessTools.FieldRefAccess<FlashMaterialGroup, Material>("material");

        private static void Postfix(FlashMaterialGroup __instance)
        {
            if (!FlashControl.Active)
            {
                return;
            }

            Material material = MaterialRef(__instance);
            if (material != null)
            {
                material.SetFloat("_FlashAmount", __instance.flashAmount * FlashControl.Strength);
            }
        }
    }

    /// <summary>
    /// The full-screen white flash is a SimpleSpriteFade lerping towards its
    /// fade-in colour. Dimming that colour keeps the transition without the
    /// whole screen going white.
    /// </summary>
    [HarmonyPatch(typeof(SimpleSpriteFade), "Awake")]
    internal static class WhiteFlashFadePatch
    {
        private static void Postfix(SimpleSpriteFade __instance)
        {
            if (!FlashControl.Active)
            {
                return;
            }

            Color colour = __instance.fadeInColor;
            colour.a *= FlashControl.Strength;
            __instance.fadeInColor = colour;
        }
    }

    [HarmonyPatch(typeof(SpriteFlash), "flashBenchRest")]
    internal static class BenchRestFlashPatch
    {
        private static bool Prefix()
        {
            return !FlashControl.Active;
        }
    }
}
