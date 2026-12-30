using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using SkiaSharp;
using Wildbrush.World;

namespace Wildbrush.MapTool
{
    /// <summary>
    /// A world file (or a test world) into a PNG of its map, lettered in Fraunces and Figtree.
    ///   dotnet run --project tools/map -- bay|valley|woods|FILE.wild OUT.png [options]
    ///   --size 1024    the sheet's width      --half M      half the drawing's side in metres
    ///   --centre X Z   its middle             --all         the whole world, not a view round the painting
    ///   --seen R       only within R metres of the middle has been walked (to see the pencil)
    ///   --bare         no words               --time        print how long drawing takes
    /// </summary>
    public static class Program
    {
        public static int Main(string[] args)
        {
            // page OUT.html [WIDTH HEIGHT]: a picture of the game's map page, laid out by the same code.
            if (args.Length >= 2 && args[0] == "page")
            {
                Mock(args[1], args.Length > 3 ? int.Parse(args[2]) : 1280, args.Length > 3 ? int.Parse(args[3]) : 720);
                return 0;
            }
            // lakes OUTDIR: a lake drawn on ground at 3, 8 and 20 m, its map and its side view.
            if (args.Length == 2 && args[0] == "lakes")
            {
                Lakes(args[1]);
                return 0;
            }
            if (args.Length < 2)
            {
                Console.Error.WriteLine("usage: map bay|valley|woods|FILE.wild OUT.png [--size N] [--half M] [--centre X Z] [--all] [--seen R] [--bare] [--time]");
                return 2;
            }
            float Number(int i) => float.Parse(args[i], CultureInfo.InvariantCulture);
            WorldData world = args[0] switch
            {
                "bay" => Bay.Make(),
                "valley" => TestWorlds.Valley(),
                "woods" => TestWorlds.Woods(),
                _ => WorldCode.TryParse(args[0], out WorldCode code) ? WorldMaker.Make(code) : WorldStore.Load(args[0])
            };
            if (world == null)
            {
                Console.Error.WriteLine("map: could not read " + args[0]);
                return 1;
            }
            var options = new MapOptions();
            MapPainter.Fit(world, options);
            bool bare = false, time = false;
            for (int i = 2; i < args.Length; i++)
                switch (args[i])
                {
                    case "--size": options.Width = (int)Number(++i); break;
                    case "--half": options.Half = Number(++i); break;
                    case "--centre": options.CentreX = Number(++i); options.CentreZ = Number(++i); break;
                    case "--all": options.CentreX = options.CentreZ = 0f; options.Half = 176f; break;
                    case "--bare": bare = true; break;
                    case "--time": time = true; break;
                    case "--seen":
                        float r = Number(++i);
                        options.Seen = (x, z) =>
                        {
                            float wx = (x + .5f) * 8f - WorldData.Half - options.CentreX, wz = (z + .5f) * 8f - WorldData.Half - options.CentreZ;
                            return wx * wx + wz * wz < r * r;
                        };
                        break;
                    default:
                        Console.Error.WriteLine("map: what is " + args[i] + "?");
                        return 2;
                }

            var painter = new MapPainter(world, options);
            var watch = Stopwatch.StartNew();
            painter.Paint();
            Console.WriteLine($"painted {painter.Width}x{painter.Height} in {watch.ElapsedMilliseconds} ms (first time)");
            if (time) Time(painter);

            using var bitmap = new SKBitmap(new SKImageInfo(painter.Width, painter.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
            Marshal.Copy(painter.Pixels, 0, bitmap.GetPixels(), painter.Pixels.Length);
            if (!bare)
                using (var canvas = new SKCanvas(bitmap))
                    Letter(canvas, painter.Labels);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            using (FileStream file = File.Create(args[1])) data.SaveTo(file);
            foreach (PlaceName n in painter.Names) Console.WriteLine($"  {n.Kind,-8} {n.X,6:0} {n.Z,6:0}  {n.Text}");
            return 0;
        }

        private static void Save(SKBitmap bitmap, string path)
        {
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            using FileStream file = File.Create(path);
            data.SaveTo(file);
        }

        private static void Lakes(string folder)
        {
            const int wide = 1200, tall = 260;
            using var sides = new SKBitmap(wide, tall * 3);
            using var on = new SKCanvas(sides);
            on.Clear(new SKColor(241, 231, 209));
            using var ink = new SKPaint { Color = new SKColor(59, 51, 44), IsAntialias = true };
            using var font = new SKFont { Size = 18 };
            int row = 0;
            foreach (float high in new[] { 3f, 8f, 20f })
            {
                var world = new WorldData(5);
                for (int z = 0; z < WorldData.Size; z++)
                for (int x = 0; x < WorldData.Size; x++)
                    world.Land[WorldData.Cell(x, z)] = (short)((int)Math.Round((high - world.Base(x + .5f - WorldData.Half, z + .5f - WorldData.Half)) * 4f) * 4);
                var before = new float[401];
                for (int i = 0; i <= 400; i++) before[i] = world.Height(i * .5f - 100f, 0f);
                var stroke = new MapStroke(new Painting(world));
                stroke.Begin(World.MapTool.Lake, -14f, 0f);
                stroke.Extend(14f, 0f);
                stroke.End();

                // Side view through the middle, heights drawn three times as tall as lengths.
                float ground = row * tall + 215f;
                float X(float m) => wide * .5f + m * 5.5f;
                float Y(float h) => ground - (h - WorldData.Bed) * 8f;
                using var water = new SKPaint { Color = new SKColor(150, 188, 190) };
                for (int i = 0; i <= 400; i++)
                {
                    float m = i * .5f - 100f, h = world.Height(m, 0f);
                    if (h < WorldData.WaterLevel) on.DrawRect(X(m), Y(WorldData.WaterLevel), 3f, Y(h) - Y(WorldData.WaterLevel), water);
                }
                using var was = new SKPaint { Color = new SKColor(168, 67, 47), IsAntialias = true, StrokeWidth = 1.5f };
                using var now = new SKPaint { Color = new SKColor(74, 90, 40), IsAntialias = true, StrokeWidth = 3f };
                for (int i = 1; i <= 400; i++)
                {
                    float a = (i - 1) * .5f - 100f, b = i * .5f - 100f;
                    if (i % 6 < 3) on.DrawLine(X(a), Y(before[i - 1]), X(b), Y(before[i]), was);
                    on.DrawLine(X(a), Y(world.Height(a, 0f)), X(b), Y(world.Height(b, 0f)), now);
                }
                on.DrawText($"ground at {high:0} m: before (dashed) and after. 200 m across, heights drawn 1.45 times as tall", 16f, row * tall + 24f, SKTextAlign.Left, font, ink);
                row++;

                var painter = new MapPainter(world, new MapOptions { Width = 640, Half = 112f });
                painter.Paint();
                using var sheet = new SKBitmap(new SKImageInfo(painter.Width, painter.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
                Marshal.Copy(painter.Pixels, 0, sheet.GetPixels(), painter.Pixels.Length);
                using (var canvas = new SKCanvas(sheet)) Letter(canvas, painter.Labels);
                Save(sheet, Path.Combine(folder, $"lake-{high:0}m-map.png"));
            }
            on.Flush();
            Save(sides, Path.Combine(folder, "lake-side-views.png"));
        }

        private static string Data(byte[] rgba, int width, int height)
        {
            using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
            Marshal.Copy(rgba, 0, bitmap.GetPixels(), rgba.Length);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 100);
            return "data:image/png;base64," + Convert.ToBase64String(data.ToArray());
        }

        private static string Font(string name) =>
            "data:font/ttf;base64," + Convert.ToBase64String(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fonts", name + ".ttf")));

        private static void Mock(string path, int width, int height)
        {
            MapLayout page = MapLayout.Of(width, height, false);
            WorldData world = Bay.Make();
            var painter = new MapPainter(world, new MapOptions { Width = (int)page.Sheet.W, Names = world.Names, Lettering = MapLayout.Lettering });
            painter.Paint();
            using var bitmap = new SKBitmap(new SKImageInfo(painter.Width, painter.Height, SKColorType.Rgba8888, SKAlphaType.Opaque));
            Marshal.Copy(painter.Pixels, 0, bitmap.GetPixels(), painter.Pixels.Length);
            using (var canvas = new SKCanvas(bitmap)) Letter(canvas, painter.Labels);
            var sheet = new byte[painter.Pixels.Length];
            Marshal.Copy(bitmap.GetPixels(), sheet, 0, sheet.Length);

            var html = new System.Text.StringBuilder();
            string N(float v) => v.ToString("0.#", CultureInfo.InvariantCulture);
            string At(PageRect r) => $"position:absolute;left:{N(r.X)}px;top:{N(r.Y)}px;width:{N(r.W)}px;height:{N(r.H)}px";
            float u = page.Unit;
            html.Append("<!doctype html><meta charset=utf-8><style>@font-face{font-family:F;src:url(" + Font("Fraunces-Light") + ")}@font-face{font-family:G;src:url(" + Font("Figtree-Medium") + ")}");
            html.Append($"body{{margin:0;width:{width}px;height:{height}px;overflow:hidden;position:relative;background:radial-gradient(#33445c,#141b2e);color:#f3ead9;font-family:G}}div{{text-align:center}}</style>");
            html.Append($"<img style='{At(page.Sheet)};filter:drop-shadow(0 10px 22px #0009)' src='{Data(sheet, painter.Width, painter.Height)}'>");
            string ring = Data(MapIcons.Ring(), MapIcons.Side, MapIcons.Side), stroke = Data(MapIcons.Stroke(), MapIcons.StrokeWide, MapIcons.StrokeHigh);
            foreach ((World.MapTool tool, string words, string key, PageRect at) in page.Tools)
            {
                bool chosen = tool == World.MapTool.Woods;
                html.Append($"<div style='{At(at)};font-size:{N(14 * u)}px;text-shadow:0 1px 3px #000'>");
                if (chosen) html.Append($"<img style='position:absolute;left:{N(6 * u)}px;top:0;width:{N(64 * u)}px' src='{ring}'>");
                html.Append($"<img style='position:absolute;left:{N(10 * u)}px;top:{N(4 * u)}px;width:{N(56 * u)}px' src='{Data(MapIcons.Tool(tool), MapIcons.Side, MapIcons.Side)}'>");
                html.Append($"<span style='position:absolute;left:-10px;right:-10px;top:{N(66 * u)}px;color:{(chosen ? "#f7cf8b" : "#f3ead9")}'>{words}</span></div>");
            }
            void Words(PageRect at, string words, bool marked)
            {
                html.Append($"<div style='{At(at)};font:{N(22 * u)}px/{N(at.H)}px F;{(marked ? $"background:url({stroke}) center/100% 100%;color:#2a211a" : "text-shadow:0 1px 3px #000")}'>{words}</div>");
            }
            Words(page.Undo, "Undo", false);
            Words(page.Redo, "Redo", false);
            Words(page.NewWorld, "New world", false);
            Words(page.Explore, "Explore", true);
            File.WriteAllText(path, html.ToString());
        }

        private static void Time(MapPainter painter)
        {
            var watch = new Stopwatch();
            for (int i = 0; i < 4; i++)
            {
                watch.Restart();
                painter.Paint();
                Console.WriteLine($"  whole: {watch.Elapsed.TotalMilliseconds:0} ms");
            }
            var brush = new Painting(painter.World);
            for (int i = 0; i < 4; i++)
            {
                Area area = brush.Begin(Tool.Forest, 10f, painter.Options.CentreX + i * 9f, painter.Options.CentreZ);
                brush.End();
                watch.Restart();
                PixelRect r = painter.Update(area);
                Console.WriteLine($"  small change: {watch.Elapsed.TotalMilliseconds:0.0} ms, {r.X1 - r.X0}x{r.Y1 - r.Y0} pixels");
                brush.Undo();
                painter.Update(area);
            }
            for (int i = 0; i < 3; i++)
            {
                watch.Restart();
                painter.Relabel();
                Console.WriteLine($"  names and labels: {watch.Elapsed.TotalMilliseconds:0.0} ms");
            }
            painter.Paint();
        }

        private static SKTypeface Face(string name) =>
            SKTypeface.FromFile(Path.Combine(AppContext.BaseDirectory, "fonts", name + ".ttf")) ?? throw new FileNotFoundException(name);

        private static void Letter(SKCanvas canvas, List<MapLabel> labels)
        {
            SKTypeface title = Face("Fraunces-Light"), italic = Face("Fraunces-Light"), plain = Face("Figtree-Medium"), bold = Face("Figtree-Medium");
            SKColor paper = new SKColor(0xf1, 0xe7, 0xcc), ink = new SKColor(0x3b, 0x33, 0x2c);
            foreach (MapLabel label in labels)
            {
                SKTypeface face = label.Kind switch
                {
                    LabelKind.Title => title,
                    LabelKind.Water => italic,
                    LabelKind.River => italic,
                    LabelKind.Land => bold,
                    _ => plain
                };
                SKColor colour = label.Faint ? new SKColor(0x7c, 0x73, 0x6a) : label.Kind switch
                {
                    LabelKind.Water => new SKColor(0x2f, 0x4f, 0x52),
                    LabelKind.River => new SKColor(0x2f, 0x4f, 0x52),
                    LabelKind.Land => new SKColor(0x4a, 0x37, 0x25),
                    LabelKind.Subtitle => new SKColor(0xa8, 0x43, 0x2f),
                    _ => ink
                };
                using var font = new SKFont(face, label.Size) { Edging = SKFontEdging.Antialias, Subpixel = true };
                string text = label.Caps ? label.Text.ToUpperInvariant() : label.Text;
                var widths = new float[text.Length];
                float total = 0f;
                for (int i = 0; i < text.Length; i++)
                {
                    widths[i] = font.MeasureText(text.Substring(i, 1)) + (i < text.Length - 1 ? label.Tracking * label.Size : 0f);
                    total += widths[i];
                }
                bool halo = label.Kind == LabelKind.Water || label.Kind == LabelKind.River || label.Kind == LabelKind.Land
                    || label.Text.Length == 1;
                using var around = new SKPaint { Color = paper.WithAlpha(215), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = label.Size * .24f, StrokeJoin = SKStrokeJoin.Round };
                using var fill = new SKPaint { Color = colour, IsAntialias = true };

                // Every letter's place and turn, first the halos of all, then the letters.
                var places = new (float x, float y, float turn)[text.Length];
                float at = label.Left ? 0f : -total * .5f;
                if (label.Path != null)
                {
                    float length = 0f;
                    for (int i = 2; i < label.Path.Length; i += 2) length += Hypot(label.Path[i] - label.Path[i - 2], label.Path[i + 1] - label.Path[i - 1]);
                    float from = (length - total) * .5f;
                    for (int i = 0; i < text.Length; i++)
                    {
                        // The turn is taken over more than a letter, so that the word bends gently.
                        float middle = from + widths[i] * .5f;
                        On(label.Path, middle, out float x, out float y);
                        On(label.Path, middle - label.Size, out float ax, out float ay);
                        On(label.Path, middle + label.Size, out float bx, out float by);
                        float turn = (float)Math.Atan2(by - ay, bx - ax);
                        places[i] = (x - (float)Math.Cos(turn) * widths[i] * .5f, y - (float)Math.Sin(turn) * widths[i] * .5f, turn * 180f / (float)Math.PI);
                        from += widths[i];
                    }
                }
                else
                {
                    double a = label.Angle * Math.PI / 180;
                    for (int i = 0; i < text.Length; i++)
                    {
                        places[i] = (label.X + (float)Math.Cos(a) * at, label.Y + (float)Math.Sin(a) * at, label.Angle);
                        at += widths[i];
                    }
                }
                foreach (SKPaint paint in halo ? new[] { around, fill } : new[] { fill })
                    for (int i = 0; i < text.Length; i++)
                    {
                        canvas.Save();
                        canvas.Translate(places[i].x, places[i].y);
                        canvas.RotateDegrees(places[i].turn);
                        canvas.DrawText(text.Substring(i, 1), 0f, label.Size * .34f, SKTextAlign.Left, font, paint);
                        canvas.Restore();
                    }
            }
        }

        private static float Hypot(float x, float y) => (float)Math.Sqrt(x * x + y * y);

        private static void On(float[] path, float far, out float x, out float y)
        {
            int i = 0;
            for (; i + 5 < path.Length; i += 2)
            {
                float step = Hypot(path[i + 2] - path[i], path[i + 3] - path[i + 1]);
                if (far <= step) break;
                far -= step;
            }
            float length = Math.Max(1e-3f, Hypot(path[i + 2] - path[i], path[i + 3] - path[i + 1]));
            x = path[i] + (path[i + 2] - path[i]) * far / length;
            y = path[i + 1] + (path[i + 3] - path[i + 1]) * far / length;
        }
    }
}
