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
}
