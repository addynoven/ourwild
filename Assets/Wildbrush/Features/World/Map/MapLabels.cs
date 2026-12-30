using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// How a label is to be set: Title and Water and River in Fraunces light (the last two italic),
    /// Land in Figtree semibold, the small words of the sheet in Figtree.
    /// </summary>
    public enum LabelKind
    {
        Title,
        Subtitle,
        Water,
        River,
        Land,
        Note
    }

    public sealed class MapLabel
    {
        public string Text;
        /// <summary>The middle of the words (their left end if <see cref="Left"/>), in pixels of the sheet.</summary>
        public float X, Y;
        /// <summary>Degrees, clockwise as seen on the sheet.</summary>
        public float Angle;
        /// <summary>The type's size in pixels, and the space between letters as a share of it.</summary>
        public float Size, Tracking;
        public LabelKind Kind;
        /// <summary>For a river: the line its letters follow, x, y pairs in pixels, left to right.</summary>
        public float[] Path;
        /// <summary>Set in capitals (small capitals if the font has them).</summary>
        public bool Caps;
        public bool Left;
        /// <summary>Which of the world's names these words are; -1 for the sheet's own words.</summary>
        public int Name = -1;
        /// <summary>A typed name of a place not yet seen: draw it in pencil.</summary>
        public bool Faint;

        /// <summary>A generous guess at the words' width, without the fonts.</summary>
        public float Width => Text.Length * Size * ((Caps ? .66f : .5f) + Tracking);
    }

    public sealed partial class MapPainter
    {
        private struct Round
        {
            public float X, Y, R;
        }

        private static readonly PlaceKind[] Order =
        {
            PlaceKind.Sea, PlaceKind.Lake, PlaceKind.Bay, PlaceKind.River, PlaceKind.Wood, PlaceKind.Island, PlaceKind.Hill,
            PlaceKind.Cape, PlaceKind.Pond, PlaceKind.Meadow
        };

        /// <summary>Lay the words out again (after names were changed by hand, say).</summary>
        public void LayOut()
        {
            // The legend's and scale's words belong to the drawing and stay.
            Labels.RemoveAll(l => l.Kind != LabelKind.Note);
            var taken = new List<Round>();
            foreach (MapSign s in Signs) taken.Add(new Round { X = s.X, Y = s.Y, R = s.Size * .55f });
            // Names keep off the footpaths too, where they can.
            foreach (float[] path in paths)
                for (int i = 0; i < path.Length; i += 4)
                {
                    ToPixel(path[i], path[i + 1], out float x, out float y);
                    taken.Add(new Round { X = x, Y = y, R = 1f });
                }
            SheetWords();

            Feature[] places = PlaceNames.Match(Names, features);
            var order = new List<int>();
            for (int i = 0; i < Names.Count; i++)
                if (Names[i].Kind != PlaceKind.Land)
                    order.Add(i);
            // Typed names first, then by kind, then the larger.
            order.Sort((a, b) =>
            {
                if (Names[a].Own != Names[b].Own) return Names[a].Own ? -1 : 1;
                int ka = Array.IndexOf(Order, Names[a].Kind), kb = Array.IndexOf(Order, Names[b].Kind);
                if (ka != kb) return ka.CompareTo(kb);
                float aa = places[a]?.Area ?? 0f, ab = places[b]?.Area ?? 0f;
                return aa != ab ? ab.CompareTo(aa) : a.CompareTo(b);
            });

            var ofKind = new int[WorldData.PlaceKinds];
            int most = Options.Handheld ? 10 : (int)(20 * Math.Min(1.25f, Math.Max(.4f, Unit))), placed = 0;
            foreach (int i in order)
            {
                PlaceName name = Names[i];
                int kind = (int)name.Kind;
                int cap = name.Kind == PlaceKind.Lake || name.Kind == PlaceKind.Wood ? 6 : name.Kind == PlaceKind.Sea ? 2 : name.Kind == PlaceKind.Hill || name.Kind == PlaceKind.Pond ? 4 : 3;
                if (!name.Own && (placed >= most || ofKind[kind] >= cap)) continue;
                if (!Place(name, places[i], taken)) continue;
                Labels[Labels.Count - 1].Name = i;
                ofKind[kind]++;
                placed++;
            }
        }

        private void SheetWords()
        {
            if (!Options.Frame) return;
            float w = Width, u = w / 1024f;
            foreach (PlaceName n in Names)
                if (n.Kind == PlaceKind.Land)
                    Labels.Add(new MapLabel { Name = Names.IndexOf(n), Text = n.Text, X = MapX + MapSide * .5f, Y = 33f * u, Size = 46f * u * Options.Lettering, Tracking = .04f, Kind = LabelKind.Title });
            Labels.Add(new MapLabel { Text = World.Untouched ? "found by chance, walked on foot" : "painted by hand, walked on foot", X = MapX + MapSide * .5f, Y = 79f * u, Size = Readable(13f * u * Options.Lettering) * (Options.Handheld ? .8f : 1f), Tracking = .22f, Kind = LabelKind.Subtitle, Caps = true });
        }

        /// <summary>The compass letters, the legend's words and the scale's: they follow every change of the drawing.</summary>
        private void SheetNotes(List<int> legend)
        {
            Labels.RemoveAll(l => l.Kind == LabelKind.Note);
            if (!Options.Frame) return;
            float w = Width, u = w / 1024f;
            float cx = w * CompassAcross, cy = MapY + 62f * u;
            foreach ((string letter, float dx, float dy) in new[] { ("N", 0f, -53f), ("E", 53f, 0f), ("S", 0f, 53f), ("W", -53f, 0f) })
                Labels.Add(new MapLabel { Text = letter, X = cx + dx * u, Y = cy + dy * u, Size = Readable(13f * u * Options.Lettering), Kind = LabelKind.Note });
            for (int row = 0; row < legend.Count; row++)
                Labels.Add(new MapLabel { Text = Legend[legend[row]], X = w * LegendLeft + 32f * u, Y = w * (LegendTop + LegendRow * row), Size = Readable(12.5f * u * Options.Lettering), Kind = LabelKind.Note, Left = true });

            float bar = ScaleBar(out string words);
            Labels.Add(new MapLabel { Text = words, X = MapX + 4f * u + bar + 14f * u, Y = MapY + MapSide + 17f * u, Size = Readable(13f * u * Options.Lettering), Kind = LabelKind.Note, Left = true });
        }

        private bool Place(in PlaceName name, Feature place, List<Round> taken)
        {
            float x = place?.X ?? name.X, z = place?.Z ?? name.Z;
            bool faint = SeenAt(x, z) < .5f;
            // Where one has not been there is nothing to call by name, unless the player did.
            if (faint && !name.Own) return false;

            float u = Math.Max(.7f, Unit) * Options.Lettering;
            var label = new MapLabel { Text = name.Text, Kind = LabelKind.Land, Caps = true, Tracking = .14f, Faint = faint };
            switch (name.Kind)
            {
                case PlaceKind.Sea:
                    Watery(label, 30f * u);
                    label.Tracking = .32f;
                    break;
                case PlaceKind.Lake: Watery(label, 20f * u); break;
                case PlaceKind.Bay: Watery(label, 19f * u); break;
                case PlaceKind.Pond: Watery(label, 14.5f * u); break;
                case PlaceKind.River:
                    Watery(label, 16f * u);
                    label.Kind = LabelKind.River;
                    break;
                case PlaceKind.Wood: label.Size = 13.5f * u; break;
                case PlaceKind.Hill: label.Size = 11.5f * u; break;
                default: label.Size = 12f * u; break;
            }
            label.Size = Readable(label.Size);

            if (name.Kind == PlaceKind.Sea || name.Kind == PlaceKind.Bay) return OnOpenWater(label, name, place, x, z, taken);
            if (name.Kind == PlaceKind.Lake || name.Kind == PlaceKind.Pond) return InOrBeside(label, name, place, x, z, taken);
            if (name.Kind != PlaceKind.River) return OnOneGround(label, name, place, x, z, taken);

            if (place?.Spine != null) return Along(label, place, taken);
            label.Kind = LabelKind.Water;
            return InOrBeside(label, name, place, x, z, taken);
        }

        /// <summary>How much of the box round the words is water, 0 to 1.</summary>
        private float WaterUnder(MapLabel label)
        {
            double turn = label.Angle * Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), width = label.Width;
            int columns = Math.Max(3, (int)Math.Ceiling(width / (label.Size * .5f)) + 1), wet = 0;
            for (int i = 0; i < columns; i++)
            for (int row = -1; row <= 1; row++)
            {
                float a = (i / (float)(columns - 1) - .5f) * width, b = row * label.Size * .5f;
                ToWorld(label.X + cos * a - sin * b, label.Y + sin * a + cos * b, out float x, out float z);
                if (MapField.At(Field.Wet, x, z) > 0f) wet++;
            }
            return wet / (columns * 3f);
        }

        /// <summary>
        /// The sea's and a bay's names lie wholly on water: as near the place as there is room, smaller or
        /// upright if it must be.
        /// </summary>
        private bool OnOpenWater(MapLabel label, in PlaceName name, Feature place, float x, float z, List<Round> taken)
        {
            ToPixel(x, z, out float px, out float py);
            float size = label.Size, tracking = label.Tracking;
            bool sea = name.Kind == PlaceKind.Sea;
            // The sea may be named anywhere on it; a bay only close by.
            float farthest = sea ? MapSide * 2f : 130f * Math.Max(.7f, Unit);
            float grid = 14f * Math.Max(.5f, Unit);
            foreach ((float scale, float spread, float turn) in new[]
            {
                (1f, 1f, 0f), (.82f, .6f, 0f), (1f, 1f, -90f), (.82f, .6f, 90f), (.66f, .25f, 0f), (.66f, .25f, -90f)
            })
            {
                label.Size = Readable(size * scale);
                label.Tracking = tracking * spread;
                label.Angle = turn;
                var tries = new List<(float far, float x, float y)>();
                for (float sy = MapY + grid; sy < MapY + MapSide; sy += grid)
                for (float sx = MapX + grid; sx < MapX + MapSide; sx += grid)
                {
                    float far = (float)Math.Sqrt((sx - px) * (sx - px) + (sy - py) * (sy - py));
                    if (far > farthest) continue;
                    // The sea's name reads best along the foot or the head of the sheet.
                    if (sea) far = -Math.Abs(sy - (MapY + MapSide * .5f)) + Math.Abs(sx - (MapX + MapSide * .5f)) * .5f;
                    tries.Add((far, sx, sy));
                }
                tries.Sort((a, b) => a.far != b.far ? a.far.CompareTo(b.far) : a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
                foreach ((float _, float sx, float sy) in tries)
                {
                    label.X = sx;
                    label.Y = sy;
                    if (WaterUnder(label) >= 1f && Take(label, taken)) return true;
                }
            }
            if (!name.Own) return false;
            // A typed name is never left out.
            label.Size = size;
            label.Tracking = tracking;
            label.Angle = 0f;
            return OnOneGround(label, name, place, x, z, taken);
        }

        /// <summary>A lake's or pond's name: on its water if it fits there, else on the land close beside it.</summary>
        private bool InOrBeside(MapLabel label, in PlaceName name, Feature place, float x, float z, List<Round> taken)
        {
            ToPixel(x, z, out float px, out float py);
            float left = px, right = px, top = py, foot = py;
            if (place != null)
            {
                foreach (int c in place.Cells)
                {
                    place.Grid.Middle(c, out float wx, out float wz);
                    ToPixel(wx, wz, out float sx, out float sy);
                    left = Math.Min(left, sx);
                    right = Math.Max(right, sx);
                    top = Math.Min(top, sy);
                    foot = Math.Max(foot, sy);
                }
                float turn = -place.Angle * 180f / (float)Math.PI;
                label.Angle = Math.Abs(turn) <= 35f ? turn : 0f;
            }
            float size = label.Size, line = size * 1.25f;
            foreach (float scale in new[] { 1f, .85f })
            {
                label.Size = Readable(size * scale);
                foreach (float dy in new[] { 0f, -.8f, .8f, -1.6f, 1.6f })
                foreach (float dx in new[] { 0f, -.15f, .15f, -.3f, .3f })
                {
                    label.X = px + dx * label.Width;
                    label.Y = py + dy * line;
                    if (WaterUnder(label) >= 1f && Take(label, taken)) return true;
                }
            }
            label.Size = size;
            label.Angle = 0f;
            float half = label.Width * .5f, cx = (left + right) * .5f, cy = (top + foot) * .5f;
            foreach (float gap in new[] { .15f, .6f, 1.2f, 2f })
            {
                float g = gap * line;
                foreach ((float sx, float sy) in new[]
                {
                    (cx, foot + g + line * .5f), (cx, top - g - line * .5f), (right + g + half, cy), (left - g - half, cy),
                    (right + g + half * .5f, foot + g), (left - g - half * .5f, foot + g),
                    (right + g + half * .5f, top - g), (left - g - half * .5f, top - g)
                })
                {
                    // Near the sheet's edge the words slide along to stay on it.
                    label.X = Math.Max(MapX + half + Inset + 2f, Math.Min(MapX + MapSide - half - Inset - 2f, sx));
                    label.Y = sy;
                    if (WaterUnder(label) <= 0f && Take(label, taken)) return true;
                }
            }
            if (!name.Own) return false;
            label.X = Math.Max(MapX + half + Inset + 2f, Math.Min(MapX + MapSide - half - Inset - 2f, px));
            label.Y = py;
            return Take(label, taken);
        }

        private const int OpenGround = 0, WoodGround = 1, WaterGround = 2;

        /// <summary>
        /// The share of the words that does not lie on one kind of ground: 0 is all on woods, all on open
        /// ground or all on water. For a wood's, meadow's or sea's own name, <paramref name="own"/> says
        /// whether it lies on that very place.
        /// </summary>
        private float Straddles(MapLabel label, Feature place, bool dry, out bool own)
        {
            double turn = label.Angle * Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), width = label.Width;
            int columns = Math.Max(3, (int)Math.Ceiling(width / (label.Size * .7f)) + 1), on = 0;
            int open = 0, woods = 0, water = 0;
            for (int i = 0; i < columns; i++)
            for (int row = -1; row <= 1; row += 2)
            {
                float a = (i / (float)(columns - 1) - .5f) * width, b = row * label.Size * .4f;
                ToWorld(label.X + cos * a - sin * b, label.Y + sin * a + cos * b, out float x, out float z);
                int ground = MapField.At(Field.Wet, x, z) > 0f ? WaterGround
                    : MapField.At(Field.Woods, x, z) > .22f ? WoodGround : OpenGround;
                if (ground == OpenGround) open++;
                else if (ground == WoodGround) woods++;
                else water++;
                if (place != null && place.Has(x, z)) on++;
            }
            int all = columns * 2;
            own = on >= all * .9f;
            float off = 1f - Math.Max(open, Math.Max(woods, water)) / (float)all;
            // The name of something on land does not swim.
            return dry ? Math.Max(off, water / (float)all) : off;
        }

        /// <summary>
        /// Where a name lies wholly on one ground: inside its place if there is room (along it if the
        /// place is long and narrow), else beside it.
        /// </summary>
        private bool OnOneGround(MapLabel label, in PlaceName name, Feature place, float x, float z, List<Round> taken)
        {
            bool area = place != null && (name.Kind == PlaceKind.Wood || name.Kind == PlaceKind.Meadow || name.Kind == PlaceKind.Sea);
            ToPixel(x, z, out float px, out float py);
            float line = label.Size * 1.25f, width = label.Width;
            var spots = new List<(float x, float y)>();
            foreach (float dy in new[] { 0f, -1f, 1f, -2f, 2f, -3f, 3f })
            foreach (float dx in new[] { 0f, -.3f, .3f, -.6f, .6f })
                spots.Add((px + dx * width, py + dy * line));
            float nearX = px, nearY = py;
            if (area)
            {
                var cells = new List<int>(place.Cells);
                cells.Sort();
                float sumX = 0f, sumY = 0f;
                var inView = new List<(float x, float y)>();
                foreach (int c in cells)
                {
                    place.Grid.Middle(c, out float wx, out float wz);
                    ToPixel(wx, wz, out float sx, out float sy);
                    if (sx < MapX || sy < MapY || sx > MapX + MapSide || sy > MapY + MapSide) continue;
                    inView.Add((sx, sy));
                    sumX += sx;
                    sumY += sy;
                }
                for (int i = 0; i < inView.Count; i += Math.Max(1, inView.Count / 160)) spots.Add(inView[i]);
                // A place partly off the sheet is named in the middle of what shows.
                if (inView.Count > 0 && (name.Kind == PlaceKind.Sea || px < MapX || py < MapY || px > MapX + MapSide || py > MapY + MapSide))
                {
                    nearX = sumX / inView.Count;
                    nearY = sumY / inView.Count;
                }
            }

            var turns = new List<float> { 0f };
            if (area && name.Kind != PlaceKind.Sea)
            {
                float along = -place.Angle * 180f / (float)Math.PI;
                while (along > 90f) along -= 180f;
                while (along < -90f) along += 180f;
                if (along > 65f) along -= 180f; // upright words read upwards
                if (Math.Abs(along) > 20f) turns.Add(along);
            }

            var tries = new List<(float cost, float x, float y, float turn)>();
            foreach (float turn in turns)
            foreach ((float sx, float sy) in spots)
            {
                label.X = sx;
                label.Y = sy;
                label.Angle = turn;
                bool dry = name.Kind == PlaceKind.Wood || name.Kind == PlaceKind.Meadow || name.Kind == PlaceKind.Hill;
                float off = Straddles(label, place, dry, out bool own);
                float far = (float)Math.Sqrt((sx - nearX) * (sx - nearX) + (sy - nearY) * (sy - nearY)) / Math.Max(.5f, Unit);
                // Beside its wood or meadow a name must still be near it.
                if (area && !own && far > 90f) continue;
                float cost = (off > .06f ? 2000f + off * 1000f : 0f) + (area && !own ? 120f : 0f) + (turn != 0f ? 45f : 0f) + far * .4f;
                tries.Add((cost, sx, sy, turn));
            }
            tries.Sort((a, b) => a.cost.CompareTo(b.cost));
            foreach ((float cost, float sx, float sy, float turn) in tries)
            {
                // Better left out than lying across two grounds, unless the player typed it.
                if (cost >= 2000f + 250f && !name.Own) return false;
                label.X = sx;
                label.Y = sy;
                label.Angle = turn;
                if (Take(label, taken)) return true;
            }
            return false;
        }

        private static void Watery(MapLabel label, float size)
        {
            label.Kind = LabelKind.Water;
            label.Caps = false;
            label.Tracking = .03f;
            label.Size = size;
        }

        /// <summary>A river's name runs beside it, bending gently with it, where it runs straightest.</summary>
        private bool Along(MapLabel label, Feature place, List<Round> taken)
        {
            int n = place.Spine.Length / 2;
            var line = new float[n * 2];
            for (int i = 0; i < n; i++) ToPixel(place.Spine[i * 2], place.Spine[i * 2 + 1], out line[i * 2], out line[i * 2 + 1]);
            // Smoothed over a few letters: each one turning with every wiggle would be unreadable.
            var soft = new float[n * 2];
            int span = Math.Max(2, (int)(label.Size * 2.2f / Math.Max(1f, 2f * Scale)));
            for (int i = 0; i < n; i++)
            {
                int reach = Math.Min(span, Math.Min(i, n - 1 - i));
                for (int k = i - reach; k <= i + reach; k++)
                {
                    soft[i * 2] += line[k * 2] / (2 * reach + 1);
                    soft[i * 2 + 1] += line[k * 2 + 1] / (2 * reach + 1);
                }
            }
            var along = new float[n];
            for (int i = 1; i < n; i++)
            {
                float dx = soft[i * 2] - soft[i * 2 - 2], dy = soft[i * 2 + 1] - soft[i * 2 - 1];
                along[i] = along[i - 1] + (float)Math.Sqrt(dx * dx + dy * dy);
            }
            float want = label.Width;
            if (along[n - 1] < want) return false;

            var tries = new List<(float bend, int first, int last)>();
            for (int first = 0; first < n; first += 2)
            {
                int last = first;
                while (last < n - 1 && along[last] - along[first] < want) last++;
                if (along[last] - along[first] < want) break;
                float cx = soft[last * 2] - soft[first * 2], cy = soft[last * 2 + 1] - soft[first * 2 + 1];
                float chord = Math.Max(1f, (float)Math.Sqrt(cx * cx + cy * cy)), bend = 0f;
                for (int i = first; i <= last; i++)
                    bend = Math.Max(bend, Math.Abs((soft[i * 2] - soft[first * 2]) * cy - (soft[i * 2 + 1] - soft[first * 2 + 1]) * cx) / chord);
                // Better near the middle of the river than at an end.
                bend += Math.Abs((along[first] + along[last]) * .5f - along[n - 1] * .5f) * .03f;
                tries.Add((bend, first, last));
            }
            tries.Sort((a, b) => a.bend != b.bend ? a.bend.CompareTo(b.bend) : a.first.CompareTo(b.first));
            foreach ((float bend, int first, int last) in tries)
            {
                if (bend > label.Size * 2.5f) break;
                float ex = soft[last * 2] - soft[first * 2], ey = soft[last * 2 + 1] - soft[first * 2 + 1];
                // Read from the left; a river running up the sheet is read upwards.
                bool turn = Math.Abs(ex) > Math.Abs(ey) * .35f ? ex < 0f : ey > 0f;
                var path = new float[(last - first + 1) * 2];
                for (int k = 0; k <= last - first; k++)
                {
                    int i = turn ? last - k : first + k;
                    float dx = turn ? -ex : ex, dy = turn ? -ey : ey;
                    float length = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy)), off = label.Size * 1.05f + 3f * Scale;
                    path[k * 2] = soft[i * 2] + dy / length * off;
                    path[k * 2 + 1] = soft[i * 2 + 1] - dx / length * off;
                }
                label.Path = path;
                label.X = path[path.Length / 4 * 2];
                label.Y = path[path.Length / 4 * 2 + 1];
                label.Angle = (float)(Math.Atan2(path[path.Length - 1] - path[1], path[path.Length - 2] - path[0]) * 180 / Math.PI);
                if (Take(label, taken)) return true;
            }
            return false;
        }

        /// <summary>Put the label down if it lies on the drawing and on nothing else.</summary>
        private bool Take(MapLabel label, List<Round> taken)
        {
            var mine = new List<Round>();
            float r = label.Size * .62f, width = label.Width;
            if (label.Path != null)
                for (int i = 0; i < label.Path.Length; i += 2)
                    mine.Add(new Round { X = label.Path[i], Y = label.Path[i + 1], R = r });
            else
            {
                double turn = label.Angle * Math.PI / 180;
                float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                int count = Math.Max(2, (int)Math.Ceiling((width - 2f * r) / r) + 1);
                for (int i = 0; i < count; i++)
                {
                    float at = (i / (float)(count - 1) - .5f) * Math.Max(0f, width - 2f * r);
                    mine.Add(new Round { X = label.X + cos * at, Y = label.Y + sin * at, R = r });
                }
            }
            foreach (Round a in mine)
            {
                if (a.X - a.R < MapX + Inset || a.X + a.R > MapX + MapSide - Inset || a.Y - a.R < MapY + Inset || a.Y + a.R > MapY + MapSide - Inset) return false;
                foreach (Round b in taken)
                {
                    float dx = a.X - b.X, dy = a.Y - b.Y, near = b.R <= 1f ? a.R * .7f : a.R + b.R + label.Size * .5f;
                    if (dx * dx + dy * dy < near * near) return false;
                }
            }
            taken.AddRange(mine);
            Labels.Add(label);
            return true;
        }
    }
}
