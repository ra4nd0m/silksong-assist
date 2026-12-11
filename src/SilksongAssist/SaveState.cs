using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Reads the most recent save file so the map can tell collected placements
    /// from uncollected ones. The save is base64 + AES-ECB with a key from the
    /// game binaries, wrapping plain JSON.
    /// </summary>
    internal static class SaveState
    {
        private static readonly byte[] Key = Encoding.UTF8.GetBytes("UKu52ePUBwetZ9wNX88o54dnfKRu0T1l");
        private static Dictionary<string, Dictionary<string, bool>> _persistent;
        private static DateTime _stamp;
        private static DateTime _checkedAt;

        internal static bool IsFound(string scene, string id)
        {
            if (scene == null || id == null)
            {
                return false;
            }

            // Live game state first: the save on disk is only written when the
            // player rests, so a pickup made a minute ago would otherwise still
            // look uncollected until the next session.
            if (TryLive(scene, id, out bool live))
            {
                return live;
            }

            RefreshIfNeeded();
            if (_persistent == null)
            {
                return false;
            }

            return _persistent.TryGetValue(scene, out Dictionary<string, bool> values)
                && values.TryGetValue(id, out bool value)
                && value;
        }

        private static bool TryLive(string scene, string id, out bool found)
        {
            found = false;
            try
            {
                SceneData data = SceneData.instance;
                if (data == null || data.PersistentBools == null)
                {
                    return false;
                }

                if (!data.PersistentBools.TryGetValue(scene, id, out PersistentItemData<bool> item) || item == null)
                {
                    return false;
                }

                found = item.Value;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static void RefreshIfNeeded()
        {
            if (_persistent != null && (DateTime.UtcNow - _checkedAt).TotalSeconds < 5)
            {
                return;
            }

            _checkedAt = DateTime.UtcNow;
            string path = NewestSave();
            if (path == null)
            {
                return;
            }

            DateTime stamp = File.GetLastWriteTimeUtc(path);
            if (_persistent != null && stamp <= _stamp)
            {
                return;
            }

            try
            {
                _persistent = Parse(path);
                _stamp = stamp;
                AssistPlugin.Log.LogInfo($"Map markers: save loaded, {_persistent.Count} scenes");
            }
            catch (Exception exception)
            {
                AssistPlugin.Log.LogWarning($"Map markers: save unreadable ({exception.Message})");
            }
        }

        private static string NewestSave()
        {
            string root = Application.persistentDataPath;
            if (string.IsNullOrEmpty(root) || !Directory.Exists(root))
            {
                return null;
            }

            // Prefer the slot the game currently has loaded; "newest file" can be a
            // different character entirely when several save slots exist.
            int slot = 0;
            if (GameManager.instance != null)
            {
                slot = GameManager.instance.profileID;
            }

            if (slot > 0)
            {
                string expected = slot == 0 ? "user.dat" : $"user{slot}.dat";
                foreach (string path in Directory.EnumerateFiles(root, expected, SearchOption.AllDirectories))
                {
                    if (string.Equals(Path.GetFileName(path), expected, StringComparison.OrdinalIgnoreCase))
                    {
                        return path;
                    }
                }
            }

            string newest = null;
            DateTime newestStamp = DateTime.MinValue;
            foreach (string path in Directory.EnumerateFiles(root, "user*.dat", SearchOption.AllDirectories))
            {
                if (path.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                DateTime stamp = File.GetLastWriteTimeUtc(path);
                if (stamp > newestStamp)
                {
                    newestStamp = stamp;
                    newest = path;
                }
            }

            return newest;
        }

        private static Dictionary<string, Dictionary<string, bool>> Parse(string path)
        {
            byte[] raw = File.ReadAllBytes(path);
            if (raw.Length < 30)
            {
                return null;
            }

            string base64 = Encoding.ASCII.GetString(raw, 25, raw.Length - 26);
            using (Aes aes = Aes.Create())
            {
                aes.Key = Key;
                aes.Mode = CipherMode.ECB;
                aes.Padding = PaddingMode.None;
                byte[] cipher = Convert.FromBase64String(base64);
                byte[] plain = aes.CreateDecryptor().TransformFinalBlock(cipher, 0, cipher.Length);
                int length = plain.Length - plain[plain.Length - 1];
                JObject root = JObject.Parse(Encoding.UTF8.GetString(plain, 0, length));

                Dictionary<string, Dictionary<string, bool>> result =
                    new Dictionary<string, Dictionary<string, bool>>(StringComparer.OrdinalIgnoreCase);

                JToken list = root["sceneData"]?["persistentBools"]?["serializedList"];
                if (list == null)
                {
                    return result;
                }

                foreach (JToken entry in list)
                {
                    string scene = (string)entry["SceneName"];
                    string id = (string)entry["ID"];
                    if (scene == null || id == null)
                    {
                        continue;
                    }

                    if (!result.TryGetValue(scene, out Dictionary<string, bool> values))
                    {
                        values = new Dictionary<string, bool>(StringComparer.Ordinal);
                        result[scene] = values;
                    }

                    values[id] = (bool?)entry["Value"] ?? false;
                }

                return result;
            }
        }
    }
}
