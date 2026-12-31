using System;
using System.Collections.Generic;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class BigMaker
    {
        private sealed partial class Plan
        {
            private struct Water
            {
                public int X, Z;
                /// <summary>Tenths of a metre from the middle to the shore sideways; along it is Stretch tenths of that.</summary>
                public int Across, Stretch;
                public int WayX, WayZ;
                /// <summary>Metres: a circle of the same size.</summary>
                public int Radius;
            }

            private struct Hill
            {
                public int X, Z, Radius, High;
            }

            private readonly List<Water> waters = new List<Water>();
            private readonly List<Hill> hills = new List<Hill>();
            private readonly List<(List<(int x, int z)> path, bool spring)> streams = new List<(List<(int x, int z)>, bool)>();
            private int homeX, homeZ, frontX, frontZ, startX, startZ;
            /// <summary>From the cabin's middle to the water in front of its deck, in tenths of a metre.</summary>
            private int ToShore => Salt ? 160 : 100;

            /// <summary>Tenths of a metre from here to this lake's shore, below zero in it.</summary>
            private int ShoreOf(in Water w, int x, int z)
            {
                int dx = x - w.X, dz = z - w.Z;
                int along = (dx * w.WayX + dz * w.WayZ) * 10 >> 10, aside = (dx * w.WayZ - dz * w.WayX) * 10 >> 10;
                int round = Root((long)(along * 10 / w.Stretch) * (along * 10 / w.Stretch) + (long)aside * aside);
                // Far from the shore nobody asks how it runs.
                if (round > w.Across * 3 + 600) return round - w.Across;
                int period = Math.Max(24, w.Across / 11);
                return round - w.Across + (int)((long)(Drift(x, z, period, salt + 41) - 2048) * w.Across * 44 / 204800)
                       + (int)((long)(Drift(x, z, period / 2, salt + 43) - 2048) * w.Across * 11 / 204800)
                       + (Drift(x, z, 27, salt + 42) - 2048) * 35 / 2048;
            }

            public IEnumerable<int> Land() => kind == LandKind.Valley ? Lakes() : OtherLand();

            private IEnumerable<int> Lakes()
            {
                int size = dice.Between(105, 140), off = dice.Between(20, 110), stretch = dice.Between(12, 20);
                int side = dice.Below(2) == 0 ? 1 : -1;
                // Long like the valley it lies in.
                var big = new Water
                {
                    X = Mid + ax * off * side / 1024, Z = Mid + az * off * side / 1024, Radius = size, Stretch = stretch,
                    WayX = ax, WayZ = az, Across = Sideways(size, stretch)
                };
                waters.Add(big);
                foreach (int piece in Fill(big)) yield return piece;
                foreach (int piece in Home()) yield return piece;
                HomeHill();
                Islets();

                int more = dice.Between(1, 4);
                for (int n = 0; n < more; n++)
                {
                    int radius = n == 0 ? dice.Between(44, 62) : dice.Between(26, 46);
                    if (!Room(radius, out int x, out int z) && !Room(radius = 26, out x, out z)) continue;
                    Way(dice.Below(16), out int wx, out int wz);
                    int longer = dice.Between(10, 18);
                    var one = new Water { X = x, Z = z, Radius = radius, Stretch = longer, WayX = wx, WayZ = wz, Across = Sideways(radius, longer) };
                    waters.Add(one);
                    foreach (int piece in Fill(one)) yield return piece;
                }
                foreach (Water w in waters)
                    spots.Add(new MapPlace { Type = PlaceType.Lake, X = w.X - Mid, Z = w.Z - Mid, Radius = w.Radius });

                Array.Copy(lake, shore, shore.Length);
                Join();
                foreach ((List<(int x, int z)> path, bool _) in streams)
                    foreach (int piece in Valley(path)) yield return piece;
                FarHills();
                yield return 0;
            }

            /// <summary>Tenths of a metre to the shore sideways, for the same water however long it is.</summary>
            private static int Sideways(int radius, int stretch) => radius * 1000 / Root(stretch * 1000);

            /// <summary>Lays a lake among the others.</summary>
            private IEnumerable<int> Fill(Water w)
            {
                bool first = waters.Count == 1;
                for (int z = 0, i = 0; z < C; z++)
                {
                    for (int x = 0; x < C; x++, i++)
                    {
                        int e = ShoreOf(w, Middle(x), Middle(z));
                        lake[i] = first ? e : Math.Min(lake[i], e);
                    }
                    if (z % 8 == 7) yield return z;
                }
            }

            /// <summary>The way of the sun at the hour one sets out (Atmosphere turns it by 15 degrees an hour), 1024 long.</summary>
            private const int SunX = -274, SunZ = 987;

            /// <summary>The longest way round the shore from the first view to the cabin's yard, in tenths of a metre.</summary>
            private const int Stroll = 1000;

            /// <summary>
            /// Where the cabin stands and where one first sees it: two spots on the shore of the big lake with the
            /// water between them and a short walk round it, the glass front of the cabin turned towards both.
            /// </summary>
            private IEnumerable<int> Home()
            {
                var edge = new List<int>();
                for (int z = 6; z < C - 6; z++)
                for (int x = 6; x < C - 6; x++)
                    if (lake[z * C + x] >= 0 && lake[z * C + x] < 40)
                        edge.Add(z * C + x);
                // In the wider lands: only the shores about where the house is wanted, so that the search stays short.
                if (kind == LandKind.Valley) nearX = nearZ = Mid;
                else
                {
                    List<int> about = edge.FindAll(e => Far(Middle(e % C), Middle(e / C), nearX, nearZ) < 190);
                    if (about.Count > 0) edge = about;
                    if (edge.Count > 300)
                    {
                        var thin = new List<int>();
                        for (int k = 0; k < edge.Count; k += 1 + edge.Count / 300) thin.Add(edge[k]);
                        edge = thin;
                    }
                }
                int best = int.MinValue, homeAt = edge[0];
                startX = Middle(edge[0] % C);
                startZ = Middle(edge[0] / C);
                for (int a = 0; a < edge.Count; a++)
                {
                    int c = edge[a], x = Middle(c % C), z = Middle(c / C);
                    Front(x, z, out int fx, out int fz);
                    // Dry land behind and on both sides of the house.
                    if (lake[At(x - fx * 30 / 1024, z - fz * 30 / 1024)] < 180 || lake[At(x - (fx * 14 + fz * 18) / 1024, z - (fz * 14 - fx * 18) / 1024)] < 40
                        || lake[At(x - (fx * 14 - fz * 18) / 1024, z - (fz * 14 + fx * 18) / 1024)] < 40) continue;
                    int hx = x + fx * (lake[c] - ToShore) / 10240, hz = z + fz * (lake[c] - ToShore) / 10240;
                    int middle = Math.Max(0, Far(x, z, nearX, nearZ) - (kind == LandKind.Valley ? 200 : 90)) * 3;
                    Dictionary<int, int> stroll = null;
                    foreach (int d in edge)
                    {
                        int sx = Middle(d % C), sz = Middle(d / C);
                        if (Math.Abs(sx - hx) > 90 || Math.Abs(sz - hz) > 90) continue;
                        Front(sx, sz, out int bx, out int bz);
                        sx -= bx * 6 / 1024;
                        sz -= bz * 6 / 1024;
                        int far = Far(hx, hz, sx, sz);
                        if (far < 56 || far > 78) continue;
                        int facing = ((sx - hx) * fx + (sz - hz) * fz) / far;
                        if (facing < 380) continue;
                        int wet = 0;
                        for (int k = 1; k < 12; k++)
                            if (lake[At(hx + (sx - hx) * k / 12, hz + (sz - hz) * k / 12)] < -10) wet++;
                        if (wet < 5) continue;
                        // Low over the lake and in the picture, if it can be had.
                        int sun = ((hx - sx) * SunX + (hz - sz) * SunZ) / far;
                        int score = wet * 170 + Math.Min(facing, 760) + Math.Min(sun, 850) - middle;
                        if (score <= best) continue;
                        stroll ??= Strolls(hx, hz, fx, fz);
                        if (!stroll.TryGetValue(At(sx, sz), out int walked)) continue;
                        score -= Math.Max(0, walked - Stroll) * 20;
                        if (score <= best) continue;
                        best = score;
                        homeAt = c;
                        startX = sx;
                        startZ = sz;
                    }
                    if (a % 4 == 0) yield return a;
                }
                int shoreX = Middle(homeAt % C), shoreZ = Middle(homeAt / C);
                Front(shoreX, shoreZ, out frontX, out frontZ);
                // The square lies a little inland; the house stands back from the water line itself.
                homeX = shoreX + frontX * (lake[homeAt] - ToShore) / 10240;
                homeZ = shoreZ + frontZ * (lake[homeAt] - ToShore) / 10240;

                for (int z = Clamp(homeZ / Side - 14); z <= Clamp(homeZ / Side + 14); z++)
                for (int x = Clamp(homeX / Side - 14); x <= Clamp(homeX / Side + 14); x++)
                {
                    int dx = Middle(x) - homeX, dz = Middle(z) - homeZ;
                    int ahead = (dx * frontX + dz * frontZ) * 10 >> 10, share = Smooth(46, 19, Root(dx * dx + dz * dz));
                    // Tenths of a metre to a straight shore in front of the deck.
                    lake[z * C + x] = Mix(lake[z * C + x], ToShore - ahead, share);
                }
                Settle();
            }

            /// <summary>How far it is on foot to the yard of a house that might stand here, round the water and round the house, in tenths of a metre.</summary>
            private Dictionary<int, int> Strolls(int hx, int hz, int fx, int fz)
            {
                const int rings = 64, most = Stroll + 200;
                var far = new Dictionary<int, int>();
                var ring = new List<int>[rings];
                for (int i = 0; i < rings; i++) ring[i] = new List<int>();
                // The yard before the steps, as in Walks.
                int yard = At(hx + (fz * 10 - fx * 3) / 1024, hz - (fx * 10 + fz * 3) / 1024);
                far[yard] = 0;
                ring[0].Add(yard);
                for (int at = 0; at <= most; at++)
                {
                    List<int> now = ring[at % rings];
                    foreach (int c in now)
                    {
                        if (far[c] != at) continue;
                        for (int s = 0; s < 8; s++)
                        {
                            int nx = c % C + StepX[s], nz = c / C + StepZ[s], n = nz * C + nx, cost = at + (s < 4 ? 40 : 57);
                            if (nx < 2 || nz < 2 || nx >= C - 2 || nz >= C - 2) continue;
                            int dx = Middle(nx) - hx, dz = Middle(nz) - hz, right = (dx * fz - dz * fx) >> 10, ahead = (dx * fx + dz * fz) >> 10;
                            // Round the house the shore will be straight.
                            if (dx * dx + dz * dz < 400 ? ahead > 7 : lake[n] < 30) continue;
                            if (right > -11 && right < 7 && ahead > -10 && ahead < 14) continue;
                            if (far.TryGetValue(n, out int was) && was <= cost) continue;
                            far[n] = cost;
                            ring[cost % rings].Add(n);
                        }
                    }
                    now.Clear();
                }
                return far;
            }

            /// <summary>
            /// From the cabin's own tenths of a metre (right, ahead; CabinPlan.json) to those of the map. The door is in
            /// the right wall, 3.9 and 2.0; the steps of the deck begin at 4.7 and 0 and go up ahead.
            /// </summary>
            private void Yard(int right, int ahead, out int x, out int z)
            {
                x = homeX * 10 + (frontX * ahead + frontZ * right) / 1024;
                z = homeZ * 10 + (frontZ * ahead - frontX * right) / 1024;
            }

            private void Indoors(int x, int z, out int right, out int ahead)
            {
                int dx = x - homeX, dz = z - homeZ;
                right = (dx * frontZ - dz * frontX) >> 10;
                ahead = (dx * frontX + dz * frontZ) >> 10;
            }

            /// <summary>Where the house, its deck or one of its rooms stands, now or one day? Whole metres.</summary>
            private bool Built(int x, int z)
            {
                Indoors(x, z, out int right, out int ahead);
                return ahead >= -7 && ahead < -3 ? right >= -8 && right <= 5 : ahead >= -3 && ahead < 14 && right >= -8 && right < (ahead < 0 ? 4 : 6);
            }

            /// <summary>The way to the open water from a spot on the shore, 1024 long.</summary>
            private void Front(int x, int z, out int fx, out int fz)
            {
                const int r = 14;
                fx = lake[At(x - r, z)] - lake[At(x + r, z)];
                fz = lake[At(x, z - r)] - lake[At(x, z + r)];
                int length = Math.Max(1, Root((long)fx * fx + (long)fz * fz));
                fx = fx * 1024 / length;
                fz = fz * 1024 / length;
            }

            /// <summary>One or two small islands in the big lake, out of the way of the cabin's view: something to row to.</summary>
            private void Islets()
            {
                int wanted = dice.Between(1, 2);
                for (int t = 0; t < 200 && wanted > 0; t++)
                {
                    int r = dice.Between(11, 17), x = waters[0].X + dice.Between(-160, 160), z = waters[0].Z + dice.Between(-160, 160);
                    if (lake[At(x, z)] > -(r + 22) * 10 || Far(x, z, homeX, homeZ) < 75 + r || Far(x, z, startX, startZ) < 45 + r) continue;
                    wanted--;
                    for (int iz = Clamp(z / Side - 10); iz <= Clamp(z / Side + 10); iz++)
                    for (int ix = Clamp(x / Side - 10); ix <= Clamp(x / Side + 10); ix++)
                    {
                        int mx = Middle(ix), mz = Middle(iz), e = (r - Far(mx, mz, x, z)) * 10 + (Drift(mx, mz, 19, salt + 44) - 2048) * 45 / 2048;
                        if (e > lake[iz * C + ix]) lake[iz * C + ix] = e;
                    }
                }
            }

            /// <summary>The first hill stands behind the cabin: its flank holds the first cave.</summary>
            private void HomeHill()
            {
                int best = int.MinValue;
                Hill hill = default;
                for (int t = 0; t < 80; t++)
                {
                    int aside = dice.Between(-900, 900), far = dice.Between(270, 330);
                    int wx = -frontX * 1024 + frontZ * aside, wz = -frontZ * 1024 - frontX * aside;
                    int length = Math.Max(1, Root((long)wx * wx + (long)wz * wz));
                    int x = homeX + (int)((long)wx * far / length), z = homeZ + (int)((long)wz * far / length);
                    int score = Math.Min(lake[At(x, z)] / 10, 220) - Math.Max(0, Far(x, z, Mid, Mid) - 420) * 2 - Math.Abs(aside) / 12;
                    if (score <= best) continue;
                    best = score;
                    hill = new Hill { X = x, Z = z };
                }
                hill.Radius = dice.Between(165, 190);
                hill.High = dice.Between(34, 42);
                hills.Add(hill);
            }

            /// <summary>Room for one more lake, away from the cabin, the hill and the other lakes: the lowest such spot.</summary>
            private bool Room(int radius, out int x, out int z)
            {
                x = z = Mid;
                int best = int.MaxValue;
                for (int t = 0; t < 160; t++)
                {
                    int cx = Mid + dice.Between(-500, 500), cz = Mid + dice.Between(-500, 500), from = Far(cx, cz, Mid, Mid);
                    if (from > 545 - radius || Far(cx, cz, homeX, homeZ) < 300 + radius || lake[At(cx, cz)] < (radius + 120) * 10) continue;
                    if (Far(cx, cz, hills[0].X, hills[0].Z) < hills[0].Radius * 3 / 4 + radius) continue;
                    int low = Natural(cx, cz);
                    if (low >= best) continue;
                    best = low;
                    x = cx;
                    z = cz;
                }
                return best < int.MaxValue;
            }

            /// <summary>Streams from lake to lake, never a ring of them, and one from the hills down the valley.</summary>
            private void Join()
            {
                for (int a = 1; a < waters.Count; a++)
                {
                    int near = 0;
                    for (int b = 1; b < a; b++)
                        if (Between(a, b) < Between(a, near)) near = b;
                    if (Between(a, near) < 460) Run(waters[a].X, waters[a].Z, waters[near].X, waters[near].Z, false);
                }
                Water big = waters[0];
                for (int turn = 0; turn < 2; turn++)
                {
                    int side = turn == 0 == (big.X - Mid) * ax + (big.Z - Mid) * az > 0 ? -1 : 1, far = dice.Between(430, 500);
                    if (Run(Mid + ax * far * side / 1024, Mid + az * far * side / 1024, big.X, big.Z, true)) break;
                }
            }

            private int Between(int a, int b) => Far(waters[a].X, waters[a].Z, waters[b].X, waters[b].Z) - waters[a].Radius - waters[b].Radius;

            /// <summary>One stream, if nothing is in its way.</summary>
            private bool Run(int x0, int z0, int x1, int z1, bool spring)
            {
                int length = Math.Max(1, Far(x0, z0, x1, z1));
                var path = new List<(int x, int z)>();
                for (int s = 0; s <= length; s++)
                {
                    // It swings from side to side but always comes on, so it can neither ring nor run beside itself.
                    int taper = Math.Min(60, Math.Min(s, length - s));
                    int off = (int)((long)(Noise(s, x0 + z1, 95, salt + 53) - 2048) * 460 / 2048) * taper / 60;
                    off += (Noise(s, x1 + z0, 31, salt + 54) - 2048) * taper / 2048;
                    path.Add((x0 * 10 + (x1 - x0) * 10 * s / length - (z1 - z0) * off / length,
                        z0 * 10 + (z1 - z0) * 10 * s / length + (x1 - x0) * off / length));
                }
                int land = 0, wet = 0, joined = 0;
                foreach ((int x, int z) in path)
                {
                    int px = x / 10, pz = z / 10;
                    if (lake[At(px, pz)] < 0)
                    {
                        // Into a lake and out again is a ring, and what lies in it cannot be reached.
                        if (land > 0) wet = 1;
                        continue;
                    }
                    if (wet > 0) return false;
                    land++;
                    if (lake[At(px, pz)] < 150) continue;
                    foreach ((List<(int x, int z)> other, bool _) in streams)
                        for (int k = 0; k < other.Count; k += 8)
                            if (Far(x, z, other[k].x, other[k].z) < 700) joined++;
                    if (Far(px, pz, homeX, homeZ) < 70 || Far(px, pz, startX, startZ) < 45) return false;
                    foreach (Hill hill in hills)
                        if (Far(px, pz, hill.X, hill.Z) < hill.Radius * 2 / 3) return false;
                }
                if (land < 60 || joined > 0) return false;
                streams.Add((path, spring));
                return true;
            }

            /// <summary>How far the land about a stream is from it.</summary>
            private IEnumerable<int> Valley(List<(int x, int z)> path)
            {
                const int reach = 30;
                for (int k = 0; k < path.Count; k += 4)
                {
                    int cx = path[k].x / 10 / Side, cz = path[k].z / 10 / Side;
                    for (int z = Clamp(cz - reach); z <= Clamp(cz + reach); z++)
                    for (int x = Clamp(cx - reach); x <= Clamp(cx + reach); x++)
                    {
                        int d = Far(path[k].x, path[k].z, Middle(x) * 10, Middle(z) * 10) - 20;
                        if (d < shore[z * C + x]) shore[z * C + x] = d;
                    }
                    if (k % 16 == 0) yield return k;
                }
            }

            /// <summary>One or two more high places, far from each other.</summary>
            private void FarHills()
            {
                int wanted = dice.Between(2, 3);
                for (int apart = 420; hills.Count < wanted && apart > 200; apart -= 60)
                for (int t = 0; t < 120 && hills.Count < wanted; t++)
                {
                    int x = Mid + dice.Between(-470, 470), z = Mid + dice.Between(-470, 470), r = dice.Between(140, 185);
                    if (Far(x, z, Mid, Mid) > 490 || Far(x, z, homeX, homeZ) < 330 || shore[At(x, z)] < (r - 10) * 10) continue;
                    if (hills.Exists(other => Far(x, z, other.X, other.Z) < apart)) continue;
                    hills.Add(new Hill { X = x, Z = z, Radius = r, High = r * dice.Between(21, 25) / 100 });
                }
            }

            /// <summary>The land before water and walkers had their say.</summary>
            private int Natural(int x, int z)
            {
                int wx = x + (Fractal(x, z, 240, salt + 1) - 2048) * 60 / 2048, wz = z + (Fractal(x, z, 240, salt + 4) - 2048) * 60 / 2048;
                int along = ((wx - Mid) * ax + (wz - Mid) * az) >> 10, aside = ((wx - Mid) * az - (wz - Mid) * ax) >> 10;
                int valley = Smooth(80, 440, Math.Abs(aside + (Noise(along + 2000, 0, 380, salt + 7) - 2048) * 90 / 2048));
                int land = valley * 26 * M >> 10;
                land += (int)((long)Fractal(wx, wz, 210, salt + 8) * 16 * M / 4096 * (380 + valley * 644 / 1024) >> 10);
                land += Noise(x, z, 64, salt + 11) * 3 * M / 4096;

                return land;
            }

            /// <summary>The far mountains: nearer on both sides of the valley than at its ends, with spurs that reach in.</summary>
            private int Mountain(int x, int z, int dry)
            {
                int far = Far(x, z, Mid, Mid);
                if (far < 430 || dry < 150) return 0;
                int aside = Math.Abs(((x - Mid) * az - (z - Mid) * ax) >> 10);
                int d = far + (Smooth(120, 560, aside) * 60 >> 10) + (Drift(x, z, 210, salt + 15) - 2048) * 75 / 2048;
                // Whatever the spurs do, the rim itself is closed.
                int rise = Math.Max(Smooth(560, 752, d), Smooth(640, 752, far));
                if (rise == 0) return 0;
                int wx = x + (Drift(x, z, 90, salt + 18) - 2048) * 34 / 2048, wz = z + (Drift(x, z, 90, salt + 19) - 2048) * 34 / 2048;
                int ridge = 4095 - Math.Abs(Drift(wx, wz, 170, salt + 16) - 2048) * 2;
                int crag = 4095 - Math.Abs(Drift(wx, wz, 58, salt + 17) - 2048) * 2;
                int high = 58 * M + ridge * 44 * M / 4096 + (Smooth(200, 800, rise) * (crag * 17 * M / 4096) >> 10);
                return (int)((long)rise * high >> 10) * Smooth(150, 1000, dry) >> 10;
            }

            /// <summary>How high the land may be this far from water, in tenths of a metre: a beach, a meadow, then hills.</summary>
            private static int Bank(int e)
            {
                if (e <= 20) return -230;
                if (e <= 120) return -230 + (e - 20) * 256 / 100;
                if (e <= 450) return 26 + (e - 120) * 28 / 10;
                return 950 + (e - 450) * 77 / 10;
            }

            public IEnumerable<int> Heights()
            {
                for (int z = 0, i = 0; z < C; z++)
                {
                    for (int x = 0; x < C; x++, i++)
                    {
                        int mx = Middle(x), mz = Middle(z), land = Natural(mx, mz);
                        foreach (Hill hill in hills)
                        {
                            int d = Far(mx, mz, hill.X, hill.Z);
                            if (d >= hill.Radius + 24) continue;
                            d += (Fractal(mx, mz, 80, salt + 21) - 2048) * 22 / 2048;
                            land += Smooth(hill.Radius, hill.Radius / 9, d) * hill.High * M >> 10;
                        }
                        h[i] = Math.Min(Shape(mx, mz, land), ShoreCap(i, mx, mz)) + (huge ? 0 : Mountain(mx, mz, shore[i]));
                    }
                    if (z % 4 == 3) yield return z;
                }
                foreach (int piece in Soften()) yield return piece;
                foreach (int piece in Weather()) yield return piece;
            }

            /// <summary>One gentle blur, so that a bank and a hill meet without a crease.</summary>
            private IEnumerable<int> Soften()
            {
                var was = (int[])h.Clone();
                for (int z = 1; z < C - 1; z++)
                {
                    for (int x = 1, i = z * C + 1; x < C - 1; x++, i++)
                        h[i] = (was[i] * 4 + (was[i - 1] + was[i + 1] + was[i - C] + was[i + C]) * 2
                                + was[i - C - 1] + was[i - C + 1] + was[i + C - 1] + was[i + C + 1]) / 16;
                    if (z % 24 == 0) yield return z;
                }
            }

            /// <summary>Loose ground slides until the valley has no step too steep to walk; the far mountains keep theirs.</summary>
            private IEnumerable<int> Weather()
            {
                for (int pass = 0; pass < 6; pass++)
                for (int z = 1; z < C - 1; z++)
                {
                    for (int k = 1; k < C - 1; k++)
                    {
                        int x = (pass & 1) == 0 ? k : C - 1 - k, i = z * C + x, low = i - 1;
                        if (h[i + 1] < h[low]) low = i + 1;
                        if (h[i - C] < h[low]) low = i - C;
                        if (h[i + C] < h[low]) low = i + C;
                        // Little by little steeper towards the mountains, so that no line shows where that begins.
                        int over = h[i] - h[low] - Side * M * 45 / 100;
                        if (over <= 0) continue;
                        over -= Math.Max(0, Far(Middle(x), Middle(z), Mid, Mid) - 520) * Side * M / 100;
                        if (over <= 0 || crag[i]) continue;
                        h[i] -= over / 2;
                        h[low] += over / 2;
                    }
                    if (z % 24 == 0) yield return z;
                }
            }

            /// <summary>A gorge: rock walls on both sides of a winding way that goes in at one end and out at the other.</summary>
            public IEnumerable<int> Gorge()
            {
                const int half = 118, deep = 17;
                int best = int.MinValue, gx = 0, gz = 0, wx = 0, wz = 0;
                for (int t = 0; t < 400; t++)
                {
                    int x = Mid + dice.Between(-480, 480), z = Mid + dice.Between(-480, 480);
                    Way(dice.Below(16), out int ux, out int uz);
                    int from = Far(x, z, Mid, Mid);
                    if (from > 500 || Far(x, z, homeX, homeZ) < 230) continue;
                    int least = int.MaxValue, most = int.MinValue, dry = Dry;
                    for (int s = -half; s <= half; s += half / 4)
                    {
                        int c = At(x + ux * s / 1024, z + uz * s / 1024);
                        least = Math.Min(least, h[c]);
                        most = Math.Max(most, h[c]);
                        dry = Math.Min(dry, shore[c]);
                    }
                    int top = int.MaxValue;
                    foreach (Hill hill in hills) top = Math.Min(top, Far(x, z, hill.X, hill.Z));
                    if (dry < 700 || top < 90) continue;
                    int score = Math.Min(h[At(x, z)], 24 * M) - (most - least) * 2 - Math.Max(0, from - 330) * 16;
                    if (score > best)
                    {
                        best = score;
                        gx = x;
                        gz = z;
                        wx = ux;
                        wz = uz;
                    }
                    if (t % 60 == 0) yield return t;
                }
                if (best == int.MinValue) yield break;
                var was = (int[])h.Clone();
                int Bend(int s) => (Noise(s + 1000, 0, 62, salt + 61) - 2048) * 17 / 2048;
                for (int z = Clamp((gz - half - 60) / Side); z <= Clamp((gz + half + 60) / Side); z++)
                {
                    for (int x = Clamp((gx - half - 60) / Side); x <= Clamp((gx + half + 60) / Side); x++)
                    {
                        int dx = Middle(x) - gx, dz = Middle(z) - gz, s = (dx * wx + dz * wz) >> 10;
                        if (Math.Abs(s) >= half) continue;
                        int bend = Bend(s), d = Math.Abs(((dx * wz - dz * wx) >> 10) - bend);
                        // Wider in the middle, so that one steps into a room.
                        int wide = 9 + Smooth(60, 0, Math.Abs(s)) * 6 / 1024;
                        if (d >= wide + 9) continue;
                        int floor = was[At(gx + (wx * s + wz * bend) / 1024, gz + (wz * s - wx * bend) / 1024)] - (Smooth(half, 22, Math.Abs(s)) * deep * M >> 10);
                        int i = z * C + x;
                        // The new lands lie low in places: there the way through must not dig down to water.
                        if (kind != LandKind.Valley) floor = Math.Max(floor, 0);
                        h[i] = Mix(h[i], Math.Min(h[i], floor), Smooth(wide + 9, wide, d));
                    }
                    if (z % 16 == 0) yield return z;
                }
            }
        }
    }
}
