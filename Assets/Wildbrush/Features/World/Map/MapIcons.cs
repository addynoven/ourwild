using System;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// The page's own small paintings, made in code: the tools, the brush stroke that marks a choice and the
    /// ring drawn by hand round the tool in hand. RGBA with clear around, top row first.
    /// </summary>
    public static class MapIcons
    {
        public const int Side = 96, StrokeWide = 256, StrokeHigh = 64;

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

        public static byte[] Tool(MapTool tool)
        {
            var on = new Raster(Side, Side);
            Ink ink = MapColours.Text;
            void Shape(Ink wash, params float[] p)
            {
                on.Fill(p, wash);
                on.Outline(p, 2.6f, ink, .85f);
            }
            void Wash(Ink wash, int seed) => on.Fill(Blob(48, 56, 40, 30, seed), wash, .9f);
            void Tree(float x, float y, float s, Ink colour)
            {
                on.Line(x, y, x, y + s * .5f, 4f, ink);
                Shape(colour, x, y - s, x + s * .55f, y + s * .15f, x - s * .55f, y + s * .15f);
            }
            void Wave(float y, Ink colour)
            {
                for (int i = 0; i < 24; i++)
                    on.Line(18 + i * 2.5f, y + (float)Math.Sin(i * .55f) * 3.5f, 18 + (i + 1) * 2.5f, y + (float)Math.Sin((i + 1) * .55f) * 3.5f, 2.8f, colour);
            }
            switch (tool)
            {
                case MapTool.Woods:
                    Wash(MapColours.Woods, 1);
                    Tree(34, 52, 30, MapColours.Tree);
                    Tree(62, 56, 34, MapColours.TreeLight);
                    break;
                case MapTool.Meadow:
                    Wash(MapColours.Meadow, 2);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = 24 + i * 16, y = 64 - (i & 1) * 16;
                        on.Line(x, y + 12, x, y - 4, 2.6f, MapColours.Tree);
                        on.Dot(x, y - 6, 5.5f, (i & 1) == 0 ? MapColours.Rust : MapColours.Paper);
                        on.Dot(x, y - 6, 2f, MapColours.Gold);
                    }
                    break;
                case MapTool.Lake:
                    Shape(MapColours.Water, Blob(48, 52, 36, 26, 3, .14f));
                    Wave(48, MapColours.Shore);
                    Wave(62, MapColours.Shore);
                    break;
                case MapTool.River:
                    Wash(MapColours.Meadow, 4);
                    float px = 66, py = 14;
                    for (int i = 1; i <= 20; i++)
                    {
                        float x = 66 - i * 1.9f + (float)Math.Sin(i * .6f) * 11f, y = 14 + i * 3.7f;
                        on.Line(px, py, x, y, 6f + i * .5f, MapColours.DeepWater);
                        px = x;
                        py = y;
                    }
                    break;
                case MapTool.Hill:
                    Shape(MapColours.Meadow, 8, 76, 22, 58, 34, 44, 48, 38, 62, 44, 74, 58, 88, 76);
                    on.Line(30, 62, 46, 52, 2f, MapColours.Line);
                    on.Line(46, 52, 64, 62, 2f, MapColours.Line);
                    break;
                case MapTool.Mountain:
                    Shape(MapColours.Rock, 6, 78, 38, 18, 52, 44, 62, 32, 90, 78);
                    on.Fill(new float[] { 38, 18, 49, 38, 41, 35, 36, 42, 29, 35 }, MapColours.Paper);
                    on.Line(38, 20, 46, 50, 2f, MapColours.RockLine);
                    on.Line(62, 34, 68, 66, 2f, MapColours.RockLine);
                    break;
                case MapTool.Sea:
                    Wash(MapColours.DeepWater, 5);
                    Wave(40, MapColours.Paper);
                    Wave(54, MapColours.Shore);
                    on.Fill(new float[] { 12, 62, 40, 66, 66, 76, 80, 84, 24, 84 }, MapColours.Sand);
                    break;
                case MapTool.Sand:
                    Shape(MapColours.Sand, 10, 74, 26, 54, 44, 48, 60, 58, 72, 46, 86, 74);
                    for (int i = 0; i < 22; i++) on.Dot(20 + MapNoise.Cell(i, 5) * 56, 60 + MapNoise.Cell(i, 9) * 13, 1.7f, MapColours.Line);
                    break;
                case MapTool.Rock:
                    Shape(MapColours.Rock, 14, 76, 22, 46, 38, 36, 50, 56, 54, 76);
                    Shape(MapColours.Rock, 46, 76, 56, 52, 72, 48, 84, 76);
                    on.Line(34, 42, 30, 66, 2f, MapColours.RockLine);
                    on.Line(70, 54, 64, 72, 2f, MapColours.RockLine);
                    break;
                case MapTool.Open:
                    Wash(MapColours.Clearing, 6);
                    Shape(MapColours.Gold, 24, 60, 56, 24, 76, 42, 44, 78);
                    Shape(MapColours.Rust, 24, 60, 36, 46, 57, 65, 44, 78);
                    break;
                case MapTool.Cabin:
                    Shape(MapColours.Wood, 24, 46, 72, 46, 72, 78, 24, 78);
                    Shape(MapColours.Rust, 14, 50, 48, 18, 82, 50);
                    Shape(MapColours.Gold, 41, 56, 55, 56, 55, 78, 41, 78);
                    break;
                case MapTool.Lighthouse:
                    Shape(MapColours.Paper, 36, 82, 41, 34, 55, 34, 60, 82);
                    Shape(MapColours.Rust, 39, 62, 40, 50, 56, 50, 57, 62);
                    Shape(MapColours.Gold, 41, 22, 55, 22, 55, 34, 41, 34);
                    Shape(MapColours.Rust, 37, 23, 48, 12, 59, 23);
                    on.Line(62, 26, 82, 20, 2.6f, MapColours.Rust);
                    on.Line(34, 26, 14, 20, 2.6f, MapColours.Rust);
                    break;
                case MapTool.Pier:
                    on.Fill(Blob(56, 62, 34, 24, 7), MapColours.Water);
                    Shape(MapColours.Wood, 12, 40, 20, 30, 80, 64, 72, 74);
                    for (int i = 1; i < 6; i++) on.Line(12 + i * 10, 40 + i * 5.7f, 20 + i * 10, 30 + i * 5.7f, 1.8f, ink, .6f);
                    break;
                case MapTool.Boat:
                    on.Line(48, 16, 48, 60, 3f, ink);
                    Shape(MapColours.Paper, 51, 18, 74, 54, 51, 54);
                    Shape(MapColours.Wood, 14, 62, 82, 62, 68, 78, 28, 78);
                    Wave(84, MapColours.Shore);
                    break;
                default: // the hand: a small brush
                    on.Line(70, 18, 40, 52, 7f, MapColours.Wood);
                    on.Line(70, 18, 40, 52, 2f, ink, .5f);
                    Shape(MapColours.Text, 40, 46, 48, 54, 34, 72, 18, 80, 26, 62);
                    break;
            }
            return on.Pixels;
        }

        /// <summary>A stroke of lantern gold from a wide brush, to lie behind the chosen words.</summary>
        public static byte[] Stroke()
        {
            var on = new Raster(StrokeWide, StrokeHigh);
            var path = new float[68];
            for (int i = 0; i <= 14; i++)
            {
                path[i * 2] = 14 + i * 16;
                path[i * 2 + 1] = 8 + MapNoise.Cell(i, 71) * 7;
                path[(16 + i) * 2] = 236 - i * 16;
                path[(16 + i) * 2 + 1] = 50 + MapNoise.Cell(i, 93) * 8;
            }
            path[30] = 250;
            path[31] = 28;
            path[62] = 4;
            path[63] = 36;
            path[64] = 14;
            path[65] = 24;
            path[66] = 6;
            path[67] = 14;
            on.Fill(path, MapColours.Gold);
            for (int i = 0; i < 24; i++)
            {
                float y = 12 + MapNoise.Cell(i, 3) * 40, from = 20 + MapNoise.Cell(i, 4) * 170;
                on.Line(from, y, from + 20 + MapNoise.Cell(i, 6) * 40, y + MapNoise.Cell(i, 8) * 4 - 2, 1.4f, MapColours.Paper, .45f);
            }
            return on.Pixels;
        }

        /// <summary>A ring drawn by hand, round once and a little more.</summary>
        public static byte[] Ring()
        {
            var on = new Raster(Side, Side);
            float px = 0f, py = 0f;
            for (int i = 0; i <= 52; i++)
            {
                float a = i * (float)Math.PI * 2f / 48f - 1.9f, k = 43f + MapNoise.Cell(i, 41) * 1.4f + (i > 46 ? 2f : 0f);
                float x = 48 + (float)Math.Cos(a) * k, y = 48 + (float)Math.Sin(a) * k * .97f;
                if (i > 0) on.Line(px, py, x, y, 3.2f, MapColours.Gold);
                px = x;
                py = y;
            }
            return on.Pixels;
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

        /// <summary>Cream sketchbook paper, any size.</summary>
        public static byte[] Paper(int width, int height)
        {
            var on = new Raster(width, height);
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float g = 1f + (MapNoise.Cell(x, y) - .5f) * .045f + (MapNoise.At(x * .03f, y * .03f) - .5f) * .05f;
                float edge = Math.Min(Math.Min(x, width - 1 - x), Math.Min(y, height - 1 - y));
                if (edge < 2f + MapNoise.At(x * .2f, y * .2f) * 4f) continue;
                on.Set(x, y, MapColours.Paper.R * g, MapColours.Paper.G * g, MapColours.Paper.B * g);
            }
            return on.Pixels;
        }
    }
}
