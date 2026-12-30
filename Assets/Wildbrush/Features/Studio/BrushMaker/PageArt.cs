using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery.Paint;
using Wildbrush.World;
using Canvas = Wildbrush.Scenery.Paint.Canvas;

namespace Wildbrush.Studio
{
    /// <summary>The sketchbook page's own pictures, painted in code, and its two fonts (OFL, see CREDITS.md).</summary>
    internal sealed class PageArt
    {
        public static readonly Color Ink = new Color32(51, 40, 28, 255);
        public static readonly Color Faint = new Color32(51, 40, 28, 150);
        public static readonly Color Brown = new Color32(138, 90, 34, 255);
        private static readonly Color PaperColor = new Color32(241, 231, 209, 255);

        public readonly Font Serif, Sans;
        public readonly Texture2D Paper, Stroke, Ring, Window, Blot;
        private readonly Dictionary<Subject, Texture2D> things = new Dictionary<Subject, Texture2D>();
        private readonly Dictionary<(Subject, BrushTint), Texture2D> tinted = new Dictionary<(Subject, BrushTint), Texture2D>();
        private readonly List<Texture2D> made = new List<Texture2D>();

        public PageArt()
        {
            Serif = Resources.Load<Font>("Fonts/Fraunces-Light");
            Sans = Resources.Load<Font>("Fonts/Figtree-Medium");
            Paper = Keep(PaintPaper());
            Stroke = Keep(PaintStroke());
            Ring = Keep(PaintRing());
            Window = Keep(PaintWindow());
            var blot = new Canvas(64, 64);
            blot.Polygon(Jagged(32, 32, 27, 27, 24, .09f, 5), Color.white);
            Blot = Keep(Upload(blot, 64, 64));
        }

        public void Destroy()
        {
            foreach (Texture2D texture in made) UnityEngine.Object.Destroy(texture);
            made.Clear();
            things.Clear();
            tinted.Clear();
        }

        /// <summary>A subject as the game paints it.</summary>
        public Texture2D Picture(Subject subject)
        {
            if (!things.TryGetValue(subject, out Texture2D picture)) things[subject] = picture = Keep(Paint(subject));
            return picture;
        }

        /// <summary>A subject in a brush's colour. Grass keeps its own.</summary>
        public Texture2D Picture(Subject subject, BrushTint tint)
        {
            if (tint == BrushTint.None || !BrushDraft.Colours(subject)) return Picture(subject);
            if (tinted.TryGetValue((subject, tint), out Texture2D had)) return had;
            float r, g, b;
            if (subject == Subject.Stones || subject == Subject.Boulders) BrushColors.OfStone(tint, out r, out g, out b);
            else BrushColors.Of(tint, out r, out g, out b);
            Texture2D plain = Picture(subject);
            Color32[] pixels = plain.GetPixels32();
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                pixels[i] = new Color32((byte)Mathf.Min(255f, c.r * r), (byte)Mathf.Min(255f, c.g * g),
                    (byte)Mathf.Min(255f, c.b * b), c.a);
            }
            var texture = new Texture2D(plain.width, plain.height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return tinted[(subject, tint)] = Keep(texture);
        }

        /// <summary>The colour a swatch shows; what grows is multiplied, so this is how it comes out on pale petals.</summary>
        public static Color Swatch(BrushTint tint)
        {
            if (tint == BrushTint.None) return new Color32(143, 160, 138, 255);
            BrushColors.Of(tint, out float r, out float g, out float b);
            return new Color(Mathf.Clamp01(.56f * r), Mathf.Clamp01(.58f * g), Mathf.Clamp01(.54f * b), 1f);
        }

        private Texture2D Keep(Texture2D texture)
        {
            made.Add(texture);
            return texture;
        }

        private static Texture2D Upload(Canvas canvas, int width, int height)
        {
            Color32[] pixels = canvas.Mips(width, height, 0f)[0];
            // The canvas keeps colour times alpha; the page is drawn with straight alpha.
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 c = pixels[i];
                if (c.a == 0 || c.a == 255) continue;
                pixels[i] = new Color32((byte)Math.Min(255, c.r * 255 / c.a), (byte)Math.Min(255, c.g * 255 / c.a),
                    (byte)Math.Min(255, c.b * 255 / c.a), c.a);
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }

        private static Vector2[] Jagged(float cx, float cy, float rx, float ry, int points, float rough, int seed)
        {
            var r = new System.Random(seed);
            var poly = new Vector2[points];
            for (int i = 0; i < points; i++)
            {
                float a = i * Mathf.PI * 2f / points, k = 1f + rough * ((float)r.NextDouble() * 2f - 1f);
                poly[i] = new Vector2(cx + Mathf.Cos(a) * rx * k, cy + Mathf.Sin(a) * ry * k);
            }
            return poly;
        }

        private static float Grain(float x, float y) =>
            (Mathf.PerlinNoise(x * .03f, y * .03f) - .5f) * .05f + (Mathf.PerlinNoise(x * .41f, y * .37f) - .5f) * .025f;

        private static Texture2D PaintPaper()
        {
            const int w = 780, h = 440;
            var x = new Canvas(w, h);
            var r = new System.Random(3);
            var edge = new List<Vector2>();
            float Rag() => (float)r.NextDouble() * 3f;
            for (int i = 0; i <= 60; i++) edge.Add(new Vector2(3 + i * (w - 6) / 60f, Rag()));
            for (int i = 1; i <= 34; i++) edge.Add(new Vector2(w - Rag(), 3 + i * (h - 6) / 34f));
            for (int i = 59; i >= 0; i--) edge.Add(new Vector2(3 + i * (w - 6) / 60f, h - Rag()));
            for (int i = 33; i > 0; i--) edge.Add(new Vector2(Rag(), 3 + i * (h - 6) / 34f));
            x.Polygon(edge, (px, py) =>
            {
                float g = Grain(px, py);
                return new Color(PaperColor.r + g, PaperColor.g + g, PaperColor.b + g, 1f);
            });
            return Upload(x, w, h);
        }

        private static Texture2D PaintStroke()
        {
            const int w = 256, h = 64;
            var x = new Canvas(w, h);
            var r = new System.Random(9);
            var gold = new Color32(247, 207, 139, 255);
            var path = new List<Vector2>();
            float Rag(float much) => (float)r.NextDouble() * much;
            for (int i = 0; i <= 14; i++) path.Add(new Vector2(14 + i * 16, 8 + Rag(7)));
            path.Add(new Vector2(252, 14));
            path.Add(new Vector2(238, 30));
            path.Add(new Vector2(250, 42));
            for (int i = 14; i >= 0; i--) path.Add(new Vector2(12 + i * 16, 52 + Rag(8)));
            path.Add(new Vector2(3, 44));
            path.Add(new Vector2(14, 30));
            path.Add(new Vector2(5, 16));
            x.Polygon(path, gold);
            for (int i = 0; i < 26; i++)
            {
                float y = 10 + Rag(44), from = Rag(200);
                x.Line(new Vector2(from, y), new Vector2(from + 20 + Rag(40), y + Rag(4) - 2), 1.2f, new Color(1f, .93f, .75f, .35f));
            }
            return Upload(x, w, h);
        }

        private static Texture2D PaintRing()
        {
            var x = new Canvas(128, 128);
            var r = new System.Random(4);
            var path = new List<Vector2>();
            for (int i = 0; i <= 52; i++)
            {
                float a = i * Mathf.PI * 2f / 48f - 1.9f, k = 58f + (float)r.NextDouble() * 1.6f + (i > 46 ? 2.5f : 0f);
                path.Add(new Vector2(64 + Mathf.Cos(a) * k, 64 + Mathf.Sin(a) * k * .97f));
            }
            x.Stroke(path, 3.6f, new Color32(190, 133, 60, 255));
            return Upload(x, 128, 128);
        }

        /// <summary>Paper with a ragged hole: laid over the living patch, so it sits in the page like a painting.</summary>
        private static Texture2D PaintWindow()
        {
            const int w = 310, h = 280;
            var x = new Canvas(w, h);
            x.Each((px, py) =>
            {
                float dx = (px - w / 2f) / (w / 2f - 4f), dy = (py - h / 2f) / (h / 2f - 4f);
                // Rounder than a box, squarer than an ellipse.
                float d = Mathf.Pow(dx * dx * dx * dx + dy * dy * dy * dy, .25f);
                d += (Mathf.PerlinNoise(px * .045f, py * .045f) - .5f) * .16f + (Mathf.PerlinNoise(px * .2f, py * .2f) - .5f) * .05f;
                float g = Grain(px * 2f, py * 2f);
                return new Color(PaperColor.r + g, PaperColor.g + g, PaperColor.b + g, Mathf.Clamp01((d - .9f) * 14f));
            });
            return Upload(x, w, h);
        }

        private static Texture2D Paint(Subject subject)
        {
            switch (subject)
            {
                case Subject.Pines: return Upload(Painters.Pine(57, .34f, 168), 128, 256);
                case Subject.Birches: return Upload(Painters.Birch(31), 128, 256);
                case Subject.BareTrees: return Upload(Painters.Pine(411, .50f, 160), 128, 256);
                case Subject.Bushes: return Upload(Painters.Bush(9, new Vector3(16, 44, 62), new Vector3(92, 146, 96)), 192, 150);
                case Subject.Ferns: return Upload(Painters.Fern(3), 192, 120);
                case Subject.Flowers: return Upload(Painters.Flowers(6), 160, 160);
                case Subject.TallGrass: return Upload(Grass(), 192, 96);
                case Subject.Stones: return Upload(Stones(new[] { 70f, 190, 44, 126, 200, 32, 190, 186, 38 }), 192, 144);
                default: return Upload(Stones(new[] { 122f, 160, 88, 210, 200, 42 }), 192, 144);
            }
        }

        // The game colours its grass from the ground under it; here it gets the meadow's green.
        private static Canvas Grass()
        {
            var x = new Canvas(512, 256);
            var r = new System.Random(11);
            for (int i = 0; i < 90; i++)
            {
                float foot = 256 + (float)(r.NextDouble() * 220 - 110), high = 80 + (float)r.NextDouble() * 160;
                float lean = (float)(r.NextDouble() * 120 - 60), f = (float)r.NextDouble();
                x.Curve(new Vector2(foot, 254), new Vector2(foot + lean * .2f, 254 - high * .7f), new Vector2(foot + lean, 254 - high),
                    5f, Color.Lerp(new Color32(52, 96, 82, 255), new Color32(184, 170, 100, 255), f));
            }
            return x;
        }

        private static Canvas Stones(float[] each)
        {
            var x = new Canvas(256, 256);
            for (int i = 0; i < each.Length; i += 3)
            {
                float cx = each[i], cy = each[i + 1], s = each[i + 2];
                x.Polygon(Jagged(cx, cy, s, s * .72f, 11, .14f, i + 2), (px, py) =>
                    Color.Lerp(new Color32(176, 150, 150, 255), new Color32(78, 68, 98, 255), Mathf.Clamp01((py - cy) / s + .5f)));
            }
            return x;
        }
    }
}
