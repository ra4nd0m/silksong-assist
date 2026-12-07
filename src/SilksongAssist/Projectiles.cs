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
    /// by k and gravity by k^2, which keeps the arc's shape and only stretches the
    /// flight time. Every tracked body keeps its original gravity so pooled reuse
    /// and disabling the feature restore it cleanly.
    /// </summary>
    internal static class ProjectileSlow
    {
        private sealed class Entry
        {
            public GameObject Body;
            public Rigidbody2D Rigidbody;
            public float BaseGravity;
            public Vector2 LastWritten;
            public bool Active;
            public bool GravityScaled;
        }

        private static readonly Dictionary<int, Entry> Entries = new Dictionary<int, Entry>();
        internal static readonly HashSet<int> Patched = new HashSet<int>();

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
            if (!Entries.TryGetValue(id, out Entry entry) || entry.Body != body.gameObject)
            {
                entry = new Entry { Body = body.gameObject, Rigidbody = body, BaseGravity = body.gravityScale };
                Entries[id] = entry;
            }

            if (!body.gameObject.activeInHierarchy)
            {
                entry.Active = false;
                return;
            }

            if (!entry.Active)
            {
                // Fresh launch, including a pooled object coming back into use.
                entry.Active = true;
                entry.GravityScaled = false;
                entry.LastWritten = body.linearVelocity;
                if (body.gravityScale != entry.BaseGravity)
                {
                    body.gravityScale = entry.BaseGravity;
                }
            }

            Vector2 velocity = body.linearVelocity;

            // Some FSM actions re-apply their velocity every frame, and some read
            // the current velocity as their base. Only scale values we have not
            // produced ourselves, or the speed decays frame after frame.
            if ((velocity - entry.LastWritten).sqrMagnitude < 0.0001f)
            {
                return;
            }

            body.linearVelocity = velocity * mult;
            entry.LastWritten = body.linearVelocity;

            if (!entry.GravityScaled)
            {
                entry.GravityScaled = true;
                body.gravityScale = entry.BaseGravity * mult * mult;
            }

            Patched.Add(id);
        }

        /// <summary>Restores original gravity and forgets everything we touched.</summary>
        internal static void RestoreAll()
        {
            foreach (Entry entry in Entries.Values)
            {
                if (entry.Rigidbody != null && entry.GravityScaled)
                {
                    entry.Rigidbody.gravityScale = entry.BaseGravity;
                }
            }

            Entries.Clear();
            Patched.Clear();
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
    /// becomes readable instead of a wall. The suppressed action still finishes, so
    /// its FSM does not wait for a completion that will never arrive.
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
            if (ProjectileDensity.AllowSpawn(__instance.gameObject == null ? null : __instance.gameObject.Value))
            {
                return true;
            }

            __instance.Finish();
            return false;
        }
    }

    [HarmonyPatch(typeof(SpawnObjectFromGlobalPoolV2), "OnEnter")]
    internal static class SpawnObjectV2DensityPatch
    {
        private static bool Prefix(SpawnObjectFromGlobalPoolV2 __instance)
        {
            if (ProjectileDensity.AllowSpawn(__instance.gameObject == null ? null : __instance.gameObject.Value))
            {
                return true;
            }

            __instance.Finish();
            return false;
        }
    }
}
