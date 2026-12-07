using HarmonyLib;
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
        private static void Prefix(ref tk2dSpriteAnimationClip clip, ref float clipStartTime, ref float overrideFps, tk2dSpriteAnimator __instance)
        {
            if (clip == null || __instance == null)
            {
                return;
            }

            float speed = Mathf.Clamp(AssistPlugin.TelegraphSpeed.Value, 0.2f, 1f);
            GameObject go = __instance.gameObject;

            if (speed >= 1f || go == null || go.GetComponentInParent<HealthManager>() == null || go.GetComponentInParent<HeroController>() != null)
            {
                return;
            }

            // Clip naming is inconsistent, so the FSM's current state is the fallback.
            if (!IsAnticipation(clip.name) && !EnemyState.IsAnticipating(go))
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

            if (remaining < minimum)
            {
                fps = frames / (start + minimum);
            }

            overrideFps = fps;
        }

        private static bool IsAnticipation(string clipName)
        {
            if (string.IsNullOrEmpty(clipName))
            {
                return false;
            }

            string name = clipName.ToLowerInvariant();
            return name.Contains("antic") || name.Contains("windup") || name.Contains("wind up") || name.Contains("telegraph");
        }
    }
}
