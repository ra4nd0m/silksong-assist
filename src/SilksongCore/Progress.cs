using System.Collections.Generic;
using System.Linq;

namespace SilksongCore
{
    public sealed class CategoryProgress
    {
        public string Category;
        public int Placed;
        public int Found;

        public int Missing => Placed - Found;
    }

    public sealed class SceneProgress
    {
        public string Scene;
        public int Placed;
        public int Found;

        public int Missing => Placed - Found;
    }

    /// <summary>Found-versus-placed summaries over a placement set.</summary>
    public static class Progress
    {
        public static List<CategoryProgress> ByCategory(IEnumerable<Placement> placements)
        {
            Dictionary<string, CategoryProgress> map = new Dictionary<string, CategoryProgress>();
            foreach (Placement placement in placements)
            {
                string key = string.IsNullOrEmpty(placement.Category) ? "Other" : placement.Category;
                if (!map.TryGetValue(key, out CategoryProgress category))
                {
                    category = new CategoryProgress { Category = key };
                    map[key] = category;
                }

                category.Placed++;
                if (SaveState.IsFound(placement.Scene, placement.Id))
                {
                    category.Found++;
                }
            }

            return map.Values
                .OrderByDescending(category => category.Missing)
                .ThenBy(category => category.Category)
                .ToList();
        }

        public static List<SceneProgress> ByScene(IEnumerable<Placement> placements)
        {
            Dictionary<string, SceneProgress> map = new Dictionary<string, SceneProgress>();
            foreach (Placement placement in placements)
            {
                if (string.IsNullOrEmpty(placement.Scene))
                {
                    continue;
                }

                if (!map.TryGetValue(placement.Scene, out SceneProgress scene))
                {
                    scene = new SceneProgress { Scene = placement.Scene };
                    map[placement.Scene] = scene;
                }

                scene.Placed++;
                if (SaveState.IsFound(placement.Scene, placement.Id))
                {
                    scene.Found++;
                }
            }

            return map.Values
                .OrderByDescending(scene => scene.Missing)
                .ThenBy(scene => scene.Scene)
                .ToList();
        }

        public static int MissingCount(IEnumerable<Placement> placements)
        {
            int missing = 0;
            foreach (Placement placement in placements)
            {
                if (!SaveState.IsFound(placement.Scene, placement.Id))
                {
                    missing++;
                }
            }

            return missing;
        }
    }
}
