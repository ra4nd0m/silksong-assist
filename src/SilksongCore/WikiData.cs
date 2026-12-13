using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace SilksongCore
{
    /// <summary>Scene id to a human area name, by the longest matching prefix.</summary>
    public static class Areas
    {
        private static readonly Dictionary<string, string> Map =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public static void Load(string path)
        {
            Map.Clear();
            string text = EmbeddedData.Read("scene_areas.json", path);
            if (text == null)
            {
                return;
            }

            try
            {
                JObject root = JObject.Parse(text);
                foreach (JProperty property in root.Properties())
                {
                    if (property.Name.StartsWith("_", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    Map[property.Name] = (string)property.Value;
                }
            }
            catch (Exception error)
            {
                CoreLog.Warn?.Invoke($"Areas: {Path.GetFileName(path)} failed ({error.Message})");
            }
        }

        public static string Display(string scene)
        {
            if (string.IsNullOrEmpty(scene))
            {
                return string.Empty;
            }

            string best = null;
            foreach (KeyValuePair<string, string> pair in Map)
            {
                bool matches = scene.Equals(pair.Key, StringComparison.OrdinalIgnoreCase)
                    || scene.StartsWith(pair.Key + "_", StringComparison.OrdinalIgnoreCase);
                if (matches && (best == null || pair.Key.Length > best.Length))
                {
                    best = pair.Key;
                }
            }

            if (best != null)
            {
                return Map[best];
            }

            int separator = scene.IndexOf('_');
            string prefix = separator < 0 ? scene : scene.Substring(0, separator);
            return prefix.Length == 0
                ? scene
                : char.ToUpperInvariant(prefix[0]) + prefix.Substring(1);
        }
    }

    public sealed class ItemTotal
    {
        public string Item;
        public string Display;
        public int Total;
    }

    /// <summary>Canonical in-game totals, filled from the wiki once and shipped as data.</summary>
    public static class Totals
    {
        private static readonly Dictionary<string, ItemTotal> Map =
            new Dictionary<string, ItemTotal>(StringComparer.OrdinalIgnoreCase);

        public static void Load(string path)
        {
            Map.Clear();
            string text = EmbeddedData.Read("wiki_totals.json", path);
            if (text == null)
            {
                return;
            }

            try
            {
                JObject root = JObject.Parse(text);
                foreach (JProperty property in root.Properties())
                {
                    if (property.Name.StartsWith("_", StringComparison.Ordinal) || !(property.Value is JObject value))
                    {
                        continue;
                    }

                    Map[property.Name] = new ItemTotal
                    {
                        Item = property.Name,
                        Display = (string)value["display"] ?? property.Name,
                        Total = (int?)value["total"] ?? 0,
                    };
                }
            }
            catch (Exception error)
            {
                CoreLog.Warn?.Invoke($"Totals: {Path.GetFileName(path)} failed ({error.Message})");
            }
        }

        public static ItemTotal For(string item)
        {
            return item != null && Map.TryGetValue(item, out ItemTotal total) ? total : null;
        }

        public static IEnumerable<ItemTotal> All => Map.Values;
    }
}
