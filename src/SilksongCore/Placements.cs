using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json.Linq;

namespace SilksongCore
{
    /// <summary>One placed pickup: what it is, where it sits, and the save id it flips.</summary>
    public sealed class Placement
    {
        public string Scene;
        public string Id;
        public string Item;
        public string Category;
        public float X;
        public float Y;
        public float SizeX;
        public float SizeY;
    }

    public static class PlacementSet
    {
        public static List<Placement> Load(string path)
        {
            List<Placement> placements = new List<Placement>();
            string text = EmbeddedData.Read("collectibles.json", path);
            if (text == null)
            {
                return placements;
            }

            JArray array = JArray.Parse(text);
            foreach (JToken token in array)
            {
                placements.Add(
                    new Placement
                    {
                        Scene = (string)token["scene"],
                        Id = (string)token["id"],
                        Item = (string)token["item"],
                        Category = (string)token["itemClass"],
                        X = (float)token["x"],
                        Y = (float)token["y"],
                        SizeX = (float)token["sizeX"],
                        SizeY = (float)token["sizeY"],
                    }
                );
            }

            return placements;
        }

        public static List<Placement> Missing(IEnumerable<Placement> placements)
        {
            List<Placement> missing = new List<Placement>();
            foreach (Placement placement in placements)
            {
                if (!SaveState.IsFound(placement.Scene, placement.Id))
                {
                    missing.Add(placement);
                }
            }

            return missing;
        }
    }
}
