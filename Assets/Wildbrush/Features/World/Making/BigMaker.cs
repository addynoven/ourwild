using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// Makes the big world of an adventure: a valley with a lake, a cabin on its shore, and places to find all
    /// round. It is planned in whole numbers on squares of four metres, so that the same seed gives the same land
    /// on every machine, and then laid out smoothly a metre at a time. Every piece of work is a few milliseconds.
    /// </summary>
    public static partial class BigMaker
    {
        /// <summary>
        /// Fills an empty big world; each value is the share done, 0 to 1.
        /// </summary>
        public static IEnumerable<float> Steps(int seed, WorldData into)
        {
            if (!into.Big) throw new ArgumentException("an adventure needs a big world", nameof(into));
            into.Seed = seed;
            if (into.Huge)
            {
                // The huge land is planned in pieces and its chunks are laid as they are walked to.
                yield return 0f;
                foreach (float share in Planning(seed)) yield return share;
                ((Plan)into.Chunks.Plan).HandOver(into);
                yield return 1f;
                yield break;
            }
            var plan = new Plan(seed);
            yield return 0f;
            var pieces = new (IEnumerable<int> work, float until)[]
            {
                (plan.Land(), .06f), (plan.Heights(), .22f), (plan.Gorge(), .25f), (plan.Walks(), .32f),
                (plan.Places(), .40f), (plan.Walks(), .46f), (plan.Cover(), .55f), (plan.Lay(into), .99f)
            };
            float done = 0f;
            foreach ((IEnumerable<int> work, float until) in pieces)
            {
                // How many pieces a part has is not known before: come closer to its end, never past it.
                float at = done;
                foreach (int _ in work)
                {
                    at += (until - at) * .02f;
                    yield return at;
                }
                done = until;
            }
            yield return 1f;
        }

        /// <summary>A round piece of land made level for something.</summary>
        private struct Pad
        {
            public int X, Z, Flat, Soft;
            /// <summary>The height it is levelled to, in 256ths of a metre.</summary>
            public int Level;
        }

        private sealed partial class Plan
        {
            /// <summary>Squares each way and metres each; positions are whole metres from the corner, the middle is Mid.</summary>
            private const int C = Field.N, Side = 4, Mid = WorldData.BigSize / 2, M = Field.Metre, Dry = 9999;

            private Field.Dice dice;
            private readonly uint salt;
            /// <summary>Land above the meadow, in 256ths of a metre.</summary>
            private readonly int[] h = new int[Field.Cells];
            /// <summary>Tenths of a metre to the shore of the nearest lake, below zero in it; and to any water.</summary>
            private readonly int[] lake = new int[Field.Cells], shore = new int[Field.Cells];
            /// <summary>The way the valley runs, 1024 long.</summary>
            private readonly int ax, az;

            private readonly List<MapPlace> spots = new List<MapPlace>();
            private readonly List<Pad> pads = new List<Pad>();

            public Plan(int seed)
            {
                kind = LandOf(seed);
                dice = new Field.Dice(unchecked((ulong)seed * 7919UL + 77003UL));
                salt = (uint)dice.Raw();
                Field.Way(dice.Below(16), out ax, out az);
            }

            /// <summary>The square root of a sum of whole squares: exact on every machine.</summary>
            private static int Root(long v) => (int)Math.Sqrt(v);

            private static int Far(int x0, int z0, int x1, int z1) =>
                Root((long)(x1 - x0) * (x1 - x0) + (long)(z1 - z0) * (z1 - z0));

            private static int Mix(int a, int b, int share) => a + (int)((long)(b - a) * share >> 10);

            /// <summary>
            /// Noise as <see cref="Field.Noise"/>, 0 to 4095, but of two grids turned against each other, so that
            /// nothing in the land lies along the compass.
            /// </summary>
            private static int Drift(int x, int z, int period, uint salt)
            {
                int a = Field.Noise((x * 4 - z * 3) / 5, (x * 3 + z * 4) / 5, period, salt);
                int b = Field.Noise((x * 5 + z * 12) / 13, (z * 5 - x * 12) / 13, period * 2 / 3, salt + 500);
                int v = 2048 + ((a - 2048) * 3 + (b - 2048) * 2) * 4 / 15;
                return v < 0 ? 0 : v > 4095 ? 4095 : v;
            }

            /// <summary>The square this many metres from the corner lies in.</summary>
            private static int At(int x, int z) => Clamp(z / Side) * C + Clamp(x / Side);

            private static int Clamp(int i) => i < 0 ? 0 : i >= C ? C - 1 : i;

            /// <summary>The middle of a square in metres.</summary>
            private static int Middle(int i) => i * Side + Side / 2;

            /// <summary>Rise for each metre, in 256ths.</summary>
            private int Slope(int c)
            {
                int x = Math.Max(1, Math.Min(C - 2, c % C)), z = Math.Max(1, Math.Min(C - 2, c / C)), i = z * C + x;
                long dx = h[i + 1] - h[i - 1], dz = h[i + C] - h[i - C];
                return Root(dx * dx + dz * dz) / (2 * Side);
            }

            /// <summary>The way the land falls over some metres, 1024 long; false on level ground.</summary>
            private bool Downhill(int x, int z, int reach, out int wx, out int wz)
            {
                wx = h[At(x - reach, z)] - h[At(x + reach, z)];
                wz = h[At(x, z - reach)] - h[At(x, z + reach)];
                int length = Root((long)wx * wx + (long)wz * wz);
                if (length < 8)
                {
                    wx = 0;
                    wz = 1024;
                    return false;
                }
                wx = wx * 1024 / length;
                wz = wz * 1024 / length;
                return true;
            }
        }
    }
}
