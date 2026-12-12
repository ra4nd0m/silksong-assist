using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Reads the numbers the game keeps on tools but never prints: damage, damage
    /// effect flags, status ticks, silk cost, cooldown and capacity. Everything is
    /// read live, so crest and upgrade changes show up on the next open.
    /// </summary>
    internal static class ToolCodex
    {
        internal sealed class Entry
        {
            public string Name;
            public string Stats;
            public string Description;
            public bool Equipped;
        }

        private static readonly AccessTools.FieldRef<ToolItemManager, ToolItemList> ToolList =
            AccessTools.FieldRefAccess<ToolItemManager, ToolItemList>("toolItems");

        internal static string Summary()
        {
            PlayerData data = PlayerData.instance;
            if (data == null)
            {
                return "No save loaded.";
            }

            string crest = string.IsNullOrEmpty(data.CurrentCrestID) ? "no crest" : data.CurrentCrestID;
            return $"Nail damage {data.nailDamage}   ·   Crest {crest}";
        }

        internal static string EquippedLine()
        {
            PlayerData data = PlayerData.instance;
            if (data == null || data.ToolEquips == null || string.IsNullOrEmpty(data.CurrentCrestID))
            {
                return "Equipped: none";
            }

            try
            {
                ToolCrestsData.Data crest = data.ToolEquips.GetData(data.CurrentCrestID);
                List<string> names = new List<string>();
                if (crest.Slots != null)
                {
                    foreach (ToolCrestsData.SlotData slot in crest.Slots)
                    {
                        if (!string.IsNullOrEmpty(slot.EquippedTool))
                        {
                            names.Add(slot.EquippedTool);
                        }
                    }
                }

                return names.Count == 0 ? "Equipped: none" : "Equipped: " + string.Join(", ", names);
            }
            catch (Exception)
            {
                return "Equipped: unavailable";
            }
        }

        private static bool _dumped;

        /// <summary>One-shot census used while datamining new content.</summary>
        private static float _nextProbe;

        internal static void MaybeDump()
        {
            if (_dumped || !AssistPlugin.LogEnemyAnimations.Value)
            {
                return;
            }

            if (HeroController.instance == null || UnityEngine.Time.unscaledTime < _nextProbe)
            {
                return;
            }

            _nextProbe = UnityEngine.Time.unscaledTime + 5f;
            if (ToolItemManager.Instance == null)
            {
                AssistPlugin.Log.LogInfo("[tool] census: tool manager not ready");
                return;
            }

            List<Entry> entries = Build();
            AssistPlugin.Log.LogInfo($"[tool] census: {entries.Count} tools");
            if (entries.Count == 0)
            {
                return;
            }

            _dumped = true;
            foreach (Entry entry in entries)
            {
                AssistPlugin.Log.LogInfo($"[tool] {entry.Name} | {entry.Stats} | {entry.Description}");
            }

            ToolDump.Write();
        }

        internal static List<ToolItem> All()
        {
            List<ToolItem> tools = new List<ToolItem>();
            ToolItemManager manager = ToolItemManager.Instance;
            if (manager == null)
            {
                return tools;
            }

            ToolItemList list = ToolList(manager);
            if (list == null)
            {
                return tools;
            }

            foreach (ToolItem tool in list)
            {
                if (tool != null)
                {
                    tools.Add(tool);
                }
            }

            return tools;
        }

        internal static List<Entry> Build()
        {
            List<Entry> entries = new List<Entry>();
            ToolItemManager manager = ToolItemManager.Instance;
            if (manager == null)
            {
                return entries;
            }

            ToolItemList list = ToolList(manager);
            if (list == null)
            {
                return entries;
            }

            foreach (ToolItem tool in list)
            {
                if (tool == null)
                {
                    continue;
                }

                entries.Add(BuildEntry(tool));
            }

            entries.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            return entries;
        }

        private static Entry BuildEntry(ToolItem tool)
        {
            string name = tool.name;
            string description = string.Empty;
            try
            {
                name = tool.GetPopupName();
            }
            catch (Exception)
            {
                // Fall back to the asset name.
            }

            if (string.IsNullOrEmpty(name))
            {
                name = tool.name;
            }

            try
            {
                description = tool.Description;
            }
            catch (Exception)
            {
                // Descriptions are localised and may be missing.
            }

            StringBuilder stats = new StringBuilder();
            stats.Append(TypeName(tool.Type));

            try
            {
                ToolItem.UsageOptions usage = tool.Usage;
                if (usage.SilkRequired > 0)
                {
                    Append(stats, $"{usage.SilkRequired} silk");
                }

                if (usage.ThrowCooldown > 0f)
                {
                    Append(stats, $"{usage.ThrowCooldown:0.0}s cooldown");
                }

                if (usage.MaxActive > 1)
                {
                    Append(stats, $"{usage.MaxActive} at once");
                }

                if (usage.ThrowPrefab != null)
                {
                    DamageHero damage = usage.ThrowPrefab.GetComponentInChildren<DamageHero>(true);
                    if (damage != null && damage.damageDealt > 0)
                    {
                        Append(stats, $"{damage.damageDealt} damage");
                    }
                }
            }
            catch (Exception)
            {
                // Some tools compute their usage data at runtime.
            }

            string flags = DamageFlags(tool.DamageFlags);
            if (flags.Length > 0)
            {
                Append(stats, flags);
            }

            if (tool.PoisonDamageTicks > 0)
            {
                Append(stats, $"poison {tool.PoisonDamageTicks} ticks");
            }

            if (tool.ZapDamageTicks > 0)
            {
                Append(stats, $"zap {tool.ZapDamageTicks} ticks");
            }

            if (tool.BaseStorageAmount > 0)
            {
                Append(stats, $"holds {tool.BaseStorageAmount}");
            }

            bool equipped;
            try
            {
                equipped = ToolItemManager.IsToolEquipped(tool, ToolEquippedReadSource.Active);
            }
            catch (Exception)
            {
                equipped = false;
            }

            return new Entry
            {
                Name = name,
                Stats = stats.ToString(),
                Description = description,
                Equipped = equipped,
            };
        }

        private static string TypeName(ToolItemType type)
        {
            switch (type)
            {
                case ToolItemType.Red:
                    return "Red";
                case ToolItemType.Blue:
                    return "Blue";
                case ToolItemType.Yellow:
                    return "Yellow";
                case ToolItemType.Skill:
                    return "Skill";
                default:
                    return "Tool";
            }
        }

        private static string DamageFlags(ToolDamageFlags flags)
        {
            if (flags == ToolDamageFlags.None)
            {
                return string.Empty;
            }

            List<string> parts = new List<string>();
            if ((flags & ToolDamageFlags.Shredding) != 0)
            {
                parts.Add("shredding");
            }

            if ((flags & ToolDamageFlags.Spearing) != 0)
            {
                parts.Add("spearing");
            }

            if ((flags & ToolDamageFlags.Searing) != 0)
            {
                parts.Add("searing");
            }

            return string.Join(" + ", parts);
        }

        private static void Append(StringBuilder builder, string part)
        {
            if (builder.Length > 0)
            {
                builder.Append("  ·  ");
            }

            builder.Append(part);
        }
    }
}
