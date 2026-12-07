using System.Collections.Generic;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Slows enemy projectiles without shortening their reach. Scaling only the
    /// launch velocity makes gravity win and the shot falls short, so the launch
    /// velocity is scaled by k and gravity by k^2: the arc keeps its shape and
    /// range, and only the time spent flying grows by 1/k.
    /// </summary>
    internal class ProjectilePacer : MonoBehaviour
    {
        private sealed class Entry
        {
            public GameObject Body;
            public float BaseGravity;
            public bool WasActive;
        }

        private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();
        private readonly HashSet<string> _logged = new HashSet<string>();
        private float _timer;

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f)
            {
                return;
            }

            _timer = 0.1f;

            if (!AssistPlugin.EnableProjectileSlow.Value)
            {
                return;
            }

            float mult = Mathf.Clamp(AssistPlugin.ProjectileSpeed.Value, 0.1f, 1f);
            if (mult >= 1f)
            {
                return;
            }

            DamageHero[] damagers = UnityEngine.Object.FindObjectsByType<DamageHero>(FindObjectsSortMode.None);
            for (int i = 0; i < damagers.Length; i++)
            {
                DamageHero damager = damagers[i];
                if (damager == null)
                {
                    continue;
                }

                GameObject go = damager.gameObject;
                if (go.GetComponentInParent<HealthManager>() != null || go.GetComponentInParent<HeroController>() != null)
                {
                    continue;
                }

                Rigidbody2D body = go.GetComponentInParent<Rigidbody2D>();
                if (body == null)
                {
                    if (AssistPlugin.LogEnemyAnimations.Value && _logged.Add(go.name))
                    {
                        System.Text.StringBuilder components = new System.Text.StringBuilder();
                        MonoBehaviour[] behaviours = go.GetComponentsInChildren<MonoBehaviour>(true);
                        for (int j = 0; j < behaviours.Length; j++)
                        {
                            if (behaviours[j] == null)
                            {
                                continue;
                            }

                            if (components.Length > 0)
                            {
                                components.Append(", ");
                            }

                            components.Append(behaviours[j].GetType().Name);
                        }

                        AssistPlugin.Log.LogInfo($"[projectile] {go.name}: no Rigidbody2D; components {components}");

                        PlayMakerFSM[] fsms = go.GetComponentsInChildren<PlayMakerFSM>(true);
                        for (int j = 0; j < fsms.Length; j++)
                        {
                            if (fsms[j] != null)
                            {
                                AssistPlugin.Log.LogInfo(
                                    $"[projectile] {go.name} fsm '{fsms[j].FsmName}' at state '{fsms[j].ActiveStateName}'");
                            }
                        }
                    }

                    continue;
                }

                int id = body.GetInstanceID();
                if (ProjectileSlow.Patched.Contains(id))
                {
                    continue;
                }

                if (!_entries.TryGetValue(id, out Entry entry) || entry.Body != body.gameObject)
                {
                    entry = new Entry
                    {
                        Body = body.gameObject,
                        BaseGravity = body.gravityScale,
                        WasActive = false
                    };
                    _entries[id] = entry;

                    if (AssistPlugin.LogEnemyAnimations.Value && _logged.Add(body.gameObject.name))
                    {
                        AssistPlugin.Log.LogInfo(
                            $"[projectile] {body.gameObject.name}: speed {body.linearVelocity.magnitude:0.00}, gravity {body.gravityScale:0.00}");
                    }
                }

                if (!body.gameObject.activeInHierarchy)
                {
                    entry.WasActive = false;
                    continue;
                }

                if (entry.WasActive)
                {
                    continue;
                }

                // Fresh launch, either the first one or a pooled object coming back.
                entry.WasActive = true;
                body.linearVelocity *= mult;
                body.gravityScale = entry.BaseGravity * mult * mult;
            }
        }
    }
}
