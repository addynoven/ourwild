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

            public Plan(WorldCode code)
            {
                this.code = code;
                dice = new Dice((ulong)code.Seed * 8 + (ulong)code.Kind + 1);
                kind = code.Kind == WorldKind.Surprise ? (WorldKind)dice.Below((int)WorldKind.Surprise) : code.Kind;
                salt = (uint)dice.Raw();
                axis = dice.Below(16);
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

            private bool HasSea => kind == WorldKind.Island || kind == WorldKind.Coast || code.Sea != Side.Auto;

            public void Shape()
            {
                Way(axis, out int ax, out int az);
                int seaTurn = code.Sea == Side.Auto ? dice.Below(16) : ((int)code.Sea - 1) * 4;
                Way(seaTurn, out int sx, out int sz);
                int coastAt = dice.Between(25, 60), islandAt = dice.Between(105, 130), floor = dice.Between(18, 30);
                bool hasSea = HasSea;
                for (int z = 0, i = 0; z < Field.N; z++)
                for (int x = 0; x < Field.N; x++, i++)
                {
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
                            high = 2 * Metre + Smooth(20, 100, islandAt - Far(0, 0, wx, wz)) * (7 * Metre + roll * 3) / 1024 + small / 3;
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
                    if (kind == WorldKind.Island) wet = Far(0, 0, wx, wz) + ragged > islandAt;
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
            private void Sink()
            {
                var group = new int[Cells];
                var line = new int[Cells];
                int groups = 0, most = 0, main = 0;
                for (int i = 0; i < Cells; i++)
                {
                    if (sea[i] || group[i] != 0) continue;
                    group[i] = ++groups;
                    line[0] = i;
                    int end = 1, within = 0;
                    for (int at = 0; at < end; at++)
                    {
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
                    if (within <= most) continue;
                    most = within;
                    main = groups;
                }
                for (int i = 0; i < Cells; i++)
                    if (group[i] != main) sea[i] = true;
            }

            /// <summary>The sea's shore is low; lakes lie in hollows of their own.</summary>
            public void Waters()
            {
                Sink();
                toSea = Distance(sea);
                for (int i = 0; i < Cells; i++)
                    if (sea[i]) h[i] = 0;
                    else h[i] = (int)((long)h[i] * Smooth(20, 280, toSea[i]) >> 10);

                int count, size;
                switch (kind)
                {
                    case WorldKind.Lakes: count = dice.Between(4, 6); size = 24; break;
                    case WorldKind.Valley: count = 1; size = 22; break;
                    case WorldKind.Mountains: count = 1; size = 20; break;
                    case WorldKind.DeepWoods: count = 1; size = 13; break;
                    case WorldKind.Island: count = dice.Below(2); size = 14; break;
                    default: count = 0; size = 16; break;
                }
                if (code.Lakes == Amount.None) count = 0;
                else if (code.Lakes == Amount.Few) count = 1;
                else if (code.Lakes == Amount.Many) count = Math.Max(5, count + 2);
                else if (count == 0 && (code.LakePlace != Place.Auto || code.LakeSize != LakeSize.Auto)) count = 1;
                if (code.LakeSize == LakeSize.Small) size = 12;
                else if (code.LakeSize == LakeSize.Big) size = 38;

                Way(axis, out int ax, out int az);
                for (int n = 0; n < count; n++)
                {
                    int r = Math.Max(8, size + dice.Between(-4, 4) - (n > 0 ? 5 : 0));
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
                        for (int t = 0; t < 60; t++)
                        {
                            int cx = Mid + dice.Between(-105, 105), cz = Mid + dice.Between(-105, 105);
                            int i = cz * Field.N + cx;
                            bool clear = toSea[i] > (r + 22) * 10;
                            foreach (var other in lakes)
                                if (Far(cx, cz, other.x, other.z) < r + other.r + 16) clear = false;
                            if (!clear || h[i] >= best) continue;
                            best = h[i];
                            x = cx;
                            z = cz;
                        }
                        if (best == int.MaxValue) continue;
                    }
                    lakes.Add((x, z, r));
                    Hollow(x, z, r);
                }
            }

            private void Hollow(int cx, int cz, int r)
            {
                int reach = r * 2 + 40;
                for (int z = Math.Max(2, cz - reach); z < Math.Min(Field.N - 2, cz + reach); z++)
                for (int x = Math.Max(2, cx - reach); x < Math.Min(Field.N - 2, cx + reach); x++)
                {
                    int i = z * Field.N + x;
                    // Metres to the shore, in tenths; bays and points from the noise.
                    int e = Far(cx * 10, cz * 10, x * 10, z * 10) - r * 10
                            + (int)((long)(Fractal(x, z, 30, salt + 41) - 2048) * r * 8 / 2048);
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
            public void Gullies()
            {
                Drain(Jittered(), Outlets(), out int[] into, out int[] order);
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
                for (int z = 2; z < Field.N - 2; z++)
                for (int x = 2; x < Field.N - 2; x++)
                {
                    int i = z * Field.N + x;
                    if (sea[i]) continue;
                    // Widened and softened: a gully, not a scratch.
                    int sum = 0;
                    for (int b = -2; b <= 2; b++)
                    for (int a = -2; a <= 2; a++)
                        sum += cut[i + b * Field.N + a];
                    h[i] = Math.Max(0, h[i] - sum / 9);
                }
            }

            private readonly List<int> river = new List<int>();

            /// <summary>One river from high ground down the way water would really go, to a lake or the sea.</summary>
            public void River()
            {
                bool wanted = code.River == Choice.Yes
                              || code.River == Choice.Auto && kind != WorldKind.Island && code.Lakes != Amount.None;
                if (!wanted) return;
                if (lakes.Count == 0 && !HasSea)
                {
                    var (x, z) = Spot(code.LakePlace, 70);
                    lakes.Add((x, z, 14));
                    Hollow(x, z, 14);
                }
                Drain(Jittered(), Outlets(), out int[] into, out _);
                // The stream lies at the one water level, so a spring high up would sit in a pit: springs rise
                // from low ground, the lower the better.
                int best = int.MinValue, source = -1;
                for (int t = 0; t < 400; t++)
                {
                    int x = Mid + dice.Between(-135, 135), z = Mid + dice.Between(-135, 135), c = z * Field.N + x;
                    int length = 0, end = c;
                    while (into[end] >= 0 && !sea[end] && water[end] < 200 && length < 600)
                    {
                        end = into[end];
                        length++;
                    }
                    if (!sea[end] && water[end] < 200 || length < 30) continue;
                    int score = Math.Min(length, 190) - h[c] / (Metre / 12);
                    if (score <= best) continue;
                    best = score;
                    source = c;
                }
                if (source < 0) return;
                for (int c = source; c >= 0; c = into[c])
                {
                    river.Add(c);
                    if (sea[c] || water[c] >= 200) break;
                }

                // The valley floor only ever falls on the way down.
                var level = new int[river.Count];
                int below = 0;
                for (int k = river.Count - 1; k >= 0; k--)
                {
                    below = Math.Max(below, Math.Min(h[river[k]], below + Metre / 8));
                    level[k] = below;
                }
                // The stream itself wanders: the path's corners rounded off, then bent by slow noise.
                const int reach = 30, span = 5;
                for (int k = 0; k < river.Count; k++)
                {
                    int sx = 0, sz = 0, n = 0;
                    for (int j = Math.Max(0, k - span); j <= Math.Min(river.Count - 1, k + span); j++, n++)
                    {
                        sx += river[j] % Field.N * 10;
                        sz += river[j] / Field.N * 10;
                    }
                    int px = sx / n, pz = sz / n, cx = px / 10, cz = pz / 10;
                    // Its ends stay where they are, so that it still arrives.
                    int bend = Math.Min(10, Math.Min(k, river.Count - 1 - k));
                    px += (Noise(cx, cz, 19, salt + 53) - 2048) * bend / 300;
                    pz += (Noise(cx, cz, 19, salt + 54) - 2048) * bend / 300;
                    cx = px / 10;
                    cz = pz / 10;
                    // Narrow at the spring, wider at the mouth, in tenths of a metre.
                    int wide = 18 + 20 * k / river.Count;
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
