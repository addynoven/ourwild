using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// The footpaths between cabins, lighthouse and piers: the easiest way over dry ground, not too
    /// steep, gladly along a path that is there already.
    /// </summary>
    public static class MapPaths
    {
        private const float Step = 4f;
                private const int MostEnds = 10;

        /// <summary>Each path as x, z pairs in metres.</summary>
        public static List<float[]> Find(MapField field)
        {
            WorldData world = field.World;
            var ends = new List<(float x, float z)>();
            foreach (Cabin c in world.Cabins) ends.Add((c.X, c.Z));
            foreach (Thing t in world.Things)
                if (t.Kind == ThingKind.Lighthouse || t.Kind == ThingKind.Pier)
                    ends.Add((t.X, t.Z));
            if (ends.Count > MostEnds) ends.RemoveRange(MostEnds, ends.Count - MostEnds);
            var paths = new List<float[]>();
            if (ends.Count < 2) return paths;

            int W = field.N / 4;
            // Squares of this many metres.
            float step = Step * field.Cell;
            var cost = new float[W * W];
            for (int i = 0; i < cost.Length; i++)
            {
                float x = X(i, W, step), z = Z(i, W, step);
                if (field.Of(field.Wet, x, z) > -.15f) continue; // 0: no way
                float gx = (field.Of(field.Smooth, x + 2f, z) - field.Of(field.Smooth, x - 2f, z)) / 4f;
                float gz = (field.Of(field.Smooth, x, z + 2f) - field.Of(field.Smooth, x, z - 2f)) / 4f;
                float steep = (float)Math.Sqrt(gx * gx + gz * gz);
                if (steep > .9f) continue;
                cost[i] = 1f + steep * 8f + field.Of(field.Woods, x, z) * .5f + MapNoise.At(x * .07f, z * .07f) * .7f;
            }

            // Grow one net: the next end is the one nearest to what is joined already.
            var joined = new List<(float x, float z)> { ends[0] };
            ends.RemoveAt(0);
            while (ends.Count > 0)
            {
                int best = 0, to = 0;
                float near = float.MaxValue;
                for (int i = 0; i < ends.Count; i++)
                for (int j = 0; j < joined.Count; j++)
                {
                    float dx = ends[i].x - joined[j].x, dz = ends[i].z - joined[j].z, d = dx * dx + dz * dz;
                    if (d >= near) continue;
                    near = d;
                    best = i;
                    to = j;
                }
                float[] path = Way(cost, ends[best], joined[to], step);
                if (path != null) paths.Add(path);
                joined.Add(ends[best]);
                ends.RemoveAt(best);
            }
            return paths;
        }

        private static float X(int c, int w, float step) => (c % w + .5f) * step - w * step / 2f;
        private static float Z(int c, int w, float step) => (c / w + .5f) * step - w * step / 2f;

        private static int Nearest(float[] cost, int W, (float x, float z) at, float step)
        {
            float half = W * step / 2f;
            int cx = (int)((at.x + half) / step), cz = (int)((at.z + half) / step);
            for (int far = 0; far <= 10; far++)
            {
                int best = -1;
                float near = float.MaxValue;
                for (int z = Math.Max(0, cz - far); z <= Math.Min(W - 1, cz + far); z++)
                for (int x = Math.Max(0, cx - far); x <= Math.Min(W - 1, cx + far); x++)
                {
                    int c = z * W + x;
                    float dx = X(c, W, step) - at.x, dz = Z(c, W, step) - at.z, d = dx * dx + dz * dz;
                    if (cost[c] > 0f && d < near)
                    {
                        near = d;
                        best = c;
                    }
                }
                if (best >= 0) return best;
            }
            return -1;
        }

        private static float[] Way(float[] cost, (float x, float z) from, (float x, float z) to, float step)
        {
            int W = (int)Math.Round(Math.Sqrt(cost.Length));
            int a = Nearest(cost, W, from, step), b = Nearest(cost, W, to, step);
            if (a < 0 || b < 0) return null;
            var best = new float[W * W];
            var back = new int[W * W];
            for (int i = 0; i < best.Length; i++) best[i] = float.MaxValue;
            best[a] = 0f;
            var open = new MapHeap();
            open.Push(a, 0f);
            while (open.Count > 0)
            {
                int c = open.Pop(out _);
                if (c == b) break;
                int x = c % W, z = c / W;
                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0 || x + dx < 0 || z + dz < 0 || x + dx >= W || z + dz >= W) continue;
                    int n = c + dz * W + dx;
                    if (cost[n] <= 0f) continue;
                    float go = best[c] + (dx != 0 && dz != 0 ? 1.414f : 1f) * (cost[n] + cost[c]) * .5f;
                    if (go >= best[n]) continue;
                    best[n] = go;
                    back[n] = c;
                    float ex = (X(n, W, step) - X(b, W, step)) / step, ez = (Z(n, W, step) - Z(b, W, step)) / step;
                    open.Push(n, go + (float)Math.Sqrt(ex * ex + ez * ez) * .5f);
                }
            }
            if (best[b] == float.MaxValue) return null;

            var line = new List<float> { to.x, to.z };
            for (int c = b; c != a; c = back[c])
            {
                cost[c] = Math.Min(cost[c], .6f);
                if (c == b) continue;
                // A foot never walks a ruled line.
                float cx = X(c, W, step), cz = Z(c, W, step);
                line.Add(cx + (MapNoise.At(cx * .11f, cz * .11f) - .5f) * 3f);
                line.Add(cz + (MapNoise.At(cz * .11f + 30f, cx * .11f) - .5f) * 3f);
            }
            line.Add(from.x);
            line.Add(from.z);
            float[] p = line.ToArray();
            for (int round = 0; round < 2; round++) p = Round(p);
            return p;
        }

        /// <summary>Cut the corners (Chaikin), keeping both ends.</summary>
        private static float[] Round(float[] p)
        {
            var q = new List<float> { p[0], p[1] };
            for (int i = 0; i + 3 < p.Length; i += 2)
            {
                q.Add(p[i] * .75f + p[i + 2] * .25f);
                q.Add(p[i + 1] * .75f + p[i + 3] * .25f);
                q.Add(p[i] * .25f + p[i + 2] * .75f);
                q.Add(p[i + 1] * .25f + p[i + 3] * .75f);
            }
            q.Add(p[p.Length - 2]);
            q.Add(p[p.Length - 1]);
            return q.ToArray();
        }
    }
}
