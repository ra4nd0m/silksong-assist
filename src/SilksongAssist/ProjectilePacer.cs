using System.Collections.Generic;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Some enemy projectiles never ask PlayMaker for a velocity - they are just
    /// rigidbodies with a bouncy collider. For those, cap the speed they are
    /// allowed to travel at, measured from their own launch speed.
    /// </summary>
    internal class ProjectilePacer : MonoBehaviour
    {
        private sealed class Entry
        {
            public GameObject Body;
            public float BaseSpeed;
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

            _timer = 0.25f;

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
                        AssistPlugin.Log.LogInfo($"[projectile] {go.name}: no Rigidbody2D, cannot pace by speed");
                    }

                    continue;
                }

                int id = body.GetInstanceID();
                if (ProjectileSlow.Patched.Contains(id))
                {
                    continue;
                }

                Vector2 velocity = body.linearVelocity;
                float speed = velocity.magnitude;

                if (!_entries.TryGetValue(id, out Entry entry) || entry.Body != body.gameObject)
                {
                    entry = new Entry { Body = body.gameObject, BaseSpeed = speed, WasActive = body.gameObject.activeInHierarchy };
                    _entries[id] = entry;

                    if (AssistPlugin.LogEnemyAnimations.Value && _logged.Add(body.gameObject.name))
                    {
                        AssistPlugin.Log.LogInfo($"[projectile] {body.gameObject.name}: speed {speed:0.0}");
                    }
                }
                else if (!body.gameObject.activeInHierarchy)
                {
                    entry.WasActive = false;
                    continue;
                }
                else if (!entry.WasActive)
                {
                    // Reactivated from the pool: this is a fresh shot.
                    entry.WasActive = true;
                    entry.BaseSpeed = speed;
                }

                if (speed > entry.BaseSpeed * 1.2f)
                {
                    entry.BaseSpeed = speed;
                }

                float cap = entry.BaseSpeed * mult;
                if (speed > cap * 1.02f && speed > 0.01f)
                {
                    body.linearVelocity = velocity / speed * cap;
                }
            }
        }
    }
}
