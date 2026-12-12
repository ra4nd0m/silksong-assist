using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using Newtonsoft.Json;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Writes every serialized field the game keeps on a tool and on the prefab it
    /// throws, so the numbers behind "shredding, 2 poison ticks" can be inspected
    /// without guessing at the asset bundles.
    /// </summary>
    internal static class ToolDump
    {
        internal static void Write()
        {
            try
            {
                List<Dictionary<string, object>> rows = new List<Dictionary<string, object>>();
                foreach (ToolItem tool in ToolCodex.All())
                {
                    Dictionary<string, object> row = new Dictionary<string, object>
                    {
                        { "asset", tool.name },
                        { "class", tool.GetType().Name },
                        { "name", Text(() => tool.DisplayName) },
                        { "description", Text(() => tool.Description) },
                        { "type", tool.Type.ToString() },
                        { "damageFlags", tool.DamageFlags.ToString() },
                        { "poisonTicks", tool.PoisonDamageTicks },
                        { "zapTicks", tool.ZapDamageTicks },
                        { "storage", tool.BaseStorageAmount },
                        { "fields", Fields(tool, 3) },
                    };

                    try
                    {
                        ToolItem.UsageOptions usage = tool.Usage;
                        row["usage"] = Fields(usage, 3);
                        row["throwPrefab"] = usage.ThrowPrefab == null ? null : Prefab(usage.ThrowPrefab);
                    }
                    catch (Exception)
                    {
                        // Some tools build their usage at runtime.
                    }

                    rows.Add(row);
                }

                string path = Path.Combine(Paths.PluginPath, "tools_dump.json");
                File.WriteAllText(path, JsonConvert.SerializeObject(rows, Formatting.Indented));
                AssistPlugin.Log.LogInfo($"[tool] dump: {rows.Count} tools -> {path}");
            }
            catch (Exception error)
            {
                AssistPlugin.Log.LogWarning($"[tool] dump failed: {error.Message}");
            }
        }

        private static string Text(Func<object> read)
        {
            try
            {
                return read()?.ToString() ?? string.Empty;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        private static List<Dictionary<string, object>> Prefab(GameObject prefab)
        {
            List<Dictionary<string, object>> parts = new List<Dictionary<string, object>>();
            foreach (Component component in prefab.GetComponentsInChildren<Component>(true))
            {
                if (component == null)
                {
                    continue;
                }

                string name = component.GetType().Name;
                bool interesting = name.Contains("Damage") || name.Contains("Hit")
                    || name.Contains("Multi") || name.Contains("Projectile")
                    || name.Contains("PlayMakerFSM") || name.Contains("Recoil");
                if (!interesting)
                {
                    continue;
                }

                parts.Add(
                    new Dictionary<string, object>
                    {
                        { "type", name },
                        { "fields", Fields(component, 2) },
                    });
            }

            return parts;
        }

        private static Dictionary<string, object> Fields(object value, int depth)
        {
            Dictionary<string, object> result = new Dictionary<string, object>();
            if (value == null || depth <= 0)
            {
                return result;
            }

            Type type = value.GetType();
            while (type != null && type != typeof(object))
            {
                foreach (FieldInfo field in type.GetFields(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    object raw;
                    try
                    {
                        raw = field.GetValue(value);
                    }
                    catch (Exception)
                    {
                        continue;
                    }

                    object simple = Simplify(raw, depth - 1);
                    if (simple != null)
                    {
                        result[field.Name] = simple;
                    }
                }

                type = type.BaseType;
            }

            return result;
        }

        private static object Simplify(object value, int depth)
        {
            if (value == null)
            {
                return null;
            }

            Type type = value.GetType();
            if (type.IsPrimitive || type.IsEnum || value is string)
            {
                return value is Enum ? value.ToString() : value;
            }

            if (value is Vector2 v2)
            {
                return new[] { v2.x, v2.y };
            }

            if (value is Vector3 v3)
            {
                return new[] { v3.x, v3.y, v3.z };
            }

            if (value is UnityEngine.Object unityObject)
            {
                return unityObject == null ? null : unityObject.name;
            }

            if (depth > 0 && type.IsValueType)
            {
                return Fields(value, depth);
            }

            return null;
        }
    }
}
