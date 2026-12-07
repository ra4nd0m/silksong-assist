using System.Collections.Generic;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Drops a configurable share of enemy projectile spawns outright, so a volley
    /// becomes readable instead of a wall. Non-projectile spawns are untouched.
    /// </summary>
    internal static class ProjectileDensity
    {
        private static readonly HashSet<string> Logged = new HashSet<string>();

        internal static bool AllowSpawn(GameObject prefab)
        {
            if (!AssistPlugin.EnableProjectileDensity.Value || prefab == null)
            {
                return true;
            }

            float density = Mathf.Clamp(AssistPlugin.ProjectileDensity.Value, 0f, 1f);
            if (density >= 1f || !IsEnemyAttack(prefab))
            {
                return true;
            }

            if (AssistPlugin.LogEnemyAnimations.Value && Logged.Add(prefab.name))
            {
                AssistPlugin.Log.LogInfo($"[spawn] thinning '{prefab.name}' to {density:0.00}");
            }

            return Random.value < density;
        }

        private static bool IsEnemyAttack(GameObject prefab)
        {
            if (prefab.GetComponentInParent<HealthManager>() != null
                || prefab.GetComponentInChildren<HealthManager>(true) != null)
            {
                return false;
            }

            return prefab.GetComponent<DamageHero>() != null
                || prefab.GetComponentInChildren<DamageHero>(true) != null;
        }
    }

    [HarmonyPatch(typeof(SpawnObjectFromGlobalPool), "OnEnter")]
    internal static class SpawnObjectDensityPatch
    {
        private static bool Prefix(SpawnObjectFromGlobalPool __instance)
        {
            return ProjectileDensity.AllowSpawn(__instance.gameObject == null ? null : __instance.gameObject.Value);
        }
    }

    [HarmonyPatch(typeof(SpawnObjectFromGlobalPoolV2), "OnEnter")]
    internal static class SpawnObjectV2DensityPatch
    {
        private static bool Prefix(SpawnObjectFromGlobalPoolV2 __instance)
        {
            return ProjectileDensity.AllowSpawn(__instance.gameObject == null ? null : __instance.gameObject.Value);
        }
    }
}
