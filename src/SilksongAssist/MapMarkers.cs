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
        }

        private readonly List<Placement> _placements = new List<Placement>();
        private readonly List<Marker> _markers = new List<Marker>();
        private bool _loaded;
        private GameMap _map;
        private Transform _mapRoot;
        private float _timer;
        private Sprite _sprite;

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
            bool mapOpen = map != null && map.isActiveAndEnabled;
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

        private void Load()
        {
            _loaded = true;
            string path = Path.Combine(Paths.PluginPath, "collectibles.json");
            if (!File.Exists(path))
            {
                AssistPlugin.Log.LogWarning($"Map markers: {path} missing");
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

                AssistPlugin.Log.LogInfo($"Map markers: {_placements.Count} placements loaded");
            }
            catch (Exception exception)
            {
                AssistPlugin.Log.LogError($"Map markers failed to load: {exception.Message}");
            }
        }

        private void Build(GameMap map)
        {
            GameMapScene[] scenes = map.GetComponentsInChildren<GameMapScene>(true);
            Dictionary<string, GameMapScene> byName = new Dictionary<string, GameMapScene>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < scenes.Length; i++)
            {
                if (scenes[i] != null && !byName.ContainsKey(scenes[i].name))
                {
                    byName[scenes[i].name] = scenes[i];
                }
            }

            for (int i = 0; i < _placements.Count; i++)
            {
                Placement placement = _placements[i];
                if (!IsTracked(placement))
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
                markerObject.transform.localScale = Vector3.one * 0.12f;

                SpriteRenderer renderer = markerObject.AddComponent<SpriteRenderer>();
                renderer.sprite = Sprite;
                renderer.color = ColourFor(placement);
                renderer.sortingOrder = 100;

                _markers.Add(new Marker { Object = markerObject, Renderer = renderer, Placement = placement });
            }

            if (_markers.Count > 0)
            {
                AssistPlugin.Log.LogInfo($"Map markers: {_markers.Count} markers placed");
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
            if (item.Contains("Mask Shard") || item.Contains("Spool Fragment"))
            {
                return AssistPlugin.ShowMapUpgrades.Value;
            }

            if (item.Contains("Crest Socket Unlocker"))
            {
                return AssistPlugin.ShowMapLockets.Value;
            }

            if (placement.Category == "CollectableItemMemento" || item.Contains("Memento"))
            {
                return AssistPlugin.ShowMapMementos.Value;
            }

            return false;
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
            for (int i = 0; i < _markers.Count; i++)
            {
                Marker marker = _markers[i];
                if (marker.Object == null)
                {
                    continue;
                }

                bool found = SaveState.IsFound(marker.Placement.Scene, marker.Placement.Id);
                bool visible = found ? AssistPlugin.ShowMapCollected.Value : AssistPlugin.ShowMapMissing.Value;
                if (marker.Object.activeSelf != visible)
                {
                    marker.Object.SetActive(visible);
                }
            }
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
    }
}
