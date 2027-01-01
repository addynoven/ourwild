using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    public sealed class MapOptions
    {
        /// <summary>The sheet's width in pixels. With a frame it is 0.92 as high, without one square.</summary>
        public int Width = 1024;
        /// <summary>The sheet with its title, compass, legend and scale; else the drawing alone.</summary>
        public bool Frame = true;
        /// <summary>The middle of the drawing and half its side, in metres. North (+Z) is up.</summary>
        public float CentreX, CentreZ, Half = 176f;
        /// <summary>The world's names; the painter adds to them and takes from them. Null: its own.</summary>
        public List<PlaceName> Names;
        /// <summary>Has the walker been in this eighth metre square of the 48 by 48? (x east, z north).
        /// Null: everywhere. Elsewhere there are only pencil lines.</summary>
        public Func<int, int, bool> Seen;
        /// <summary>Makes all the words larger or smaller, for a sheet shown small.</summary>
        public float Lettering = 1f;
        /// <summary>For a phone held in the hand: no small word under a readable size, fewer names, all of them
        /// well inside the frame, and a narrower drawing so the legend has room.</summary>
        public bool Handheld;
        /// <summary>Metres between the places the map looks at (<see cref="MapField.Step"/>).</summary>
        public int FieldStep = 1;
    }

    public struct PixelRect
    {
        public int X0, Y0, X1, Y1; // the far edges are not included
    }

    public enum SignKind
    {
        Cabin,
        Lighthouse,
        Pier,
        Boat
    }

    public struct MapSign
    {
        public SignKind Kind;
        /// <summary>Its middle, in pixels of the sheet, and its height.</summary>
        public float X, Y, Size;
    }

    /// <summary>
    /// Draws a painted map of the world as it is: RGBA pixels, the top row first, and the words for it as
    /// data (<see cref="Labels"/>), so that whoever shows it sets them in its own fonts.
    /// </summary>
    public sealed partial class MapPainter
    {
        private int SeenAcross => Field.World.SeenSize;
        private const float SeenCell = WorldData.SeenCell;
        private const float ContourStep = 2f;

        public readonly WorldData World;
        public readonly MapOptions Options;
        public readonly MapField Field;
        public readonly List<PlaceName> Names;
        public readonly List<MapSign> Signs = new List<MapSign>();
        public readonly List<MapLabel> Labels = new List<MapLabel>();
        /// <summary>The drawing's place on the sheet, in pixels, and pixels to a metre.</summary>
        public readonly int MapX, MapY, MapSide;
        public readonly float Scale;

        private readonly Raster ground, sheet;
        private List<float[]> paths = new List<float[]>();
        private List<Feature> features = new List<Feature>();
        private int coast;
        private bool pathShows, dirtyAll = true, namesDue;
        private Area dirty, shown;
        private PixelRect last;
        private IEnumerator<bool> job;

        public int Width => sheet.Width;
        public int Height => sheet.Height;
        public byte[] Pixels => sheet.Pixels;

        public MapPainter(WorldData world, MapOptions options = null)
        {
            World = world;
            Options = options ?? new MapOptions();
            Names = Options.Names ?? new List<PlaceName>();
            Field = new MapField(world) { Step = world.Huge ? 1 : Math.Max(1, Options.FieldStep) };
            int width = Math.Max(64, Options.Width);
            int height = Options.Frame ? (int)Math.Round(width * .92f) : width;
            MapX = Options.Frame ? (int)Math.Round(width * .033f) : 0;
            MapY = Options.Frame ? (int)Math.Round(width * .09f) : 0;
            MapSide = Options.Frame ? (int)Math.Round(width * (Options.Handheld ? .75f : .8f)) : width;
            Scale = MapSide / (2f * Options.Half);
            ground = new Raster(width, height);
            sheet = new Raster(width, height);
            // Plain paper wherever nothing is painted yet: a sheet half done shows no holes.
            foreach (Raster on in new[] { ground, sheet })
                for (int i = 0; i < on.Pixels.Length; i += 4)
                {
                    on.Pixels[i] = 0xef;
                    on.Pixels[i + 1] = 0xe2;
                    on.Pixels[i + 2] = 0xc6;
                    on.Pixels[i + 3] = 255;
                }
        }

        /// <summary>A view round what was painted, in steps of 16 metres so that it seldom moves.</summary>
        public static void Fit(WorldData world, MapOptions options)
        {
            float x0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, z1 = float.MinValue;
            // A huge world has no whole maps to look through: it is shown all.
            if (world.Huge)
            {
                options.CentreX = options.CentreZ = 0f;
                options.Half = world.Half - 16f;
                return;
            }
            void Take(float x, float z)
            {
                x0 = Math.Min(x0, x);
                x1 = Math.Max(x1, x);
                z0 = Math.Min(z0, z);
                z1 = Math.Max(z1, z);
            }
            byte[] water = world.Maps[(int)Layer.Water], cliff = world.Maps[(int)Layer.Cliff], paint = world.Maps[(int)Layer.Ground];
            for (int cz = 0; cz < world.Size; cz += 2)
            for (int cx = 0; cx < world.Size; cx += 2)
            {
                int i = world.Cell(cx, cz);
                bool touched = water[i] > 40 || cliff[i] > 40 || paint[i] != 0 || Math.Abs(world.Land[i]) > 16;
                for (int l = 0; l < world.Painted.Count && !touched; l++) touched = world.Painted[l].At(cx, cz) > 60;
                float x = cx - world.Half, z = cz - world.Half;
                if (touched && x * x + z * z < (world.WalkRadius + 15f) * (world.WalkRadius + 15f)) Take(x, z);
            }
            foreach (Cabin c in world.Cabins) Take(c.X, c.Z);
            foreach (Thing t in world.Things) Take(t.X, t.Z);
            if (x0 > x1)
            {
                options.CentreX = options.CentreZ = 0f;
                options.Half = world.Half - 16f;
                return;
            }
            float half = Math.Max(x1 - x0, z1 - z0) * .5f + 24f;
            options.Half = Math.Max(96f, Math.Min(world.Half - 16f, (float)Math.Ceiling(half / 16f) * 16f));
            float most = world.Half - options.Half;
            options.CentreX = Math.Max(-most, Math.Min(most, (float)Math.Round((x0 + x1) / 32f) * 16f));
            options.CentreZ = Math.Max(-most, Math.Min(most, (float)Math.Round((z0 + z1) / 32f) * 16f));
        }

        public void ToPixel(float x, float z, out float px, out float py)
        {
            px = MapX + (x - Options.CentreX + Options.Half) * Scale;
            py = MapY + (Options.CentreZ + Options.Half - z) * Scale;
        }

        public void ToWorld(float px, float py, out float x, out float z)
        {
            x = Options.CentreX - Options.Half + (px - MapX) / Scale;
            z = Options.CentreZ + Options.Half - (py - MapY) / Scale;
        }

        /// <summary>Draw everything, and bring the names and labels up to date.</summary>
        public void Paint()
        {
            DirtyAll();
            while (Busy) Work(double.MaxValue);
        }

        /// <summary>
        /// Draw a changed part of the world again; quick enough to follow a brush. Names and labels wait
        /// for <see cref="Relabel"/>, at the stroke's end.
        /// </summary>
        public PixelRect Update(Area changed)
        {
            last = new PixelRect();
            Dirty(changed);
            bool names = namesDue;
            namesDue = false;
            while (job != null || dirtyAll || !dirty.Empty) Work(double.MaxValue);
            namesDue |= names;
            return last;
        }

        /// <summary>Find the places again, name the new ones, lay the labels out and draw.</summary>
        public void Relabel()
        {
            NamesDue();
            while (Busy) Work(double.MaxValue);
        }

        /// <summary>This part of the world changed: <see cref="Work"/> draws it again.</summary>
        public void Dirty(Area changed) => dirty.Add(changed);

        public void DirtyAll() => dirtyAll = true;

        /// <summary>Places may have come or gone: <see cref="Work"/> names them again when the drawing is done.</summary>
        public void NamesDue() => namesDue = true;

        /// <summary>
        /// More has been seen here and the world itself is the same: paint this part and set the words again,
        /// without looking for paths and places anew (that takes long in a big world).
        /// </summary>
        public void Reveal(Area area) => shown.Add(area);

        public bool Busy => job != null || dirtyAll || namesDue || !dirty.Empty || !shown.Empty;

        /// <summary>
        /// Do waiting work for about this many milliseconds, in small pieces, for a screen that has one
        /// thread. True if the pixels or the labels changed.
        /// </summary>
        public bool Work(double milliseconds)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            bool changed = false;
            do
            {
                if (job == null)
                {
                    if (dirtyAll)
                    {
                        dirtyAll = false;
                        dirty = new Area();
                        job = Whole();
                    }
                    else if (!dirty.Empty)
                    {
                        Area part = dirty;
                        dirty = new Area();
                        job = Part(part);
                    }
                    else if (namesDue)
                    {
                        namesDue = false;
                        job = Naming();
                    }
                    else if (!shown.Empty)
                    {
                        Area part = shown;
                        shown = new Area();
                        job = Revealing(part);
                    }
                    else break;
                }
                if (job.MoveNext()) changed |= job.Current;
                else job = null;
            } while (watch.Elapsed.TotalMilliseconds < milliseconds);
            return changed;
        }

        private const int Band = 8, Strip = 6;

        private IEnumerator<bool> Whole()
        {
            bool sea = World.Coast.Any; // works the shore out if it is stale
            coast = World.Coast.Version;
            Field.Look();
            yield return false;
            for (int z = 0; z < Field.N; z += Band)
            {
                Field.ReadCells(0, z, Field.N - 1, z + Band - 1);
                yield return false;
            }
            for (int z = 0; z < Field.N; z += Band * 2)
            {
                Field.Blur(0, z, Field.N - 1, z + Band * 2 - 1);
                yield return false;
            }
            if (Options.Frame)
            {
                for (int y = 0; y < Height; y += 24)
                {
                    PaintPaper(y, y + 24);
                    Show(0, y, Width, y + 24);
                    yield return true;
                }
                PaintSheet();
                Array.Copy(ground.Pixels, sheet.Pixels, ground.Pixels.Length);
                yield return true;
            }
            for (int y = MapY; y < MapY + MapSide; y += Strip)
            {
                PaintGround(MapX, y, MapX + MapSide, Math.Min(MapY + MapSide, y + Strip));
                Show(MapX, y, MapX + MapSide, Math.Min(MapY + MapSide, y + Strip));
                yield return true;
            }
            paths = MapPaths.Find(Field);
            yield return false;
            PaintOver();
            namesDue = true;
            yield return true;
        }

        private IEnumerator<bool> Part(Area changed)
        {
            // The sea's shore says how deep and how sandy it is well away from where it was painted.
            bool sea = World.Coast.Any; // works the shore out if it is stale
            float margin = 10f; // a cliff reaches this far past its paint
            if (World.Coast.Version != coast) margin = 30f;
            coast = World.Coast.Version;
            Field.Look();
            int Cell(float v) => Math.Max(0, Math.Min(Field.N - 1, (int)Math.Floor((v + World.Half) / Field.Cell)));
            int x0 = Cell(changed.MinX - margin), z0 = Cell(changed.MinZ - margin), x1 = Cell(changed.MaxX + margin), z1 = Cell(changed.MaxZ + margin);
            yield return false;
            for (int z = z0; z <= z1; z += Band * 2)
            {
                Field.ReadCells(x0, z, x1, Math.Min(z1, z + Band * 2 - 1));
                yield return false;
            }
            Field.Blur(x0 - 2, z0 - 2, x1 + 2, z1 + 2);
            yield return false;
            // What a pixel looks at: the warped spot, the blurred heights, and the marks that reach over.
            float reach = margin + 12f;
            ToPixel(changed.MinX - reach, changed.MaxZ + reach, out float ax, out float ay);
            ToPixel(changed.MaxX + reach, changed.MinZ - reach, out float bx, out float by);
            var rect = new PixelRect
            {
                X0 = Math.Max(MapX, (int)Math.Floor(ax)), Y0 = Math.Max(MapY, (int)Math.Floor(ay)),
                X1 = Math.Min(MapX + MapSide, (int)Math.Ceiling(bx)), Y1 = Math.Min(MapY + MapSide, (int)Math.Ceiling(by))
            };
            for (int y = rect.Y0; y < rect.Y1 && rect.X1 > rect.X0; y += Strip * 2)
            {
                PaintGround(rect.X0, y, rect.X1, Math.Min(rect.Y1, y + Strip * 2));
                yield return false;
            }
            last = rect;
            paths = MapPaths.Find(Field);
            yield return false;
            PaintOver();
            yield return true;
        }

        private IEnumerator<bool> Revealing(Area changed)
        {
            const float reach = 22f;
            ToPixel(changed.MinX - reach, changed.MaxZ + reach, out float ax, out float ay);
            ToPixel(changed.MaxX + reach, changed.MinZ - reach, out float bx, out float by);
            int x0 = Math.Max(MapX, (int)Math.Floor(ax)), y0 = Math.Max(MapY, (int)Math.Floor(ay));
            int x1 = Math.Min(MapX + MapSide, (int)Math.Ceiling(bx)), y1 = Math.Min(MapY + MapSide, (int)Math.Ceiling(by));
            for (int y = y0; y < y1 && x1 > x0; y += Strip * 2)
            {
                PaintGround(x0, y, x1, Math.Min(y1, y + Strip * 2));
                yield return false;
            }
            PaintOver();
            yield return true;
            LayOut();
            yield return true;
        }

        private IEnumerator<bool> Naming()
        {
            var found = new List<Feature>();
            foreach (bool step in PlaceNames.Finding(Field, found)) yield return step;
            features = found;
            PlaceNames.Refresh(Field, Names, features);
            yield return false;
            PaintOver();
            yield return true;
            LayOut();
            yield return true;
        }

        private void Show(int x0, int y0, int x1, int y1)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(Height, y1); y++)
                Array.Copy(ground.Pixels, (y * Width + x0) * 4, sheet.Pixels, (y * Width + x0) * 4, (x1 - x0) * 4);
        }

        /// <summary>How much of this spot the walker has seen, 0 to 1, with a soft edge.</summary>
        private float SeenAt(float x, float z)
        {
            Func<int, int, bool> seen = Options.Seen;
            if (seen == null) return 1f;
            x += (MapNoise.At(x * .09f, z * .09f) - .5f) * 7f;
            z += (MapNoise.At(z * .09f + 20f, x * .09f) - .5f) * 7f;
            float gx = (x + Field.World.Half) / SeenCell - .5f, gz = (z + Field.World.Half) / SeenCell - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            float At(int a, int b) => a >= 0 && b >= 0 && a < SeenAcross && b < SeenAcross && seen(a, b) ? 1f : 0f;
            float near = At(ix, iz) + (At(ix + 1, iz) - At(ix, iz)) * fx;
            float far = At(ix, iz + 1) + (At(ix + 1, iz + 1) - At(ix, iz + 1)) * fx;
            return Noise.Smooth(.25f, .75f, near + (far - near) * fz);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        private void PaintGround(int x0, int y0, int x1, int y1)
        {
            ground.Clip(x0, y0, x1, y1);
            float[] woodsAt = Field.Woods, wetAt = Field.Wet, smooth = Field.Smooth;
            float metre = 1f / Scale;
            for (int py = ground.ClipY0; py < ground.ClipY1; py++)
            for (int px = ground.ClipX0; px < ground.ClipX1; px++)
            {
                ToWorld(px + .5f, py + .5f, out float x, out float z);
                // A hand does not follow the grid: edges wander, broadly and finely.
                float broadX = MapNoise.At(x * .13f, z * .13f) - .5f, broadZ = MapNoise.At(z * .13f + 40f, x * .13f) - .5f;
                float fine = MapNoise.At(x * .7f, z * .7f) - .5f, fine2 = MapNoise.At(z * .7f + 11f, x * .7f) - .5f;
                float ux = x + broadX * 5f + fine * 1.6f, uz = z + broadZ * 5f + fine2 * 1.6f;
                float wx = x + broadX * 1.2f + fine * .8f, wz = z + broadZ * 1.2f + fine2 * .8f;

                float wet = Field.Of(wetAt, wx, wz);
                float wetX = (Field.Of(wetAt, wx + 1f, wz) - wet), wetZ = (Field.Of(wetAt, wx, wz + 1f) - wet);
                float bank = Math.Max(.02f, (float)Math.Sqrt(wetX * wetX + wetZ * wetZ));
                float bankPx = wet / bank * Scale; // pixels in from the water's edge
                float shore = Field.Of(Field.Shore, wx, wz);

                float height = Field.Of(smooth, x, z);
                float gx = (Field.Of(smooth, x + 2f, z) - Field.Of(smooth, x - 2f, z)) * .25f;
                float gz = (Field.Of(smooth, x, z + 2f) - Field.Of(smooth, x, z - 2f)) * .25f;
                float steep = (float)Math.Sqrt(gx * gx + gz * gz);

                float woods = Field.Of(woodsAt, ux, uz);
                if (woods > .02f) woods += (MapNoise.At(x * .085f + 5f, z * .085f) - .55f) * .42f;

                // Height lines: every one thin, every fifth stronger.
                float line = 0f;
                int level = (int)Math.Round(height / ContourStep);
                if (level >= 1 && steep > .025f)
                {
                    float away = Math.Abs(height - level * ContourStep) / steep * Scale;
                    bool strong = level % 5 == 0;
                    line = Clamp01((strong ? 1.35f : .9f) - away) * (strong ? .7f : .36f);
                }

                // Turned and pushed about, so that no clearing keeps the noise's square shape.
                float tx = x * .8f + z * .6f + broadX * 26f, tz = z * .8f - x * .6f + broadZ * 26f;
                float blot = MapNoise.At(tx * .036f + 3f, tz * .036f) * .68f + MapNoise.At(tz * .093f, tx * .093f + 9f) * .32f;
                Ink ink = Ink.Mix(MapColours.Open, MapColours.Clearing, Noise.Smooth(.555f, .575f, blot + fine * .07f));
                // Washes never dry evenly.
                float mottle = 1f + (MapNoise.At(tx * .06f + 71f, tz * .06f) - .5f) * .07f;
                ink = new Ink { R = ink.R * mottle, G = ink.G * mottle, B = ink.B * mottle };

                float meadow = Field.Of(Field.Meadow, ux, uz);
                if (meadow > .08f)
                {
                    float t = Noise.Smooth(.16f, .22f, meadow);
                    ink = Ink.Mix(ink, MapColours.Meadow, t * (.82f + .18f * MapNoise.At(x * .2f, z * .2f)));
                }
                float grass = Field.Of(Field.Grass, ux, uz);
                if (grass > .08f) ink = Ink.Mix(ink, MapColours.Grass, Noise.Smooth(.1f, .3f, grass) * .9f);

                float woodsEdge = Noise.Smooth(.2f, .24f, woods);
                if (woodsEdge > 0f)
                {
                    Ink green = Ink.Mix(MapColours.Woods, MapColours.Deep, Noise.Smooth(.62f, .68f, woods));
                    // Watercolour gathers at the rim of a wash.
                    float rim = 1f - Noise.Smooth(.24f, .34f, woods);
                    rim = Math.Max(rim, woods > .66f ? 1f - Noise.Smooth(.68f, .76f, woods) : 0f);
                    float wash = 1f - rim * .09f + (MapNoise.At(x * .11f + 17f, z * .11f) - .5f) * .09f;
                    green = new Ink { R = green.R * wash, G = green.G * wash, B = green.B * wash };
                    ink = Ink.Mix(ink, green, woodsEdge);
                }

                float sand = Field.Of(Field.Sand, ux, uz);
                if (sand > .08f)
                {
                    float t = Noise.Smooth(.2f, .32f, sand);
                    ink = Ink.Mix(ink, MapColours.Sand, t * .95f);
                    if (t > .5f && MapNoise.Cell(px / 2, py / 2) > .9f) ink = Ink.Mix(ink, MapColours.Line, .35f);
                }

                float rock = Field.Of(Field.Rock, ux, uz);
                if (steep > .75f) rock = Math.Max(rock, Noise.Smooth(.75f, 1.15f, steep));
                if (rock > .08f)
                {
                    float t = Noise.Smooth(.16f, .28f, rock);
                    ink = Ink.Mix(ink, MapColours.Rock, t);
                    // Fine strokes down the stone, broken here and there.
                    float across = (x * .8f + z * .45f + MapNoise.At(x * .25f, z * .25f) * 2.2f) * .75f;
                    float stripe = Math.Abs(across - (float)Math.Floor(across) - .5f) / .75f * Scale;
                    if (MapNoise.At(x * .3f + 60f, z * .3f) > .5f)
                        ink = Ink.Mix(ink, MapColours.RockLine, t * Clamp01(1f - stripe) * .65f);
                }

                // Light from the north west.
                float light = (gx - gz) * .7f;
                light = light < -.3f ? -.3f : light > .3f ? .3f : light;
                float shade = 1f + light * (light < 0f ? .42f : .32f);
                ink = new Ink { R = ink.R * shade, G = ink.G * shade, B = ink.B * (shade * .97f + .03f) };
                if (line > 0f) ink = Ink.Mix(ink, MapColours.Line, line);

                float inWater = Clamp01(bankPx + .5f);
                if (inWater > 0f)
                {
                    bool sea = shore > 0f;
                    float deep = sea ? Noise.Smooth(3f, 26f, shore + (MapNoise.At(x * .06f, z * .06f) - .5f) * 9f) : Noise.Smooth(.25f, .95f, wet);
                    Ink water = Ink.Mix(MapColours.Water, MapColours.DeepWater, deep);
                    float wash = 1f + (MapNoise.At(x * .07f, z * .07f + 8f) - .5f) * .08f;
                    water = new Ink { R = water.R * wash, G = water.G * wash, B = water.B * wash };
                    // Lines that follow the shore, as old maps draw water.
                    float from = sea ? shore : bankPx * metre;
                    from += (MapNoise.At(x * .18f, z * .18f) - .5f) * 1.2f;
                    float rings = 0f;
                    for (int k = 0; k < (sea ? 3 : 2); k++)
                    {
                        float at = sea ? k == 0 ? 2.6f : k == 1 ? 6f : 10.5f : k == 0 ? 2.2f : 4.8f;
                        float a = Clamp01(1.1f - Math.Abs(from - at) * Scale) * (.55f - k * .16f);
                        if (MapNoise.At(x * .12f + k * 31f, z * .12f) > .3f) rings = Math.Max(rings, a);
                    }
                    water = Ink.Mix(water, MapColours.Shore, rings);
                    ink = Ink.Mix(ink, water, inWater);
                }
                float edge = Clamp01(1.45f - Math.Abs(bankPx)) * (bank > .021f || Math.Abs(wet) < .1f ? 1f : 0f);
                if (edge > 0f) ink = Ink.Mix(ink, MapColours.Shore, edge * .9f);

                float grain = Grain(px, py);
                float seen = SeenAt(x, z);
                if (seen < 1f)
                {
                    // Not been there: only a faint pencil drawing on the paper.
                    float pencil = Math.Max(edge * .6f, line * .5f);
                    float woodsLine = Clamp01(1f - Math.Abs(woods - .22f) * 22f);
                    pencil = Math.Max(pencil, woodsLine * .4f);
                    if (woods > .3f)
                    {
                        float across = (x - z) * .22f;
                        if (Math.Abs(across - (float)Math.Floor(across) - .5f) / .22f * Scale < .8f && MapNoise.At(x * .2f, z * .2f) > .45f)
                            pencil = Math.Max(pencil, .22f);
                    }
                    Ink blank = Ink.Mix(MapColours.Paper, MapColours.Pencil, pencil * (.6f + .8f * MapNoise.Cell(px, py + 7)));
                    ink = Ink.Mix(blank, ink, seen);
                }
                ground.Set(px, py, ink.R * grain, ink.G * grain, ink.B * grain);
            }
            PaintMarks();
            PaintBorder();
            Folds(ground);
        }

        private static float Grain(int px, int py) =>
            1f + (MapNoise.Cell(px, py) - .5f) * .05f + (MapNoise.At(px * .31f, py * .31f) - .5f) * .045f
               + (MapNoise.At(px * .012f + 50f, py * .012f) - .5f) * .055f;

        /// <summary>Small painted marks: trees in deep woods, tufts in meadows, placed trees and rocks.</summary>
        private void PaintMarks()
        {
            float ax, az, bx, bz;
            ToWorld(ground.ClipX0, ground.ClipY1, out ax, out az);
            ToWorld(ground.ClipX1, ground.ClipY0, out bx, out bz);
            const float reach = 12f;

            // Row by row from the north, so that a nearer tree stands before a farther one.
            // On a map of a big world the trees stand further apart, or the woods turn black.
            float gap = Scale >= .8f ? 5.6f : 8f / Scale;
            for (int j = (int)Math.Floor((bz + reach) / gap); j >= (int)Math.Floor((az - reach) / gap); j--)
            for (int i = (int)Math.Floor((ax - reach) / gap); i <= (int)Math.Floor((bx + reach) / gap); i++)
            {
                float x = (i + .15f + .7f * MapNoise.Cell(i + 300, j + 300) + ((j & 1) == 0 ? 0f : .5f)) * gap;
                float z = (j + .15f + .7f * MapNoise.Cell(i + 700, j + 100)) * gap;
                float under = Field.Of(Field.Wet, x, z);
                if (under > -.25f)
                {
                    // A few small waves out on open water.
                    if ((i & 3) == 0 && (j & 3) == 0 && MapNoise.Cell(i + 9, j + 61) > .55f && Field.Of(Field.Shore, x, z) > 16f)
                    {
                        ToPixel(x, z, out float wx, out float wy);
                        float s = 4.5f * Math.Max(.6f, Unit), a = .5f * SeenAt(x, z);
                        for (int k = -2; k < 2; k++)
                            ground.Line(wx + k * s, wy - (float)Math.Sin(k * Math.PI / 2) * s * .35f,
                                wx + (k + 1) * s, wy - (float)Math.Sin((k + 1) * Math.PI / 2) * s * .35f, 1.1f, MapColours.Shore, a);
                    }
                    continue;
                }
                float woods = Field.Of(Field.Woods, x, z);
                if (woods > .68f && MapNoise.At(x * .055f, z * .055f) > .34f)
                {
                    ToPixel(x, z, out float px, out float py);
                    Tree(ground, px, py, Math.Max(6f, 4.6f * Scale) * (.75f + .5f * MapNoise.Cell(i, j)), SeenAt(x, z));
                }
                else if (woods < .12f && Field.Of(Field.Meadow, x, z) < .3f && Field.Of(Field.Sand, x, z) < .1f
                         && MapNoise.Cell(i + 11, j + 7) > .8f && MapNoise.At(x * .045f + 30f, z * .045f) > .5f)
                {
                    ToPixel(x, z, out float px, out float py);
                    float s = Math.Max(1.6f, .8f * Scale), a = .45f * SeenAt(x, z);
                    ground.Line(px - s, py - s, px, py, 1f, MapColours.RockLine, a);
                    ground.Line(px + s, py - s, px, py, 1f, MapColours.RockLine, a);
                }
                else if (woods < .15f && Field.Of(Field.Meadow, x, z) > .4f && MapNoise.Cell(i + 40, j + 90) > .45f)
                {
                    ToPixel(x, z, out float px, out float py);
                    float s = Math.Max(2f, 1.1f * Scale), a = .6f * SeenAt(x, z);
                    ground.Line(px - s, py - s * .7f, px - s * .2f, py, 1f, MapColours.TreeLight, a);
                    ground.Line(px, py - s, px, py, 1f, MapColours.TreeLight, a);
                    ground.Line(px + s, py - s * .7f, px + s * .2f, py, 1f, MapColours.TreeLight, a);
                    if (MapNoise.Cell(i, j + 33) > .6f) ground.Dot(px + s * 1.6f, py - s, 1.3f, MapColours.Rust, a);
                }
            }

            foreach (Thing t in World.Things)
            {
                if (t.Kind == ThingKind.Lighthouse && Field.Of(Field.Wet, t.X, t.Z) > 0f) Skerry(t);
                if (t.X < ax - reach || t.X > bx + reach || t.Z < az - reach || t.Z > bz + reach) continue;
                float seen = SeenAt(t.X, t.Z);
                ToPixel(t.X, t.Z, out float px, out float py);
                if (t.Kind == ThingKind.Tree) Tree(ground, px, py, Math.Max(8f, 6f * Scale * Math.Min(1.6f, t.Size)), seen);
                else if (t.Kind == ThingKind.Rock || t.Kind == ThingKind.Boulder || t.Kind == ThingKind.SeaStack)
                {
                    float s = Math.Max(3f, Math.Min(12f, 2f * Scale * t.Size));
                    float[] shape = { px - s, py + s * .5f, px - s * .5f, py - s * .5f, px + s * .2f, py - s * .8f, px + s, py + s * .5f };
                    ground.Fill(shape, MapColours.Rock, seen);
                    ground.Outline(shape, 1.1f, MapColours.RockLine, .85f * seen);
                }
            }
        }

        /// <summary>The rock a lighthouse stands on out in the water.</summary>
        private void Skerry(in Thing t)
        {
            ToPixel(t.X, t.Z, out float px, out float py);
            float r = Things.RockRadius * Scale * 1.05f, seen = SeenAt(t.X, t.Z);
            var shape = new float[28];
            for (int k = 0; k < 14; k++)
            {
                double a = k * Math.PI / 7;
                float wob = r * (.8f + .45f * MapNoise.Cell(k + 17, (int)t.X + 400));
                shape[k * 2] = px + (float)Math.Cos(a) * wob;
                shape[k * 2 + 1] = py + (float)Math.Sin(a) * wob * .85f + r * .2f;
            }
            ground.Fill(shape, MapColours.Rock, seen);
            ground.Outline(shape, 1.4f, MapColours.Shore, .9f * seen);
        }

        private static void Tree(Raster on, float px, float py, float s, float seen)
        {
            if (seen <= 0f) return;
            float w = s * .34f;
            float[] shape = { px, py - s * .65f, px + w, py + s * .2f, px + w * .25f, py + s * .12f, px - w * .25f, py + s * .12f, px - w, py + s * .2f };
            on.Line(px, py, px, py + s * .38f, Math.Max(1f, s * .09f), MapColours.Tree, .8f * seen);
            on.Fill(shape, MapColours.Tree, .82f * seen);
            float[] lit = { px, py - s * .65f, px - w, py + s * .2f, px - w * .2f, py + s * .1f };
            on.Fill(lit, MapColours.TreeLight, .75f * seen);
        }
    }
}
