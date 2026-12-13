using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using SilksongCore;
using UnityEngine;

namespace SilksongCompanion
{
    /// <summary>Small standalone panel: what is still missing, live, without hooks.</summary>
    internal class CompanionMenu : MonoBehaviour
    {
        private static readonly Dictionary<string, string> CategoryNames = new Dictionary<string, string>
        {
            { "CollectableItemBasic", "Pickups" },
            { "CollectableItemMemento", "Mementos" },
            { "CollectableRelic", "Relics" },
            { "CollectableItemStack", "Stacks" },
            { "PlayerDataCollectable", "Progress items" },
            { "ToolItemBasic", "Tools" },
            { "ToolItemToggleState", "Tools (toggle)" },
            { "ToolItemLerpStates", "Tools (lerp)" },
            { "FsmGrant", "FSM grants" },
            { "Quest", "Quest items" },
        };

        private bool _open;
        private KeyCode _key = KeyCode.F7;
        private List<Placement> _placements;
        private List<CategoryProgress> _categories = new List<CategoryProgress>();
        private readonly List<SceneProgress> _missingScenes = new List<SceneProgress>();
        private float _nextRefresh;
        private Vector2 _scroll;
        private bool _warned;

        private GUIStyle _title;
        private GUIStyle _text;
        private GUIStyle _small;

        private void Awake()
        {
            if (Enum.TryParse(CompanionPlugin.MenuKeyName.Value, true, out KeyCode parsed))
            {
                _key = parsed;
            }
        }

        private void Update()
        {
            if (Input.GetKeyDown(_key))
            {
                _open = !_open;
                if (_open)
                {
                    Refresh();
                }
            }

            if (_open && Input.GetKeyDown(KeyCode.Escape))
            {
                _open = false;
            }

            if (!_open || Time.unscaledTime < _nextRefresh)
            {
                return;
            }

            _nextRefresh = Time.unscaledTime + 2f;
            Refresh();
        }

        private void Refresh()
        {
            if (_placements == null)
            {
                string path = Path.Combine(Paths.PluginPath, "collectibles.json");
                _placements = PlacementSet.Load(path);
                if (_placements.Count == 0 && !_warned)
                {
                    _warned = true;
                    CompanionPlugin.Log.LogWarning($"Companion: no placements at {path}");
                }
            }

            if (_placements == null || _placements.Count == 0)
            {
                return;
            }

            _categories = Progress.ByCategory(_placements);
            _missingScenes.Clear();
            foreach (SceneProgress scene in Progress.ByScene(_placements))
            {
                if (scene.Missing > 0)
                {
                    _missingScenes.Add(scene);
                }
            }
        }

        private void OnGUI()
        {
            if (!_open)
            {
                return;
            }

            if (_categories.Count == 0)
            {
                Refresh();
            }

            EnsureStyles();

            float width = Mathf.Min(720f, Screen.width - 80f);
            float height = Mathf.Min(680f, Screen.height - 80f);
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            GUI.Box(panel, string.Empty);
            GUI.Label(new Rect(panel.x + 24f, panel.y + 16f, width - 48f, 32f), "Silksong Companion", _title);
            GUI.Label(
                new Rect(panel.x + 24f, panel.y + 48f, width - 48f, 22f),
                "Live progress from the running game. F7 to close.",
                _small);

            float y = panel.y + 80f;
            if (_placements == null || _placements.Count == 0)
            {
                GUI.Label(new Rect(panel.x + 24f, y, width - 48f, 24f), "collectibles.json not found in BepInEx/plugins.", _text);
                return;
            }

            int missing = 0;
            int placed = _placements.Count;
            foreach (CategoryProgress category in _categories)
            {
                missing += category.Missing;
            }

            GUI.Label(
                new Rect(panel.x + 24f, y, width - 48f, 26f),
                $"Missing {missing} of {placed} tracked placements",
                _text);
            y += 34f;

            foreach (CategoryProgress category in _categories)
            {
                string label = CategoryNames.TryGetValue(category.Category, out string friendly)
                    ? friendly
                    : category.Category;

                GUI.Label(
                    new Rect(panel.x + 32f, y, width - 64f, 20f),
                    $"{label}: {category.Found}/{category.Placed} found, {category.Missing} left",
                    _small);
                y += 20f;
            }

            y += 10f;
            GUI.Label(new Rect(panel.x + 24f, y, width - 48f, 22f), "Areas with something left", _text);
            y += 26f;

            Rect listRect = new Rect(panel.x + 24f, y, width - 48f, panel.yMax - y - 44f);
            Rect viewRect = new Rect(0f, 0f, listRect.width - 20f, Mathf.Max(listRect.height, _missingScenes.Count * 22f));
            _scroll = GUI.BeginScrollView(listRect, _scroll, viewRect);
            for (int i = 0; i < _missingScenes.Count; i++)
            {
                SceneProgress scene = _missingScenes[i];
                GUI.Label(
                    new Rect(0f, i * 22f, viewRect.width, 20f),
                    $"{scene.Scene} — {scene.Missing} left of {scene.Placed}",
                    _small);
            }

            GUI.EndScrollView();

            GUI.Label(
                new Rect(panel.x + 24f, panel.yMax - 30f, width - 48f, 20f),
                "Scene ids are the game's own. Wiki names land here once the map table is filled in.",
                _small);
        }

        private void EnsureStyles()
        {
            if (_title != null)
            {
                return;
            }

            _title = new GUIStyle(GUI.skin.label)
            {
                fontSize = 24,
                fontStyle = FontStyle.Bold,
            };
            _text = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 14 };
        }
    }
}
