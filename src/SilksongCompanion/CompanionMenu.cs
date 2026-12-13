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

        private sealed class TotalRow
        {
            public ItemTotal Total;
            public int Placed;
            public int Found;
        }

        private bool _open;
        private KeyCode _key = KeyCode.F7;
        private List<Placement> _placements;
        private List<CategoryProgress> _categories = new List<CategoryProgress>();
        private readonly List<SceneProgress> _missingScenes = new List<SceneProgress>();
        private readonly List<TotalRow> _totals = new List<TotalRow>();
        private float _nextRefresh;
        private Vector2 _scroll;
        private bool _warned;
        private bool _wikiLoaded;

        private GUIStyle _title;
        private GUIStyle _text;
        private GUIStyle _small;

        private void Awake()
        {
            if (Enum.TryParse(CompanionPlugin.MenuKeyName.Value, true, out KeyCode parsed))
            {
                _key = parsed;
            }

            CoreEvents.SaveLoaded += OnSaveLoaded;
        }

        private void OnSaveLoaded()
        {
            // A freshly read save invalidates the counts; refresh on the next frame.
            _nextRefresh = 0f;
        }

        private void OnDestroy()
        {
            CoreEvents.SaveLoaded -= OnSaveLoaded;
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

            if (!_wikiLoaded)
            {
                _wikiLoaded = true;
                Areas.Load(Path.Combine(Paths.PluginPath, "scene_areas.json"));
                Totals.Load(Path.Combine(Paths.PluginPath, "wiki_totals.json"));
            }

            if (_placements == null || _placements.Count == 0)
            {
                return;
            }

            _categories.Clear();
            foreach (CategoryProgress category in Progress.ByCategory(_placements))
            {
                if (category.Missing > 0)
                {
                    _categories.Add(category);
                }
            }

            _missingScenes.Clear();
            foreach (SceneProgress scene in Progress.ByScene(_placements))
            {
                if (scene.Missing > 0)
                {
                    int index = _missingScenes.FindIndex(existing => existing.Scene == scene.Scene);
                    if (index < 0)
                    {
                        _missingScenes.Add(scene);
                    }
                }
            }

            _totals.Clear();
            foreach (ItemTotal total in Totals.All)
            {
                TotalRow row = new TotalRow { Total = total };
                foreach (Placement placement in _placements)
                {
                    if (!string.Equals(placement.Item, total.Item, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    row.Placed++;
                    if (SaveState.IsFound(placement.Scene, placement.Id))
                    {
                        row.Found++;
                    }
                }

                if (row.Placed > 0)
                {
                    _totals.Add(row);
                }
            }
        }

        private void OnGUI()
        {
            if (!_open)
            {
                return;
            }

            if (_placements == null)
            {
                Refresh();
            }

            EnsureStyles();

            float width = Mathf.Min(760f, Screen.width - 80f);
            float height = Mathf.Min(700f, Screen.height - 80f);
            Rect panel = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            GUI.Box(panel, string.Empty);
            GUI.Label(new Rect(panel.x + 24f, panel.y + 14f, width - 48f, 32f), "Silksong Companion", _title);
            GUI.Label(
                new Rect(panel.x + 24f, panel.y + 46f, width - 48f, 22f),
                "Live progress from the running game. F7 closes.",
                _small);

            float y = panel.y + 76f;
            if (_placements == null || _placements.Count == 0)
            {
                GUI.Label(new Rect(panel.x + 24f, y, width - 48f, 24f), "collectibles.json not found in BepInEx/plugins.", _text);
                return;
            }

            int missing = 0;
            foreach (CategoryProgress category in _categories)
            {
                missing += category.Missing;
            }

            GUI.Label(
                new Rect(panel.x + 24f, y, width - 48f, 26f),
                $"Missing {missing} of {_placements.Count} tracked placements",
                _text);
            y += 30f;

            foreach (CategoryProgress category in _categories)
            {
                string label = CategoryNames.TryGetValue(category.Category, out string friendly)
                    ? friendly
                    : category.Category;

                GUI.Label(
                    new Rect(panel.x + 32f, y, width - 64f, 19f),
                    $"{label}: {category.Found}/{category.Placed} found, {category.Missing} left",
                    _small);
                y += 19f;
            }

            if (_totals.Count > 0)
            {
                y += 8f;
                GUI.Label(new Rect(panel.x + 24f, y, width - 48f, 22f), "Against the game's totals (wiki)", _text);
                y += 24f;
                foreach (TotalRow row in _totals)
                {
                    int offGrid = row.Total.Total - row.Placed;
                    string extra = offGrid > 0 ? $" · {offGrid} not placed (shops, wishes)" : string.Empty;
                    GUI.Label(
                        new Rect(panel.x + 32f, y, width - 64f, 19f),
                        $"{row.Total.Display}: {row.Found} found · {row.Placed} placed · {row.Total.Total} in game{extra}",
                        _small);
                    y += 19f;
                }
            }

            y += 10f;
            GUI.Label(new Rect(panel.x + 24f, y, width - 48f, 22f), "Areas with something left", _text);
            y += 26f;

            Rect listRect = new Rect(panel.x + 24f, y, width - 48f, panel.yMax - y - 40f);
            Rect viewRect = new Rect(0f, 0f, listRect.width - 20f, Mathf.Max(listRect.height, _missingScenes.Count * 21f));
            _scroll = GUI.BeginScrollView(listRect, _scroll, viewRect);
            for (int i = 0; i < _missingScenes.Count; i++)
            {
                SceneProgress scene = _missingScenes[i];
                GUI.Label(
                    new Rect(0f, i * 21f, viewRect.width, 20f),
                    $"{Areas.Display(scene.Scene)} — {scene.Missing} left of {scene.Placed}  ({scene.Scene})",
                    _small);
            }

            GUI.EndScrollView();

            GUI.Label(
                new Rect(panel.x + 24f, panel.yMax - 28f, width - 48f, 20f),
                "Totals are canonical game counts; placements come from the world dump.",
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
