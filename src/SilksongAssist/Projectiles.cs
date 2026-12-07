using System.Collections.Generic;
using HarmonyLib;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Enemy projectiles and flying attack objects are enemies to the eye but not
    /// to the game: they carry a DamageHero and no HealthManager. Scaling the
    /// velocity the FSM sets when they fire gives back tracking time.
    /// </summary>
    internal static class ProjectileSlow
    {
        internal static readonly HashSet<int> Patched = new HashSet<int>();

        internal static void Scale(GameObject go)
        {
            if (!AssistPlugin.EnableProjectileSlow.Value)
            {
                return;
            }

            float mult = Mathf.Clamp(AssistPlugin.ProjectileSpeed.Value, 0.1f, 1f);
            if (mult >= 1f || go == null)
            {
                return;
            }

            if (go.GetComponentInParent<HealthManager>() != null || go.GetComponentInParent<HeroController>() != null)
            {
                return;
            }

            if (go.GetComponent<DamageHero>() == null && go.GetComponentInChildren<DamageHero>() == null)
            {
                return;
            }

            Rigidbody2D body = go.GetComponent<Rigidbody2D>();
            if (body != null)
            {
                body.linearVelocity *= mult;
                Patched.Add(body.gameObject.GetInstanceID());
            }
        }
    }

    [HarmonyPatch(typeof(SetVelocity2d), "DoSetVelocity")]
    internal static class SetVelocity2dPatch
    {
        private static void Postfix(SetVelocity2d __instance)
        {
            ProjectileSlow.Scale(__instance.Fsm == null ? null : __instance.Fsm.GameObject);
        }
    }

    [HarmonyPatch(typeof(SetVelocityByScale), "DoSetVelocity")]
    internal static class SetVelocityByScalePatch
    {
        private static void Postfix(SetVelocityByScale __instance)
        {
            ProjectileSlow.Scale(__instance.Fsm == null ? null : __instance.Fsm.GameObject);
        }
    }

    [HarmonyPatch(typeof(ProjectileVelocityManager), "UpdateVelocity")]
    internal static class ProjectileVelocityManagerPatch
    {
        private static void Postfix(ProjectileVelocityManager __instance)
        {
            ProjectileSlow.Scale(__instance.gameObject);
        }
    }

    /// <summary>
    /// Drops a configurable share of enemy projectile spawns outright, so a volley
    /// becomes readable instead of a wall. Non-projectile spawns are untouched.
    /// </summary>
    internal static class ProjectileDensity
    {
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
