using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>What lies round the drawing and on top of it: the sheet, its compass, legend and scale,
    /// the folds, the footpaths and the signs.</summary>
    public sealed partial class MapPainter
    {
        /// <summary>How fast the walker walks, metres a second (Explore's Motion.WalkSpeed).</summary>
        public const float WalkSpeed = 2.8f;
        private const float LegendTop = .262f;
        private float LegendRow => Options.Handheld ? .04f : .033f;
        private float LegendLeft => Options.Handheld ? .797f : .846f;

        private static readonly string[] Legend =
            { "Woods", "Deep woods", "Meadow", "Open ground", "Water", "Sand", "Bare rock", "Height line", "Footpath", "Cabin", "Lighthouse", "Pier", "Boat" };

        /// <summary>The paper's one unit: a pixel on a sheet 1024 wide.</summary>
        private float Unit => MapSide / 819f;

        /// <summary>The compass's middle, as a share of the sheet's width.</summary>
        private float CompassAcross => Options.Handheld ? .893f : .918f;

        /// <summary>A small word's size: on a phone never under a fortieth of the sheet.</summary>
        private float Readable(float size) => Options.Handheld ? Math.Max(size, Options.Width * .025f) : size;

        /// <summary>How far inside the drawing's frame the names stay.</summary>
        private float Inset => Options.Handheld ? Options.Width * .016f : 4f;

        /// <summary>The scale bar: its length in pixels and what it stands for.</summary>
        private float ScaleBar(out string words)
        {
            float minute = WalkSpeed * 60f * Scale, most = MapSide * .24f;
            float share = minute <= most ? 1f : minute * .5f <= most ? .5f : .25f;
            words = share == 1f ? "one minute on foot" : share == .5f ? "half a minute on foot" : "a quarter minute on foot";
            return minute * share;
        }

        private void PaintPaper(int from, int to)
        {
            ground.Unclip();
            int w = ground.Width, h = ground.Height;
            Ink aged = new Ink(0xcfb184);
            for (int y = from; y < Math.Min(h, to); y++)
            for (int x = 0; x < w; x++)
            {
                if (x >= MapX && x < MapX + MapSide && y >= MapY && y < MapY + MapSide) continue;
                float edge = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y)) / (w * .03f);
                edge += (MapNoise.At(x * .03f, y * .03f) - .5f) * .5f;
                Ink ink = Ink.Mix(MapColours.Paper, aged, (1f - Noise.Smooth(0f, 1.3f, edge)) * .75f);
                float grain = Grain(x, y);
                ground.Set(x, y, ink.R * grain, ink.G * grain, ink.B * grain);
            }
        }

        private void PaintSheet()
        {
            ground.Unclip();
            int w = ground.Width;
            float u = w / 1024f;
            Compass(w * CompassAcross, MapY + 62f * u, 40f * u);

            float bar = ScaleBar(out _);
            float bx = MapX + 4f * u, by = MapY + MapSide + 17f * u;
            for (int i = 0; i < 4; i++)
            {
                float a = bx + bar * i / 4f, b = bx + bar * (i + 1) / 4f;
                float[] block = { a, by - 3f * u, b, by - 3f * u, b, by + 3f * u, a, by + 3f * u };
                ground.Fill(block, (i & 1) == 0 ? MapColours.Text : MapColours.Paper);
                ground.Outline(block, u, MapColours.Text);
            }
            Folds(ground);
        }

        /// <summary>A ring drawn with one sweep of a brush, not quite closed, and a needle.</summary>
        private void Compass(float cx, float cy, float r)
        {
            const int steps = 90;
            float px = 0f, py = 0f;
            for (int i = 0; i <= steps; i++)
            {
                float t = i / (float)steps;
                double a = -2.0 + t * 5.95;
                float wander = r * (1f + (MapNoise.At(t * 9f, 3f) - .5f) * .09f + t * .03f);
                float x = cx + (float)Math.Cos(a) * wander, y = cy + (float)Math.Sin(a) * wander;
                if (i > 0)
                {
                    float width = r * (.04f + .12f * (1f - t) * Math.Min(1f, t * 8f + .4f));
                    ground.Line(px, py, x, y, width, MapColours.Text, .8f);
                    // Bristles running beside the stroke.
                    if (t > .55f) ground.Line(px * 1f, py - width, x, y - width, 1f, MapColours.Text, .3f);
                }
                px = x;
                py = y;
            }
            ground.Dot(cx, cy, r * .72f, MapColours.Gold, .5f);
            float n = r * .66f, side = r * .15f;
            ground.Fill(new[] { cx, cy - n, cx + side, cy, cx - side, cy }, MapColours.Rust);
            ground.Fill(new[] { cx, cy + n, cx + side, cy, cx - side, cy }, MapColours.Text, .85f);
            ground.Dot(cx, cy, r * .07f, MapColours.Paper);
        }

        private void Swatch(Raster ground, int i, float x, float y, float u)
        {
            var blob = new float[24];
            for (int k = 0; k < 12; k++)
            {
                double a = k * Math.PI / 6;
                float wob = 1f + (MapNoise.Cell(i * 13 + k, 5) - .5f) * .28f;
                blob[k * 2] = x + (float)Math.Cos(a) * 14f * u * wob;
                blob[k * 2 + 1] = y + (float)Math.Sin(a) * 10f * u * wob;
            }
            void Wash(Ink ink)
            {
                ground.Fill(blob, ink);
                ground.Outline(blob, u, MapColours.RockLine, .45f);
            }
            switch (i)
            {
                case 0: Wash(MapColours.Woods); break;
                case 1:
                    Wash(MapColours.Deep);
                    Tree(ground, x - 4f * u, y, 12f * u, 1f);
                    Tree(ground, x + 6f * u, y + 2f * u, 10f * u, 1f);
                    break;
                case 2: Wash(MapColours.Meadow); break;
                case 3: Wash(MapColours.Open); break;
                case 4:
                    Wash(MapColours.Water);
                    ground.Line(x - 7f * u, y + 2f * u, x + 7f * u, y + 2f * u, u, MapColours.Shore, .6f);
                    break;
                case 5: Wash(MapColours.Sand); break;
                case 6:
                    Wash(MapColours.Rock);
                    for (int k = -1; k <= 1; k++)
                        ground.Line(x + (k * 6f + 3f) * u, y - 5f * u, x + (k * 6f - 3f) * u, y + 5f * u, u, MapColours.RockLine, .8f);
                    break;
                case 7:
                    for (int k = 0; k < 2; k++)
                        for (int s = -13; s < 13; s++)
                            ground.Line(x + s * u, y + (k * 8f - 4f - (float)Math.Cos(s / 9f) * 4f) * u,
                                x + (s + 1) * u, y + (k * 8f - 4f - (float)Math.Cos((s + 1) / 9f) * 4f) * u, (k == 0 ? 1.8f : 1f) * u, MapColours.Line, .8f);
                    break;
                case 8:
                    for (int k = -2; k <= 2; k++) ground.Dot(x + k * 6f * u, y + (k & 1) * 3f * u, 1.7f * u, MapColours.Rust);
                    break;
                case 9: Sign(ground, SignKind.Cabin, x, y, 20f * u, 0f, 1f); break;
                case 10: Sign(ground, SignKind.Lighthouse, x, y, 23f * u, 0f, 1f); break;
                case 11: Plank(ground, x - 12f * u, y + 4f * u, x + 12f * u, y - 4f * u, 5f * u, 1f); break;
                default: Sign(ground, SignKind.Boat, x, y, 19f * u, 0f, 1f); break;
            }
        }

        /// <summary>The legend's rows (indices into <see cref="Legend"/>) for what can be seen on this drawing.</summary>
        private List<int> OnTheMap()
        {
            var count = new int[Legend.Length];
            float half = Options.Half;
            float cell = Field.Cell, look = 2f * cell;
            for (float z = Options.CentreZ - half + cell; z < Options.CentreZ + half; z += look)
            for (float x = Options.CentreX - half + cell; x < Options.CentreX + half; x += look)
            {
                if (SeenAt(x, z) < .5f) continue;
                if (Field.Of(Field.Wet, x, z) > 0f)
                {
                    count[4]++;
                    continue;
                }
                float woods = Field.Of(Field.Woods, x, z), meadow = Field.Of(Field.Meadow, x, z), grass = Field.Of(Field.Grass, x, z);
                float sand = Field.Of(Field.Sand, x, z), rock = Field.Of(Field.Rock, x, z), high = Field.Of(Field.Smooth, x, z);
                if (woods > .66f) count[1]++;
                else if (woods > .22f) count[0]++;
                if (meadow > .18f || grass > .15f) count[2]++;
                if (sand > .26f) count[5]++;
                if (rock > .22f) count[6]++;
                if (woods <= .22f && meadow <= .18f && grass <= .15f && sand <= .26f && rock <= .22f) count[3]++;
                if (high >= ContourStep && Math.Abs(high - Field.Of(Field.Smooth, x + 2f, z)) + Math.Abs(high - Field.Of(Field.Smooth, x, z + 2f)) > .1f)
                    count[7]++;
            }
            var rows = new List<int>();
            for (int i = 0; i < 8; i++)
                if (count[i] >= 6)
                    rows.Add(i);
            if (paths.Count > 0 && pathShows) rows.Add(8);
            foreach ((SignKind kind, int row) in new[] { (SignKind.Cabin, 9), (SignKind.Lighthouse, 10), (SignKind.Pier, 11), (SignKind.Boat, 12) })
                if (Signs.Exists(s => s.Kind == kind && s.X > MapX && s.X < MapX + MapSide && s.Y > MapY && s.Y < MapY + MapSide))
                    rows.Add(row);
            return rows;
        }

        private static void Plank(Raster on, float ax, float ay, float bx, float by, float width, float alpha)
        {
            float dx = bx - ax, dy = by - ay, length = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
            float nx = -dy / length * width * .5f, ny = dx / length * width * .5f;
            float[] deck = { ax + nx, ay + ny, bx + nx, by + ny, bx - nx, by - ny, ax - nx, ay - ny };
            on.Fill(deck, MapColours.Wood, alpha);
            on.Outline(deck, 1.2f, MapColours.Text, .85f * alpha);
            int boards = Math.Max(2, (int)(length / (width * .7f)));
            for (int i = 1; i < boards; i++)
            {
                float x = ax + dx * i / boards, y = ay + dy * i / boards;
                on.Line(x + nx, y + ny, x - nx, y - ny, 1f, MapColours.Text, .5f * alpha);
            }
        }

        /// <summary>A sign, centred, with this height; a soft patch of paper behind it.</summary>
        private static void Sign(Raster on, SignKind kind, float x, float y, float s, float halo, float alpha)
        {
            if (halo > 0f)
                for (int k = 3; k > 0; k--)
                    on.Dot(x, y, halo * (.55f + k * .15f), MapColours.Paper, .22f * alpha);
            float w = Math.Max(1f, s * .065f);
            float[] P(params float[] p)
            {
                for (int i = 0; i < p.Length; i += 2)
                {
                    p[i] = x + p[i] * s;
                    p[i + 1] = y + p[i + 1] * s;
                }
                return p;
            }
            void Shape(Ink ink, float[] p)
            {
                on.Fill(p, ink, alpha);
                on.Outline(p, w, MapColours.Text, alpha);
            }
            switch (kind)
            {
                case SignKind.Cabin:
                    Shape(MapColours.Text, P(.18f, -.42f, .3f, -.42f, .3f, -.12f, .18f, -.2f));
                    Shape(MapColours.Wood, P(-.38f, -.06f, .38f, -.06f, .38f, .4f, -.38f, .4f));
                    Shape(MapColours.Rust, P(-.52f, .02f, 0f, -.42f, .52f, .02f));
                    Shape(MapColours.Gold, P(-.1f, .12f, .12f, .12f, .12f, .4f, -.1f, .4f));
                    break;
                case SignKind.Lighthouse:
                    for (int i = -1; i <= 1; i += 2)
                    {
                        on.Line(x + i * s * .24f, y - s * .34f, x + i * s * .52f, y - s * .46f, w, MapColours.Rust, .8f * alpha);
                        on.Line(x + i * s * .24f, y - s * .28f, x + i * s * .56f, y - s * .22f, w, MapColours.Rust, .8f * alpha);
                    }
                    Shape(MapColours.Paper, P(-.2f, .46f, -.12f, -.18f, .12f, -.18f, .2f, .46f));
                    Shape(MapColours.Rust, P(-.17f, .24f, -.147f, .06f, .147f, .06f, .17f, .24f));
                    Shape(MapColours.Gold, P(-.11f, -.38f, .11f, -.38f, .11f, -.18f, -.11f, -.18f));
                    Shape(MapColours.Rust, P(-.17f, -.36f, 0f, -.52f, .17f, -.36f));
                    break;
                case SignKind.Boat:
                    on.Line(x, y - s * .42f, x, y + s * .14f, w, MapColours.Text, alpha);
                    Shape(MapColours.Paper, P(.05f, -.42f, .34f, .04f, .05f, .04f));
                    Shape(MapColours.Wood, P(-.48f, .12f, .48f, .12f, .28f, .38f, -.3f, .38f));
                    break;
                default:
                    break;
            }
        }

        private void PaintBorder()
        {
            if (!Options.Frame) return;
            void Edge(bool across, float at)
            {
                const int step = 12;
                for (int s = 0; s < MapSide; s += step)
                {
                    float a = s, b = Math.Min(MapSide, s + step);
                    float wa = at + (MapNoise.At(a * .05f, at) - .5f) * 2.2f, wb = at + (MapNoise.At(b * .05f, at) - .5f) * 2.2f;
                    if (across) ground.Line(MapX + a, wa, MapX + b, wb, 2.4f * Unit, MapColours.Text, .85f);
                    else ground.Line(wa, MapY + a, wb, MapY + b, 2.4f * Unit, MapColours.Text, .85f);
                }
            }
            Edge(true, MapY + 2.5f);
            Edge(true, MapY + MapSide - 2.5f);
            Edge(false, MapX + 2.5f);
            Edge(false, MapX + MapSide - 2.5f);
        }

        /// <summary>The creases of a sheet that was folded in three and in two.</summary>
        private void Folds(Raster on)
        {
            if (!Options.Frame) return;
            void Crease(bool upright, int at)
            {
                int x0 = upright ? at - 12 : 0, x1 = upright ? at + 9 : on.Width;
                int y0 = upright ? 0 : at - 12, y1 = upright ? on.Height : at + 9;
                x0 = Math.Max(x0, on.ClipX0);
                x1 = Math.Min(x1, on.ClipX1);
                y0 = Math.Max(y0, on.ClipY0);
                y1 = Math.Min(y1, on.ClipY1);
                for (int y = y0; y < y1; y++)
                for (int x = x0; x < x1; x++)
                {
                    int d = (upright ? x : y) - at;
                    float f = d == 0 ? .94f : d < 0 ? 1f - .03f * (1f + d / 12f) : 1f + .045f * (1f - d / 9f);
                    int i = (y * on.Width + x) * 4;
                    on.Set(x, y, on.Pixels[i] * f, on.Pixels[i + 1] * f, on.Pixels[i + 2] * f);
                }
            }
            Crease(true, on.Width / 3);
            Crease(true, on.Width * 2 / 3);
            Crease(false, on.Height / 2);
        }

        /// <summary>The finished ground, and on it the footpaths and the signs.</summary>
        private void PaintOver()
        {
            Array.Copy(ground.Pixels, sheet.Pixels, ground.Pixels.Length);
            sheet.Clip(MapX + 4, MapY + 4, MapX + MapSide - 4, MapY + MapSide - 4);
            float u = Math.Max(.6f, Unit);

            pathShows = false;
            foreach (float[] path in paths)
            {
                float left = 0f;
                for (int i = 0; i + 3 < path.Length; i += 2)
                {
                    ToPixel(path[i], path[i + 1], out float ax, out float ay);
                    ToPixel(path[i + 2], path[i + 3], out float bx, out float by);
                    float dx = bx - ax, dy = by - ay, length = (float)Math.Sqrt(dx * dx + dy * dy);
                    for (; left < length; left += 8f * u)
                    {
                        float x = ax + dx * left / length, y = ay + dy * left / length;
                        ToWorld(x, y, out float wx, out float wz);
                        float seen = SeenAt(wx, wz);
                        pathShows |= seen > .5f && x > MapX && x < MapX + MapSide && y > MapY && y < MapY + MapSide;
                        sheet.Dot(x, y, 2.9f * u, MapColours.Paper, .6f * seen);
                        sheet.Dot(x, y, 1.9f * u, MapColours.Rust, .95f * seen);
                    }
                    left -= length;
                }
            }

            Signs.Clear();
            foreach (Thing t in World.Things)
            {
                if (t.Kind != ThingKind.Pier || SeenAt(t.X, t.Z) < .5f) continue;
                Things.Way(t.Yaw, out float wx, out float wz);
                ToPixel(t.X, t.Z, out float ax, out float ay);
                ToPixel(t.X + wx * t.Length, t.Z + wz * t.Length, out float bx, out float by);
                Plank(sheet, ax, ay, bx, by, Math.Max(5f * u, Things.DeckHalf * 2f * Scale), 1f);
                Signs.Add(new MapSign { Kind = SignKind.Pier, X = (ax + bx) * .5f, Y = (ay + by) * .5f, Size = 14f * u });
            }
            foreach (Thing t in World.Things)
            {
                if (t.Kind != ThingKind.Boat && t.Kind != ThingKind.Lighthouse || SeenAt(t.X, t.Z) < .5f) continue;
                ToPixel(t.X, t.Z, out float x, out float y);
                if (t.Kind == ThingKind.Boat) Mark(SignKind.Boat, x, y, 20f * u);
                else Mark(SignKind.Lighthouse, x, y, 38f * u, Field.Of(Field.Wet, t.X, t.Z) <= 0f);
            }
            foreach (Cabin c in World.Cabins)
            {
                if (SeenAt(c.X, c.Z) < .5f) continue;
                ToPixel(c.X, c.Z, out float x, out float y);
                Mark(SignKind.Cabin, x, y, 27f * u);
            }
            // What cannot stand where the land now is stays where it is, and is marked.
            foreach ((float sx, float sz) in MapDesk.Stranded(World))
            {
                if (SeenAt(sx, sz) < .5f) continue;
                ToPixel(sx, sz, out float x, out float y);
                x += 13f * u;
                y -= 13f * u;
                sheet.Dot(x, y, 8f * u, MapColours.Rust);
                sheet.Dot(x, y, 6f * u, MapColours.Paper);
                sheet.Line(x, y - 3.6f * u, x, y + .8f * u, 2f * u, MapColours.Rust);
                sheet.Dot(x, y + 3.6f * u, 1.2f * u, MapColours.Rust);
            }
            sheet.Unclip();

            List<int> legend = OnTheMap();
            if (Options.Frame)
            {
                float w = Width, unit = w / 1024f;
                for (int row = 0; row < legend.Count; row++)
                    Swatch(sheet, legend[row], w * LegendLeft + 12f * unit, w * (LegendTop + LegendRow * row), unit);
            }
            SheetNotes(legend);

            void Mark(SignKind kind, float x, float y, float size, bool halo = true)
            {
                Sign(sheet, kind, x, y, size, kind == SignKind.Boat || !halo ? 0f : size * .7f, 1f);
                Signs.Add(new MapSign { Kind = kind, X = x, Y = y, Size = size });
            }
        }
    }
}
