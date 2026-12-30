using System;

namespace Wildbrush.World
{
    /// <summary>
    /// Whole-number tools for the maker: the same results on every machine. Positions are in cells,
    /// heights in 256ths of a metre, noise runs from 0 to 4095, directions are 1024 long.
    /// </summary>
    internal static class Field
    {
        public const int N = WorldData.SmallSize, Cells = N * N, Metre = 256;

        public struct Dice
        {
            private ulong state;
            public Dice(ulong seed) => state = seed * 0x9E3779B97F4A7C15UL + 0x2545F4914F6CDD1DUL;

            public ulong Raw()
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }

            /// <summary>From 0 to one less than this.</summary>
            public int Below(int n) => (int)(Raw() % (ulong)n);
            public int Between(int low, int high) => low + Below(high - low + 1);
        }

        private static int Lattice(int x, int z, uint salt)
        {
            unchecked
            {
                uint h = (uint)x * 1597334673u ^ (uint)z * 3812015801u ^ salt * 2246822519u;
                h = (h ^ (h >> 15)) * 2246822519u;
                h = (h ^ (h >> 13)) * 3266489917u;
                return (int)((h ^ (h >> 16)) >> 20);
            }
        }

        /// <summary>Smooth value noise with this many cells between its points, 0 to 4095.</summary>
        public static int Noise(int x, int z, int period, uint salt)
        {
            int gx = x + 4096 * period, gz = z + 4096 * period;
            int ix = gx / period, iz = gz / period;
            long fx = (gx % period) * 1024L / period, fz = (gz % period) * 1024L / period;
            fx = fx * fx * (3072 - 2 * fx) >> 20;
            fz = fz * fz * (3072 - 2 * fz) >> 20;
            long a = Lattice(ix, iz, salt), b = Lattice(ix + 1, iz, salt), c = Lattice(ix, iz + 1, salt), d = Lattice(ix + 1, iz + 1, salt);
            long near = a * 1024 + (b - a) * fx, far = c * 1024 + (d - c) * fx;
            return (int)((near * 1024 + (far - near) * fz) >> 20);
        }

        /// <summary>Three sizes of noise together, 0 to 4095.</summary>
        public static int Fractal(int x, int z, int period, uint salt) =>
            (Noise(x, z, period, salt) * 4 + Noise(x, z, period / 2 + 1, salt + 1) * 2 + Noise(x, z, period / 4 + 1, salt + 2)) / 7;

        /// <summary>0 at or below <paramref name="from"/>, 1024 at or above <paramref name="to"/>, soft between.</summary>
        public static int Smooth(int from, int to, int v)
        {
            if (from == to) return v < from ? 0 : 1024;
            long t = (v - (long)from) * 1024 / (to - from);
            t = t < 0 ? 0 : t > 1024 ? 1024 : t;
            return (int)(t * t * (3072 - 2 * t) >> 20);
        }

        public static int Root(long v)
        {
            if (v <= 0) return 0;
            long r = v, next = (r + 1) / 2;
            while (next < r)
            {
                r = next;
                next = (r + v / r) / 2;
            }
            return (int)r;
        }

        public static int Far(int x0, int z0, int x1, int z1) => Root((long)(x1 - x0) * (x1 - x0) + (long)(z1 - z0) * (z1 - z0));

        /// <summary>Degrees from +z towards +x of a way, to about a quarter of a degree.</summary>
        public static int Yaw(int dx, int dz)
        {
            int ax = Math.Abs(dx), az = Math.Abs(dz);
            if (ax == 0 && az == 0) return 0;
            int r = (int)(Math.Min(ax, az) * 1024L / Math.Max(ax, az));
            int a = (int)((45L * r + r * (1024L - r) * 1564 / 102400) + 512) >> 10;
            if (ax > az) a = 90 - a;
            if (dz < 0) a = 180 - a;
            return dx < 0 ? (360 - a) % 360 : a;
        }

        private static readonly int[] Sine = { 0, 392, 724, 946, 1024, 946, 724, 392, 0, -392, -724, -946, -1024, -946, -724, -392 };

        /// <summary>One of sixteen ways, 1024 long; 0 is north (+z), 4 is east (+x).</summary>
        public static void Way(int turn, out int x, out int z)
        {
            x = Sine[turn & 15];
            z = Sine[(turn + 4) & 15];
        }

        /// <summary>
        /// How far every cell is from the nearest marked one, in tenths of a metre (10 a step, 14 across).
        /// </summary>
        public static int[] Distance(bool[] marked)
        {
            const int none = 1 << 20;
            var d = new int[Cells];
            for (int i = 0; i < Cells; i++) d[i] = marked[i] ? 0 : none;
            for (int z = 0, i = 0; z < N; z++)
            for (int x = 0; x < N; x++, i++)
            {
                int v = d[i];
                if (x > 0) v = Math.Min(v, d[i - 1] + 10);
                if (z > 0)
                {
                    v = Math.Min(v, d[i - N] + 10);
                    if (x > 0) v = Math.Min(v, d[i - N - 1] + 14);
                    if (x < N - 1) v = Math.Min(v, d[i - N + 1] + 14);
                }
                d[i] = v;
            }
            for (int z = N - 1, i = Cells - 1; z >= 0; z--)
            for (int x = N - 1; x >= 0; x--, i--)
            {
                int v = d[i];
                if (x < N - 1) v = Math.Min(v, d[i + 1] + 10);
                if (z < N - 1)
                {
                    v = Math.Min(v, d[i + N] + 10);
                    if (x < N - 1) v = Math.Min(v, d[i + N + 1] + 14);
                    if (x > 0) v = Math.Min(v, d[i + N - 1] + 14);
                }
                d[i] = v;
            }
            return d;
        }

        /// <summary>
        /// Water finds its way: from the outlets upwards, lowest first, every cell learns which neighbour
        /// it drains into. Filling hollows as it goes, so that every cell reaches an outlet.
        /// </summary>
        public static void Drain(int[] key, bool[] outlet, out int[] into, out int[] order)
        {
            const int step = Metre / 8, buckets = 2048, lowest = 512;
            into = new int[Cells];
            order = new int[Cells];
            var seen = new bool[Cells];
            var head = new int[buckets];
            var next = new int[Cells];
            var tail = new int[buckets];
            for (int b = 0; b < buckets; b++) head[b] = tail[b] = -1;
            int at = 0, count = 0;
            var toLine = into;
            var found = order;

            void Put(int c, int from, int level)
            {
                seen[c] = true;
                toLine[c] = from;
                int b = Math.Max(at, Math.Min(buckets - 1, level));
                next[c] = -1;
                if (head[b] < 0) head[b] = c;
                else next[tail[b]] = c;
                tail[b] = c;
            }

            int Level(int c) => key[c] / step + lowest;

            for (int c = 0; c < Cells; c++)
            {
                int x = c % N, z = c / N;
                if (outlet[c] || x == 0 || z == 0 || x == N - 1 || z == N - 1) Put(c, -1, Level(c));
            }
            var around = new[] { -1, 1, -N, N, -N - 1, -N + 1, N - 1, N + 1 };
            for (; at < buckets; at++)
                while (head[at] >= 0)
                {
                    int c = head[at];
                    head[at] = next[c];
                    found[count++] = c;
                    int x = c % N, z = c / N;
                    for (int k = 0; k < 8; k++)
                    {
                        int m = c + around[k];
                        if (m < 0 || m >= Cells || seen[m] || Math.Abs(m % N - x) > 1 || Math.Abs(m / N - z) > 1) continue;
                        Put(m, c, Level(m));
                    }
                }
        }
    }
}
