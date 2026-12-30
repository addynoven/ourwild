using System;
using Wildbrush.Core;

namespace Wildbrush.World
{
    public struct Ink
    {
        public float R, G, B;

        public Ink(int hex)
        {
            R = (hex >> 16) & 255;
            G = (hex >> 8) & 255;
            B = hex & 255;
        }

        public static Ink Mix(Ink a, Ink b, float t) => new Ink { R = a.R + (b.R - a.R) * t, G = a.G + (b.G - a.G) * t, B = a.B + (b.B - a.B) * t };
    }

    /// <summary>Our colours for the map: cream sketchbook paper, two warm greens, lantern gold.</summary>
    public static class MapColours
    {
        public static readonly Ink Paper = new Ink(0xefe2c6), Open = new Ink(0xd9cf9b), Clearing = new Ink(0xeee1bd),
            Meadow = new Ink(0xd4d08e), Grass = new Ink(0xc3c886), Woods = new Ink(0xb0b377), Deep = new Ink(0x8c9a66),
            Tree = new Ink(0x566d4b), TreeLight = new Ink(0x748657), Water = new Ink(0xaac2b6), DeepWater = new Ink(0x8cacaa),
            Shore = new Ink(0x4f6b68), Sand = new Ink(0xf0d596), Rock = new Ink(0xcfbb9c), RockLine = new Ink(0x7d6a54),
            Line = new Ink(0x9a7244), Text = new Ink(0x3b332c), Rust = new Ink(0xa8432f), Gold = new Ink(0xf7cf8b),
            Wood = new Ink(0xb9805a), Pencil = new Ink(0x7c736a);
    }

    /// <summary>Noise looked up from a table: the painter asks for it at every pixel.</summary>
    public static class MapNoise
    {
        private const int Side = 256, Mask = Side - 1;
        private static readonly float[] Table = Make();

        private static float[] Make()
        {
            var table = new float[Side * Side];
            var random = new Lcg(9173);
            for (int i = 0; i < table.Length; i++) table[i] = random.Next();
            return table;
        }

        /// <summary>Smooth noise, 0 to 1.</summary>
        public static float At(float x, float y)
        {
            int ix = (int)x, iy = (int)y;
            if (x < ix) ix--;
            if (y < iy) iy--;
            float fx = x - ix, fy = y - iy;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int a = (iy & Mask) * Side, b = ((iy + 1) & Mask) * Side, c = ix & Mask, d = (ix + 1) & Mask;
            float top = Table[a + c] + (Table[a + d] - Table[a + c]) * fx;
            float bottom = Table[b + c] + (Table[b + d] - Table[b + c]) * fx;
            return top + (bottom - top) * fy;
        }

        /// <summary>One value per whole pair, 0 to 1.</summary>
        public static float Cell(int x, int y) => Table[((y & Mask) * Side + (x & Mask)) ^ ((x >> 8) * 31 + (y >> 8) * 57 & 0xffff)];
    }

    /// <summary>An RGBA picture, top row first, and the few strokes a map needs. Everything is clipped.</summary>
    public sealed class Raster
    {
        public readonly int Width, Height;
        public readonly byte[] Pixels;
        public int ClipX0, ClipY0, ClipX1, ClipY1;

        public Raster(int width, int height)
        {
            Width = width;
            Height = height;
            Pixels = new byte[width * height * 4];
            Unclip();
        }

        public void Unclip() => Clip(0, 0, Width, Height);

        /// <summary>Only these pixels may change; the far edges are not included.</summary>
        public void Clip(int x0, int y0, int x1, int y1)
        {
            ClipX0 = Math.Max(0, x0);
            ClipY0 = Math.Max(0, y0);
            ClipX1 = Math.Min(Width, x1);
            ClipY1 = Math.Min(Height, y1);
        }

        public void Set(int x, int y, float r, float g, float b)
        {
            int i = (y * Width + x) * 4;
            Pixels[i] = (byte)(r < 0f ? 0f : r > 255f ? 255f : r + .5f);
            Pixels[i + 1] = (byte)(g < 0f ? 0f : g > 255f ? 255f : g + .5f);
            Pixels[i + 2] = (byte)(b < 0f ? 0f : b > 255f ? 255f : b + .5f);
            Pixels[i + 3] = 255;
        }

        public void Blend(int x, int y, Ink ink, float alpha)
        {
            if (alpha <= 0f || x < ClipX0 || y < ClipY0 || x >= ClipX1 || y >= ClipY1) return;
            if (alpha > 1f) alpha = 1f;
            int i = (y * Width + x) * 4;
            if (Pixels[i + 3] < 255)
            {
                // Onto clear paper: the colour keeps its strength and the pixel grows more solid.
                float had = Pixels[i + 3] / 255f * (1f - alpha), all = alpha + had;
                Pixels[i] = (byte)((ink.R * alpha + Pixels[i] * had) / all + .5f);
                Pixels[i + 1] = (byte)((ink.G * alpha + Pixels[i + 1] * had) / all + .5f);
                Pixels[i + 2] = (byte)((ink.B * alpha + Pixels[i + 2] * had) / all + .5f);
                Pixels[i + 3] = (byte)(all * 255f + .5f);
                return;
            }
            Pixels[i] = (byte)(Pixels[i] + (ink.R - Pixels[i]) * alpha + .5f);
            Pixels[i + 1] = (byte)(Pixels[i + 1] + (ink.G - Pixels[i + 1]) * alpha + .5f);
            Pixels[i + 2] = (byte)(Pixels[i + 2] + (ink.B - Pixels[i + 2]) * alpha + .5f);
        }

        /// <summary>A round-ended stroke from a to b.</summary>
        public void Line(float ax, float ay, float bx, float by, float width, Ink ink, float alpha = 1f)
        {
            float half = width * .5f;
            int x0 = Math.Max(ClipX0, (int)(Math.Min(ax, bx) - half - 1f)), x1 = Math.Min(ClipX1 - 1, (int)(Math.Max(ax, bx) + half + 1f));
            int y0 = Math.Max(ClipY0, (int)(Math.Min(ay, by) - half - 1f)), y1 = Math.Min(ClipY1 - 1, (int)(Math.Max(ay, by) + half + 1f));
            float dx = bx - ax, dy = by - ay, length = dx * dx + dy * dy;
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                float px = x + .5f - ax, py = y + .5f - ay;
                float t = length > 0f ? (px * dx + py * dy) / length : 0f;
                t = t < 0f ? 0f : t > 1f ? 1f : t;
                float ex = px - dx * t, ey = py - dy * t;
                float cover = half + .5f - (float)Math.Sqrt(ex * ex + ey * ey);
                if (cover > 0f) Blend(x, y, ink, Math.Min(1f, cover) * alpha);
            }
        }

        public void Dot(float x, float y, float radius, Ink ink, float alpha = 1f) => Line(x, y, x, y, radius * 2f, ink, alpha);

        /// <summary>A filled shape: points as x, y pairs.</summary>
        public void Fill(float[] p, Ink ink, float alpha = 1f)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < p.Length; i += 2)
            {
                minX = Math.Min(minX, p[i]);
                maxX = Math.Max(maxX, p[i]);
                minY = Math.Min(minY, p[i + 1]);
                maxY = Math.Max(maxY, p[i + 1]);
            }
            int x0 = Math.Max(ClipX0, (int)minX), x1 = Math.Min(ClipX1 - 1, (int)maxX + 1);
            int y0 = Math.Max(ClipY0, (int)minY), y1 = Math.Min(ClipY1 - 1, (int)maxY + 1);
            for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                int hits = 0;
                for (int s = 0; s < 4; s++)
                {
                    float sx = x + .25f + .5f * (s & 1), sy = y + .25f + .5f * (s >> 1);
                    bool inside = false;
                    for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
                        if (p[i + 1] > sy != p[j + 1] > sy && sx < (p[j] - p[i]) * (sy - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i])
                            inside = !inside;
                    if (inside) hits++;
                }
                if (hits > 0) Blend(x, y, ink, alpha * hits * .25f);
            }
        }

        /// <summary>The outline of a shape, closed.</summary>
        public void Outline(float[] p, float width, Ink ink, float alpha = 1f)
        {
            for (int i = 0; i < p.Length; i += 2)
                Line(p[i], p[i + 1], p[(i + 2) % p.Length], p[(i + 3) % p.Length], width, ink, alpha);
        }
    }
}
