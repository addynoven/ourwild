using System;
using System.Collections.Generic;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class WorldMaker
    {
        /// <summary>The middle of the world in cells: cell c lies c - 191.5 metres from it.</summary>
        private const int Mid = Field.N / 2;

        private sealed partial class Plan
        {
            private readonly WorldCode code;
            private readonly WorldKind kind;
            private Dice dice;
            private readonly uint salt;
            /// <summary>Land above the meadow, in 256ths of a metre.</summary>
            private readonly int[] h = new int[Cells];
            private readonly bool[] sea = new bool[Cells];
            private readonly byte[] water = new byte[Cells], cliff = new byte[Cells];
            private int[] toSea, toWater;
            private readonly List<(int x, int z, int r)> lakes = new List<(int x, int z, int r)>();
            /// <summary>The way the land leads the eye, one of sixteen.</summary>
            private readonly int axis;
            private readonly int relief;
            private readonly IslandShape shape;
            private readonly List<(int u, int v, int r)> isles = new List<(int u, int v, int r)>();
            /// <summary>The largest piece of land: home is on it.</summary>
            private readonly bool[] mainland = new bool[Cells];

            /// <summary>Discs of land for the shapes made of several, along and across the island.</summary>
            private void Isles()
            {
                if (shape == IslandShape.Isles)
                {
                    isles.Add((-50, 0, dice.Between(54, 62)));
                    isles.Add((68, 38, dice.Between(36, 42)));
                    if (dice.Below(3) > 0) isles.Add((45, -72, dice.Between(24, 31)));
                }
                if (shape != IslandShape.Skerries) return;
                isles.Add((0, 0, dice.Between(68, 80)));
                for (int k = 0; k < 11; k++)
                {
                    Way(k * 16 / 11 + dice.Below(2), out int x, out int z);
                    int far = dice.Between(100, 128);
                    isles.Add((x * far / 1024, z * far / 1024, dice.Between(7, 12)));
                }
            }

            /// <summary>Metres from this spot to the island's shore, positive on land.</summary>
            private int Ashore(int u, int v, int size)
            {
                switch (shape)
                {
                    case IslandShape.Crescent: return Math.Min(126 - Far(0, 0, u, v), Far(78, 0, u, v) - 76);
                    case IslandShape.Long: return 44 - Far(0, 0, u * 44 / 140, v);
                    case IslandShape.Lagoon:
                    {
                        int ring = 28 - Math.Abs(Far(0, 0, u, v) - 90);
                        // One way in, so that a boat can reach the lagoon.
                        return u > 0 ? Math.Min(ring, Math.Abs(v) - 14) : ring;
                    }
                    case IslandShape.Isles:
                    case IslandShape.Skerries:
                    {
                        int most = -100;
                        foreach (var isle in isles) most = Math.Max(most, isle.r - Far(isle.u, isle.v, u, v));
                        return most;
                    }
                    default: return size - Far(0, 0, u, v);
                }
            }

            public Plan(WorldCode code)
            {
                this.code = code;
                dice = new Dice((ulong)code.Seed * 8 + (ulong)code.Kind + 1);
                kind = code.Kind != WorldKind.Surprise ? code.Kind
                    : code.NoSea ? inland[dice.Below(inland.Length)] : (WorldKind)dice.Below((int)WorldKind.Surprise);
                salt = (uint)dice.Raw();
                axis = dice.Below(16);
                shape = code.Shape != IslandShape.Auto ? code.Shape : (IslandShape)(1 + dice.Below((int)IslandShape.Skerries));
                // Percent of the kind's usual height.
                relief = code.Hills == Hills.Flat ? 30 : code.Hills == Hills.Gentle ? 65 : code.Hills == Hills.High ? 160 : 100;
            }

            /// <summary>A point of the map for a place asked for, this many metres from the middle.</summary>
            private static (int x, int z) Spot(Place place, int far)
            {
                int across = far * 3 / 4;
                switch (place)
                {
                    case Place.North: return (Mid, Mid + far);
                    case Place.South: return (Mid, Mid - far);
                    case Place.East: return (Mid + far, Mid);
                    case Place.West: return (Mid - far, Mid);
                    case Place.NorthEast: return (Mid + across, Mid + across);
                    case Place.NorthWest: return (Mid - across, Mid + across);
                    case Place.SouthEast: return (Mid + across, Mid - across);
                    case Place.SouthWest: return (Mid - across, Mid - across);
                    default: return (Mid, Mid);
                }
            }

            /// <summary>What a surprise may be where no sea is wanted.</summary>
            private static readonly WorldKind[] inland = { WorldKind.Valley, WorldKind.Lakes, WorldKind.Mountains, WorldKind.DeepWoods };

            private bool HasSea => kind == WorldKind.Island || kind == WorldKind.Coast || code.Sea != Side.Auto;

            public IEnumerable<bool> Shape()
            {
                Way(axis, out int ax, out int az);
                int seaTurn = code.Sea == Side.Auto ? dice.Below(16) : ((int)code.Sea - 1) * 4;
                Way(seaTurn, out int sx, out int sz);
                int coastAt = dice.Between(25, 60), islandAt = dice.Between(105, 130), floor = dice.Between(18, 30);
                bool hasSea = HasSea;
                if (kind == WorldKind.Island) Isles();
                int rough = shape == IslandShape.Round ? 100 : shape == IslandShape.Crescent ? 60 : 35;
                for (int z = 0, i = 0; z < Field.N; z++)
                for (int x = 0; x < Field.N; x++, i++)
                {
                    if (x == 0 && (z & 7) == 7) yield return true;
                    int px = x - Mid, pz = z - Mid;
                    // Warped, so that no shape comes out ruled.
                    int wx = px + (Noise(x, z, 47, salt + 3) - 2048) / 110, wz = pz + (Noise(x, z, 47, salt + 4) - 2048) / 110;
                    int along = (wx * ax + wz * az) >> 10, aside = (wx * az - wz * ax) >> 10;
                    int roll = Fractal(x, z, 70, salt) - 2048, small = Fractal(x, z, 24, salt + 7) - 2048;
                    int ridge = 4095 - Math.Abs(Fractal(x + wx - px, z + wz - pz, 96, salt + 11) - 2048) * 3;
                    ridge = Math.Max(0, ridge);
                    int high = 0;
                    switch (kind)
                    {
                        case WorldKind.Valley:
                        {
                            int off = Math.Abs(aside + (Noise(along + 500, 3, 110, salt + 5) - 2048) / 70);
                            int side = Smooth(floor, floor + 75, off);
                            high = (int)((long)side * (16 * Metre + roll * 2 + ridge / 2) >> 10) + small / 6 + Metre;
                            break;
                        }
                        case WorldKind.Mountains:
                        {
                            int off = Math.Abs(aside + (Noise(along + 500, 3, 90, salt + 5) - 2048) / 60);
                            int side = 180 + Smooth(floor - 8, floor + 60, off) * 844 / 1024;
                            int peak = (int)((long)ridge * ridge >> 12);
                            high = (int)((long)side * (peak * 3 / 2 + 5 * Metre + roll * 3) >> 10) + small / 2;
                            break;
                        }
                        case WorldKind.Lakes:
                            high = 3 * Metre + roll * 5 / 2 + small / 2;
                            break;
                        case WorldKind.DeepWoods:
                            high = 3 * Metre + roll * 2 + small * 2 / 3;
                            break;
                        case WorldKind.Island:
                            high = 2 * Metre + Smooth(8, 75, Ashore(along, aside, islandAt)) * (7 * Metre + roll * 3) / 1024 + small / 3;
                            break;
                        default: // Coast
                        {
                            int inland = coastAt - ((wx * sx + wz * sz) >> 10);
                            high = 2 * Metre + Smooth(20, 190, inland) * (13 * Metre + roll * 2) / 1024 + roll + small / 3;
                            break;
                        }
                    }
                    h[i] = Math.Max(0, (int)((long)high * relief / 100));
                    if (!hasSea) continue;
                    int ragged = (Fractal(x, z, 60, salt + 21) - 2048) / 45;
                    bool wet;
                    if (kind == WorldKind.Island) wet = Ashore(along, aside, islandAt) < ragged * rough / 100;
                    else wet = ((wx * sx + wz * sz) >> 10) + ragged > (kind == WorldKind.Coast ? coastAt : 85);
                    // An island ends well inside the rim, or its land would run on to the horizon.
                    if (kind == WorldKind.Island && Far(0, 0, px, pz) > 146) wet = true;
                    sea[i] = wet && (long)px * px + (long)pz * pz < 191L * 191L;
                }
                HillAsked();
            }

            /// <summary>A range of hills where one was asked for.</summary>
            private void HillAsked()
            {
                if (code.HillPlace == Place.Auto) return;
                var (hx, hz) = Spot(code.HillPlace, 85);
                int tall = (code.Hills == Hills.Flat ? 5 : code.Hills == Hills.High ? 26 : 15) * Metre;
                Heap(hx, hz, 70, tall);
            }

            /// <summary>A rounded, lumpy hill.</summary>
            private void Heap(int cx, int cz, int radius, int tall)
            {
                for (int z = Math.Max(1, cz - radius); z < Math.Min(Field.N - 1, cz + radius); z++)
                for (int x = Math.Max(1, cx - radius); x < Math.Min(Field.N - 1, cx + radius); x++)
                {
                    int d = Far(cx, cz, x, z) + (Noise(x, z, 17, salt + 31) - 2048) / 300;
                    if (d >= radius) continue;
                    h[z * Field.N + x] += (int)((long)tall * Smooth(radius, radius / 12, d) >> 10);
                }
            }

            /// <summary>Specks of land cut off from the rest go under: every place is on the mainland.</summary>
            private IEnumerable<bool> Sink()
            {
                var group = new int[Cells];
                var line = new int[Cells];
                int groups = 0, most = 0, main = 0;
                var size = new List<int> { 0 };
                for (int i = 0; i < Cells; i++)
                {
                    if (sea[i] || group[i] != 0) continue;
                    group[i] = ++groups;
                    line[0] = i;
                    int end = 1, within = 0;
                    for (int at = 0; at < end; at++)
                    {
                        if ((at & 8191) == 8191) yield return true;
                        int c = line[at], x = c % Field.N;
                        // Only land one could walk on counts: the ring outside the sea is larger than a small island.
                        if (Far(Mid, Mid, x, c / Field.N) < 150) within++;
                        void Take(int m)
                        {
                            if (m < 0 || m >= Cells || sea[m] || group[m] != 0) return;
                            group[m] = groups;
                            line[end++] = m;
                        }
                        if (x > 0) Take(c - 1);
                        if (x < Field.N - 1) Take(c + 1);
                        Take(c - Field.N);
                        Take(c + Field.N);
                    }
                    size.Add(within);
                    if (within <= most) continue;
                    most = within;
                    main = groups;
                }
                // Islands meant to be there stay; elsewhere only the mainland does.
                bool many = kind == WorldKind.Island && (shape == IslandShape.Isles || shape == IslandShape.Skerries);
                for (int i = 0; i < Cells; i++)
                {
                    mainland[i] = group[i] == main && !sea[i];
                    if (!sea[i] && group[i] != main && !(many && size[group[i]] >= 60)) sea[i] = true;
                }
            }

            /// <summary>The sea's shore is low; lakes lie in hollows of their own.</summary>
            public IEnumerable<bool> Waters()
            {
                foreach (bool pause in Sink()) yield return pause;
                yield return true;
                toSea = Distance(sea);
                yield return true;
                for (int i = 0; i < Cells; i++)
                    if (sea[i]) h[i] = 0;
                    else h[i] = (int)((long)h[i] * Smooth(20, 280, toSea[i]) >> 10);

                int count, size;
                switch (kind)
                {
                    case WorldKind.Lakes: count = dice.Between(4, 6); size = dice.Between(36, 44); break;
                    case WorldKind.Valley: count = 1; size = dice.Between(18, 30); break;
                    case WorldKind.Mountains: count = 1; size = dice.Between(16, 26); break;
                    case WorldKind.DeepWoods: count = 1; size = dice.Between(10, 17); break;
                    case WorldKind.Island: count = shape == IslandShape.Round || shape == IslandShape.Crescent ? dice.Below(2) : 0; size = 14; break;
                    default: count = 0; size = 16; break;
                }
                if (code.Lakes == Amount.None) count = 0;
                else if (code.Lakes == Amount.Few) count = 1;
                else if (code.Lakes == Amount.Many) count = Math.Max(5, count + 2);
                else if (count == 0 && (code.LakePlace != Place.Auto || code.LakeSize != LakeSize.Auto)) count = 1;
                if (code.LakeSize == LakeSize.Small) size = 12;
                else if (code.LakeSize == LakeSize.Big) size = 38;

                yield return true;
                Way(axis, out int ax, out int az);
                for (int n = 0; n < count; n++)
                {
                    // One large, one or two middling, the rest small.
                    int r = n == 0 ? size : n <= 1 + (salt & 1) ? Math.Min(size, dice.Between(17, 23)) : dice.Between(9, 12);
                    int turn = dice.Below(16), stretch = dice.Below(n == 0 ? 4 : 2) == 0 ? dice.Between(20, 34) : 10;
                    // In tenths of a metre: half across, and half along, for the same water either way.
                    int across = r * 100 / Root(stretch * 10), longer = across * stretch / 100;
                    int x = Mid, z = Mid;
                    if (n == 0 && code.LakePlace != Place.Auto) (x, z) = Spot(code.LakePlace, 75);
                    else if (n == 0 && (kind == WorldKind.Valley || kind == WorldKind.Mountains))
                    {
                        // At the valley's low end, where the river runs to.
                        int far = dice.Between(45, 75);
                        x = Mid - ax * far / 1024;
                        z = Mid - az * far / 1024;
                    }
                    else
                    {
                        int best = int.MaxValue;
                        for (int t = 0; t < 120; t++)
                        {
                            int cx = Mid + dice.Between(-110, 110), cz = Mid + dice.Between(-110, 110);
                            int i = cz * Field.N + cx;
                            bool clear = toSea[i] > (longer + 20) * 10;
                            foreach (var other in lakes)
                                if (Far(cx, cz, other.x, other.z) < longer + other.r + 12) clear = false;
                            if (!clear || h[i] >= best) continue;
                            best = h[i];
                            x = cx;
                            z = cz;
                        }
                        if (best == int.MaxValue) continue;
                    }
                    lakes.Add((x, z, longer));
                    foreach (bool pause in Hollow(x, z, across, turn, stretch)) yield return pause;
                }
                if (kind != WorldKind.Lakes) yield break;
                foreach (bool pause in Join()) yield return pause;
            }

            /// <summary>One or two streams between neighbouring lakes.</summary>
            private IEnumerable<bool> Join()
            {
                int joins = 1 + dice.Below(2);
                for (int a = 1; a < lakes.Count && joins > 0; a++)
                {
                    int near = 0;
                    for (int b = 1; b < a; b++)
                        if (Far(lakes[a].x, lakes[a].z, lakes[b].x, lakes[b].z) < Far(lakes[a].x, lakes[a].z, lakes[near].x, lakes[near].z))
                            near = b;
                    if (Far(lakes[a].x, lakes[a].z, lakes[near].x, lakes[near].z) > 130) continue;
                    var path = Course(lakes[a].x, lakes[a].z, lakes[near].x, lakes[near].z, 14);
                    var level = new int[path.Count];
                    for (int k = 0; k < level.Length; k++) level[k] = Metre / 2;
                    foreach (bool pause in Stream(path, level, 24, 24)) yield return pause;
                    joins--;
                }
            }

            /// <summary>A hollow of water, long or round: <paramref name="across"/> tenths of a metre to its shore sideways.</summary>
            private IEnumerable<bool> Hollow(int cx, int cz, int across, int turn, int stretch)
            {
                Way(turn, out int wx, out int wz);
                int r = across * stretch / 100, reach = r * 2 + 40;
                for (int z = Math.Max(2, cz - reach); z < Math.Min(Field.N - 2, cz + reach); z++)
                for (int x = Math.Max(2, cx - reach); x < Math.Min(Field.N - 2, cx + reach); x++)
                {
                    if (x == Math.Max(2, cx - reach) && (z & 15) == 15) yield return true;
                    int i = z * Field.N + x;
                    int along = ((x - cx) * wx + (z - cz) * wz) * 10 >> 10, aside = ((x - cx) * wz - (z - cz) * wx) * 10 >> 10;
                    // Metres to the shore, in tenths; bays and points from the noise.
                    int e = Far(0, 0, along * 10 / stretch, aside) - across
                            + (int)((long)(Fractal(x, z, 30, salt + 41) - 2048) * across * 7 / 20480);
                    if (!sea[i]) water[i] = (byte)Math.Max(water[i], Math.Min(255, Math.Max(0, (25 - e) * 255 / 35)));
                    int bank = e < 30 ? 0 : e < 220 ? (e - 30) * Metre / 60 : 190 * Metre / 60 + (e - 220) * Metre / 16;
                    if (h[i] > bank) h[i] = bank;
                }
            }

            /// <summary>Loose ground slides until no step is too steep.</summary>
            public void Weather(int passes)
            {
                int rest = kind == WorldKind.Mountains || code.Hills == Hills.High ? Metre : Metre * 3 / 4;
                for (int pass = 0; pass < passes; pass++)
                for (int z = 1; z < Field.N - 1; z++)
                for (int k = 1; k < Field.N - 1; k++)
                {
                    int x = (pass & 1) == 0 ? k : Field.N - 1 - k, i = z * Field.N + x, low = i - 1;
                    if (h[i + 1] < h[low]) low = i + 1;
                    if (h[i - Field.N] < h[low]) low = i - Field.N;
                    if (h[i + Field.N] < h[low]) low = i + Field.N;
                    int over = h[i] - h[low] - rest;
                    if (over <= 0 || sea[low]) continue;
                    h[i] -= over / 2;
                    h[low] += over / 2;
                }
            }

            private bool[] Outlets()
            {
                var outlet = new bool[Cells];
                for (int i = 0; i < Cells; i++) outlet[i] = sea[i] || water[i] >= 200;
                return outlet;
            }

            private int[] Jittered()
            {
                var key = new int[Cells];
                for (int z = 0, i = 0; z < Field.N; z++)
                for (int x = 0; x < Field.N; x++, i++)
                    key[i] = sea[i] || water[i] >= 200 ? -Metre : h[i] + Noise(x, z, 13, salt + 51) / 3;
                return key;
            }

            /// <summary>Where much water gathers, it has worn a gully.</summary>
            public IEnumerable<bool> Gullies()
            {
                int[] key = Jittered();
                yield return true;
                Drain(key, Outlets(), out int[] into, out int[] order);
                yield return true;
                var gathered = new int[Cells];
                for (int k = Cells - 1; k >= 0; k--)
                {
                    int c = order[k];
                    gathered[c]++;
                    if (into[c] >= 0) gathered[into[c]] += gathered[c];
                }
                var cut = new int[Cells];
                for (int i = 0; i < Cells; i++)
                {
                    int depth = 0;
                    for (int g = gathered[i] / 24; g > 0 && depth < 5; g >>= 1) depth++;
                    cut[i] = depth * Metre / 4;
                }
                yield return true;
                for (int z = 2; z < Field.N - 2; z++)
                for (int x = 2; x < Field.N - 2; x++)
                {
                    if (x == 2 && (z & 31) == 31) yield return true;
                    int i = z * Field.N + x;
                    if (sea[i]) continue;
                    // Widened and softened: a gully, not a scratch.
                    int sum = 0;
                    for (int b = -2; b <= 2; b++)
                    for (int a = -2; a <= 2; a++)
                        sum += cut[i + b * Field.N + a];
                    h[i] = Math.Max(0, h[i] - sum / 9);
                }
                if (kind != WorldKind.Mountains && code.Hills != Hills.High) yield break;
                foreach (bool pause in Crags()) yield return pause;
            }

            /// <summary>Breaks long even slopes into ribs and gullies, with soft ways through between them.</summary>
            private IEnumerable<bool> Crags()
            {
                var was = (int[])h.Clone();
                for (int z = 9; z < Field.N - 9; z++)
                for (int x = 9; x < Field.N - 9; x++)
                {
                    if (x == 9 && (z & 31) == 31) yield return true;
                    int i = z * Field.N + x;
                    if (sea[i] || water[i] > 0) continue;
                    int rise = was[i + 3] - was[i - 3], run = was[i + 3 * Field.N] - was[i - 3 * Field.N];
                    int steep = Root((long)rise * rise + (long)run * run) / 6;
                    int gap = Smooth(2300, 2800, Noise(x, z, 34, salt + 57));
                    if (gap > 0)
                    {
                        int sum = 0;
                        for (int b = -8; b <= 8; b += 4)
                        for (int a = -8; a <= 8; a += 4)
                            sum += was[i + b * Field.N + a];
                        h[i] += (int)((long)(sum / 25 - h[i]) * gap >> 10);
                    }
                    int rib = Noise(x + (Noise(x, z, 23, salt + 58) >> 8), z, 11, salt + 59) - 2048;
                    int share = Smooth(90, 220, steep) * (1024 - gap) >> 10;
                    h[i] = Math.Max(0, h[i] + (int)((long)(700 - Math.Abs(rib)) * share >> 11));
                }
            }

            /// <summary>
            /// A stream's course from one point to another, a point a metre, in tenths: it swings from side to
            /// side but always comes on, so it can neither ring nor run beside itself.
            /// </summary>
            private List<(int x, int z)> Course(int x0, int z0, int x1, int z1, int swing)
            {
                int length = Math.Max(1, Far(x0, z0, x1, z1));
                var path = new List<(int x, int z)>();
                for (int s = 0; s <= length; s++)
                {
                    int taper = Math.Min(24, Math.Min(s, length - s));
                    int off = (int)((long)(Noise(s, x0 + z1, 34, salt + 53) - 2048) * swing * 10 / 2048) * taper / 24;
                    off += (Noise(s, x1 + z0, 13, salt + 54) - 2048) * taper / 2048;
                    path.Add((x0 * 10 + (x1 - x0) * 10 * s / length - (z1 - z0) * off / length,
                        z0 * 10 + (z1 - z0) * 10 * s / length + (x1 - x0) * off / length));
                }
                return path;
            }

            private static int Under((int x, int z) point) =>
                Math.Max(2, Math.Min(Field.N - 3, point.z / 10)) * Field.N + Math.Max(2, Math.Min(Field.N - 3, point.x / 10));

            /// <summary>One river from the outer hills down to a lake or the sea.</summary>
            public IEnumerable<bool> River()
            {
                bool wanted = code.River == Choice.Yes
                              || code.River == Choice.Auto && kind != WorldKind.Island && code.Lakes != Amount.None;
                if (!wanted) yield break;
                if (lakes.Count == 0 && !HasSea)
                {
                    var (x, z) = Spot(code.LakePlace, 70);
                    lakes.Add((x, z, 14));
                    foreach (bool pause in Hollow(x, z, 140, 0, 10)) yield return pause;
                }
                List<(int x, int z)> best = null;
                int score = int.MinValue;
                for (int t = 0; t < 300; t++)
                {
                    if ((t & 15) == 15) yield return true;
                    int mx, mz;
                    if (lakes.Count > 0) (mx, mz) = (lakes[t % lakes.Count].x, lakes[t % lakes.Count].z);
                    else
                    {
                        mx = Mid + dice.Between(-150, 150);
                        mz = Mid + dice.Between(-150, 150);
                        if (!sea[mz * Field.N + mx]) continue;
                    }
                    // The spring lies out where the hills round the world begin.
                    Way(dice.Below(16), out int wx, out int wz);
                    int out_ = dice.Between(160, 182), sx = Mid + wx * out_ / 1024, sz = Mid + wz * out_ / 1024;
                    sx += dice.Between(-25, 25);
                    sz += dice.Between(-25, 25);
                    if (sx < 4 || sz < 4 || sx >= Field.N - 4 || sz >= Field.N - 4 || Wet(sz * Field.N + sx)) continue;
                    if (Far(sx, sz, mx, mz) < 80) continue;
                    var course = Course(sx, sz, mx, mz, 24);
                    int length = 0;
                    long high = 0;
                    while (length < course.Count && !sea[Under(course[length])] && water[Under(course[length])] < 200)
                        high += h[Under(course[length++])];
                    if (length < 60 || length == course.Count) continue;
                    // Long, and through low country, where water would choose to go.
                    int value = Math.Min(length, 180) - (int)(high / length / (Metre / 14));
                    if (value <= score) continue;
                    score = value;
                    best = course.GetRange(0, length + 1);
                }
                if (best == null) yield break;

                // The valley floor only ever falls on the way down.
                var level = new int[best.Count];
                int below = 0;
                for (int k = best.Count - 1; k >= 0; k--)
                {
                    below = Math.Max(below, Math.Min(h[Under(best[k])], below + Metre / 8));
                    level[k] = below;
                }
                foreach (bool pause in Stream(best, level, 18, 38)) yield return pause;
            }

            /// <summary>Lays water along a course and grades a valley to it; widths in tenths of a metre.</summary>
            private IEnumerable<bool> Stream(List<(int x, int z)> path, int[] level, int narrow, int broad)
            {
                const int reach = 30;
                for (int k = 0; k < path.Count; k++)
                {
                    if ((k & 15) == 15) yield return true;
                    var (px, pz) = path[k];
                    int cx = px / 10, cz = pz / 10, wide = narrow + (broad - narrow) * k / path.Count;
                    for (int z = Math.Max(2, cz - reach); z < Math.Min(Field.N - 2, cz + reach); z++)
                    for (int x = Math.Max(2, cx - reach); x < Math.Min(Field.N - 2, cx + reach); x++)
                    {
                        int i = z * Field.N + x;
                        if (sea[i]) continue;
                        int d = Far(px, pz, x * 10, z * 10);
                        if (d >= reach * 10) continue;
                        // Gentle banks, then ever steeper, so that the valley has no edge of its own.
                        int bank = level[k] + Math.Max(0, d - 50) * Metre / 30 + Math.Max(0, d - 160) * Math.Max(0, d - 160) * Metre / 700;
                        if (h[i] > bank) h[i] = bank;
                        int wet = (wide + 15 - d) * 255 / 25;
                        if (wet > water[i]) water[i] = (byte)Math.Min(255, wet);
                    }
                }
            }
        }
    }
}
