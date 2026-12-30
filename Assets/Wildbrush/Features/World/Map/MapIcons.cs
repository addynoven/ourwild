using System;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// The map's own two small paintings, made in code: the pencil's dot and the walker. RGBA with clear around,
    /// top row first. Its tools are the kit's icons.
    /// </summary>
    public static class MapIcons
    {
        public const int Side = 96;

        private static float[] Blob(float cx, float cy, float rx, float ry, int seed, float rough = .18f)
        {
            var p = new float[32];
            for (int i = 0; i < 16; i++)
            {
                double a = i * Math.PI / 8;
                float k = 1f + rough * (MapNoise.Cell(seed * 7 + i, seed) * 2f - 1f);
                p[i * 2] = cx + (float)Math.Cos(a) * rx * k;
                p[i * 2 + 1] = cy + (float)Math.Sin(a) * ry * k;
            }
            return p;
        }

        /// <summary>A soft dot of graphite, for the line under the pointer.</summary>
        public static byte[] Dot()
        {
            var on = new Raster(Side, Side);
            on.Dot(48, 48, 40, MapColours.Text, .9f);
            return on.Pixels;
        }

        /// <summary>The walker: a dab of the brush with a point towards the north of the picture.</summary>
        public static byte[] Walker()
        {
            var on = new Raster(Side, Side);
            on.Fill(new float[] { 48, 4, 68, 40, 28, 40 }, MapColours.Rust);
            on.Fill(Blob(48, 52, 22, 22, 11, .1f), MapColours.Paper);
            on.Fill(Blob(48, 52, 16, 16, 12, .14f), MapColours.Rust);
            return on.Pixels;
        }
    }
}
