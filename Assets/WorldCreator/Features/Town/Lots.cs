using System;
using System.Collections.Generic;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    /// <summary>A 3D block of cells where one or a few houses may stand.</summary>
    public sealed class Lot
    {
        public string Id;
        public int X, Y, Z, W, H, D;
        /// <summary>Alley between houses: only built where the clay is very deep.</summary>
        public bool Gap;
        /// <summary>Per-lot offset to the clay threshold: makes the town edge ragged.</summary>
        public double Bias;
    }

    /// <summary>Space is cut at random into small lots. Depends only on the seed, never on strokes.</summary>
    public static class Lots
    {
        private static readonly Dictionary<(int, int, int, int), List<Lot>> Cache =
            new Dictionary<(int, int, int, int), List<Lot>>();

        public static List<Lot> InTile(int seed, int tx, int ty, int tz)
        {
            var key = (seed, tx, ty, tz);
            if (Cache.TryGetValue(key, out List<Lot> hit)) return hit;
            var found = new List<Lot>();
            Split(seed, tx * Config.TileX, ty * Config.TileY, tz * Config.TileZ,
                Config.TileX, Config.TileY, Config.TileZ, found);
            if (Cache.Count > 2000) Cache.Clear();
            Cache[key] = found;
            return found;
        }

        private static Lot Make(int seed, int x, int y, int z, int w, int h, int d, bool gap)
        {
            string id = $"{x},{y},{z},{w}x{h}x{d}";
            double bias = gap ? 0 : (Hash.Seeded(seed).Add(id).Add("bias").Unit - 0.56) * 0.8;
            return new Lot { Id = id, X = x, Y = y, Z = z, W = w, H = h, D = d, Gap = gap, Bias = bias };
        }

        private static double Roll(int seed, int x, int y, int z, int shape, string name) =>
            Hash.Seeded(seed).Add(x).Add(y).Add(z).Add(shape).Add(name).Unit;

        private static int Clamp(int v, int lo, int hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>Recursive split: cut the longest side at 35-65%, sometimes leaving a 1-cell alley.</summary>
        private static void Split(int seed, int x, int y, int z, int w, int h, int d, List<Lot> found)
        {
            if (w <= 4 && d <= 4 && h <= 3)
            {
                found.Add(Make(seed, x, y, z, w, h, d, false));
                return;
            }
            int shape = w * 41 + h * 7 + d;
            double cut = 0.35 + 0.3 * Roll(seed, x, y, z, shape, "cut");
            bool alley = Roll(seed, x, y, z, shape, "alley") < 0.4;

            // Footprint first; only when both sides are small do we cut into storeys.
            if (w > 4 && w >= d)
            {
                int a = Clamp((int)Math.Floor(w * cut + 0.5), 2, w - 2);
                Split(seed, x, y, z, a, h, d, found);
                if (alley && w >= 7)
                {
                    found.Add(Make(seed, x + a, y, z, 1, h, d, true));
                    Split(seed, x + a + 1, y, z, w - a - 1, h, d, found);
                }
                else Split(seed, x + a, y, z, w - a, h, d, found);
            }
            else if (d > 4)
            {
                int a = Clamp((int)Math.Floor(d * cut + 0.5), 2, d - 2);
                Split(seed, x, y, z, w, h, a, found);
                if (alley && d >= 7)
                {
                    found.Add(Make(seed, x, y, z + a, w, h, 1, true));
                    Split(seed, x, y, z + a + 1, w, h, d - a - 1, found);
                }
                else Split(seed, x, y, z + a, w, h, d - a, found);
            }
            else
            {
                int a = Clamp((int)Math.Floor(h * cut + 0.5), 1, h - 1);
                Split(seed, x, y, z, w, a, d, found);
                Split(seed, x, y + a, z, w, h - a, d, found);
            }
        }
    }
}
