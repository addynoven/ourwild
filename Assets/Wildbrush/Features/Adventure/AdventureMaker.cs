using System;
using System.Collections.Generic;
using Wildbrush.World;

namespace Wildbrush.Adventure
{
    /// <summary>
    /// Makes an adventure's land from its code, step by step (each step gives how far it is, 0 to 1): the land,
    /// what grows on it, and its places in <see cref="WorldData.Spots"/>. The same seed gives the same map for
    /// ever, on every machine. <see cref="Make"/> is set by the map maker's own file; until then a plain big
    /// world with a cabin by a lake.
    /// </summary>
    public static class AdventureMaker
    {
        public delegate IEnumerable<float> Maker(int seed, int players, WorldData into);

        public static Maker Make = Plain;

        private static IEnumerable<float> Plain(int seed, int players, WorldData into)
        {
            PaintLayer forest = into.Find(BrushRecipe.Forest.Id);
            if (forest == null) into.Painted.Add(forest = new PaintLayer(BrushRecipe.Forest, into.Size));
            int mid = into.Size / 2;
            byte[] water = into.Maps[(int)Layer.Water];
            for (int z = -220; z <= 220; z++)
            {
                for (int x = -220; x <= 220; x++)
                {
                    double lake = Math.Sqrt(x * x + (z + 46) * (z + 46)), home = Math.Sqrt(x * x + z * z);
                    if (lake < 34) water[into.Cell(mid + x, mid + z)] = (byte)Math.Max(0, Math.Min(255, (34 - lake) * 40));
                    else if (home > 16 && lake > 42) forest.Set(mid + x, mid + z, (byte)Math.Min(200, (home - 16) * 12));
                }
                if (z % 44 == 0) yield return (z + 220) / 440f;
            }
            into.Spots.Add(new MapPlace { Type = PlaceType.Cabin, X = 0f, Z = -6f, Yaw = 180f, Radius = 11f });
            into.Spots.Add(new MapPlace { Type = PlaceType.Lake, X = 0f, Z = -46f, Radius = 34f });
            into.Spots.Add(new MapPlace { Type = PlaceType.Start, X = 9f, Z = 9f, Yaw = 215f, Radius = 2f });
            into.Coast.Dirty();
            yield return 1f;
        }

        /// <summary>All of it at once (tests, and machines with threads).</summary>
        public static WorldData Whole(int seed, int players = 1)
        {
            var world = new WorldData(seed, WorldData.BigSize);
            foreach (float _ in Make(seed, players, world)) { }
            return world;
        }
    }
}
