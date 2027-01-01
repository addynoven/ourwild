using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The sums behind <c>-layers</c>: where the picture is cut by distance, and how a layer is made from a picture
    /// and its distances. Pictures are rows of pixels, drawn at double size and scaled down here.
    /// </summary>
    public static class LayerRules
    {
        /// <summary>What a distance says where there is nothing but sky.</summary>
        public const float Sky = 1e6f;
        /// <summary>The picture round the one asked for, a side: room for the layers to move.</summary>
        public const float Margin = .1f;

        private const int Bins = 120;

        /// <summary>
        /// Cuts between the bands of things, nearest first, from where few pixels lie at that distance. Three cuts
        /// (five layers with the sky); a fourth only at a real gap. Empty when nothing but sky is seen.
        /// </summary>
        public static float[] Cuts(float[] distance, int step = 7)
        {
            var seen = new List<float>();
            for (int i = 0; i < distance.Length; i += step)
                if (distance[i] < Sky * .5f && distance[i] > 0f) seen.Add(distance[i]);
            if (seen.Count < 100) return new float[0];
            seen.Sort();
            float low = Mathf.Log(seen[seen.Count / 200]), high = Mathf.Log(seen[seen.Count - 1 - seen.Count / 200]);
            if (high - low < .1f) return new float[0];
            var count = new float[Bins];
            foreach (float d in seen)
                count[Mathf.Clamp((int)((Mathf.Log(d) - low) / (high - low) * Bins), 0, Bins - 1)]++;
            float mean = seen.Count / (float)Bins;

            var cuts = new List<float>();
            var bins = new List<int>();
            while (cuts.Count < 4)
            {
                int best = -1;
                float score = float.MaxValue, dense = 0f, before = 0f;
                for (int b = 1; b < Bins; b++)
                {
                    before += count[b - 1];
                    bool crowded = false;
                    foreach (int other in bins) crowded |= Math.Abs(other - b) < 10;
                    if (crowded) continue;
                    float here = (count[b - 1] + count[b]) * .5f, share = before / seen.Count;
                    // No band may be all but empty.
                    float last = 0f, next = 1f;
                    foreach (int other in bins)
                    {
                        float at = Share(count, other, seen.Count);
                        if (other < b) last = Mathf.Max(last, at);
                        else next = Mathf.Min(next, at);
                    }
                    if (share - last < .04f || next - share < .04f) continue;
                    // Of two gaps alike the one that shares the picture out better.
                    float even = Mathf.Min(Mathf.Abs(share - .25f), Mathf.Min(Mathf.Abs(share - .5f), Mathf.Abs(share - .75f)));
                    float value = here / mean + even * 3f;
                    if (value >= score) continue;
                    score = value;
                    best = b;
                    dense = here / mean;
                }
                if (best < 0 || cuts.Count == 3 && dense > .1f) break;
                bins.Add(best);
                cuts.Add(Mathf.Exp(low + (high - low) * best / Bins));
            }
            // No gaps to speak of: at least four layers all the same, by thirds of the picture.
            if (cuts.Count < 2) return new[] { seen[seen.Count / 3], seen[seen.Count * 2 / 3] };
            cuts.Sort();
            return cuts.ToArray();
        }

        private static float Share(float[] count, int bin, int all)
        {
            float sum = 0f;
            for (int i = 0; i < bin; i++) sum += count[i];
            return sum / all;
        }

        /// <summary>
        /// A layer of things between <paramref name="from"/> and <paramref name="to"/> metres, half the size of the
        /// pictures given. Where the full picture shows this band its colour is taken, so that the stack gives the full
        /// picture again; where something nearer hid it, the layer's own picture. The last layer,
        /// <paramref name="sky"/>, is opaque.
        /// </summary>
        public static Color32[] Layer(Color32[] full, float[] fullDistance, Color32[] own, float[] ownDistance,
            int width, int height, float from, float to, bool sky)
        {
            int w = width / 2, h = height / 2;
            var layer = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int r = 0, g = 0, b = 0, n = 0;
                for (int k = 0; k < 4; k++)
                {
                    int i = (y * 2 + k / 2) * width + x * 2 + k % 2;
                    float shown = fullDistance[i];
                    bool there = sky || ownDistance[i] < to && ownDistance[i] < Sky * .5f;
                    if (!there) continue;
                    bool visible = sky ? shown >= Sky * .5f : shown >= from && shown < to && shown < Sky * .5f;
                    Color32 c = visible ? full[i] : own[i];
                    r += c.r;
                    g += c.g;
                    b += c.b;
                    n++;
                }
                if (n > 0)
                    layer[y * w + x] = new Color32((byte)((r + n / 2) / n), (byte)((g + n / 2) / n), (byte)((b + n / 2) / n), (byte)(n * 255 / 4));
            }
            Bleed(layer, w, h, 8);
            return layer;
        }

        /// <summary>Colour carried out under the clear pixels, so that scaling a layer gives no dark or light fringe.</summary>
        public static void Bleed(Color32[] layer, int w, int h, int steps)
        {
            var done = new bool[layer.Length];
            var edge = new List<int>();
            for (int i = 0; i < layer.Length; i++)
                if (layer[i].a > 0) done[i] = true;
            for (int i = 0; i < layer.Length; i++)
                if (!done[i] && Beside(done, i, w, h) >= 0) edge.Add(i);
            var found = new List<Color32>();
            for (int step = 0; step < steps && edge.Count > 0; step++)
            {
                found.Clear();
                foreach (int i in edge) found.Add(layer[Beside(done, i, w, h)]);
                for (int k = 0; k < edge.Count; k++)
                {
                    Color32 c = found[k];
                    c.a = 0;
                    layer[edge[k]] = c;
                    done[edge[k]] = true;
                }
                var next = new List<int>();
                var taken = new HashSet<int>();
                foreach (int i in edge)
                {
                    int x = i % w;
                    if (x > 0 && !done[i - 1] && taken.Add(i - 1)) next.Add(i - 1);
                    if (x < w - 1 && !done[i + 1] && taken.Add(i + 1)) next.Add(i + 1);
                    if (i >= w && !done[i - w] && taken.Add(i - w)) next.Add(i - w);
                    if (i < w * (h - 1) && !done[i + w] && taken.Add(i + w)) next.Add(i + w);
                }
                edge = next;
            }
        }

        private static int Beside(bool[] done, int i, int w, int h)
        {
            int x = i % w;
            if (x > 0 && done[i - 1]) return i - 1;
            if (x < w - 1 && done[i + 1]) return i + 1;
            if (i >= w && done[i - w]) return i - w;
            if (i < w * (h - 1) && done[i + w]) return i + w;
            return -1;
        }

        /// <summary>A picture at half the size.</summary>
        public static Color32[] Half(Color32[] picture, int width, int height)
        {
            int w = width / 2, h = height / 2;
            var small = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * 2 * width + x * 2;
                Color32 a = picture[i], b = picture[i + 1], c = picture[i + width], d = picture[i + width + 1];
                small[y * w + x] = new Color32((byte)((a.r + b.r + c.r + d.r + 2) / 4), (byte)((a.g + b.g + c.g + d.g + 2) / 4),
                    (byte)((a.b + b.b + c.b + d.b + 2) / 4), 255);
            }
            return small;
        }

        /// <summary>The distances at half the size: of four the nearest.</summary>
        public static float[] Half(float[] distance, int width, int height)
        {
            int w = width / 2, h = height / 2;
            var small = new float[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * 2 * width + x * 2;
                small[y * w + x] = Math.Min(Math.Min(distance[i], distance[i + 1]), Math.Min(distance[i + width], distance[i + width + 1]));
            }
            return small;
        }

        /// <summary><paramref name="layer"/> laid over <paramref name="under"/>.</summary>
        public static void Over(Color32[] under, Color32[] layer)
        {
            for (int i = 0; i < under.Length; i++)
            {
                int a = layer[i].a, rest = 255 - a;
                if (a == 0) continue;
                under[i] = new Color32((byte)((layer[i].r * a + under[i].r * rest + 127) / 255),
                    (byte)((layer[i].g * a + under[i].g * rest + 127) / 255), (byte)((layer[i].b * a + under[i].b * rest + 127) / 255), 255);
            }
        }

        /// <summary>The biggest and the mean difference of two pictures, in steps of 255.</summary>
        public static void Differ(Color32[] one, Color32[] two, out int most, out float mean)
        {
            most = 0;
            long sum = 0;
            for (int i = 0; i < one.Length; i++)
            {
                int r = Math.Abs(one[i].r - two[i].r), g = Math.Abs(one[i].g - two[i].g), b = Math.Abs(one[i].b - two[i].b);
                most = Math.Max(most, Math.Max(r, Math.Max(g, b)));
                sum += r + g + b;
            }
            mean = one.Length == 0 ? 0f : (float)(sum / (3.0 * one.Length));
        }
    }
}
