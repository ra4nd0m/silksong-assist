using GlobalEnums;
using HarmonyLib;
using UnityEngine;

namespace SilksongAssist
{
    [HarmonyPatch(typeof(HeroController), nameof(HeroController.TakeDamage))]
    internal static class HeroTakeDamagePatch
    {
        private static bool Prefix(GameObject go, ref int damageAmount, HazardType hazardType)
        {
            // Body contact only: same collider the enemy wanders around with. If the
            // enemy is mid-swing, its hitbox lives on that same body and must still hurt.
            if (AssistPlugin.ImmuneToContact.Value && hazardType == HazardType.ENEMY && go != null)
            {
                HealthManager enemy = go.GetComponentInParent<HealthManager>();
                if (enemy != null
                    && !EnemyState.IsAttacking(enemy.gameObject)
                    && EnemyState.HasAttackStates(enemy.gameObject))
                {
                    return false;
                }
            }

            if (!AssistPlugin.AffectsPlatformingHazards.Value && IsPlatformingHazard(hazardType))
            {
                return true;
            }

            if (!AssistPlugin.EnableDamageTaken.Value)
            {
                return true;
            }

            float mult = Mathf.Clamp(AssistPlugin.DamageTakenMultiplier.Value, 0f, 1f);
            if (mult < 1f)
            {
                damageAmount = ScaleDamage(damageAmount, mult);
            }

            SilksongCore.CoreEvents.RaiseHeroDamaged(damageAmount);
            return true;
        }

        internal static int ScaleDamage(int amount, float mult)
        {
            if (amount <= 0)
            {
                return amount;
            }

            if (mult <= 0f)
            {
                return 0;
            }

            return Mathf.Max(1, Mathf.CeilToInt(amount * mult));
        }

        private static bool IsPlatformingHazard(HazardType hazardType)
        {
            switch (hazardType)
            {
                case HazardType.SPIKES:
                case HazardType.ACID:
                case HazardType.LAVA:
                case HazardType.COAL:
                case HazardType.COAL_SPIKES:
                case HazardType.ZAP:
                case HazardType.STEAM:
                case HazardType.SINK:
                    return true;
                default:
                    return false;
            }
        }
    }

    [HarmonyPatch(typeof(HeroController), "StartInvulnerable")]
    internal static class HeroInvulnerabilityPatch    {
        private static void Prefix(ref float duration)
        {
            if (!AssistPlugin.EnableInvulnerability.Value)
            {
                return;
            }

            float mult = Mathf.Max(1f, AssistPlugin.InvulnerabilityMultiplier.Value);
            duration *= mult;
        }
    }

    [HarmonyPatch(typeof(HealthManager), nameof(HealthManager.Hit))]
    internal static class EnemyDamagePatch
    {
        private static void Prefix(ref HitInstance hitInstance)
        {
            if (!AssistPlugin.EnableEnemyDamage.Value)
            {
                return;
            }

            float mult = AssistPlugin.EnemyDamageMultiplier.Value;
            if (Mathf.Approximately(mult, 1f) || hitInstance.DamageDealt <= 0)
            {
                return;
            }

            hitInstance.DamageDealt = Mathf.Max(1, Mathf.RoundToInt(hitInstance.DamageDealt * Mathf.Max(0.05f, mult)));
        }
    }

    [HarmonyPatch(typeof(CurrencyManager), nameof(CurrencyManager.AddGeo))]
    internal static class GeoPickupPatch
    {
        private static void Prefix(ref int amount)
        {
            amount = Scaled(amount);
        }

        internal static int Scaled(int amount)
        {
            if (!AssistPlugin.EnableDropMultiplier.Value || amount <= 0)
            {
                return amount;
            }

            float mult = Mathf.Clamp(AssistPlugin.DropMultiplier.Value, 1f, 5f);
            return mult <= 1f ? amount : Mathf.Max(1, Mathf.RoundToInt(amount * mult));
        }
    }

    [HarmonyPatch(typeof(CurrencyManager), nameof(CurrencyManager.AddShards))]
    internal static class ShardPickupPatch
    {
        private static void Prefix(ref int amount)
        {
            amount = GeoPickupPatch.Scaled(amount);
        }
    }

    [HarmonyPatch(typeof(HeroController), "DoSilkRegen")]
    internal static class SilkRegenMarker
    {
        internal static bool Active;

        private static void Prefix()
        {
            Active = true;
        }

        private static void Postfix()
        {
            Active = false;
        }
    }

    [HarmonyPatch(typeof(HeroController), "AddSilk", new[]
    {
        typeof(int),
        typeof(bool),
        typeof(SilkSpool.SilkAddSource),
        typeof(bool)
    })]
    internal static class SilkGainPatch
    {
        private static void Prefix(ref int amount, SilkSpool.SilkAddSource source)
        {
            if (!AssistPlugin.EnableSilkGain.Value
                || SilkRegenMarker.Active
                || source != SilkSpool.SilkAddSource.Normal
                || amount <= 0)
            {
                return;
            }

            float mult = Mathf.Clamp(AssistPlugin.SilkGainMultiplier.Value, 1f, 5f);
            if (mult <= 1f)
            {
                return;
            }

            amount = Mathf.Max(1, Mathf.RoundToInt(amount * mult));
        }
    }

    // The menu lives on Start + Select, but the game binds Start to pause and
    // Select to the inventory. Swallow both while the combo is held or the menu is up.
    internal static class Suppression
    {
        internal static bool Active => AssistMenu.OpenForPatches || AssistMenu.ComboHeld;
    }

    [HarmonyPatch(typeof(GameManager), "PauseGameToggle")]
    internal static class PauseSuppressionPatch
    {
        private static bool Prefix()
        {
            return !Suppression.Active;
        }
    }

    [HarmonyPatch(typeof(InventoryPaneInput), nameof(InventoryPaneInput.GetInventoryButtonPressed))]
    internal static class InventoryButtonSuppressionPatch
    {
        private static bool Prefix(ref InventoryPaneList.PaneTypes __result)
        {
            if (!Suppression.Active)
            {
                return true;
            }

            __result = InventoryPaneList.PaneTypes.None;
            return false;
        }
    }

    [HarmonyPatch(typeof(InventoryPaneInput), nameof(InventoryPaneInput.GetInventoryInputPressed))]
    internal static class InventoryInputSuppressionPatch
    {
        private static bool Prefix(ref InventoryPaneList.PaneTypes __result)
        {
            if (!Suppression.Active)
            {
                return true;
            }

            __result = InventoryPaneList.PaneTypes.None;
            return false;
        }
    }
}
