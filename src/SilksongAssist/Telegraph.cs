using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using HutongGames.PlayMaker;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Enemy wind-ups are sprite animations, not timed waits, so the only way to
    /// give them back their reaction time is to play the anticipation clip slower.
    /// </summary>
    [HarmonyPatch(typeof(tk2dSpriteAnimator), "Play", new[]
    {
        typeof(tk2dSpriteAnimationClip),
        typeof(float),
        typeof(float)
    })]
    internal static class EnemyTelegraphPatch
    {
        private static readonly HashSet<string> Seen = new HashSet<string>();

        private static void Prefix(ref tk2dSpriteAnimationClip clip, ref float clipStartTime, ref float overrideFps, tk2dSpriteAnimator __instance)
        {
            if (clip == null || __instance == null)
            {
                return;
            }

            GameObject go = __instance.gameObject;
            if (go == null
                || go.GetComponentInParent<HealthManager>() == null
                || go.GetComponentInParent<HeroController>() != null)
            {
                return;
            }

            // Clip naming is inconsistent, so the FSM's current state is the fallback.
            // Entrance clips (spawn, wake, emerge) lead into attacks but are not
            // wind-ups. Slowing them just delays the enemy existing.
            bool appearing = EnemyState.IsAppearanceName(clip.name) || EnemyState.IsAppearing(go);
            bool anticipation = !appearing && (IsAnticipation(clip.name) || EnemyState.IsAnticipating(go));

            if (AssistPlugin.LogEnemyAnimations.Value)
            {
                LogClip(clip.name, go, anticipation);
            }

            bool attacking = false;
            float speed;
            if (anticipation)
            {
                speed = AssistPlugin.EnableTelegraph.Value
                    ? Mathf.Clamp(AssistPlugin.TelegraphSpeed.Value, 0.2f, 1f)
                    : 1f;
            }
            else
            {
                attacking = EnemyState.IsAttacking(go);
                speed = attacking && AssistPlugin.EnableAttackAnim.Value
                    ? Mathf.Clamp(AssistPlugin.AttackAnimSpeed.Value, 0.3f, 1f)
                    : 1f;
            }

            if (speed >= 1f)
            {
                return;
            }

            float baseFps = overrideFps > 0f ? overrideFps : clip.fps;
            int frames = clip.frames == null ? 0 : clip.frames.Length;
            if (baseFps <= 0f || frames <= 0)
            {
                return;
            }

            float fps = baseFps * speed;
            float start = Mathf.Max(0f, clipStartTime);
            float minimum = Mathf.Max(0f, AssistPlugin.MinTelegraphSeconds.Value);
            float remaining = frames / fps - start;

            // The floor only exists to guarantee reaction time on a wind-up. An
            // attack swing has already started, so it just plays slower.
            if (anticipation && !attacking && remaining < minimum)
            {
                fps = frames / (start + minimum);
            }

            overrideFps = fps;
        }

        private static void LogClip(string clipName, GameObject go, bool anticipation)
        {
            StringBuilder states = new StringBuilder();
            PlayMakerFSM[] fsms = go.GetComponentsInChildren<PlayMakerFSM>(true);
            for (int i = 0; i < fsms.Length; i++)
            {
                if (fsms[i] != null && !string.IsNullOrEmpty(fsms[i].ActiveStateName))
                {
                    if (states.Length > 0)
                    {
                        states.Append(" / ");
                    }

                    states.Append(fsms[i].FsmName).Append(':').Append(fsms[i].ActiveStateName);
                }
            }

            string key = $"{go.name}|{clipName}|{states}";
            if (Seen.Add(key))
            {
                AssistPlugin.Log.LogInfo($"[anim] {go.name} clip='{clipName}' antic={anticipation} states={states}");
            }
        }

        private static bool IsAnticipation(string clipName)
        {
            if (string.IsNullOrEmpty(clipName))
            {
                return false;
            }

            string name = clipName.ToLowerInvariant();
            return name.Contains("antic") || name.Contains("windup") || name.Contains("wind up")
                || name.Contains("telegraph") || name.Contains("tell") || name.Contains("prep")
                || name.Contains("ready") || name.Contains("raise") || name.Contains("aim")
                || name.Contains("gather");
        }
    }
}
