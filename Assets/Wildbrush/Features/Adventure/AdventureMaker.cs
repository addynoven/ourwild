using System.Collections.Generic;
using Wildbrush.World;

namespace Wildbrush.Adventure
{
    /// <summary>
    /// Makes an adventure's land from its code, step by step (each step gives how far it is, 0 to 1): the land,
    /// what grows on it, and its places in <see cref="WorldData.Spots"/>. The same seed gives the same map for
    /// ever, on every machine; how many set out changes nothing, so that one code is one map for all.
    /// The land itself is made by <see cref="BigMaker"/>. What a player sees and sends is in AdventureMaker.Code.cs.
    /// </summary>
    public static partial class AdventureMaker
    {
        public delegate IEnumerable<float> Maker(int seed, int players, WorldData into);

        public static Maker Make = Valley;

        private static IEnumerable<float> Valley(int seed, int players, WorldData into) => BigMaker.Steps(Fold(seed), into);

        /// <summary>All of it at once (tests, and machines with threads).</summary>
        public static WorldData Whole(int seed, int players = 1)
        {
            var world = new WorldData(Fold(seed), WorldData.BigSize);
            foreach (float _ in Make(seed, players, world)) { }
            return world;
        }
    }
}
