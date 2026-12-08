using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using BepInEx;
using Newtonsoft.Json;
using TeamCherry.Localization;

namespace SilksongAssist
{
    /// <summary>
    /// Translates the interface by matching the English source string, so no key
    /// table has to be kept in sync. A missing entry falls back to English, and a
    /// missing file just means English.
    /// </summary>
    internal static class Loc
    {
        private static readonly Dictionary<string, string> Table =
            new Dictionary<string, string>(StringComparer.Ordinal);

        private static string _loaded = string.Empty;

        internal static string T(string english)
        {
            if (string.IsNullOrEmpty(english))
            {
                return english;
            }

            EnsureLoaded();
            return Table.TryGetValue(english, out string value) && !string.IsNullOrEmpty(value)
                ? value
                : english;
        }

        internal static void Reload()
        {
            _loaded = string.Empty;
        }

        internal static string CurrentCode()
        {
            string configured = AssistPlugin.Language == null ? "auto" : AssistPlugin.Language.Value;
            if (!string.IsNullOrEmpty(configured) && !configured.Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                return configured.ToLowerInvariant();
            }

            try
            {
                return Language.CurrentLanguage().ToString().Replace('_', '-').ToLowerInvariant();
            }
            catch (Exception)
            {
                return "en";
            }
        }

        private static void EnsureLoaded()
        {
            string code = CurrentCode();
            if (code == _loaded)
            {
                return;
            }

            _loaded = code;
            Table.Clear();
            if (code == "en")
            {
                return;
            }

            string path = Path.Combine(Paths.PluginPath, "Localization", code + ".json");
            try
            {
                if (!File.Exists(path))
                {
                    AssistPlugin.Log.LogInfo($"Localisation: no {code}.json, using English");
                    return;
                }

                Dictionary<string, string> parsed =
                    JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(path, Encoding.UTF8));
                if (parsed == null)
                {
                    return;
                }

                foreach (KeyValuePair<string, string> pair in parsed)
                {
                    Table[pair.Key] = pair.Value;
                }

                AssistPlugin.Log.LogInfo($"Localisation: {code} loaded, {Table.Count} entries");
            }
            catch (Exception error)
            {
                AssistPlugin.Log.LogWarning($"Localisation: {code}.json failed: {error.Message}");
            }
        }
    }
}
