using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.Scenery.Paint;
using Wildbrush.World;
using Canvas = Wildbrush.Scenery.Paint.Canvas;

namespace Wildbrush.Tests
{
    /// <summary>
    /// Flat pictures of our brushes, to judge what grows where without opening Unity: the game's
    /// scattering and painted cards, laid down back to front. No light, fog or painted filter.
    /// BRUSH_PICTURES=folder tools/check.sh --only PaintOurBrushes
    /// </summary>
    public sealed class BrushPictures
    {
        private const int Wide = 480, Tall = 360;
        private const float Radius = 13f, Pixel = 16f, Down = .45f, Up = .89f;

        private sealed class Card
        {
            public Color32[] Pixels;
            public int Width, Height;
        }

        private static readonly Dictionary<string, Card> cards = new Dictionary<string, Card>();

        private static Card Painted(string key, Func<Canvas> paint, int w, int h)
        {
            if (!cards.TryGetValue(key, out Card card))
                cards[key] = card = new Card { Pixels = paint().Mips(w, h, 0f)[0], Width = w, Height = h };
            return card;
        }

        private static Card Of(in Plant p)
        {
            int look = p.Look;
            switch (p.Kind)
            {
                case PlantKind.Pine:
                    var pines = new[] { (11, .12f, 205f), (57, .34f, 168f), (93, .22f, 235f), (131, .46f, 130f), (171, .08f, 150f),
                        (211, .28f, 195f), (257, .16f, 140f), (303, .40f, 185f), (359, .06f, 220f), (411, .50f, 160f) };
                    if (look >= 10) return Painted("birch" + look, () => Painters.Birch(31 + (look - 10) * 46), 128, 256);
                    return Painted("pine" + look, () => Painters.Pine(pines[look].Item1, pines[look].Item2, pines[look].Item3), 128, 256);
                case PlantKind.Bush:
                    var bushes = new[] { (5, new Vector3(52, 18, 48), new Vector3(196, 82, 74)),
                        (9, new Vector3(16, 44, 62), new Vector3(92, 146, 96)), (23, new Vector3(40, 40, 66), new Vector3(214, 166, 96)) };
                    return Painted("bush" + look, () => Painters.Bush(bushes[look].Item1, bushes[look].Item2, bushes[look].Item3), 128, 96);
                case PlantKind.Fern: return Painted("fern" + look, () => Painters.Fern(look == 0 ? 3 : 8), 128, 96);
                case PlantKind.Flower: return Painted("flower", () => Painters.Flowers(6), 96, 96);
                default:
                    int[] clumps = { 3, 19, 41, 77 };
                    return Painted("grass" + look, () => Painters.Clump(clumps[look % 4]), 128, 72);
            }
        }

        private static void Blend(byte[] to, int x, int y, float r, float g, float b, float a)
        {
            if (x < 0 || y < 0 || x >= Wide || y >= Tall) return;
            int i = (y * Wide + x) * 3;
            to[i] = (byte)Math.Min(255f, r * a * 255f + to[i] * (1f - a));
            to[i + 1] = (byte)Math.Min(255f, g * a * 255f + to[i + 1] * (1f - a));
            to[i + 2] = (byte)Math.Min(255f, b * a * 255f + to[i + 2] * (1f - a));
        }

        private static (float x, float y) Screen(float x, float y, float z) =>
            (Wide / 2f + x * Pixel, Tall * .64f - (z * Down + y * Up) * Pixel);

        private static byte[] Picture(BrushRecipe recipe)
        {
            var world = new WorldData(4127);
            var brush = new Painting(world);
            brush.Begin(Tool.Grow(recipe), Radius + 1f, 0f, 0f);
            brush.End();
            var pixels = new byte[Wide * Tall * 3];
            for (int i = 0; i < pixels.Length; i += 3)
            {
                pixels[i] = 205;
                pixels[i + 1] = 190;
                pixels[i + 2] = 210;
            }
            var ground = recipe.Ground == GroundLook.Woods ? (.10f, .19f, .24f) : recipe.Ground == GroundLook.Stones ? (.22f, .26f, .32f)
                : recipe.Ground == GroundLook.Meadow ? (.30f, .40f, .28f) : (.16f, .32f, .30f);
            for (int y = 0; y < Tall; y++)
            for (int x = 0; x < Wide; x++)
            {
                float wx = (x - Wide / 2f) / Pixel, wz = (Tall * .64f - y) / Pixel / Down;
                if (wx * wx + wz * wz < Radius * Radius) Blend(pixels, x, y, ground.Item1, ground.Item2, ground.Item3, 1f);
            }

            var plants = new List<Plant>();
            var rocks = new List<Rock>();
            Scatter.Trees(world, -15, -15, 30, plants);
            Scatter.Plants(world, -15, -15, 30, plants);
            Scatter.Grass(world, -15, -15, 30, plants);
            Scatter.Rocks(world, -15, -15, 30, rocks);
            var order = new List<(float z, Action draw)>();
            foreach (Plant found in plants)
            {
                Plant p = found;
                if (p.X * p.X + p.Z * p.Z > Radius * Radius) continue;
                if (!BrushColors.ScatterPaints)
                    foreach (Growth g in recipe.Grows)
                    {
                        if (g.Kind.ToString() != p.Kind.ToString() || p.Kind == PlantKind.Pine && Array.IndexOf(g.Looks, p.Look) < 0) continue;
                        BrushColors.Paint(ref p, g.Tint);
                        if (p.Kind == PlantKind.Pine && p.Look >= 10) p.Width *= BrushColors.BirchWider;
                        break;
                    }
                order.Add((p.Z, () => Draw(pixels, p, ground)));
            }
            foreach (Rock found in rocks)
            {
                Rock rock = found;
                if (rock.X * rock.X + rock.Z * rock.Z > Radius * Radius) continue;
                foreach (Growth g in recipe.Grows)
                    if (g.Kind == GrowKind.Rock && !BrushColors.ScatterPaints)
                        BrushColors.Paint(ref rock, g.Tint);
                order.Add((rock.Z, () => Draw(pixels, rock)));
            }
            order.Sort((a, b) => b.z.CompareTo(a.z));
            foreach (var one in order) one.draw();
            return pixels;
        }

        private static void Draw(byte[] pixels, in Plant p, (float, float, float) ground)
        {
            Card card = Of(p);
            var (cx, cy) = Screen(p.X, p.Y, p.Z);
            float w = p.Width * Pixel, h = p.Height * Up * Pixel;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = y / h;
                Color32 c = card.Pixels[(int)(v * card.Height) * card.Width + (int)(x / w * card.Width)];
                if (c.a < 115) continue;
                float r = c.r / (float)c.a, g = c.g / (float)c.a, b = c.b / (float)c.a;
                if (p.Kind == PlantKind.Grass)
                {
                    float lift = 1f + (1.75f * r + .55f - 1f) * Math.Min(1f, v * 1.2f);
                    Blend(pixels, (int)(cx - w / 2 + x), (int)(cy - y), ground.Item1 * lift, ground.Item2 * lift, ground.Item3 * lift, 1f);
                    continue;
                }
                float shade = .45f + .6f * Math.Min(1f, v / .6f);
                Blend(pixels, (int)(cx - w / 2 + x), (int)(cy - y), r * p.R * shade, g * p.G * shade, b * p.B * shade, 1f);
            }
        }

        private static void Draw(byte[] pixels, in Rock rock)
        {
            var (cx, cy) = Screen(rock.X, Math.Max(0f, rock.Y), rock.Z);
            float rx = rock.Sx * Pixel * .6f, ry = rock.Sy * Pixel * .6f;
            for (int y = (int)-ry; y <= ry; y++)
            for (int x = (int)-rx; x <= rx; x++)
            {
                if (x * x / (rx * rx) + y * y / (ry * ry) > 1f) continue;
                float light = 1.25f - .5f * (y / ry) - .15f * (x / rx);
                Blend(pixels, (int)cx + x, (int)cy + y, rock.R * light, rock.G * light, rock.B * light, 1f);
            }
        }

        [Test]
        public void PaintOurBrushes()
        {
            string folder = Environment.GetEnvironmentVariable("BRUSH_PICTURES");
            if (string.IsNullOrEmpty(folder)) Assert.Ignore("Set BRUSH_PICTURES to a folder to get the pictures.");
            // Three across, in the order of OurBrushes.All.
            const int across = 3;
            int down = (OurBrushes.All.Count + across - 1) / across;
            var sheet = new byte[Wide * across * Tall * down * 3];
            for (int n = 0; n < OurBrushes.All.Count; n++)
            {
                byte[] one = Picture(OurBrushes.All[n]);
                for (int y = 0; y < Tall; y++)
                    Buffer.BlockCopy(one, y * Wide * 3, sheet, ((n / across * Tall + y) * Wide * across + n % across * Wide) * 3, Wide * 3);
            }
            using (var file = File.Create(Path.Combine(folder, "brushes.ppm")))
            {
                byte[] head = System.Text.Encoding.ASCII.GetBytes($"P6 {Wide * across} {Tall * down} 255\n");
                file.Write(head, 0, head.Length);
                file.Write(sheet, 0, sheet.Length);
            }
        }
    }
}
