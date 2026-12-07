using System;
using System.IO;
using BepInEx;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// Borrows the game's own Trajan font for the menu. It is read out of the
    /// player's install at runtime (never shipped), preferring a bundle the game
    /// has already loaded so we do not duplicate it.
    /// </summary>
    internal static class GameFont
    {
        private static readonly string[] Candidates =
        {
            "TrajanPro-Bold.otf",
            "TrajanPro-Regular.otf",
            "Perpetua.ttf",
            "TrajanPro-Bold",
            "TrajanPro-Regular",
            "Perpetua",
        };

        private static Font _font;
        private static bool _tried;

        internal static Font Font
        {
            get
            {
                if (!_tried)
                {
                    _tried = true;
                    _font = Load();
                }

                return _font;
            }
        }

        private static AssetBundle _bundle;

        private static Font Load()
        {
            // Prefer our own copy: Addressables can unload the menu font bundle
            // when leaving the menus, which would leave the styles pointing at a
            // destroyed font.
            string basePath = Path.Combine(
                Paths.GameRootPath,
                "Hollow Knight Silksong_Data",
                "StreamingAssets",
                "aa",
                "StandaloneWindows64");

            foreach (string file in new[] { "fonts_assets_english.bundle", "fonts_assets_.bundle" })
            {
                string path = Path.Combine(basePath, file);
                if (!File.Exists(path))
                {
                    continue;
                }

                try
                {
                    _bundle = AssetBundle.LoadFromFile(path);
                    if (_bundle == null)
                    {
                        // Full-compressed (LZMA) bundles cannot be memory-mapped.
                        byte[] bytes = File.ReadAllBytes(path);
                        AssistPlugin.Log.LogInfo(
                            $"Menu font: memory-mapping {file} failed ({bytes.Length} bytes), loading into memory");
                        _bundle = AssetBundle.LoadFromMemory(bytes);
                    }

                    Font font = FromBundle(_bundle);
                    if (font != null)
                    {
                        AssistPlugin.Log.LogInfo($"Menu font: {font.name} ({file})");
                        return font;
                    }

                    if (_bundle != null)
                    {
                        string[] names = _bundle.GetAllAssetNames();
                        AssistPlugin.Log.LogWarning(
                            $"Menu font: {file} has {names.Length} assets, none matched; first: "
                            + string.Join(", ", names.Length > 5 ? names[..5] : names));
                    }
                }
                catch (Exception error)
                {
                    AssistPlugin.Log.LogWarning($"Menu font: could not read {file}: {error.Message}");
                }
            }

            try
            {
                foreach (AssetBundle bundle in AssetBundle.GetAllLoadedAssetBundles())
                {
                    Font font = FromBundle(bundle);
                    if (font != null)
                    {
                        AssistPlugin.Log.LogInfo($"Menu font: {font.name} (loaded bundle)");
                        return font;
                    }
                }
            }
            catch (Exception error)
            {
                AssistPlugin.Log.LogWarning($"Menu font: loaded-bundle lookup failed: {error.Message}");
            }

            // The game keeps a legacy Font on its font-fallback assets; if the
            // bundle route fails, borrow the instance it already loaded.
            try
            {
                foreach (UnityFontFallback fallback in Resources.FindObjectsOfTypeAll<UnityFontFallback>())
                {
                    if (fallback != null && fallback.font != null)
                    {
                        AssistPlugin.Log.LogInfo($"Menu font: {fallback.font.name} (font fallback asset)");
                        return fallback.font;
                    }
                }
            }
            catch (Exception error)
            {
                AssistPlugin.Log.LogWarning($"Menu font: fallback asset lookup failed: {error.Message}");
            }

            try
            {
                foreach (Font font in Resources.FindObjectsOfTypeAll<Font>())
                {
                    if (font == null)
                    {
                        continue;
                    }

                    if (font.name.Contains("Trajan") || font.name.Contains("Perpetua"))
                    {
                        AssistPlugin.Log.LogInfo($"Menu font: {font.name} (loaded font)");
                        return font;
                    }
                }
            }
            catch (Exception error)
            {
                AssistPlugin.Log.LogWarning($"Menu font: loaded font lookup failed: {error.Message}");
            }

            AssistPlugin.Log.LogWarning("Menu font: game font not found, keeping the default font");
            return null;
        }

        private static Font FromBundle(AssetBundle bundle)
        {
            if (bundle == null)
            {
                return null;
            }

            foreach (string name in Candidates)
            {
                try
                {
                    Font font = bundle.LoadAsset<Font>(name);
                    if (font != null)
                    {
                        return font;
                    }
                }
                catch (Exception)
                {
                    // Asset not in this bundle.
                }
            }

            return null;
        }
    }
}
