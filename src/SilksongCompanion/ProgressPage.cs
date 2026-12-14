using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using SilksongCore;

namespace SilksongCompanion
{
    /// <summary>
    /// The Companion's contribution to the shared menu: pure information rows, so
    /// the host keeps ownership of styling, input and navigation.
    /// </summary>
    internal static class ProgressPage
    {
        private static bool _logged;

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

        internal static List<MenuRow> Build()
        {
            List<MenuRow> rows = new List<MenuRow>();

            List<Placement> placements = PlacementSet.Load(
                Path.Combine(Paths.PluginPath, "collectibles.json"));
            Areas.Load(Path.Combine(Paths.PluginPath, "scene_areas.json"));
            Totals.Load(Path.Combine(Paths.PluginPath, "wiki_totals.json"));

            if (placements.Count == 0)
            {
                rows.Add(new InfoRow("No placement data", "collectibles.json missing and nothing embedded.", string.Empty));
                return rows;
            }

            int missing = Progress.MissingCount(placements);
            rows.Add(new InfoRow(
                $"Missing {missing} of {placements.Count} tracked placements",
                "Live counts; updates as you pick things up.",
                string.Empty));

            foreach (CategoryProgress category in Progress.ByCategory(placements))
            {
                string label = CategoryNames.TryGetValue(category.Category, out string friendly)
                    ? friendly
                    : category.Category;
                rows.Add(new InfoRow(
                    label,
                    $"{category.Found} found, {category.Placed} placed",
                    $"{category.Missing} left"));
            }

            foreach (ItemTotal total in Totals.All)
            {
                int placed = 0;
                int found = 0;
                foreach (Placement placement in placements)
                {
                    if (!string.Equals(placement.Item, total.Item, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    placed++;
                    if (SaveState.IsFound(placement.Scene, placement.Id))
                    {
                        found++;
                    }
                }

                if (placed == 0)
                {
                    continue;
                }

                int offGrid = total.Total - placed;
                string note = offGrid > 0
                    ? $"{total.Total} in game, {offGrid} not placed (shops, wishes)"
                    : $"{total.Total} in game";
                rows.Add(new InfoRow(total.Display, note, $"{found} found"));
            }

            Dictionary<string, int[]> byArea = new Dictionary<string, int[]>();
            foreach (SceneProgress scene in Progress.ByScene(placements))
            {
                if (scene.Missing <= 0)
                {
                    continue;
                }

                string area = Areas.Display(scene.Scene);
                if (!byArea.TryGetValue(area, out int[] counts))
                {
                    counts = new int[2];
                    byArea[area] = counts;
                }

                counts[0] += scene.Missing;
                counts[1] += scene.Placed;
            }

            List<KeyValuePair<string, int[]>> ordered = new List<KeyValuePair<string, int[]>>(byArea);
            ordered.Sort((a, b) =>
            {
                int cmp = b.Value[0].CompareTo(a.Value[0]);
                return cmp != 0 ? cmp : string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase);
            });

            if (!_logged && ordered.Count > 0)
            {
                _logged = true;
                string sample = string.Empty;
                for (int i = 0; i < ordered.Count && i < 6; i++)
                {
                    sample += (sample.Length > 0 ? ", " : string.Empty) + ordered[i].Key;
                }

                CompanionPlugin.Log.LogInfo($"Progress areas: {sample}");
            }

            foreach (KeyValuePair<string, int[]> area in ordered)
            {
                rows.Add(new InfoRow(area.Key, string.Empty, $"{area.Value[0]} left of {area.Value[1]}"));
            }

            return rows;
        }
    }
}
