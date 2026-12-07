using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SilksongAssist
{
    /// <summary>
    /// One-shot diagnostic for the map plumbing: where the game map lives, what
    /// parent the compass icon uses, and how the scene layers are named. The
    /// collectible overlay needs exactly this to place markers.
    /// </summary>
    internal class MapProbe : MonoBehaviour
    {
        private bool _logged;

        private void Update()
        {
            if (_logged || !AssistPlugin.LogEnemyAnimations.Value)
            {
                return;
            }

            GameMap map = UnityEngine.Object.FindAnyObjectByType<GameMap>(FindObjectsInactive.Include);
            if (map == null || !map.isActiveAndEnabled)
            {
                return;
            }

            _logged = true;
            AssistPlugin.Log.LogInfo($"[map] gameMap active: {map.gameObject.name}, path {Path(map.transform)}");

            GameObject compass = AccessTools.Field(typeof(GameMap), "compassIcon")?.GetValue(map) as GameObject;
            if (compass != null)
            {
                AssistPlugin.Log.LogInfo($"[map] compass icon under {Path(compass.transform.parent)} sibling '{compass.name}'");
            }
            else
            {
                AssistPlugin.Log.LogInfo("[map] compass icon not resolved");
            }

            StringBuilder zones = new StringBuilder();
            Transform root = map.transform;
            for (int i = 0; i < root.childCount && i < 8; i++)
            {
                Transform child = root.GetChild(i);
                zones.Append(child.name).Append(' ');
            }

            AssistPlugin.Log.LogInfo($"[map] map root children: {zones}");

            GameMapScene[] scenes = map.GetComponentsInChildren<GameMapScene>(true);
            AssistPlugin.Log.LogInfo($"[map] GameMapScene count: {scenes.Length}");
            int shown = 0;
            for (int i = 0; i < scenes.Length && shown < 8; i++)
            {
                GameMapScene scene = scenes[i];
                if (scene == null)
                {
                    continue;
                }

                AssistPlugin.Log.LogInfo(
                    $"[map] scene '{scene.name}' parent '{scene.transform.parent?.name}' pos {scene.transform.localPosition} active {scene.gameObject.activeSelf}");
                shown++;
            }
        }

        private static string Path(Transform transform)
        {
            if (transform == null)
            {
                return "(null)";
            }

            string path = transform.name;
            Transform parent = transform.parent;
            int depth = 0;
            while (parent != null && depth < 6)
            {
                path = parent.name + "/" + path;
                parent = parent.parent;
                depth++;
            }

            return path;
        }
    }
}
