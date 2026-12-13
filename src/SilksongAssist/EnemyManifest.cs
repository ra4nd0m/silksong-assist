using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;

namespace SilksongAssist
{
    internal enum StateKind
    {
        Unknown,
        Other,
        Anticipation,
        Attack,
        Recovery,
    }

    /// <summary>
    /// Exact per-enemy state classification, generated offline by
    /// tools/build_manifest.py. Anything absent from the table falls back to the
    /// name-based heuristics, and unknown enemies are logged once so the manifest
    /// can be extended from a real session.
    /// </summary>
    internal static class EnemyManifest
    {
        private sealed class ManifestFile
        {
            public Dictionary<string, Dictionary<string, RawEntry>> enemies { get; set; }
        }

        private sealed class RawEntry
        {
            public List<string> anticipation { get; set; }
            public List<string> attack { get; set; }
            public List<string> recovery { get; set; }
        }

        private sealed class Entry
        {
            public readonly HashSet<string> Anticipation = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> Attack = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> Recovery = new HashSet<string>(StringComparer.Ordinal);
        }

        private static readonly Dictionary<string, Dictionary<string, Entry>> Enemies =
            new Dictionary<string, Dictionary<string, Entry>>(StringComparer.OrdinalIgnoreCase);

        private static readonly HashSet<string> LoggedMissing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Regex CloneSuffix = new Regex(@"\(Clone\)$", RegexOptions.Compiled);
        private static readonly Regex NumberSuffix = new Regex(@" \(\d+\)$", RegexOptions.Compiled);

        private static bool _loaded;
        private static float _retryAt;

        internal static int EnemyCount => Enemies.Count;

        internal static string Normalise(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            return NumberSuffix.Replace(CloneSuffix.Replace(name, string.Empty), string.Empty).Trim();
        }

        internal static StateKind Classify(string enemyName, string fsmName, string stateName)
        {
            EnsureLoaded();

            string key = Normalise(enemyName);
            if (!Enemies.TryGetValue(key, out Dictionary<string, Entry> fsms))
            {
                NoteMissing(key);
                return StateKind.Unknown;
            }

            if (!fsms.TryGetValue(fsmName ?? string.Empty, out Entry entry))
            {
                return StateKind.Other;
            }

            string state = stateName ?? string.Empty;
            if (entry.Anticipation.Contains(state))
            {
                return StateKind.Anticipation;
            }

            if (entry.Attack.Contains(state))
            {
                return StateKind.Attack;
            }

            if (entry.Recovery.Contains(state))
            {
                return StateKind.Recovery;
            }

            return StateKind.Other;
        }

        internal static bool Knows(string enemyName)
        {
            EnsureLoaded();
            return Enemies.ContainsKey(Normalise(enemyName));
        }

        private static bool _warned;

        private static void WarnOnce(string message)
        {
            if (!_warned)
            {
                _warned = true;
                AssistPlugin.Log.LogWarning(message);
            }

            _retryAt = Time.unscaledTime + 30f;
        }

        private static void NoteMissing(string key)
        {
            if (!AssistPlugin.LogEnemyAnimations.Value || key.Length == 0 || !LoggedMissing.Add(key))
            {
                return;
            }

            AssistPlugin.Log.LogInfo($"[manifest] no entry for '{key}' - using name heuristics");
        }

        private static void EnsureLoaded()
        {
            if (_loaded || Time.unscaledTime < _retryAt)
            {
                return;
            }

            _retryAt = Time.unscaledTime + 5f;
            string path = Path.Combine(Paths.PluginPath, "windup_manifest.json");
            string text = SilksongCore.EmbeddedData.Read("windup_manifest.json", path);
            if (text == null)
            {
                WarnOnce($"Manifest: missing, falling back to name heuristics");
                return;
            }

            try
            {
                ManifestFile parsed = JsonConvert.DeserializeObject<ManifestFile>(text);
                if (parsed == null || parsed.enemies == null)
                {
                    WarnOnce($"Manifest: {path} has no enemies object");
                    return;
                }

                foreach (KeyValuePair<string, Dictionary<string, RawEntry>> enemy in parsed.enemies)
                {
                    Dictionary<string, Entry> fsms = new Dictionary<string, Entry>(StringComparer.Ordinal);
                    foreach (KeyValuePair<string, RawEntry> fsm in enemy.Value)
                    {
                        Entry entry = new Entry();
                        if (fsm.Value != null)
                        {
                            if (fsm.Value.anticipation != null)
                            {
                                entry.Anticipation.UnionWith(fsm.Value.anticipation);
                            }

                            if (fsm.Value.attack != null)
                            {
                                entry.Attack.UnionWith(fsm.Value.attack);
                            }

                            if (fsm.Value.recovery != null)
                            {
                                entry.Recovery.UnionWith(fsm.Value.recovery);
                            }
                        }

                        fsms[fsm.Key] = entry;
                    }

                    Enemies[enemy.Key] = fsms;
                }

                _loaded = true;
                AssistPlugin.Log.LogInfo($"Manifest: {Enemies.Count} enemies loaded");
            }
            catch (Exception error)
            {
                WarnOnce($"Manifest: failed to read {path}: {error.Message}");
            }
        }
    }
}
