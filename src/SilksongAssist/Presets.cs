using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using Newtonsoft.Json;

namespace SilksongAssist
{
    /// <summary>
    /// Settings bundles kept as JSON next to the plugin. Saving writes every
    /// config entry by its section and key, so a preset survives renaming and can
    /// be shared as a single file.
    /// </summary>
    internal static class PresetStore
    {
        internal static string Folder => Path.Combine(Paths.PluginPath, "presets");

        internal static List<string> Files()
        {
            List<string> files = new List<string>();
            try
            {
                if (!Directory.Exists(Folder))
                {
                    Directory.CreateDirectory(Folder);
                }

                files.AddRange(Directory.GetFiles(Folder, "*.json"));
                files.Sort(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception error)
            {
                AssistPlugin.Log.LogWarning($"Presets: cannot read {Folder}: {error.Message}");
            }

            return files;
        }

        internal static string Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);

                Dictionary<string, string> values = new Dictionary<string, string>();
                foreach (System.Collections.Generic.KeyValuePair<ConfigDefinition, ConfigEntryBase> pair in AssistPlugin.Instance.Config)
                {
                    values[$"{pair.Key.Section}.{pair.Key.Key}"] = pair.Value.GetSerializedValue();
                }

                string path = Path.Combine(Folder, NextName());
                File.WriteAllText(path, JsonConvert.SerializeObject(values, Formatting.Indented));
                AssistPlugin.Log.LogInfo($"Presets: saved {path}");
                return path;
            }
            catch (Exception error)
            {
                AssistPlugin.Log.LogWarning($"Presets: save failed: {error.Message}");
                return null;
            }
        }

        internal static bool Load(string path)
        {
            try
            {
                Dictionary<string, string> values =
                    JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(path));
                if (values == null)
                {
                    return false;
                }

                int applied = 0;
                foreach (System.Collections.Generic.KeyValuePair<ConfigDefinition, ConfigEntryBase> pair in AssistPlugin.Instance.Config)
                {
                    string key = $"{pair.Key.Section}.{pair.Key.Key}";
                    if (values.TryGetValue(key, out string value))
                    {
                        pair.Value.SetSerializedValue(value);
                        applied++;
                    }
                }

                AssistPlugin.Log.LogInfo($"Presets: applied {applied} values from {Path.GetFileName(path)}");
                return applied > 0;
            }
            catch (Exception error)
            {
                AssistPlugin.Log.LogWarning($"Presets: load failed: {error.Message}");
                return false;
            }
        }

        private static string NextName()
        {
            for (int i = 1; i < 1000; i++)
            {
                string candidate = $"preset-{i}.json";
                if (!File.Exists(Path.Combine(Folder, candidate)))
                {
                    return candidate;
                }
            }

            return $"preset-{DateTime.Now:yyyyMMdd-HHmmss}.json";
        }
    }
}
