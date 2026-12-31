using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>A place in the world large enough for a map.</summary>
    public sealed class Feature
    {
        public PlaceKind Kind;
        /// <summary>Square metres.</summary>
        public float Area;
        /// <summary>A point well inside it, where a name goes.</summary>
        public float X, Z;
        /// <summary>The way it is longest, in radians from east towards north, and how long, in metres.</summary>
        public float Angle, Length;
        /// <summary>A river's middle line, as x, z pairs from end to end; else null.</summary>
        public float[] Spine;
        /// <summary>Too small to be given a name, but a place that has one keeps it.</summary>
        public bool Small;
        internal HashSet<int> Cells;
        /// <summary>The grid its cells are numbered in.</summary>
        internal PlaceNames Grid;

        public bool Has(float x, float z) => Cells.Contains(Grid.CellAt(x, z));
    }

    /// <summary>
    /// Finds lakes, ponds, rivers, woods, hilltops, meadows, bays, islands and capes and names them.
    /// A name stays for as long as its place does; a typed name stays for good.
    /// </summary>
    public sealed class PlaceNames
    {
        /// <summary>Metres a square is wide, its area, and half the width of all of them.</summary>
        private readonly float Step, CellArea, Half;
        /// <summary>Squares each way: two of the field's cells make one.</summary>
        private readonly int W;

        private PlaceNames(MapField field)
        {
            W = field.N / 2;
            Step = 2f * field.Cell;
            CellArea = Step * Step;
            Half = W * Step * .5f;
        }
        private const float LeastLake = 700f;

        internal int CellAt(float x, float z)
        {
            int ix = (int)Math.Floor((x + Half) / Step), iz = (int)Math.Floor((z + Half) / Step);
            return ix < 0 || iz < 0 || ix >= W || iz >= W ? -1 : iz * W + ix;
        }

        internal void Middle(int cell, out float x, out float z)
        {
            x = X(cell);
            z = Z(cell);
        }

        private float X(int cell) => (cell % W + .5f) * Step - Half;
        private float Z(int cell) => (cell / W + .5f) * Step - Half;

        private static bool SameGroup(PlaceKind a, PlaceKind b)
        {
            bool Water(PlaceKind k) => k == PlaceKind.Lake || k == PlaceKind.Pond || k == PlaceKind.River;
            return a == b || Water(a) && Water(b);
        }

        /// <summary>
        /// Bring the world's names up to date: new places get one, places that are gone lose theirs
        /// (unless typed). True if anything changed. The world's own name is the entry of kind World.
        /// </summary>
        public static bool Refresh(MapField field, List<PlaceName> names) => Refresh(field, names, Find(field));

        public static bool Refresh(MapField field, List<PlaceName> names, List<Feature> features)
        {
            int seed = field.World.Seed;
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PlaceName n in names) used.Add(n.Text);
            bool changed = false;
            if (!names.Exists(n => n.Kind == PlaceKind.Land))
            {
                names.Insert(0, new PlaceName { Kind = PlaceKind.Land, Text = Pick(PlaceKind.Land, seed, 0f, 0f, used) });
                changed = true;
            }

            Feature[] claimed = Match(names, features);
            var taken = new HashSet<Feature>();
            foreach (Feature f in claimed)
                if (f != null)
                    taken.Add(f);
            var keep = new List<PlaceName>();
            for (int i = 0; i < names.Count; i++)
            {
                PlaceName n = names[i];
                Feature f = claimed[i];
                if (!n.Own && n.Kind != PlaceKind.Land && NameLists.Of(n.Kind) != null)
                {
                    if (f == null)
                    {
                        changed = true;
                        continue;
                    }
                    if (n.Kind != f.Kind || !f.Has(n.X, n.Z))
                    {
                        n.Kind = f.Kind;
                        if (!f.Has(n.X, n.Z))
                        {
                            n.X = f.X;
                            n.Z = f.Z;
                        }
                        changed = true;
                    }
                }
                keep.Add(n);
            }
            names.Clear();
            names.AddRange(keep);

            foreach (Feature f in features)
            {
                if (f.Small || taken.Contains(f) || names.Count >= WorldData.MostNames) continue;
                names.Add(new PlaceName { Kind = f.Kind, X = f.X, Z = f.Z, Text = Pick(f.Kind, seed, f.X, f.Z, used) });
                changed = true;
            }
            return changed;
        }

        /// <summary>Which place each name belongs to; null for none. Typed names choose first, then the oldest.</summary>
        public static Feature[] Match(List<PlaceName> names, List<Feature> features)
        {
            var claimed = new Feature[names.Count];
            var taken = new HashSet<Feature>();
            // Own first; then those whose point is inside their place; then those whose place moved a little.
            for (int pass = 0; pass < 3; pass++)
            for (int i = 0; i < names.Count; i++)
            {
                PlaceName n = names[i];
                if (n.Kind == PlaceKind.Land || claimed[i] != null || (pass == 0) != n.Own && pass < 2) continue;
                Feature best = null;
                float score = float.MaxValue;
                foreach (Feature f in features)
                {
                    if (taken.Contains(f) || !SameGroup(n.Kind, f.Kind)) continue;
                    float s;
                    if (f.Has(n.X, n.Z)) s = (f.Kind == n.Kind ? 0f : 1f) - f.Area * 1e-7f;
                    else if (pass < 2) continue;
                    else
                    {
                        s = float.MaxValue;
                        foreach (int c in f.Cells)
                        {
                            f.Grid.Middle(c, out float cx, out float cz);
                            float dx = cx - n.X, dz = cz - n.Z;
                            s = Math.Min(s, dx * dx + dz * dz);
                        }
                        if (s > 24f * 24f) continue;
                        s += 10f;
                    }
                    if (s >= score) continue;
                    score = s;
                    best = f;
                }
                if (best == null) continue;
                claimed[i] = best;
                taken.Add(best);
            }
            return claimed;
        }

        private static string Pick(PlaceKind kind, int seed, float x, float z, HashSet<string> used)
        {
            string[] list = NameLists.Of(kind);
            var start = (int)(Hash.Seeded(seed).Add("name").Add((int)kind).Add(Math.Floor(x / 8f)).Add(Math.Floor(z / 8f)).Value % (uint)list.Length);
            for (int round = 1; ; round++)
                for (int i = 0; i < list.Length; i++)
                {
                    string text = list[(start + i) % list.Length];
                    if (round > 1) text += " " + round;
                    if (used.Add(text)) return text;
                }
        }

        /// <summary>Every place in the world, the largest of each kind first.</summary>
        public static List<Feature> Find(MapField field)
        {
            var found = new List<Feature>();
            foreach (bool _ in Finding(field, found)) { }
            return found;
        }

        /// <summary><see cref="Find"/> a piece at a time, for a screen that may not stall.</summary>
        internal static IEnumerable<bool> Finding(MapField field, List<Feature> found)
        {
            var grid = new PlaceNames(field);
            foreach (bool step in grid.Search(field, found)) yield return step;
            foreach (Feature f in found) f.Grid = grid;
        }

        private IEnumerable<bool> Search(MapField field, List<Feature> found)
        {
            float walk = field.World.WalkRadius;
            var water = new bool[W * W];
            var sea = new bool[W * W];
            var woods = new bool[W * W];
            var meadow = new bool[W * W];
            var land = new bool[W * W];
            var height = new float[W * W];
            bool anySea = false, anyWater = false;
            for (int i = 0; i < water.Length; i++)
            {
                float x = X(i), z = Z(i), r = x * x + z * z;
                float wet = field.Of(field.Wet, x, z), shore = field.Of(field.Shore, x, z);
                sea[i] = shore > 0f && wet > 0f;
                water[i] = !sea[i] && wet > 0f && r < (walk + 15f) * (walk + 15f);
                land[i] = wet <= 0f;
                anySea |= sea[i];
                anyWater |= water[i] || sea[i];
                bool inside = r < (walk + 5f) * (walk + 5f);
                woods[i] = inside && land[i] && field.Of(field.Woods, x, z) > .45f;
                meadow[i] = inside && land[i] && field.Of(field.Meadow, x, z) > .45f;
                height[i] = field.Of(field.Smooth, x, z);
            }

            yield return false;
            if (anyWater) Waters(water, found);
            yield return false;
            Areas(woods, PlaceKind.Wood, 600f, found);
            Areas(meadow, PlaceKind.Meadow, 500f, found);
            yield return false;
            foreach (bool step in FarWoods(field, found)) yield return step;
            if (anySea) Areas(sea, PlaceKind.Sea, 4000f, found);
            yield return false;
            Hills(field, height, found);
            yield return false;
            if (anySea) Coasts(sea, land, found);
            yield return false;
            if (anyWater) Islands(land, found);

            found.Sort((a, b) => a.Kind != b.Kind ? a.Kind.CompareTo(b.Kind)
                : b.Area != a.Area ? b.Area.CompareTo(a.Area) : a.X.CompareTo(b.X));
        }

        /// <summary>The wooded hills past the walking ground, one wood to each quarter of the sky.</summary>
        private IEnumerable<bool> FarWoods(MapField field, List<Feature> found)
        {
            for (int quarter = 0; quarter < 4; quarter++)
            {
                var mask = new bool[W * W];
                for (int i = 0; i < mask.Length; i++)
                {
                    float x = X(i), z = Z(i), r = x * x + z * z;
                    if (r < (field.World.WalkRadius + 5f) * (field.World.WalkRadius + 5f)) continue;
                    // North, east, south, west.
                    int at = Math.Abs(z) >= Math.Abs(x) ? z > 0f ? 0 : 2 : x > 0f ? 1 : 3;
                    mask[i] = at == quarter && field.Of(field.Wet, x, z) <= 0f && field.Of(field.Woods, x, z) > .45f;
                }
                Areas(mask, PlaceKind.Wood, 1500f, found);
                yield return false;
            }
        }

        private IEnumerable<int> Around(int c)
        {
            int x = c % W, z = c / W;
            if (x > 0) yield return c - 1;
            if (x < W - 1) yield return c + 1;
            if (z > 0) yield return c - W;
            if (z < W - 1) yield return c + W;
        }

        private List<List<int>> Parts(bool[] mask)
        {
            var parts = new List<List<int>>();
            var seen = new bool[mask.Length];
            for (int i = 0; i < mask.Length; i++)
            {
                if (!mask[i] || seen[i]) continue;
                var part = new List<int> { i };
                seen[i] = true;
                for (int k = 0; k < part.Count; k++)
                    foreach (int n in Around(part[k]))
                        if (mask[n] && !seen[n])
                        {
                            seen[n] = true;
                            part.Add(n);
                        }
                parts.Add(part);
            }
            return parts;
        }

        /// <summary>Steps from each cell of the mask to the nearest cell outside it.</summary>
        private int[] Depths(bool[] mask)
        {
            var depth = new int[mask.Length];
            var queue = new Queue<int>();
            for (int i = 0; i < mask.Length; i++)
            {
                if (!mask[i]) continue;
                foreach (int n in Around(i))
                    if (!mask[n])
                    {
                        depth[i] = 1;
                        queue.Enqueue(i);
                        break;
                    }
            }
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                foreach (int n in Around(c))
                    if (mask[n] && depth[n] == 0)
                    {
                        depth[n] = depth[c] + 1;
                        queue.Enqueue(n);
                    }
            }
            return depth;
        }

        private Feature Shape(PlaceKind kind, List<int> part, int[] depth, float least)
        {
            var f = new Feature { Kind = kind, Area = part.Count * CellArea, Cells = new HashSet<int>(part), Small = part.Count * CellArea < least };
            double mx = 0, mz = 0;
            foreach (int c in part)
            {
                mx += X(c);
                mz += Z(c);
            }
            mx /= part.Count;
            mz /= part.Count;
            double xx = 0, zz = 0, xz = 0;
            float best = float.MinValue;
            foreach (int c in part)
            {
                double dx = X(c) - mx, dz = Z(c) - mz;
                xx += dx * dx;
                zz += dz * dz;
                xz += dx * dz;
                // Deep inside, and near the middle.
                float score = (depth == null ? 0f : depth[c] * Step) - (float)Math.Sqrt(dx * dx + dz * dz) * .5f;
                if (score <= best) continue;
                best = score;
                f.X = X(c);
                f.Z = Z(c);
            }
            f.Angle = (float)(.5 * Math.Atan2(2 * xz, xx - zz));
            double spread = (xx + zz + Math.Sqrt((xx - zz) * (xx - zz) + 4 * xz * xz)) / (2 * part.Count);
            f.Length = (float)(3.4 * Math.Sqrt(spread));
            return f;
        }

        private void Areas(bool[] mask, PlaceKind kind, float least, List<Feature> found)
        {
            int[] depth = Depths(mask);
            foreach (List<int> part in Parts(mask))
                if (part.Count * CellArea >= least * .5f)
                    found.Add(Shape(kind, part, depth, least));
        }

        /// <summary>Wide water is a lake or a pond, long thin water a river, and the two may join.</summary>
        private void Waters(bool[] water, List<Feature> found)
        {
            const int Wide = 5; // cells from the bank: a lake is at least this far across, each way
            int[] depth = Depths(water);
            foreach (List<int> whole in Parts(water))
            {
                if (whole.Count * CellArea < 25f) continue;
                var broad = new HashSet<int>();
                var edge = new List<int>();
                foreach (int c in whole)
                    if (depth[c] >= Wide && broad.Add(c))
                        edge.Add(c);
                for (int step = 1; step < Wide + 1; step++)
                {
                    var next = new List<int>();
                    foreach (int c in edge)
                        foreach (int n in Around(c))
                            if (water[n] && broad.Add(n))
                                next.Add(n);
                    edge = next;
                }

                var lakes = new bool[water.Length];
                var thin = new bool[water.Length];
                foreach (int c in whole) (broad.Contains(c) ? lakes : thin)[c] = true;
                var rivers = new List<Feature>();
                foreach (List<int> part in Parts(thin))
                {
                    if (part.Count < 12) continue;
                    float[] spine = Spine(part, depth, out float length);
                    if (length < 40f || length * length / (part.Count * CellArea) < 6f) continue;
                    Feature river = Shape(PlaceKind.River, part, depth, 0f);
                    river.Spine = spine;
                    river.Length = length;
                    int middle = spine.Length / 4 * 2;
                    river.X = spine[middle];
                    river.Z = spine[middle + 1];
                    rivers.Add(river);
                }
                found.AddRange(rivers);

                if (broad.Count > 0)
                {
                    foreach (List<int> part in Parts(lakes))
                        found.Add(Shape(part.Count * CellArea < LeastLake ? PlaceKind.Pond : PlaceKind.Lake, part, depth, 80f));
                }
                else if (rivers.Count == 0 && whole.Count * CellArea >= 30f)
                    found.Add(Shape(whole.Count * CellArea < LeastLake ? PlaceKind.Pond : PlaceKind.Lake, whole, depth, 60f));
            }
        }

        /// <summary>The line from one end to the other, keeping to the middle.</summary>
        private float[] Spine(List<int> part, int[] depth, out float length)
        {
            var inside = new HashSet<int>(part);
            int Farthest(int from, Dictionary<int, int> back)
            {
                var cost = new Dictionary<int, float> { [from] = 0f };
                var open = new MapHeap();
                open.Push(from, 0f);
                int last = from;
                while (open.Count > 0)
                {
                    int c = open.Pop(out float at);
                    if (at > cost[c]) continue;
                    last = c;
                    foreach (int n in Around(c))
                    {
                        if (!inside.Contains(n)) continue;
                        float to = at + 1f + 4f / (depth[n] * depth[n]);
                        if (cost.TryGetValue(n, out float old) && old <= to) continue;
                        cost[n] = to;
                        if (back != null) back[n] = c;
                        open.Push(n, to);
                    }
                }
                return last;
            }
            int a = Farthest(part[0], null);
            var way = new Dictionary<int, int>();
            int b = Farthest(a, way);
            var cells = new List<int> { b };
            while (b != a) cells.Add(b = way[b]);
            // From west to east, so that the name reads along it.
            if (X(cells[0]) > X(cells[cells.Count - 1])) cells.Reverse();
            var line = new float[cells.Count * 2];
            length = 0f;
            for (int i = 0; i < cells.Count; i++)
            {
                float x = 0f, z = 0f;
                int count = 0;
                for (int k = Math.Max(0, i - 3); k <= Math.Min(cells.Count - 1, i + 3); k++, count++)
                {
                    x += X(cells[k]);
                    z += Z(cells[k]);
                }
                line[i * 2] = x / count;
                line[i * 2 + 1] = z / count;
                if (i > 0)
                {
                    float dx = line[i * 2] - line[i * 2 - 2], dz = line[i * 2 + 1] - line[i * 2 - 1];
                    length += (float)Math.Sqrt(dx * dx + dz * dz);
                }
            }
            return line;
        }

        /// <summary>Tops that stand out from the ground around them, the highest first, not close together.</summary>
        private void Hills(MapField field, float[] height, List<Feature> found)
        {
            var tops = new List<(float high, int cell)>();
            for (int z = 8; z < W - 8; z++)
            for (int x = 8; x < W - 8; x++)
            {
                int c = z * W + x;
                float h = height[c], wx = X(c), wz = Z(c);
                if (h < 3.5f || wx * wx + wz * wz > field.World.WalkRadius * field.World.WalkRadius) continue;
                bool top = true;
                for (int dz = -3; dz <= 3 && top; dz++)
                for (int dx = -3; dx <= 3; dx++)
                    if (height[c + dz * W + dx] > h)
                    {
                        top = false;
                        break;
                    }
                if (!top) continue;
                float around = 0f;
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI / 4;
                    around += field.Of(field.Smooth, wx + (float)Math.Cos(a) * 24f, wz + (float)Math.Sin(a) * 24f);
                }
                if (h - around / 8f >= 2f) tops.Add((h, c));
            }
            tops.Sort((a, b) => a.high != b.high ? b.high.CompareTo(a.high) : a.cell.CompareTo(b.cell));
            var chosen = new List<int>();
            foreach ((float high, int cell) in tops)
            {
                if (chosen.Exists(o => (X(o) - X(cell)) * (X(o) - X(cell)) + (Z(o) - Z(cell)) * (Z(o) - Z(cell)) < 40f * 40f)) continue;
                chosen.Add(cell);
                var cells = new HashSet<int>();
                for (int dz = -5; dz <= 5; dz++)
                for (int dx = -5; dx <= 5; dx++)
                {
                    int n = cell + dz * W + dx;
                    if (n >= 0 && n < height.Length && dx * dx + dz * dz <= 25 && height[n] > high - 3f) cells.Add(n);
                }
                found.Add(new Feature { Kind = PlaceKind.Hill, Area = high * 100f, X = X(cell), Z = Z(cell), Cells = cells });
            }
        }

        /// <summary>A bay is sea with land on most sides; a cape is land with sea on most sides.</summary>
        private void Coasts(bool[] sea, bool[] land, List<Feature> found)
        {
            const int R = 11;
            var sum = new int[(W + 1) * (W + 1)];
            for (int z = 0; z < W; z++)
            for (int x = 0; x < W; x++)
                sum[(z + 1) * (W + 1) + x + 1] = (sea[z * W + x] ? 1 : 0)
                    + sum[z * (W + 1) + x + 1] + sum[(z + 1) * (W + 1) + x] - sum[z * (W + 1) + x];
            var bay = new bool[W * W];
            var cape = new bool[W * W];
            for (int z = R; z < W - R; z++)
            for (int x = R; x < W - R; x++)
            {
                int c = z * W + x;
                float wx = X(c), wz = Z(c);
                if (wx * wx + wz * wz > (Half - 42f) * (Half - 42f)) continue;
                int wet = sum[(z + R + 1) * (W + 1) + x + R + 1] - sum[(z - R) * (W + 1) + x + R + 1]
                    - sum[(z + R + 1) * (W + 1) + x - R] + sum[(z - R) * (W + 1) + x - R];
                float share = wet / (float)((2 * R + 1) * (2 * R + 1));
                // The sea on a straight shore has about .52 of sea round it: well under that, land holds it.
                bay[c] = sea[c] && share < .48f && share > .08f;
                cape[c] = land[c] && share > .68f;
            }
            Areas(bay, PlaceKind.Bay, 150f, found);
            Areas(cape, PlaceKind.Cape, 100f, found);
        }

        private void Islands(bool[] land, List<Feature> found)
        {
            int[] depth = Depths(land);
            foreach (List<int> part in Parts(land))
            {
                if (part.Count * CellArea < 30f || part.Count * CellArea > 30000f) continue;
                if (part.Exists(c => c % W == 0 || c % W == W - 1 || c / W == 0 || c / W == W - 1)) continue;
                found.Add(Shape(PlaceKind.Island, part, depth, 60f));
            }
        }
    }

    /// <summary>The smallest first.</summary>
    internal sealed class MapHeap
    {
        private readonly List<(float key, int item)> all = new List<(float, int)>();

        public int Count => all.Count;

        public void Push(int item, float key)
        {
            all.Add((key, item));
            int i = all.Count - 1;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (all[up].key <= all[i].key) break;
                (all[up], all[i]) = (all[i], all[up]);
                i = up;
            }
        }

        public int Pop(out float key)
        {
            (float key, int item) first = all[0];
            all[0] = all[all.Count - 1];
            all.RemoveAt(all.Count - 1);
            for (int i = 0; ;)
            {
                int low = i, a = 2 * i + 1, b = a + 1;
                if (a < all.Count && all[a].key < all[low].key) low = a;
                if (b < all.Count && all[b].key < all[low].key) low = b;
                if (low == i) break;
                (all[low], all[i]) = (all[i], all[low]);
                i = low;
            }
            key = first.key;
            return first.item;
        }
    }
}
