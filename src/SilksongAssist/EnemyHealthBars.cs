using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Draws a small number-and-bar panel under each enemy that is close and on
    /// screen, and a larger one under bosses listed by BossSceneController. Max
    /// health is remembered per HealthManager, so the numbers stay honest as the
    /// enemy is damaged.
    /// </summary>
    internal class EnemyHealthBars : MonoBehaviour
    {
        private sealed class Bar
        {
            public HealthManager Manager;
            public Collider2D Collider;
            public float MaxHp;
            public float LastSeen;
            public bool Boss;
        }

        private const float Range = 60f;
        private const float RescanInterval = 0.5f;

        private readonly Dictionary<int, Bar> _bars = new Dictionary<int, Bar>();
        private float _nextScan;
        private float _fontScale = -1f;
        private Font _font;
        private GUIStyle _text;

        internal static EnemyHealthBars Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        internal static void NoteHealth(HealthManager manager)
        {
            if (Instance == null || manager == null)
            {
                return;
            }

            Instance.Note(manager);
        }

        private void Note(HealthManager manager)
        {
            int id = manager.GetInstanceID();
            if (_bars.TryGetValue(id, out Bar bar))
            {
                bar.MaxHp = Mathf.Max(bar.MaxHp, manager.hp);
            }
            else
            {
                _bars[id] = new Bar { Manager = manager, MaxHp = manager.hp, LastSeen = Time.unscaledTime };
            }
        }

        private void Update()
        {
            if (!AssistPlugin.EnableHealthBars.Value || Time.unscaledTime < _nextScan)
            {
                return;
            }

            _nextScan = Time.unscaledTime + RescanInterval;
            HealthManager[] managers = FindObjectsByType<HealthManager>(
                FindObjectsInactive.Exclude, FindObjectsSortMode.None);

            float now = Time.unscaledTime;
            for (int i = 0; i < managers.Length; i++)
            {
                HealthManager manager = managers[i];
                if (manager == null || manager.hp <= 0 || manager.GetComponent<HeroController>() != null)
                {
                    continue;
                }

                int id = manager.GetInstanceID();
                Bar bar;
                if (_bars.TryGetValue(id, out bar))
                {
                    bar.MaxHp = Mathf.Max(bar.MaxHp, manager.hp);
                }
                else
                {
                    bar = new Bar { Manager = manager, MaxHp = manager.hp };
                    _bars[id] = bar;
                }

                bar.LastSeen = now;
                if (bar.Collider == null)
                {
                    bar.Collider = manager.GetComponent<Collider2D>();
                    if (bar.Collider == null)
                    {
                        bar.Collider = manager.GetComponentInChildren<Collider2D>(true);
                    }
                }
            }

            List<int> stale = null;
            foreach (KeyValuePair<int, Bar> pair in _bars)
            {
                if (pair.Value.Manager == null || now - pair.Value.LastSeen > 2f)
                {
                    stale ??= new List<int>();
                    stale.Add(pair.Key);
                }
            }

            if (stale != null)
            {
                foreach (int id in stale)
                {
                    _bars.Remove(id);
                }
            }

            BossSceneController bossScene = BossSceneController.Instance;
            HealthManager[] bosses = bossScene != null ? bossScene.bosses : null;
            foreach (Bar bar in _bars.Values)
            {
                bool listed = bosses != null && System.Array.IndexOf(bosses, bar.Manager) >= 0;
                bar.Boss = listed || bar.MaxHp >= 150f;
            }
        }

        private void OnGUI()
        {
            if (!AssistPlugin.EnableHealthBars.Value || AssistMenu.OpenForPatches || _bars.Count == 0)
            {
                return;
            }

            PlayerData data = PlayerData.instance;
            if (data != null && data.isInventoryOpen)
            {
                return;
            }

            Camera camera = Camera.main;
            HeroController hero = HeroController.instance;
            if (camera == null || hero == null)
            {
                return;
            }

            float scale = Mathf.Clamp(AssistPlugin.HealthBarScale.Value, 0.5f, 2.5f);
            EnsureStyle(scale);

            Vector2 heroPosition = hero.transform.position;
            bool onlyDamaged = AssistPlugin.HealthBarOnlyDamaged.Value;

            foreach (Bar bar in _bars.Values)
            {
                HealthManager manager = bar.Manager;
                if (manager == null || manager.hp <= 0 || bar.MaxHp <= 0f)
                {
                    continue;
                }

                Vector2 position = manager.transform.position;
                float distance = Vector2.Distance(position, heroPosition);
                bool boss = bar.Boss && AssistPlugin.HealthBarBossBars.Value;
                if (!boss && distance > Range)
                {
                    continue;
                }

                bool damaged = manager.hp < Mathf.RoundToInt(bar.MaxHp);
                if (onlyDamaged && !damaged)
                {
                    continue;
                }

                Vector3 screen = camera.WorldToScreenPoint(GetAnchor(bar, boss));
                if (screen.z <= 0f)
                {
                    continue;
                }

                float x = screen.x;
                float y = Screen.height - screen.y;
                if (x < -80f || x > Screen.width + 80f || y < -80f || y > Screen.height + 80f)
                {
                    continue;
                }

                Draw(bar, x, y, scale, boss);
            }
        }

        private static Vector3 GetAnchor(Bar bar, bool boss)
        {
            HealthManager manager = bar.Manager;
            Collider2D collider = bar.Collider;
            float bottom = collider != null ? collider.bounds.min.y : manager.transform.position.y - 1f;
            float gap = boss ? 0.55f : 0.25f;
            return new Vector3(manager.transform.position.x, bottom - gap, 0f);
        }

        private void Draw(Bar bar, float x, float y, float scale, bool boss)
        {
            int hp = Mathf.Max(0, bar.Manager.hp);
            int max = Mathf.Max(1, Mathf.RoundToInt(bar.MaxHp));
            float fraction = Mathf.Clamp01((float)hp / max);

            float width = (boss ? 240f : 64f) * scale;
            float height = (boss ? 12f : 5f) * scale;

            Rect background = new Rect(x - width * 0.5f, y, width, height);
            Color previous = GUI.color;

            GUI.color = new Color(0f, 0f, 0f, 0.65f);
            GUI.DrawTexture(background, Texture2D.whiteTexture);

            Color fill = boss
                ? Color.Lerp(new Color(0.85f, 0.25f, 0.2f), new Color(0.95f, 0.78f, 0.3f), fraction)
                : Color.Lerp(new Color(0.85f, 0.2f, 0.2f), new Color(0.4f, 0.85f, 0.4f), fraction);

            GUI.color = fill;
            GUI.DrawTexture(new Rect(background.x, background.y, Mathf.Max(1f, background.width * fraction), height),
                Texture2D.whiteTexture);

            GUI.color = previous;

            string label = boss
                ? $"{bar.Manager.name}   {hp}/{max}"
                : (AssistPlugin.HealthBarNumbers.Value ? $"{hp}/{max}" : string.Empty);

            if (label.Length > 0)
            {
                Rect textRect = new Rect(x - width, background.yMax + 2f * scale, width * 2f, 22f * scale);
                GUI.Label(textRect, label, _text);
            }
        }

        private void EnsureStyle(float scale)
        {
            Font font = AssistPlugin.UseGameFont.Value ? GameFont.Font : null;
            if (_text != null && Mathf.Approximately(_fontScale, scale) && _font == font)
            {
                return;
            }

            _font = font;
            _fontScale = scale;
            _text = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.RoundToInt(11f * scale),
                alignment = TextAnchor.UpperCenter,
            };

            if (font != null)
            {
                _text.font = font;
            }

            _text.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
        }
    }

    /// <summary>Remembers the health an enemy had before a hit landed.</summary>
    [HarmonyPatch(typeof(HealthManager), nameof(HealthManager.Hit))]
    internal static class HealthBarMaxTracker
    {
        private static void Prefix(HealthManager __instance)
        {
            EnemyHealthBars.NoteHealth(__instance);
        }
    }
}
