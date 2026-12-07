using System.Collections.Generic;
using HarmonyLib;
using HutongGames.PlayMaker;
using HutongGames.PlayMaker.Actions;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Enemy projectiles are recognised by carrying a DamageHero while having no
    /// HealthManager of their own. They are slowed by scaling the launch velocity
    /// by k and gravity by k^2, which keeps the arc's shape and reach and only
    /// stretches the flight time.
    /// </summary>
    internal static class ProjectileSlow
    {
        internal static readonly HashSet<int> Patched = new HashSet<int>();

        private static readonly Dictionary<int, Vector2> LastApplied = new Dictionary<int, Vector2>();
        private static readonly HashSet<int> GravityScaled = new HashSet<int>();

        internal static void Apply(GameObject go)
        {
            if (!AssistPlugin.EnableProjectileSlow.Value || go == null)
            {
                return;
            }

            float mult = Mathf.Clamp(AssistPlugin.ProjectileSpeed.Value, 0.1f, 1f);
            if (mult >= 1f)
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

            Rigidbody2D body = go.GetComponentInParent<Rigidbody2D>();
            if (body == null)
            {
                return;
            }

            int id = body.GetInstanceID();
            Vector2 velocity = body.linearVelocity;

            // Some FSM actions re-apply their velocity every frame, and some read
            // the current velocity as their base. Only scale values we have not
            // produced ourselves, or the speed decays frame after frame.
            if (LastApplied.TryGetValue(id, out Vector2 previous)
                && (velocity - previous).sqrMagnitude < 0.0001f)
            {
                return;
            }

            body.linearVelocity = velocity * mult;
            LastApplied[id] = body.linearVelocity;
            Patched.Add(id);

            if (GravityScaled.Add(id))
            {
                body.gravityScale *= mult * mult;
            }
        }
    }

    [HarmonyPatch(typeof(SetVelocity2d), "DoSetVelocity")]
    internal static class SetVelocity2dPatch
    {
        private static void Postfix(SetVelocity2d __instance)
        {
            ProjectileSlow.Apply(Target(__instance.Fsm, __instance.gameObject));
        }

        internal static GameObject Target(Fsm fsm, FsmOwnerDefault ownerDefault)
        {
            if (fsm == null)
            {
                return null;
            }

            GameObject target = fsm.GetOwnerDefaultTarget(ownerDefault);
            return target != null ? target : fsm.GameObject;
        }
    }

    [HarmonyPatch(typeof(SetVelocityByScale), "DoSetVelocity")]
    internal static class SetVelocityByScalePatch
    {
        private static void Postfix(SetVelocityByScale __instance)
        {
            ProjectileSlow.Apply(SetVelocity2dPatch.Target(__instance.Fsm, __instance.gameObject));
        }
    }

    [HarmonyPatch(typeof(ProjectileVelocityManager), "UpdateVelocity")]
    internal static class ProjectileVelocityManagerPatch
    {
        private static void Postfix(ProjectileVelocityManager __instance)
        {
            ProjectileSlow.Apply(__instance.gameObject);
        }
    }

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
