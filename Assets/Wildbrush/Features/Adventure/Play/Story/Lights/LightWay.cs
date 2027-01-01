using System;
using System.Collections.Generic;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>One thing she names on the way.</summary>
    internal struct Mark
    {
        public float X, Z, Near;
        public string Name;
    }

    /// <summary>
    /// The way from the cabin to a light by what stands there: up to three places of the plan near the straight
    /// line, the same for every player of a map. Plain rules, nothing of the engine.
    /// </summary>
    internal static class LightWay
    {
        private const int Most = 3;

        public static List<Mark> Between(IReadOnlyList<MapPlace> places, float fromX, float fromZ, float toX, float toZ)
        {
            var marks = new List<Mark>();
            float dx = toX - fromX, dz = toZ - fromZ, length = (float)Math.Sqrt(dx * dx + dz * dz);
            if (length < 60f) return marks;
            // One for each third of the way: the one that lies closest to the line.
            for (int third = 0; third < Most; third++)
            {
                float from = .15f + third * .24f, till = from + .22f, best = length * .25f;
                Mark found = default;
                foreach (MapPlace place in places)
                {
                    string name = Name(place);
                    if (name == null) continue;
                    float x = place.X - fromX, z = place.Z - fromZ;
                    float along = (x * dx + z * dz) / (length * length), aside = Math.Abs(x * dz - z * dx) / length;
                    if (along < from || along > till || aside >= best) continue;
                    best = aside;
                    found = new Mark { X = place.X, Z = place.Z, Near = place.Radius + 18f, Name = name };
                }
                if (found.Name != null) marks.Add(found);
            }
            return marks;
        }

        private static string Name(MapPlace place)
        {
            switch (place.Type)
            {
                case PlaceType.Ruin:
                    string[] ruins = { "the old chapel", "a house with no roof", "a long broken wall", "the stone arch", "the ring of stones", "the old well" };
                    return ruins[Math.Max(0, place.Look) % ruins.Length];
                case PlaceType.Camp: return "a cold campfire";
                case PlaceType.Lake: return "a stretch of water";
                case PlaceType.Quarry: return "the quarry";
                case PlaceType.RadioTower: return "the radio mast";
                case PlaceType.Clearing: return "an open clearing";
                case PlaceType.BerryPatch: return "the berry bushes";
                case PlaceType.MushroomWood: return "the mushroom wood";
                case PlaceType.Cave: return "a cave mouth";
                default: return null;
            }
        }

        /// <summary>North is +z, as on the map.</summary>
        public static string Heading(float dx, float dz)
        {
            string[] ways = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" };
            int turn = (int)Math.Round(Math.Atan2(dx, dz) / (Math.PI / 4));
            return ways[((turn % 8) + 8) % 8];
        }

        /// <summary>Is there a good stretch of water on the straight line?</summary>
        public static bool Water(Func<float, float, bool> wet, float fromX, float fromZ, float toX, float toZ)
        {
            float dx = toX - fromX, dz = toZ - fromZ, length = (float)Math.Sqrt(dx * dx + dz * dz), stretch = 0f;
            for (float at = 0f; at < length; at += 3f)
            {
                stretch = wet(fromX + dx * at / length, fromZ + dz * at / length) ? stretch + 3f : 0f;
                if (stretch >= 24f) return true;
            }
            return false;
        }
    }
}
