using System;
using System.Collections.Generic;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    /// <summary>The five kinds of land an adventure can be.</summary>
    public enum LandKind
    {
        Valley,
        Coast,
        Islands,
        Mountains,
        River
    }

    public static partial class BigMaker
    {
        /// <summary>Which land this seed is; whole numbers only, so it is the same everywhere.</summary>
        public static LandKind LandOf(int seed) => (LandKind)((int)(unchecked((uint)seed * 2654435761u) >> 16) % 5);

        private sealed partial class Plan
        {
            private readonly LandKind kind;
            /// <summary>How far along the coast runs, and how far aside the river.</summary>
            private int shoreAt, riverAside;
            /// <summary>Where the cabin should be looked for.</summary>
            private int nearX, nearZ;
            /// <summary>The cabin stands on high or open ground, not at a shore.</summary>
            private bool dry;
            /// <summary>Sea is painted as sea, with waves and beach, instead of as fresh water.</summary>
            private bool Salt => kind == LandKind.Coast || kind == LandKind.Islands;
            /// <summary>Cells whose steep face stays: sea cliffs and the step below a mountain cabin.</summary>
            private readonly bool[] crag = new bool[Field.Cells];

            /// <summary>A spot measured along the way of the land and to its right, from the middle.</summary>
            private void From(int along, int aside, out int x, out int z)
            {
                x = Mid + (ax * along + az * aside) / 1024;
                z = Mid + (az * along - ax * aside) / 1024;
            }

            private int Along(int x, int z) => ((x - Mid) * ax + (z - Mid) * az) >> 10;
            private int Aside(int x, int z) => ((x - Mid) * az - (z - Mid) * ax) >> 10;

            /// <summary>Tenths of a metre of raggedness for a shore here.</summary>
            private int Ragged(int x, int z, int most) =>
                (Drift(x, z, 130, salt + 41) - 2048) * most / 2048 + (Drift(x, z, 41, salt + 42) - 2048) * most / 5120;

            private Water Round(int x, int z, int radius) =>
                new Water { X = x, Z = z, Radius = radius, Stretch = 11, WayX = ax, WayZ = az, Across = Sideways(radius, 11) };

            private void Hill_(int x, int z, int radius, int high) => hills.Add(new Hill { X = x, Z = z, Radius = radius, High = high });

            /// <summary>The water, the cabin and the hills of the four lands that are not the lake valley.</summary>
            private IEnumerable<int> OtherLand()
            {
                int flip = dice.Below(2) == 0 ? 1 : -1;
                var islands = new List<(int x, int z, int r)>();
                var joins = new List<(int a, int b)>();
                int bayX = 0, bayZ = 0;
                shoreAt = riverAside = 0;
                if (kind == LandKind.Coast)
                {
                    shoreAt = dice.Between(60, 130);
                    From(shoreAt, flip * dice.Between(40, 140), out bayX, out bayZ);
                    waters.Add(Round(bayX, bayZ, dice.Between(105, 130)));
                    From(shoreAt - 130, (Aside(bayX, bayZ)), out nearX, out nearZ);
                }
                else if (kind == LandKind.Islands)
                {
                    From(-120, 0, out int mx, out int mz);
                    islands.Add((mx, mz, 260));
                    for (int n = 0; n < 3; n++)
                    {
                        From(n == 1 ? -370 : 40, n == 0 ? 340 : n == 1 ? 0 : -340, out int x, out int z);
                        islands.Add((x + dice.Between(-30, 30), z + dice.Between(-30, 30), dice.Between(110, 140)));
                        joins.Add((0, n + 1));
                    }
                    // The light's own rock, at the end of a causeway from the island on its side.
                    joins.Add((flip > 0 ? 1 : 3, 4));
                    From(290, flip * dice.Between(20, 90), out int lx, out int lz);
                    islands.Add((lx, lz, 62));
                    From(120, -flip * 30, out bayX, out bayZ);
                    waters.Add(Round(bayX, bayZ, 78));
                    From(0, -flip * 30, out nearX, out nearZ);
                }
                else if (kind == LandKind.Mountains)
                {
                    From(-230, flip * dice.Between(0, 90), out int tx, out int tz);
                    waters.Add(Round(tx, tz, dice.Between(75, 100)));
                    From(90, -flip * dice.Between(20, 110), out nearX, out nearZ);
                    dry = true;
                }
                else
                {
                    riverAside = flip * dice.Between(50, 110);
                    int pondAlong = dice.Between(-120, 120);
                    From(pondAlong, riverAside - flip * 85, out bayX, out bayZ);
                    waters.Add(Round(bayX, bayZ, dice.Between(62, 76)));
                    for (int n = 0; n < 3; n++)
                    {
                        From(pondAlong + (n - 1) * 300 + 150, riverAside + (n == 1 ? flip : -flip) * dice.Between(90, 160), out int x, out int z);
                        waters.Add(Round(x, z, dice.Between(24, 36)));
                    }
                    dry = dice.Below(2) == 0;
                    From(pondAlong, riverAside - flip * (dry ? 250 : 150), out nearX, out nearZ);
                }

                for (int z = 0, i = 0; z < C; z++)
                {
                    for (int x = 0; x < C; x++, i++)
                    {
                        int mx = Middle(x), mz = Middle(z), e = 4000;
                        if (kind == LandKind.Coast)
                        {
                            e = (shoreAt - Along(mx, mz)) * 10 + Ragged(mx, mz, 420);
                            e = Math.Min(e, ShoreOf(waters[0], mx, mz));
                            // A headland either side of the bay, with its feet in the water.
                        }
                        else if (kind == LandKind.Islands)
                        {
                            e = -4000;
                            foreach ((int ix, int iz, int r) in islands)
                                e = Math.Max(e, (r - Far(mx, mz, ix, iz)) * 10 + Ragged(mx, mz, Math.Min(260, r * 3)));
                            // Shallows: a bar of sand one can walk over.
                            foreach ((int a, int b) in joins)
                                e = Math.Max(e, 130 - OffLine(mx, mz, islands[a].x, islands[a].z, islands[b].x, islands[b].z) * 10 + Ragged(mx, mz, 40));
                            e = Math.Min(e, ShoreOf(waters[0], mx, mz));
                        }
                        else if (kind == LandKind.Mountains) e = ShoreOf(waters[0], mx, mz);
                        else
                        {
                            int along = Along(mx, mz);
                            int bend = (Noise(along + 2000, 3, 330, salt + 61) - 2048) * 70 / 2048;
                            int wide = 24 + Noise(along + 2000, 9, 210, salt + 62) * 16 / 4096;
                            e = (Math.Abs(Aside(mx, mz) - riverAside - bend) - wide) * 10 + Ragged(mx, mz, 60);
                            // Marsh: pools in the low ground beside the river.
                            if (e > 120 && e < 900) e = Math.Min(e, Math.Max(60, e) - (Drift(mx, mz, 46, salt + 63) - 2500) * 2 / 3);
                            // Two fords.
                            int ford = Math.Min(Math.Abs(along + 260), Math.Abs(along - 250));
                            if (ford < 16 && e < 40) e = 40;
                            foreach (Water w in waters) e = Math.Min(e, ShoreOf(w, mx, mz));
                        }
                        lake[i] = e;
                    }
                    if (z % 8 == 7) yield return z;
                }

                Array.Copy(lake, shore, shore.Length);
                if (dry)
                {
                    DryHome();
                    yield return 0;
                }
                else
                    foreach (int piece in Home()) yield return piece;
                Array.Copy(lake, shore, shore.Length);

                HomeHill();
                if (kind == LandKind.Islands)
                {
                    foreach ((int x, int z, int r) in islands)
                        if (r > 100) Hill_(x + dice.Between(-r / 4, r / 4), z + dice.Between(-r / 4, r / 4), r * 3 / 4, dice.Between(14, 22));
                }
                else if (kind == LandKind.Coast)
                {
                    for (int n = -1; n <= 1; n += 2)
                    {
                        From(shoreAt - 40, Aside(bayX, bayZ) + n * dice.Between(220, 280), out int x, out int z);
                        Hill_(x, z, dice.Between(150, 180), dice.Between(24, 30));
                    }
                    FarHills();
                }
                else if (kind == LandKind.River)
                {
                    FarHills();
                    for (int t = 0; t < 200 && hills.Count < 4; t++)
                    {
                        int x = Mid + dice.Between(-420, 420), z = Mid + dice.Between(-420, 420);
                        if (shore[At(x, z)] > 700 && Far(x, z, homeX, homeZ) > 260) Hill_(x, z, 140, dice.Between(14, 22));
                    }
                }
                else
                {
                    FarHills();
                    // A stream that comes down from the heights to the tarn.
                    for (int turn = 0; turn < 6; turn++)
                    {
                        From(dice.Between(200, 420), (turn % 2 == 0 ? 1 : -1) * dice.Between(150, 330), out int x, out int z);
                        if (Run(x, z, waters[0].X, waters[0].Z, true)) break;
                    }
                }

                // The first water of the map: the one by the cabin, or the sea's bay.
                foreach (Water w in waters)
                    spots.Add(new MapPlace { Type = PlaceType.Lake, X = w.X - Mid, Z = w.Z - Mid, Radius = w.Radius });
                foreach ((List<(int x, int z)> path, bool _) in streams)
                    foreach (int piece in Valley(path)) yield return piece;
            }

            private static int OffLine(int x, int z, int x0, int z0, int x1, int z1)
            {
                long dx = x1 - x0, dz = z1 - z0, whole = Math.Max(1, dx * dx + dz * dz);
                long t = Math.Max(0, Math.Min(1024, ((x - x0) * dx + (z - z0) * dz) * 1024 / whole));
                return Far(x, z, x0 + (int)(dx * t >> 10), z0 + (int)(dz * t >> 10));
            }

            /// <summary>A house away from the water, looking down the land; one first sees it from below.</summary>
            private void DryHome()
            {
                int best = int.MinValue, bx = nearX, bz = nearZ;
                for (int t = 0; t < 120; t++)
                {
                    int x = nearX + dice.Between(-60, 60), z = nearZ + dice.Between(-60, 60);
                    int room = Math.Min(lake[At(x, z)], lake[At(x - ax * 70 / 1024, z - az * 70 / 1024)]);
                    int score = Math.Min(room, 500) - Far(x, z, nearX, nearZ);
                    if (score <= best) continue;
                    best = score;
                    bx = x;
                    bz = z;
                }
                homeX = bx;
                homeZ = bz;
                // High up one looks down the land; in the river land towards the river.
                if (kind == LandKind.Mountains)
                {
                    frontX = -ax;
                    frontZ = -az;
                }
                else
                {
                    Front(bx, bz, out frontX, out frontZ);
                    if (frontX == 0 && frontZ == 0)
                    {
                        frontX = ax;
                        frontZ = az;
                    }
                }
                startX = homeX + frontX * 64 / 1024;
                startZ = homeZ + frontZ * 64 / 1024;
                Settle();
            }

            private void Settle()
            {
                // Its Look says which land it stands in (1 + LandKind), for its colours; 0 on maps made before.
                spots.Add(new MapPlace { Type = PlaceType.Cabin, X = homeX - Mid, Z = homeZ - Mid, Yaw = Yaw(frontX, frontZ), Radius = 14f, Look = 1 + (int)kind });
                // Where exactly one stands is settled when all that grows is known: FirstLook.
                spots.Add(new MapPlace { Type = PlaceType.Start, X = startX - Mid, Z = startZ - Mid, Yaw = Yaw(homeX - startX, homeZ - startZ), Radius = 5f });
            }

            /// <summary>What this land adds to the ground before water and walkers: in 256ths of a metre.</summary>
            private int Shape(int x, int z, int land)
            {
                switch (kind)
                {
                    case LandKind.Coast:
                        return land / 2 + Smooth(500, 60, shore[At(x, z)]) * 9 * M / 1024;
                    case LandKind.Islands:
                        return land / 3 + 2 * M;
                    case LandKind.Mountains:
                    {
                        // A long climb from the tarn, rock walls on both sides, and a step below the cabin's shelf.
                        int along = Along(x, z), aside = Math.Abs(Aside(x, z));
                        int high = land / 2 + Smooth(-260, 320, along) * 26 * M / 1024 + Smooth(330, 560, aside) * 14 * M / 1024;
                        // Two long rock walls, broken in places, that shut the high valley in.
                        // They bend, and break off into single crags with scree between them.
                        int bent = aside + (Drift(x, z, 170, salt + 67) - 2048) * 90 / 2048 + (Drift(x, z, 55, salt + 68) - 2048) * 28 / 2048;
                        int ridge = Smooth(125, 165, bent) * Smooth(305, 225, bent) >> 10;
                        ridge = ridge * Smooth(1800, 2300, Drift(x, z, 105, salt + 66)) >> 10;
                        ridge = ridge * (600 + Drift(x, z, 40, salt + 69) / 10) >> 10;
                        if (Far(x, z, homeX, homeZ) < 100) ridge = 0;
                        if (ridge > 80 && ridge < 960) crag[At(x, z)] = true;
                        return high + ridge * 22 * M / 1024;
                    }
                    case LandKind.River:
                        return land * 2 / 5;
                    default:
                        return land;
                }
            }

            /// <summary>Cliffs: high ground right at the sea's edge along part of the shore.</summary>
            private int ShoreCap(int i, int x, int z)
            {
                int e = shore[i], cap = Bank(e);
                if (kind != LandKind.Coast && kind != LandKind.Islands || e <= 130) return cap;
                if (Drift(x, z, 170, salt + 64) < 2350 || Far(x, z, homeX, homeZ) < 150) return cap;
                if (e < 320) crag[i] = true;
                return Math.Max(cap, Math.Min(3200, 26 + (e - 130) * 24));
            }

            /// <summary>One lighthouse at the largest water, then one radio tower on the best high place.</summary>
            private void Towers()
            {
                int bestX = 0, bestZ = 0, best = No;
                // First as one would like it, then with less and less asked.
                for (int ask = 0; ask < 3 && best == No; ask++)
                for (int z = 5; z < C - 5; z++)
                for (int x = 5; x < C - 5; x++)
                {
                    int c = z * C + x, e = lake[c], mx = Middle(x), mz = Middle(z);
                    if (e < 150 || e > (ask < 2 ? 320 : 600) || shore[c] < 150) continue;
                    // Not the bank of a pool or a stream.
                    if (!Salt && waters.Count > 0 && kind != LandKind.River && ShoreOf(waters[0], mx, mz) > e + 30) continue;
                    int far = Far(mx, mz, homeX, homeZ);
                    if (far < (ask < 2 ? 150 : 60) || Far(mx, mz, Mid, Mid) > Reach || !Room(mx, mz, 12) || Slope(c) > 90 + ask * 60) continue;
                    bool afoot = walk[c] != Never;
                    // The story needs the light: one walks there on every land.
                    if (!afoot) continue;
                    int score = Math.Min(far, 420) * 2 - Slope(c) * 3 + Drift(mx, mz, 90, salt + 65) / 8;
                    if (score <= best) continue;
                    best = score;
                    bestX = mx;
                    bestZ = mz;
                }
                if (best != No) Put(PlaceType.Lighthouse, bestX, bestZ, Yaw(homeX - bestX, homeZ - bestZ), 12, 0);

                best = No;
                for (int ask = 0; ask < 3 && best == No; ask++)
                for (int z = 5; z < C - 5; z += 2)
                for (int x = 5; x < C - 5; x += 2)
                {
                    int c = z * C + x, mx = Middle(x), mz = Middle(z);
                    if (walk[c] == Never || shore[c] < 250 - ask * 40 || Slope(c) > 80 + ask * 40 || h[c] > 52 * M) continue;
                    int far = Far(mx, mz, homeX, homeZ);
                    if (far < 230 - ask * 80 || Far(mx, mz, Mid, Mid) > Reach || !Room(mx, mz, 12)) continue;
                    int score = h[c] - Slope(c) * 4 + Math.Min(far, 400) * 2;
                    if (score <= best) continue;
                    best = score;
                    bestX = mx;
                    bestZ = mz;
                }
                if (best != No) Put(PlaceType.RadioTower, bestX, bestZ, Yaw(homeX - bestX, homeZ - bestZ), 12, 0);
            }

            /// <summary>A rowing boat by the cabin, and one by the lighthouse if water lies between.</summary>
            private void Boats(WorldData world)
            {
                bool[] open = Salt ? OpenSea() : null;
                Moor(world, homeX, homeZ, open);
                foreach (MapPlace p in spots)
                    if (p.Type == PlaceType.Lighthouse && walk[At((int)p.X + Mid, (int)p.Z + Mid)] == Never)
                        Moor(world, (int)p.X + Mid, (int)p.Z + Mid, open);
            }

            /// <summary>The water one can row to from the edge of the world: no pool shut in by the land.</summary>
            private bool[] OpenSea()
            {
                var open = new bool[Field.Cells];
                var next = new Stack<int>();
                void Try(int c)
                {
                    if (open[c] || lake[c] > -10) return;
                    open[c] = true;
                    next.Push(c);
                }
                for (int i = 0; i < C; i++)
                {
                    Try(i);
                    Try((C - 1) * C + i);
                    Try(i * C);
                    Try(i * C + C - 1);
                }
                while (next.Count > 0)
                {
                    int c = next.Pop(), x = c % C;
                    if (x > 0) Try(c - 1);
                    if (x < C - 1) Try(c + 1);
                    if (c >= C) Try(c - C);
                    if (c < Field.Cells - C) Try(c + C);
                }
                return open;
            }

            /// <summary>A boat on the water nearest to here that lies by ground one can walk to (or stands on, on the light's rock).</summary>
            private void Moor(WorldData world, int px, int pz, bool[] open)
            {
                bool cutOff = walk[At(px, pz)] == Never && Far(px, pz, homeX, homeZ) > 40;
                var near = new List<(int far, int c)>();
                for (int z = 4; z < C - 4; z++)
                for (int x = 4; x < C - 4; x++)
                {
                    int c = z * C + x, e = lake[c];
                    if (e > 20 || e < -60) continue;
                    // Not under the house's own deck.
                    if (Built(Middle(x), Middle(z))) continue;
                    near.Add((Far(Middle(x), Middle(z), px, pz), c));
                }
                near.Sort();
                foreach ((int _, int c) in near)
                {
                    int x = c % C, z = c / C;
                    bool land = cutOff;
                    for (int dz = -2; dz <= 2 && !land; dz++)
                    for (int dx = -2; dx <= 2 && !land; dx++)
                        land = walk[c + dz * C + dx] != Never && lake[c + dz * C + dx] < 60;
                    bool out_ = open == null;
                    for (int dz = -1; dz <= 1 && !out_; dz++)
                    for (int dx = -1; dx <= 1 && !out_; dx++)
                        out_ = open[c + dz * C + dx];
                    if (!land || !out_) continue;
                    Front(Middle(x), Middle(z), out int fx, out int fz);
                    // It lies along the shore.
                    var boat = new Thing { Kind = ThingKind.Boat, Yaw = Field.Yaw(fz, -fx) };
                    for (int dz = -1; dz <= 1; dz++)
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        boat.X = Middle(x) + dx - Mid;
                        boat.Z = Middle(z) + dz - Mid;
                        if (!Things.Floats(world, boat.X, boat.Z, boat.Yaw) || !Boardable(world, boat)) continue;
                        world.Things.Add(boat);
                        return;
                    }
                }
            }

            /// <summary>Is there dry ground to get in from? Explorer reaches 2.8 m.</summary>
            private static bool Boardable(WorldData world, in Thing boat)
            {
                for (int turn = 0; turn < 16; turn++)
                {
                    Way(turn, out int wx, out int wz);
                    if (world.Height(boat.X + wx * 2.5f / 1024f, boat.Z + wz * 2.5f / 1024f) > WorldData.WaterLevel + .03f) return true;
                }
                return false;
            }
        }
    }
}
