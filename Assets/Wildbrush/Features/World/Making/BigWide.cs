using System;
using System.Collections.Generic;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class BigMaker
    {
        private static readonly object Making = new object();
        private static Plan last;
        private static int lastSeed;

        /// <summary>
        /// The big world's land on a huge map (<see cref="WorldPlans.Lands"/>): the valley as <see cref="Steps"/>
        /// makes it in the middle, without the mountains that close it, and its kind of country on to the rim.
        /// All of it is planned from the seed here; a chunk is then laid without looking at any other.
        /// </summary>
        internal static IWorldPlan HugePlan(int seed)
        {
            // A plan never changes once made, and a copy of a world asks for the same one again.
            lock (Making)
            {
                if (last != null && lastSeed == seed) return last;
                var plan = new Plan(seed);
                foreach (float _ in plan.SetUp(seed)) { }
                lastSeed = seed;
                return last = plan;
            }
        }

        /// <summary>How many pieces of old track the huge land of this seed has: none where water parts it all.</summary>
        public static int TrackPieces(int seed)
        {
            // Costs nothing right after a world of this seed was set out: the last plan made is kept.
            var world = new WorldData(seed, WorldData.HugeSize, WorldPlans.Lands);
            return ((Plan)world.Chunks.Plan).TrackCount;
        }

        /// <summary>Is this seed's plan made already, so that asking for it costs nothing?</summary>
        public static bool Planned(int seed)
        {
            lock (Making) return last != null && lastSeed == seed;
        }

        /// <summary>
        /// The plan of a huge world made a piece at a time, for a screen with a bar; each value is the share done.
        /// After the last, a world of this seed finds its plan made. The land is the one made in one go.
        /// </summary>
        public static IEnumerable<float> Planning(int seed)
        {
            if (Planned(seed)) yield break;
            var plan = new Plan(seed);
            foreach (float share in plan.SetUp(seed)) yield return share;
            lock (Making)
            {
                lastSeed = seed;
                last = plan;
            }
        }

        /// <summary>A new huge world of this seed, as one first stands in it: with its places, its boats and its hour.</summary>
        public static WorldData SetOut(int seed)
        {
            var world = new WorldData(seed, WorldData.HugeSize, WorldPlans.Lands);
            ((Plan)world.Chunks.Plan).HandOver(world);
            return world;
        }

        /// <summary>
        /// A look at a huge world (<c>-huge</c>): one stands where an adventure begins. No adventure runs there, so
        /// the cabin and the lighthouse are set down as what the world itself can show.
        /// </summary>
        public static WorldData Trial(int seed)
        {
            WorldData world = SetOut(seed);
            foreach (MapPlace p in world.Spots)
            {
                if (p.Type == PlaceType.Cabin) world.Cabins.Add(new Cabin { X = p.X, Z = p.Z, Yaw = p.Yaw });
                else if (p.Type == PlaceType.Lighthouse) world.Things.Add(new Thing { Kind = ThingKind.Lighthouse, X = p.X, Z = p.Z, Yaw = p.Yaw, Size = 1f });
                else if (p.Type == PlaceType.Start)
                    world.Left = new Departure { X = p.X, Y = world.Height(p.X, p.Z), Z = p.Z, Yaw = p.Yaw };
            }
            return world;
        }

        private sealed partial class Plan : IWorldPlan
        {
            /// <summary>The plan's metre 0 in cells of the huge world: the two have the same middle.</summary>
            private const int Off = (WorldData.HugeSize - WorldData.BigSize) / 2;
            /// <summary>Metres a square of the country is wide, and squares each way.</summary>
            private const int Wide = 16, Squares = WorldData.HugeSize / Wide;
            /// <summary>From the middle, the larger of east and north: the plan alone within, the country alone beyond.</summary>
            private const int Own = 640, Theirs = 760;
            /// <summary>The fields a cell is laid from, in this order; the brushes are the last five.</summary>
            private const int Height = 0, Lake = 1, Bare = 2, Woods = 3, Fields = 8;
            private const int SeaBit = 5;

            private bool huge;
            private WorldData ground;
            private int[][] fine, country;
            /// <summary>For each square of the country: a bit for each brush painted in or near it, and one for sea.</summary>
            private readonly byte[] painted = new byte[Squares * Squares];
            private List<Thing> boats;
            /// <summary>Footpaths are trodden only once one knows where one first stands.</summary>
            private bool trodden;

            internal int TrackCount => tracks.Count;
            public int Maker => WorldPlans.Lands;
            public bool Sea => Salt;
            public bool Cliffs => false;

            internal IEnumerable<float> SetUp(int seed)
            {
                huge = true;
                float at = 0f;
                foreach (var work in new[] { Land(), Heights(), Gorge(), Walks(), Places(), Walks(), Cover() })
                foreach (int _ in work) yield return at += (.4f - at) * .02f;
                // Far from any lake its distance is of no use, and small numbers stay exact.
                for (int i = 0; i < Cells; i++) lake[i] = Math.Min(lake[i], 4000);
                fine = new[] { h, lake, rock, woods, old, birch, flowers, stones };
                foreach (int row in Country()) yield return .4f + .3f * row / (2 * Squares);
                Outer();
                yield return .72f;
                Tracks();
                yield return .8f;
                Mark();
                yield return .85f;

                // A world of its own to look about in: what is laid for it here is let go again.
                ground = new WorldData(seed, WorldData.HugeSize, WorldPlans.Lands);
                ground.Chunks.Use(this);
                at = .85f;
                foreach (int _ in FirstLook(ground)) yield return at += (.97f - at) * .1f;
                trodden = true;
                ground.Chunks.Trim(-10000f, -10000f);
                yield return .98f;
                Sights(ground);
                Boats(ground);
                boats = new List<Thing>(ground.Things);
                ground.Things.Clear();
                ground.Chunks.Trim(-10000f, -10000f);
            }

            internal void HandOver(WorldData world)
            {
                world.Spots.AddRange(spots);
                world.Cabins.AddRange(cabins);
                world.Things.AddRange(boats);
                world.Hour = FirstHour;
            }

            // The country round the valley.

            /// <summary>Each value is the rows done, of twice <see cref="Squares"/>.</summary>
            private IEnumerable<int> Country()
            {
                const int n = Squares;
                country = new int[Fields][];
                for (int f = 0; f < Fields; f++) country[f] = new int[n * n];
                int[] high = country[Height], wet = country[Lake];
                for (int j = 0, i = 0; j < n; j++)
                for (int k = 0; k < n; k++, i++)
                {
                    // In the plan's metres, so that its noise and its ways go on without a break.
                    int x = k * Wide + Wide / 2 - Off, z = j * Wide + Wide / 2 - Off;
                    int e = CountryShore(x, z);
                    int land = Natural(x, z);
                    land = kind == LandKind.Coast ? land / 2 + Smooth(500, 60, e) * 9 * M / 1024 : Shape(x, z, land);
                    land = Math.Min(land, Bank(e));
                    // The world ends in mountains here too, unless in the sea.
                    int rise = Smooth(1750, 2030, Far(x, z, Mid, Mid));
                    if (rise > 0) land += (int)((long)rise * (60 * M + Drift(x, z, 210, salt + 16) * 40 * M / 4096) >> 10) * Smooth(150, 1000, e) >> 10;
                    high[i] = land;
                    wet[i] = e;
                    if (k == n - 1 && j % 4 == 3) yield return j;
                }
                for (int j = 0, i = 0; j < n; j++)
                for (int k = 0; k < n; k++, i++)
                {
                    long dx = high[j * n + Math.Min(n - 1, k + 1)] - high[j * n + Math.Max(0, k - 1)];
                    long dz = high[Math.Min(n - 1, j + 1) * n + k] - high[Math.Max(0, j - 1) * n + k];
                    CountryGrow(i, k * Wide + Wide / 2 - Off, j * Wide + Wide / 2 - Off, Root(dx * dx + dz * dz) / (2 * Wide));
                    if (k == n - 1 && j % 8 == 7) yield return n + j;
                }
            }

            /// <summary>Tenths of a metre to water out in the country, below zero in it.</summary>
            private int CountryShore(int x, int z)
            {
                int e = 4000;
                if (kind == LandKind.Coast) e = (shoreAt - Along(x, z)) * 10 + Ragged(x, z, 420);
                else if (kind == LandKind.Islands) e = (Drift(x, z, 430, salt + 131) - 2650) * 3 + Ragged(x, z, 200);
                else if (kind == LandKind.River)
                {
                    int along = Along(x, z);
                    int bend = (Noise(along + 2000, 3, 330, salt + 61) - 2048) * 70 / 2048;
                    int wide = 24 + Noise(along + 2000, 9, 210, salt + 62) * 16 / 4096;
                    e = (Math.Abs(Aside(x, z) - riverAside - bend) - wide) * 10 + Ragged(x, z, 60);
                    // A ford every half a kilometre, for whoever drives.
                    if (e < 40 && (along + 4096) % 512 < 40) e = 40;
                }
                return Math.Max(-4000, Math.Min(4000, e));
            }

            /// <summary>What grows in one square of the country: as <see cref="Grow"/>, with no places to think of.</summary>
            private void CountryGrow(int i, int x, int z, int slope)
            {
                int dry = country[Lake][i], high = country[Height][i];
                if (dry < 20) return;
                int patch = Drift(x, z, 38, salt + 108);
                int bare = Math.Max(Smooth(165, 250, slope), Smooth(64 * M, 84 * M, high + (patch - 2048) * M / 160));
                country[Bare][i] = patch > 1100 ? 58 * bare >> 10 : 26 * bare >> 10;
                int scatter = Smooth(3050, 3400, Fractal(x, z, 46, salt + 101)) * 170 >> 10;
                country[7][i] = Math.Max(scatter * Smooth(20, 60, dry) >> 10, Smooth(120, 200, slope) * 190 >> 10);

                int meadow = Smooth(440, 240, dry + (Drift(x, z, 60, salt + 109) - 2048) / 12) * Smooth(1900, 2350, Drift(x, z, 118, salt + 104)) >> 10;
                int glade = Smooth(860, 640, (Drift(x, z, 92, salt + 103) * 5 + Drift(x, z, 30, salt + 107)) / 6);
                country[6][i] = (Math.Max(meadow, glade * 7 / 10) * Smooth(110, 60, slope) >> 10) * 205 >> 10;

                int open = kind == LandKind.Coast ? 260 : kind == LandKind.River ? 340 : kind == LandKind.Islands ? -90 : 0;
                int tree = Smooth(1180 + open, 1700 + open, Woodiness(x, z));
                tree = tree * (1024 - Math.Max(meadow, glade)) >> 10;
                tree = tree * Smooth(35, 90, dry) >> 10;
                tree = tree * Smooth(235, 150, slope) >> 10;
                tree = tree * Smooth(72 * M, 48 * M, high + (patch - 2048) * M / 160) >> 10;
                if (tree < 40) return;
                int light = Smooth(760, 260, dry + (Drift(x, z, 70, salt + 110) - 2048) / 5);
                int aged = Smooth(300, 480, Far(x, z, Mid, Mid) + (Drift(x, z, 140, salt + 111) - 2048) / 14);
                int birches = tree * light >> 10, dark = (tree - birches) * aged >> 10;
                country[5][i] = birches * 235 >> 10;
                country[4][i] = dark * 250 >> 10;
                country[Woods][i] = (tree - birches - dark) * 225 >> 10;
            }

            /// <summary>Where there is paint and sea, roughly and generously: a square and those round it.</summary>
            private void Mark()
            {
                void Set(int cellX, int cellZ, int bits)
                {
                    int k = cellX / Wide, j = cellZ / Wide;
                    for (int dz = Math.Max(0, j - 1); dz <= Math.Min(Squares - 1, j + 1); dz++)
                    for (int dx = Math.Max(0, k - 1); dx <= Math.Min(Squares - 1, k + 1); dx++)
                        painted[dz * Squares + dx] |= (byte)bits;
                }
                int Bits(int[][] of, int i)
                {
                    int bits = 0;
                    for (int brush = 0; brush < Fields - Woods; brush++)
                        if (of[Woods + brush][i] >= 8)
                            bits |= 1 << brush;
                    if (Salt && of[Lake][i] < 40) bits |= 1 << SeaBit;
                    return bits;
                }
                for (int z = 0, i = 0; z < C; z++)
                for (int x = 0; x < C; x++, i++)
                {
                    int bits = Bits(fine, i);
                    if (bits != 0) Set(Middle(x) + Off, Middle(z) + Off, bits);
                }
                for (int j = 0, i = 0; j < Squares; j++)
                for (int k = 0; k < Squares; k++, i++)
                {
                    int bits = Bits(country, i);
                    if (bits != 0) Set(k * Wide + Wide / 2, j * Wide + Wide / 2, bits);
                }
            }

            // One cell.

            private static readonly int[] Weights = MakeWeights();

            /// <summary>The smooth curve through four squares, at the eighths that the middles of cells fall on.</summary>
            private static int[] MakeWeights()
            {
                var weights = new int[8 * 4];
                for (int a = 1; a < 8; a += 2)
                {
                    weights[a * 4] = (8 - a) * (8 - a) * (8 - a);
                    weights[a * 4 + 1] = 3 * a * a * a - 48 * a * a + 2048;
                    weights[a * 4 + 2] = -3 * a * a * a + 24 * a * a + 192 * a + 512;
                    weights[a * 4 + 3] = a * a * a;
                }
                return weights;
            }

            /// <summary>One square's column of a plan field, smoothed along z to a metre of the plan.</summary>
            private static int Column(int[] from, int at, int z)
            {
                int k = 2 * z - 3 + 8, j0 = k / 8 - 1, w = k % 8 * 4;
                return (from[Clamp(j0 - 1) * C + at] * Weights[w] + from[Clamp(j0) * C + at] * Weights[w + 1]
                        + from[Clamp(j0 + 1) * C + at] * Weights[w + 2] + from[Clamp(j0 + 2) * C + at] * Weights[w + 3]) / (3072 / 8);
            }

            /// <summary>Four columns smoothed along x.</summary>
            private static int Across(int[] columns, int i0, int v) =>
                (columns[Clamp(i0 - 1)] * Weights[v] + columns[Clamp(i0)] * Weights[v + 1]
                 + columns[Clamp(i0 + 1)] * Weights[v + 2] + columns[Clamp(i0 + 2)] * Weights[v + 3]) / (3072 * 8);

            /// <summary>The plan's field at a metre of the plan, exactly as <see cref="Lay"/> smooths it.</summary>
            private static int Fine(int[] from, int x, int z)
            {
                int k = 2 * x - 3 + 8, i0 = k / 8 - 1, v = k % 8 * 4;
                return (Column(from, Clamp(i0 - 1), z) * Weights[v] + Column(from, Clamp(i0), z) * Weights[v + 1]
                        + Column(from, Clamp(i0 + 1), z) * Weights[v + 2] + Column(from, Clamp(i0 + 2), z) * Weights[v + 3]) / (3072 * 8);
            }

            private static int Coarse(int[] from, int cellX, int cellZ)
            {
                // Twice the metres from the middle of the first square.
                int u = Math.Max(0, 2 * cellX + 1 - Wide), v = Math.Max(0, 2 * cellZ + 1 - Wide);
                int k = Math.Min(Squares - 2, u / (2 * Wide)), j = Math.Min(Squares - 2, v / (2 * Wide));
                int fx = Math.Min(2 * Wide, u - k * 2 * Wide), fz = Math.Min(2 * Wide, v - j * 2 * Wide), at = j * Squares + k;
                long near = (long)from[at] * (2 * Wide - fx) + (long)from[at + 1] * fx;
                long far = (long)from[at + Squares] * (2 * Wide - fx) + (long)from[at + Squares + 1] * fx;
                return (int)((near * (2 * Wide - fz) + far * fz) / (4 * Wide * Wide));
            }

            /// <summary>How much of a cell is the country's, 0 to 1024.</summary>
            private static int Share(int cellX, int cellZ) =>
                Smooth(Own, Theirs, Math.Max(Math.Abs(cellX - WorldData.HugeSize / 2), Math.Abs(cellZ - WorldData.HugeSize / 2)));

            private int Value(int field, int cellX, int cellZ, int share)
            {
                if (share == 0) return Fine(fine[field], cellX - Off, cellZ - Off);
                int theirs = Coarse(country[field], cellX, cellZ);
                return share == 1024 ? theirs : Mix(Fine(fine[field], cellX - Off, cellZ - Off), theirs, share);
            }

            private int Levelled(int land, int cellX, int cellZ, Pad pad)
            {
                int x = cellX - Off, z = cellZ - Off;
                int share = Smooth(pad.Soft * 10, pad.Flat * 10, Far(x * 10 + 5, z * 10 + 5, pad.X * 10, pad.Z * 10));
                if (share == 0) return land;
                const float half = WorldData.HugeSize / 2;
                int meadow = (int)Math.Round(ground.Base(cellX + .5f - half, cellZ + .5f - half) * M);
                return Mix(land, pad.Level - meadow, share);
            }

            /// <summary>
            /// By the sea, as low as <see cref="Lay"/> lets the heights go: they are laid on the game's beach, and
            /// below this they dig pools behind it, where a cabin would stand in water.
            /// </summary>
            private int Lowest(int e) => Salt && e < 130 ? M / 20 - Math.Max(0, e) * M * 85 / 10000 : int.MinValue;

            private static short Marked(int land) => (short)Shaping.Mark(land + 8 >> 4);

            private static byte Wetness(int e) => (byte)(e < 25 ? Math.Min(255, (25 - e) * 255 / 35) : 0);

            // A chunk.

            public void Rows(LandChunk into, int cx, int cz, int from, int to)
            {
                const int size = LandChunk.Size;
                int x0 = cx * size, z0 = cz * size + from, x1 = x0 + size, z1 = cz * size + to;
                byte[] wet = into.Maps[(int)Layer.Water], sea = into.Maps[(int)Layer.Sea], bared = into.Maps[(int)Layer.Ground];
                var land = new int[size];
                var lowest = new int[size];
                var shoreBy = new int[size];
                // The plan's squares about this chunk, smoothed along z once a row, as <see cref="Lay"/> does.
                int left = Clamp((x0 - Off) / Side - 3), right = Clamp((x1 - Off) / Side + 3);
                var columns = new int[Fields][];
                for (int f = 0; f < Fields; f++) columns[f] = new int[C];
                for (int z = z0; z < z1; z++)
                {
                    int row = (z - cz * size) * size;
                    if (Share(Math.Max(x0, Math.Min(x1 - 1, WorldData.HugeSize / 2)), z) < 1024)
                        for (int f = 0; f < Fields; f++)
                        for (int at = left; at <= right; at++)
                            columns[f][at] = Column(fine[f], at, z - Off);
                    for (int x = x0; x < x1; x++)
                    {
                        int i = row + x - x0, share = Share(x, z);
                        int k = 2 * (x - Off) - 3 + 8, i0 = k / 8 - 1, v = k % 8 * 4;
                        int Here(int f)
                        {
                            if (share == 1024) return Coarse(country[f], x, z);
                            int mine = Across(columns[f], i0, v);
                            return share == 0 ? mine : Mix(mine, Coarse(country[f], x, z), share);
                        }
                        land[x - x0] = Here(Height);
                        int e = Here(Lake);
                        lowest[x - x0] = Lowest(e);
                        shoreBy[x - x0] = e;
                        if (e < 25) (Salt ? sea : wet)[i] = Wetness(e);
                        int bare = Here(Bare);
                        if (bare >= 14) bared[i] = GroundPaint.Pack(GroundKind.Rock, bare);
                        if (e < 15) continue;
                        for (int brush = 0; brush < Fields - Woods; brush++)
                        {
                            int strength = Here(Woods + brush);
                            if (strength >= 10) into.Paint[brush][i] = (byte)Math.Min(255, strength);
                        }
                    }
                    foreach (Pad pad in pads)
                    {
                        if (Math.Abs(z - Off - pad.Z) > pad.Soft) continue;
                        for (int x = Math.Max(x0, pad.X + Off - pad.Soft); x < Math.Min(x1, pad.X + Off + pad.Soft + 1); x++)
                            land[x - x0] = Levelled(land[x - x0], x, z, pad);
                    }
                    for (int x = 0; x < size; x++) into.Land[row + x] = Marked(Dooryard(Math.Max(land[x], lowest[x]), x0 + x - Off, z - Off, shoreBy[x], ground));
                }

                Streams(wet, cx, cz, z0, z1);
                if (trodden)
                    for (int t = 0; t < trails.Count; t++)
                    for (int s = 1; s < trails[t].Count; s++)
                        Tread(into, cx, cz, z0, z1, trails[t][s - 1], trails[t][s], t == 0);
                Clay(bared, cx, cz, z0, z1);
                Track(into, cx, cz, z0, z1);
            }

            private void Streams(byte[] wet, int cx, int cz, int z0, int z1)
            {
                const int reach = 6;
                int x0 = cx * LandChunk.Size, x1 = x0 + LandChunk.Size;
                foreach ((List<(int x, int z)> path, bool spring) in streams)
                for (int s = 0; s < path.Count; s++)
                {
                    int px = path[s].x + Off * 10, pz = path[s].z + Off * 10;
                    if (px / 10 + reach < x0 || px / 10 - reach >= x1 || pz / 10 + reach < z0 || pz / 10 - reach >= z1) continue;
                    int wide = 21 + Noise(s, 7, 40, salt + 55) * 12 / 4096;
                    if (spring) wide = wide * (300 + Smooth(0, 90, s) * 724 / 1024) / 1024;
                    for (int z = Math.Max(z0, pz / 10 - reach); z <= Math.Min(z1 - 1, pz / 10 + reach); z++)
                    for (int x = Math.Max(x0, px / 10 - reach); x <= Math.Min(x1 - 1, px / 10 + reach); x++)
                    {
                        int value = (wide + 15 - Far(px, pz, x * 10 + 5, z * 10 + 5)) * 255 / 25, c = (z - cz * LandChunk.Size) * LandChunk.Size + x - x0;
                        if (value > wet[c]) wet[c] = (byte)Math.Min(255, value);
                    }
                }
            }

            /// <summary>As the other <c>Tread</c>, on the cells of one chunk.</summary>
            private void Tread(LandChunk into, int cx, int cz, int z0, int z1, (int x, int z) from, (int x, int z) to, bool daily)
            {
                const int reach = 5;
                int x0 = cx * LandChunk.Size, x1 = x0 + LandChunk.Size;
                int fromX = from.x + Off * 10, fromZ = from.z + Off * 10, toX = to.x + Off * 10, toZ = to.z + Off * 10;
                int left = Math.Max(x0, Math.Min(fromX, toX) / 10 - reach), right = Math.Min(x1 - 1, Math.Max(fromX, toX) / 10 + reach);
                int low = Math.Max(z0, Math.Min(fromZ, toZ) / 10 - reach), top = Math.Min(z1 - 1, Math.Max(fromZ, toZ) / 10 + reach);
                if (left > right || low > top) return;
                byte[] wet = into.Maps[(int)Layer.Water], bared = into.Maps[(int)Layer.Ground];
                long dx = toX - fromX, dz = toZ - fromZ, whole = Math.Max(1, dx * dx + dz * dz);
                for (int z = low; z <= top; z++)
                for (int x = left; x <= right; x++)
                {
                    int px = x * 10 + 5, pz = z * 10 + 5, c = (z - cz * LandChunk.Size) * LandChunk.Size + x - x0;
                    long t = Math.Max(0, Math.Min(1024, ((px - fromX) * dx + (pz - fromZ) * dz) * 1024 / whole));
                    int d = Far(px, pz, fromX + (int)(dx * t >> 10), fromZ + (int)(dz * t >> 10));
                    if (wet[c] > (daily ? 140 : 0) || Built(x - Off, z - Off)) continue;
                    int keep = Smooth(18, 36, d);
                    if (keep < 1024)
                        for (int brush = 0; brush < (daily ? Fields - Woods : 3); brush++)
                        {
                            byte was = into.Paint[brush][c];
                            if (was > 0) into.Paint[brush][c] = (byte)Math.Min((int)was, 255 * keep >> 10);
                        }
                    // The noise is read at the plan's own metre, so that the path is the one of the small world.
                    int worn = Smooth(12, 3, d) * (daily ? 34 : Smooth(900, 1700, Noise(x - Off, z - Off, 19, salt + 113)) * 40 >> 10) >> 10;
                    if (worn >= 12 && (daily || bared[c] == 0)) bared[c] = GroundPaint.Pack(GroundKind.Sand, worn);
                }
            }

            private void Clay(byte[] bared, int cx, int cz, int z0, int z1)
            {
                int x0 = cx * LandChunk.Size, x1 = x0 + LandChunk.Size;
                foreach (MapPlace p in spots)
                {
                    if (p.Type != PlaceType.Quarry || p.Look != 0) continue;
                    int px = (int)p.X + Mid, pz = (int)p.Z + Mid, r = (int)p.Radius;
                    for (int z = Math.Max(z0, pz + Off - r - 3); z <= Math.Min(z1 - 1, pz + Off + r + 3); z++)
                    for (int x = Math.Max(x0, px + Off - r - 3); x <= Math.Min(x1 - 1, px + Off + r + 3); x++)
                    {
                        int d = Far(x - Off, z - Off, px, pz) + (Noise(x - Off, z - Off, 6, salt + 114) - 2048) / 700, share = Smooth(r, r - 5, d) * 46 >> 10;
                        if (share >= 12) bared[(z - cz * LandChunk.Size) * LandChunk.Size + x - x0] = GroundPaint.Pack(GroundKind.Sand, share);
                    }
                }
            }

            // From afar: the same fields, without footpaths, streams and clay.

            public short FarLand(int x, int z)
            {
                int land = Value(Height, x, z, Share(x, z));
                foreach (Pad pad in pads)
                    if (Math.Abs(z - Off - pad.Z) <= pad.Soft && Math.Abs(x - Off - pad.X) <= pad.Soft)
                        land = Levelled(land, x, z, pad);
                int e = Value(Lake, x, z, Share(x, z));
                return Marked(Dooryard(Math.Max(land, Lowest(e)), x - Off, z - Off, e, ground));
            }

            public byte FarMap(Layer layer, int x, int z)
            {
                if (layer == (Salt ? Layer.Sea : Layer.Water)) return Wetness(Value(Lake, x, z, Share(x, z)));
                if (layer != Layer.Ground) return 0;
                int bare = Value(Bare, x, z, Share(x, z));
                return bare >= 14 ? GroundPaint.Pack(GroundKind.Rock, bare) : (byte)0;
            }

            public byte FarPaint(int brush, int x, int z)
            {
                int share = Share(x, z);
                if (Value(Lake, x, z, share) < 15) return 0;
                int strength = Value(Woods + brush, x, z, share);
                return strength >= 10 ? (byte)Math.Min(255, strength) : (byte)0;
            }

            public bool PaintWithin(int brush, int x0, int z0, int x1, int z1) => Within(brush, x0, z0, x1, z1);

            public bool SeaWithin(int x0, int z0, int x1, int z1) => Salt && Within(SeaBit, x0, z0, x1, z1);

            private bool Within(int bit, int x0, int z0, int x1, int z1)
            {
                int Index(int v) => Math.Max(0, Math.Min(Squares - 1, v / Wide));
                for (int j = Index(z0); j <= Index(z1); j++)
                for (int k = Index(x0); k <= Index(x1); k++)
                    if ((painted[j * Squares + k] & 1 << bit) != 0)
                        return true;
                return false;
            }
        }
    }
}
