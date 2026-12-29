using System;
using System.Collections.Generic;

namespace WorldCreator.Town
{
    public struct LocalBox
    {
        public int A, B, C, W, H, D;
    }

    public struct CellRect
    {
        public int X0, Z0, X1, Z1;
    }

    public static class Boxes
    {
        /// <summary>
        /// Pull the biggest solid box out of a lot's cell mask, up to <paramref name="max"/> times.
        /// An L-shaped or stepped lot becomes 2-4 houses. Lots are tiny, so brute force is cheap.
        /// </summary>
        public static List<LocalBox> Extract(bool[] mask, int w, int h, int d, int max)
        {
            var found = new List<LocalBox>();
            var m = (bool[])mask.Clone();
            for (int n = 0; n < max; n++)
            {
                if (!Largest(m, w, h, d, out LocalBox best)) break;
                found.Add(best);
                for (int y = 0; y < best.H; y++)
                for (int z = 0; z < best.D; z++)
                for (int x = 0; x < best.W; x++)
                    m[((best.B + y) * d + best.C + z) * w + best.A + x] = false;
            }
            return found;
        }

        private static bool Largest(bool[] m, int w, int h, int d, out LocalBox best)
        {
            // sum[(y*D+z)*W+x] = count of solid cells with coords below (x,y,z)
            int wide = w + 1, deep = d + 1;
            var sum = new int[wide * deep * (h + 1)];
            int At(int x, int y, int z) => (y * deep + z) * wide + x;
            for (int y = 1; y <= h; y++)
            for (int z = 1; z <= d; z++)
            for (int x = 1; x <= w; x++)
                sum[At(x, y, z)] = (m[((y - 1) * d + z - 1) * w + x - 1] ? 1 : 0)
                    + sum[At(x - 1, y, z)] + sum[At(x, y - 1, z)] + sum[At(x, y, z - 1)]
                    - sum[At(x - 1, y - 1, z)] - sum[At(x - 1, y, z - 1)] - sum[At(x, y - 1, z - 1)]
                    + sum[At(x - 1, y - 1, z - 1)];

            best = default;
            double bestScore = 0;
            for (int y0 = 0; y0 < h; y0++)
            for (int y1 = y0 + 1; y1 <= h; y1++)
            for (int z0 = 0; z0 < d; z0++)
            for (int z1 = z0 + 1; z1 <= d; z1++)
            for (int x0 = 0; x0 < w; x0++)
            for (int x1 = x0 + 1; x1 <= w; x1++)
            {
                int volume = (x1 - x0) * (y1 - y0) * (z1 - z0);
                int solid = sum[At(x1, y1, z1)] - sum[At(x0, y1, z1)] - sum[At(x1, y0, z1)] - sum[At(x1, y1, z0)]
                    + sum[At(x0, y0, z1)] + sum[At(x0, y1, z0)] + sum[At(x1, y0, z0)] - sum[At(x0, y0, z0)];
                if (solid != volume) continue;
                // Thin slivers (1 cell wide) are allowed but less attractive.
                double score = volume * (x1 - x0 == 1 || z1 - z0 == 1 ? 0.7 : 1.0);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = new LocalBox { A = x0, B = y0, C = z0, W = x1 - x0, H = y1 - y0, D = z1 - z0 };
                }
            }
            return bestScore > 0;
        }

        /// <summary>Greedy cover of a 2D mask by rectangles, biggest first. Used for roofs.</summary>
        public static List<CellRect> CoverWithRects(bool[] mask, int w, int d)
        {
            var m = (bool[])mask.Clone();
            var found = new List<CellRect>();
            while (true)
            {
                CellRect best = default;
                int bestArea = 0;
                for (int z0 = 0; z0 < d; z0++)
                for (int x0 = 0; x0 < w; x0++)
                {
                    int maxW = w - x0;
                    for (int z1 = z0; z1 < d && maxW > 0; z1++)
                    {
                        int run = 0;
                        while (run < maxW && m[z1 * w + x0 + run]) run++;
                        maxW = run;
                        int area = run * (z1 - z0 + 1);
                        if (area > bestArea)
                        {
                            bestArea = area;
                            best = new CellRect { X0 = x0, Z0 = z0, X1 = x0 + run, Z1 = z1 + 1 };
                        }
                    }
                }
                if (bestArea == 0) return found;
                for (int z = best.Z0; z < best.Z1; z++)
                for (int x = best.X0; x < best.X1; x++)
                    m[z * w + x] = false;
                found.Add(best);
            }
        }
    }
}
