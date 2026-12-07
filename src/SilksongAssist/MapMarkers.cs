using HarmonyLib;
using BepInEx;
using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Draws markers on the full map for collectibles that have not been picked
    /// up yet (or only the collected ones, if asked). Placement data comes from
    /// tools/dump_collectibles.py, found-state from the player's save file.
    /// </summary>
    internal class MapMarkers : MonoBehaviour
    {
        private sealed class Placement
        {
            public string Scene;
            public string Id;
            public string Item;
            public string Category;
            public float X;
            public float Y;
            public float SizeX;
            public float SizeY;
        }

        private sealed class Marker
        {
            public GameObject Object;
            public SpriteRenderer Renderer;
            public Placement Placement;
            public string Category;
            public bool HasIcon;
        }

        private readonly List<Placement> _placements = new List<Placement>();
        private readonly List<Marker> _markers = new List<Marker>();
        private bool _loaded;
        private GameMap _map;
        private Transform _mapRoot;
        private float _timer;
        private Sprite _sprite;
        private readonly Dictionary<string, Sprite> _icons = new Dictionary<string, Sprite>();
        private readonly Dictionary<string, Texture2D> _iconTextures = new Dictionary<string, Texture2D>();
        private SpriteRenderer Reference;

        private void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer > 0f)
            {
                return;
            }

            _timer = 0.5f;

            if (!_loaded)
            {
                Load();
            }

            GameMap map = UnityEngine.Object.FindAnyObjectByType<GameMap>(FindObjectsInactive.Include);
            bool mapOpen = IsMapVisible(map);
            if (!mapOpen)
            {
                if (_map != null)
                {
                    Clear();
                    _map = null;
                }

                return;
            }

            if (map != _map)
            {
                Clear();
                _map = map;
                _mapRoot = map.transform;
            }

            if (_markers.Count == 0 && _placements.Count > 0)
            {
                Build(map);
            }
            else
            {
                UpdateVisibility();
            }
        }

        private bool _warnedMissing;

        private void Load()
        {
            string path = Path.Combine(Paths.PluginPath, "collectibles.json");
            if (!File.Exists(path))
            {
                if (!_warnedMissing)
                {
                    _warnedMissing = true;
                    AssistPlugin.Log.LogWarning($"Map markers: {path} missing (will retry)");
                }

                return;
            }

            try
            {
                JArray array = JArray.Parse(File.ReadAllText(path));
                foreach (JToken token in array)
                {
                    _placements.Add(
                        new Placement
                        {
                            Scene = (string)token["scene"],
                            Id = (string)token["id"],
                            Item = (string)token["item"],
                            Category = (string)token["itemClass"],
                            X = (float)token["x"],
                            Y = (float)token["y"],
                            SizeX = (float)token["sizeX"],
                            SizeY = (float)token["sizeY"],
                        }
                    );
                }

                _loaded = true;
                LoadIcons();
                AssistPlugin.Log.LogInfo($"Map markers: {_placements.Count} placements loaded, {_icons.Count} icons");
            }
            catch (Exception exception)
            {
                _placements.Clear();
                AssistPlugin.Log.LogError($"Map markers failed to load: {exception.Message}");
            }
        }

        private static readonly string[] IconKeys = { "mask_shard", "spool_fragment", "memory_locket", "memento" };

        private void LoadIcons()
        {
            foreach (string key in IconKeys)
            {
                if (_icons.ContainsKey(key))
                {
                    continue;
                }

                string path = Path.Combine(Paths.PluginPath, "icons", key + ".png");
                if (!File.Exists(path))
                {
                    continue;
                }

                try
                {
                    Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!texture.LoadImage(File.ReadAllBytes(path)))
                    {
                        continue;
                    }

                    texture.wrapMode = TextureWrapMode.Clamp;
                    _icons[key] = Sprite.Create(
                        texture,
                        new Rect(0f, 0f, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f),
                        700f);
                    _iconTextures[key] = texture;
                }
                catch (Exception exception)
                {
                    AssistPlugin.Log.LogWarning($"Map markers: icon '{key}' failed ({exception.Message})");
                }
            }
        }

        private static string CategoryKey(Placement placement)
        {
            string item = placement.Item ?? string.Empty;
            if (item.Contains("Mask Shard"))
            {
                return "mask_shard";
            }

            if (item.Contains("Spool Fragment"))
            {
                return "spool_fragment";
            }

            if (item.Contains("Crest Socket Unlocker"))
            {
                return "memory_locket";
            }

            return "memento";
        }

        private static float IconScale(string category)
        {
            return category == "spool_fragment" || category == "memory_locket" ? 3.3f : 4f;
        }

        private static float MarkerScale(string category, bool hasIcon)
        {
            float baseScale = hasIcon ? IconScale(category) : 0.4f;
            return baseScale * Mathf.Clamp(AssistPlugin.MapMarkerScale.Value, 0.5f, 3f);
        }

        private void Build(GameMap map)
        {
            if (_icons.Count == 0)
            {
                LoadIcons();
            }

            GameMapScene[] scenes = map.GetComponentsInChildren<GameMapScene>(true);
            Dictionary<string, GameMapScene> byName = new Dictionary<string, GameMapScene>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i] != null && !byName.ContainsKey(scenes[i].name))
                {
                    byName[scenes[i].name] = scenes[i];
                }
            }

            Reference = null;
            for (int i = 0; i < scenes.Length && Reference == null; i++)
            {
                GameMapScene scene = scenes[i];
                if (scene == null)
                {
                    continue;
                }

                Reference = scene.GetComponent<SpriteRenderer>();
                if (Reference == null)
                {
                    Reference = scene.GetComponentInChildren<SpriteRenderer>(true);
                }
            }

            if (Reference != null)
            {
                AssistPlugin.Log.LogInfo(
                    $"[map] marker reference '{Reference.name}' layer {LayerMask.LayerToName(Reference.gameObject.layer)} " +
                    $"sorting '{Reference.sortingLayerName}' order {Reference.sortingOrder} scale {Reference.transform.lossyScale}");
            }

            // Some mementos exist as pickup objects in several scenes: the travelling
            // caravan carries them around, and heart mementos can have display copies.
            // Only one marker per memento item, preferring the one already collected.
            Dictionary<string, Placement> mementoChoice = new Dictionary<string, Placement>(StringComparer.Ordinal);
            for (int i = 0; i < _placements.Count; i++)
            {
                Placement placement = _placements[i];
                if (CategoryKey(placement) != "memento" || !IsTracked(placement))
                {
                    continue;
                }

                string key = placement.Item ?? placement.Id;
                if (!mementoChoice.TryGetValue(key, out Placement current))
                {
                    mementoChoice[key] = placement;
                }
                else if (SaveState.IsFound(placement.Scene, placement.Id)
                         && !SaveState.IsFound(current.Scene, current.Id))
                {
                    mementoChoice[key] = placement;
                }
            }

            for (int i = 0; i < _placements.Count; i++)
            {
                Placement placement = _placements[i];
                if (!IsTracked(placement))
                {
                    continue;
                }

                if (CategoryKey(placement) == "memento"
                    && mementoChoice.TryGetValue(placement.Item ?? placement.Id, out Placement chosen)
                    && !ReferenceEquals(chosen, placement))
                {
                    continue;
                }

                if (!byName.TryGetValue(placement.Scene, out GameMapScene scene) || scene.BoundsSprite == null)
                {
                    continue;
                }

                if (placement.SizeX <= 0f || placement.SizeY <= 0f)
                {
                    continue;
                }

                Vector2 bounds = (Vector2)scene.BoundsSprite.bounds.size * (Vector2)scene.transform.localScale;
                if (bounds.x <= 0f || bounds.y <= 0f)
                {
                    continue;
                }

                Vector2 scenePos = (Vector2)scene.transform.localPosition;
                if (scene.transform.parent != null)
                {
                    scenePos += (Vector2)scene.transform.parent.localPosition;
                }

                Vector2 mapPos = new Vector2(
                    scenePos.x - bounds.x / 2f + placement.X / placement.SizeX * bounds.x,
                    scenePos.y - bounds.y / 2f + placement.Y / placement.SizeY * bounds.y);

                GameObject markerObject = new GameObject("AssistMarker");
                markerObject.transform.SetParent(_mapRoot, false);
                markerObject.transform.localPosition = new Vector3(mapPos.x, mapPos.y, -1f);
                markerObject.layer = Reference != null ? Reference.gameObject.layer : map.gameObject.layer;

                Sprite icon;
                string category = CategoryKey(placement);
                _icons.TryGetValue(category, out icon);

                markerObject.transform.localScale = Vector3.one * MarkerScale(category, icon != null);

                SpriteRenderer renderer = markerObject.AddComponent<SpriteRenderer>();
                renderer.sprite = icon != null ? icon : Sprite;
                renderer.color = icon != null ? Color.white : ColourFor(placement);
                if (Reference != null)
                {
                    renderer.sortingLayerID = Reference.sortingLayerID;
                    renderer.sortingOrder = Reference.sortingOrder + 5;
                }
                else
                {
                    renderer.sortingOrder = 100;
                }

                _markers.Add(new Marker
                {
                    Object = markerObject,
                    Renderer = renderer,
                    Placement = placement,
                    Category = category,
                    HasIcon = icon != null
                });
            }

            if (_markers.Count > 0)
            {
                Marker first = _markers[0];
                Transform t = first.Object.transform;
                AssistPlugin.Log.LogInfo(
                    $"Map markers: {_markers.Count} placed; first at {t.localPosition} scale {t.localScale} " +
                    $"layer {LayerMask.LayerToName(first.Object.layer)} sorting '{first.Renderer.sortingLayerName}'/{first.Renderer.sortingOrder} " +
                    $"colour {first.Renderer.color}");
            }

            UpdateVisibility();
        }

        private Sprite Sprite
        {
            get
            {
                if (_sprite != null)
                {
                    return _sprite;
                }

                const int size = 32;
                Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
                Color clear = new Color(1f, 1f, 1f, 0f);
                Color solid = Color.white;
                float radius = size / 2f - 1f;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        float dx = x - size / 2f + 0.5f;
                        float dy = y - size / 2f + 0.5f;
                        texture.SetPixel(x, y, dx * dx + dy * dy <= radius * radius ? solid : clear);
                    }
                }

                texture.Apply();
                _sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 64f);
                return _sprite;
            }
        }

        private static bool IsTracked(Placement placement)
        {
            string item = placement.Item ?? string.Empty;
            return item.Contains("Mask Shard")
                || item.Contains("Spool Fragment")
                || item.Contains("Crest Socket Unlocker")
                || placement.Category == "CollectableItemMemento"
                || item.Contains("Memento");
        }

        private static Color ColourFor(Placement placement)
        {
            string item = placement.Item ?? string.Empty;
            if (item.Contains("Mask Shard"))
            {
                return new Color(1f, 0.42f, 0.42f);
            }

            if (item.Contains("Spool Fragment"))
            {
                return new Color(0.55f, 0.8f, 1f);
            }

            if (item.Contains("Crest Socket Unlocker"))
            {
                return new Color(1f, 0.86f, 0.4f);
            }

            return new Color(0.82f, 0.62f, 1f);
        }

        private void UpdateVisibility()
        {
            bool showFound = AssistPlugin.ShowMapFoundOnly.Value;
            bool showMissing = AssistPlugin.ShowMapAlsoMissing.Value;

            for (int i = 0; i < _markers.Count; i++)
            {
                Marker marker = _markers[i];
                if (marker.Object == null)
                {
                    continue;
                }

                bool found = SaveState.IsFound(marker.Placement.Scene, marker.Placement.Id);
                bool visible = found ? showFound : showMissing;

                float scale = MarkerScale(marker.Category, marker.HasIcon);
                if (!Mathf.Approximately(marker.Object.transform.localScale.x, scale))
                {
                    marker.Object.transform.localScale = Vector3.one * scale;
                }

                if (marker.Object.activeSelf != visible)
                {
                    marker.Object.SetActive(visible);
                }
            }
        }

        private GUIStyle _legendBackground;

        private void OnGUI()
        {
            if (!IsMapVisible(_map) || _markers.Count == 0)
            {
                return;
            }

            if (_legendBackground == null)
            {
                _legendBackground = new GUIStyle(GUI.skin.box);
                _legendBackground.normal.textColor = Color.clear;
            }

            float s = Mathf.Clamp(AssistPlugin.MapLegendScale.Value, 0.5f, 3f);
            Rect panel = new Rect(Screen.width - 232f * s, 96f, 208f * s, 116f * s);
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.55f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = previous;

            GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(12f * s) };
            label.normal.textColor = Color.white;
            GUI.Label(new Rect(panel.x + 8f * s, panel.y + 4f * s, panel.width - 16f * s, 18f * s), "Collectibles", label);

            Legend(panel, s, 1, "mask_shard", new Color(1f, 0.42f, 0.42f), "Mask Shard");
            Legend(panel, s, 2, "spool_fragment", new Color(0.55f, 0.8f, 1f), "Spool Fragment");
            Legend(panel, s, 3, "memory_locket", new Color(1f, 0.86f, 0.4f), "Memory Locket");
            Legend(panel, s, 4, "memento", new Color(0.82f, 0.62f, 1f), "Memento");
        }

        private void Legend(Rect panel, float s, int row, string key, Color colour, string text)
        {
            float rowHeight = 20f * s;
            float iconSize = 14f * s;
            Rect iconRect = new Rect(panel.x + 10f * s, panel.y + (10f + row * 20f) * s, iconSize, iconSize);
            if (_iconTextures.TryGetValue(key, out Texture2D texture) && texture != null)
            {
                GUI.DrawTexture(iconRect, texture, ScaleMode.ScaleToFit, true);
            }
            else
            {
                Color previous = GUI.color;
                GUI.color = colour;
                GUI.DrawTexture(iconRect, Texture2D.whiteTexture);
                GUI.color = previous;
            }

            GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(12f * s) };
            label.normal.textColor = new Color(0.9f, 0.9f, 0.9f);
            GUI.Label(
                new Rect(panel.x + 28f * s, panel.y + (4f + row * 20f) * s, panel.width - 36f * s, rowHeight),
                text,
                label);
        }

        private void Clear()
        {
            for (int i = 0; i < _markers.Count; i++)
            {
                if (_markers[i].Object != null)
                {
                    UnityEngine.Object.Destroy(_markers[i].Object);
                }
            }

            _markers.Clear();
        }

        private InventoryMapManager _mapManager;
        private bool _lastState;

        private bool IsMapVisible(GameMap map)
        {
            if (map == null || !map.isActiveAndEnabled)
            {
                return false;
            }

            if (_mapManager == null)
            {
                _mapManager = UnityEngine.Object.FindAnyObjectByType<InventoryMapManager>(FindObjectsInactive.Include);
            }

            bool managerActive = _mapManager != null && _mapManager.gameObject.activeInHierarchy;
            bool spriteVisible = Reference != null && Reference.isVisible;
            bool visible = managerActive || spriteVisible;

            if (AssistPlugin.LogEnemyAnimations.Value && visible != _lastState)
            {
                _lastState = visible;
                AssistPlugin.Log.LogInfo(
                    $"[map] visibility {visible} (map manager {managerActive}, sprite visible {spriteVisible})");
            }

            return visible;
        }
    }
}
