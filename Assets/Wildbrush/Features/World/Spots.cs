using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>What a made map has put down. Saved as these numbers: add at the end only.</summary>
    public enum PlaceType
    {
        Cabin, Cave, Ruin, RadioTower, Lighthouse, Camp, BearDen, FoxDen, Lake, Pier, Clearing, Quarry, BerryPatch,
        MushroomWood, Start
    }

    /// <summary>One place of a map. Yaw in degrees, 0 looks to +z, like a cabin's.</summary>
    public struct MapPlace
    {
        public PlaceType Type;
        public float X, Z, Yaw;
        /// <summary>Within this far no tree grows and the land is roughly level. For a lake its size.</summary>
        public float Radius;
        /// <summary>
        /// Which of its kind: for its looks and what lies there. Cave: 0 small, 1 water, 2 deep. Ruin: 0 chapel, 1 house,
        /// 2 wall, 3 arch, 4 stone circle, 5 well. Quarry: 0 clay, 1 stone. Camp: 0 to 2. Clearing, berry patch and
        /// mushroom wood: 0 to 3. Dens: their number, from 0.
        /// </summary>
        public int Look;
    }

    /// <summary>The places of a world (<see cref="WorldData.Spots"/>): the map maker fills them, all others read.</summary>
    public static class Spots
    {
        public const int Most = 512, Types = (int)PlaceType.Start + 1;

        public static IEnumerable<MapPlace> Of(WorldData world, PlaceType type)
        {
            foreach (MapPlace place in world.Spots)
                if (place.Type == type)
                    yield return place;
        }

        /// <summary>The first of this type. A map always has exactly one cabin and one start.</summary>
        public static bool First(WorldData world, PlaceType type, out MapPlace first)
        {
            foreach (MapPlace place in Of(world, type))
            {
                first = place;
                return true;
            }
            first = default;
            return false;
        }

        public static bool Nearest(WorldData world, PlaceType type, float x, float z, out MapPlace nearest, out float far)
        {
            nearest = default;
            far = float.PositiveInfinity;
            foreach (MapPlace place in Of(world, type))
            {
                float d = (float)Math.Sqrt((place.X - x) * (place.X - x) + (place.Z - z) * (place.Z - z));
                if (d >= far) continue;
                far = d;
                nearest = place;
            }
            return far < float.PositiveInfinity;
        }

        /// <summary>Inside a place that keeps its ground free, by this margin?</summary>
        public static bool Free(WorldData world, float x, float z, float margin = 0f)
        {
            foreach (MapPlace place in world.Spots)
            {
                if (place.Type == PlaceType.Lake || place.Type == PlaceType.BerryPatch || place.Type == PlaceType.MushroomWood) continue;
                float dx = x - place.X, dz = z - place.Z, keep = place.Radius + margin;
                if (dx * dx + dz * dz < keep * keep) return true;
            }
            return false;
        }
    }
}
