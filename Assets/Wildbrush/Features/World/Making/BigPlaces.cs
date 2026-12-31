using System;
using System.Collections.Generic;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class BigMaker
    {
        private sealed partial class Plan
        {
            /// <summary>Steepest step a walk takes, in 256ths of a metre a metre: 27 degrees, so the ground's own small bumps leave it below 35.</summary>
            private const int Climb = 128;
            /// <summary>The least metres between the rims of two places.</summary>
            private const int Apart = 22;
            /// <summary>No place farther from the middle than this: beyond it the mountains rise.</summary>
            private const int Reach = 590;
            private const int Never = int.MaxValue;
            /// <summary>How high the meadow under the plan lies on the whole, in 256ths of a metre (WorldData.Base).</summary>
            private const int Meadow = 238;

            /// <summary>How far on foot from the cabin (ten a metre and more uphill), and where one came from.</summary>
            private readonly int[] walk = new int[Cells], back = new int[Cells];
            private readonly List<List<(int x, int z)>> trails = new List<List<(int x, int z)>>();

            private static readonly int[] StepX = { 1, -1, 0, 0, 1, 1, -1, -1 }, StepZ = { 0, 0, 1, -1, 1, -1, 1, -1 };

            /// <summary>Every way on foot from the cabin, shortest and gentlest first. Water stops it.</summary>
            public IEnumerable<int> Walks()
            {
                const int rings = 512;
                var ring = new List<int>[rings];
                for (int i = 0; i < rings; i++) ring[i] = new List<int>();
                for (int i = 0; i < Cells; i++) walk[i] = Never;
                // Every way begins in the yard before the steps, and none leads through the house.
                Yard(105, -25, out int yardX, out int yardZ);
                int home = At(yardX / 10, yardZ / 10), left = 1, taken = 0;
                walk[home] = 0;
                back[home] = home;
                ring[0].Add(home);
                for (int at = 0; left > 0; at++)
                {
                    List<int> now = ring[at % rings];
                    for (int k = 0; k < now.Count; k++)
                    {
                        int c = now[k], x = c % C, z = c / C;
                        left--;
                        if (walk[c] != at) continue;
                        // Thickets and soft ground, so that no way is drawn with a ruler.
                        int rough = Drift(Middle(x), Middle(z), 46, salt + 71) / 60;
                        for (int s = 0; s < 8; s++)
                        {
                            int nx = x + StepX[s], nz = z + StepZ[s], n = nz * C + nx, far = s < 4 ? 40 : 57;
                            if (nx < 2 || nz < 2 || nx >= C - 2 || nz >= C - 2 || shore[n] < 25) continue;
                            int rise = Math.Abs(h[n] - h[c]);
                            if (House(Middle(nx), Middle(nz))) continue;
                            if (rise * 10 > far * Climb || Far(Middle(nx), Middle(nz), Mid, Mid) > 700) continue;
                            int cost = at + far + rise / 6 + rough;
                            if (cost >= walk[n]) continue;
                            walk[n] = cost;
                            back[n] = c;
                            ring[cost % rings].Add(n);
                            left++;
                        }
                        if (++taken % 3000 == 0) yield return taken;
                    }
                    now.Clear();
                }
            }

            /// <summary>Within the house or so near it that no way leads there.</summary>
            private bool House(int x, int z)
            {
                Indoors(x, z, out int right, out int ahead);
                return right > -11 && right < 7 && ahead > -10 && ahead < 14;
            }

            /// <summary>Metres to the nearest place that is there already, lakes not counted; at most this many.</summary>
            private int Lonely(int x, int z, int most)
            {
                foreach (MapPlace p in spots)
                    if (p.Type != PlaceType.Lake)
                        most = Math.Min(most, Far(x, z, (int)p.X + Mid, (int)p.Z + Mid));
                return most;
            }

            /// <summary>Would the land made level here still have a gentle way in, from at least three of eight sides?</summary>
            private bool Open(int x, int z, int radius)
            {
                int ways = 0, soft = radius * 7 / 4 + 6;
                for (int turn = 0; turn < 16; turn += 2)
                {
                    Way(turn, out int wx, out int wz);
                    int rim = At(x + wx * soft / 1024, z + wz * soft / 1024);
                    // The land falls or rises to the level place within the soft ring round it.
                    if (walk[rim] != Never && Math.Abs(h[rim] - h[At(x, z)]) < (soft - radius) * 80) ways++;
                }
                return ways >= 3;
            }

            private bool Room(int x, int z, int radius)
            {
                foreach (MapPlace p in spots)
                    if (p.Type != PlaceType.Lake && Far(x, z, (int)p.X + Mid, (int)p.Z + Mid) < radius + (int)p.Radius + Apart)
                        return false;
                return true;
            }

            private const int No = int.MinValue;

            /// <summary>
            /// The best of many spots one can walk to, between two distances from the cabin, dry and not steep.
            /// <paramref name="like"/> says how good one is: position, square, slope.
            /// </summary>
            private bool Find(int radius, int least, int most, int steepest, Func<int, int, int, int, int> like, out int bx, out int bz)
            {
                bx = bz = 0;
                int best = No;
                for (int round = 0; round < 4 && best == No; round++)
                for (int t = 0; t < 320; t++)
                {
                    int x, z;
                    if (most < 400)
                    {
                        x = homeX + dice.Between(-most, most);
                        z = homeZ + dice.Between(-most, most);
                    }
                    else
                    {
                        x = Mid + dice.Between(-Reach, Reach);
                        z = Mid + dice.Between(-Reach, Reach);
                    }
                    int c = At(x, z), home = Far(x, z, homeX, homeZ);
                    if (home < least || home > most || walk[c] == Never || shore[c] < (radius + 9) * 10) continue;
                    if (Far(x, z, Mid, Mid) > Reach || !Room(x, z, radius) || !Open(x, z, radius)) continue;
                    // The foot of the mountains is the end of the world.
                    if (h[c] > 46 * M) continue;
                    int slope = Slope(c);
                    if (slope > steepest * (3 + round) / 3) continue;
                    int score = like(x, z, c, slope);
                    if (score <= best) continue;
                    best = score;
                    bx = x;
                    bz = z;
                }
                return best != No;
            }

            private void Put(PlaceType type, int x, int z, int yaw, int radius, int look, bool level = true)
            {
                spots.Add(new MapPlace { Type = type, X = x - Mid, Z = z - Mid, Yaw = yaw, Radius = radius, Look = look });
                if (level) pads.Add(new Pad { X = x, Z = z, Flat = radius, Soft = radius + 6 + radius * 3 / 4, Level = h[At(x, z)] });
            }

            private int DownYaw(int x, int z)
            {
                Downhill(x, z, 14, out int wx, out int wz);
                return Yaw(wx, wz);
            }

            private int[] Shuffled(int count)
            {
                var all = new int[count];
                for (int i = 0; i < count; i++)
                {
                    int k = dice.Below(i + 1);
                    all[i] = all[k];
                    all[k] = i;
                }
                return all;
            }

            /// <summary>How deep this spot lies in the woods, before anything was cleared: 0 to 1024.</summary>
            private int Deep(int x, int z) => Smooth(1300, 2600, Woodiness(x, z));

            public IEnumerable<int> Places()
            {
                // The house itself: level ground half a metre above the lake, a little beyond its walls and its yard.
                pads.Add(new Pad { X = homeX, Z = homeZ, Flat = 17, Soft = 40, Level = -65 });
                pads.Add(new Pad { X = startX, Z = startZ, Flat = 5, Soft = 16, Level = Math.Max(-40, Math.Min(150, h[At(startX, startZ)] + Meadow)) });
                int home = pads.Count;

                if (Find(6, 86, 156, 60, (x, z, c, s) => Deep(x, z) - s * 4, out int fx, out int fz)) Put(PlaceType.FoxDen, fx, fz, DownYaw(fx, fz), 6, 0);
                yield return 1;
                Caves();
                yield return 2;
                Lookouts();
                yield return 3;

                int dens = dice.Between(1, 3);
                for (int i = 0; i < dens; i++)
                    if (Find(10, 270, 900, 70, (x, z, c, s) => Deep(x, z) + s * 6 + Lonely(x, z, 200) * 4, out int x0, out int z0))
                        Put(PlaceType.BearDen, x0, z0, DownYaw(x0, z0), 10, i);
                yield return 4;

                // Clay lies low and near water, stone where the ground is steep.
                if (Find(11, 110, 430, 55, (x, z, c, s) => 1500 - Math.Abs(shore[c] - 260) * 3 + Lonely(x, z, 180) * 2, out int cx, out int cz))
                    Put(PlaceType.Quarry, cx, cz, DownYaw(cx, cz), 11, 0);
                if (Find(12, 150, 560, 95, (x, z, c, s) => s * 14 + Lonely(x, z, 180) * 3, out int qx, out int qz))
                    Put(PlaceType.Quarry, qx, qz, DownYaw(qx, qz), 12, 1);
                yield return 5;

                int[] ruins = Shuffled(6);
                int many = dice.Between(3, 6);
                for (int i = 0; i < many; i++)
                {
                    int look = ruins[i], radius = look == 0 || look == 4 ? 14 : look == 5 ? 8 : 12;
                    // A ring of stones likes a height, a house and a well low ground.
                    int high = look == 4 || look == 2 ? 1 : look == 1 || look == 5 ? -1 : 0;
                    if (Find(radius, i == 0 ? 130 : 180, i == 0 ? 300 : 900, 42, (x, z, c, s) => Lonely(x, z, 230) * 8 - s * 5 + high * h[c] / 20, out int x0, out int z0))
                        Put(PlaceType.Ruin, x0, z0, DownYaw(x0, z0), radius, look);
                    yield return 6;
                }
                int camps = dice.Between(2, 5);
                for (int i = 0; i < camps; i++)
                {
                    if (Find(9, 170, 900, 38, (x, z, c, s) => Lonely(x, z, 240) * 7 + Smooth(700, 150, shore[c]) - s * 4, out int x0, out int z0))
                        Put(PlaceType.Camp, x0, z0, DownYaw(x0, z0), 9, dice.Below(3));
                    yield return 7;
                }
                if (dice.Below(2) == 0 && Find(6, 260, 900, 60, (x, z, c, s) => Deep(x, z) + Lonely(x, z, 200) * 3, out int ox, out int oz))
                    Put(PlaceType.FoxDen, ox, oz, DownYaw(ox, oz), 6, 1);
                foreach (int piece in Growing(PlaceType.Clearing, dice.Between(3, 6), 16, 24)) yield return piece;
                foreach (int piece in Growing(PlaceType.BerryPatch, dice.Between(3, 6), 10, 14)) yield return piece;
                foreach (int piece in Growing(PlaceType.MushroomWood, dice.Between(3, 6), 14, 20)) yield return piece;

                OnTheMeadow(home);
                yield return 9;
            }

            /// <summary>Spots where something grows: the first near the cabin, the others where nothing else is yet.</summary>
            private IEnumerable<int> Growing(PlaceType type, int count, int small, int large)
            {
                for (int i = 0; i < count; i++)
                {
                    int radius = dice.Between(small, large);
                    bool near = i == 0;
                    if (Find(radius, near ? 60 : 150, near ? 230 : 900, 60, (x, z, c, s) => Lonely(x, z, near ? 100 : 260) * 8 - s * 4
                            + (type == PlaceType.MushroomWood ? Deep(x, z) / 2 : 0), out int x0, out int z0))
                        Put(type, x0, z0, dice.Below(360), radius, dice.Below(4), type == PlaceType.Clearing);
                    yield return 8;
                }
            }

            /// <summary>
            /// Mouths in a slope that rises behind them. The nearest is a cave worth the way, 150 to 300 metres
            /// from the cabin; where the land behind is too low for the tunnel, a spur of the hill is laid over it.
            /// </summary>
            private void Caves()
            {
                int count = dice.Between(2, 4), first = dice.Between(1, 2);
                for (int i = 0; i < count; i++)
                {
                    bool near = i == 0;
                    int Like(int x, int z, int c, int slope)
                    {
                        if (h[c] < 5 * M || !Downhill(x, z, 14, out int wx, out int wz)) return No;
                        int cover = 0;
                        for (int s = 12; s <= 84; s += 12)
                        for (int side = -20; side <= 20; side += 20)
                        {
                            int bx = x - (wx * s + wz * side) / 1024, bz = z - (wz * s - wx * side) / 1024, b = At(bx, bz);
                            if (shore[b] < 260 || !Room(bx, bz, 2)) return No;
                            cover += Math.Max(-900, Math.Min(0, h[b] - h[c] - s * 24));
                        }
                        return cover / 8 + Math.Min(h[c], 14 * M) / 4 + Math.Min(slope, 80) * 6 + (near ? 0 : Lonely(x, z, 260) * 4);
                    }
                    if (!Find(9, near ? 160 : 315, near ? 288 : 900, 90, Like, out int cx, out int cz)) continue;
                    Downhill(cx, cz, 14, out int fx, out int fz);
                    Put(PlaceType.Cave, cx, cz, Yaw(fx, fz), 9, near ? first : i == 1 ? 0 : dice.Below(3), false);
                    int level = h[At(cx, cz)];
                    // Level in front of the mouth; behind it the hill goes on.
                    pads.Add(new Pad { X = cx + fx * 5 / 1024, Z = cz + fz * 5 / 1024, Flat = 8, Soft = 15, Level = level });
                    Spur(cx, cz, fx, fz, level);
                }
            }

            private void Spur(int cx, int cz, int fx, int fz, int level)
            {
                const int reach = 112;
                for (int z = Clamp((cz - reach) / Side); z <= Clamp((cz + reach) / Side); z++)
                for (int x = Clamp((cx - reach) / Side); x <= Clamp((cx + reach) / Side); x++)
                {
                    int dx = Middle(x) - cx, dz = Middle(z) - cz;
                    int behind = -(dx * fx + dz * fz) >> 10, aside = Math.Abs((dx * fz - dz * fx) >> 10);
                    if (behind < 0 || aside > 44) continue;
                    int share = Smooth(44, 20, aside) * Smooth(108, 84, behind) >> 10;
                    int wanted = level + Math.Min(behind, 40) * 44, i = z * C + x;
                    if (h[i] < wanted) h[i] = Mix(h[i], wanted, share);
                }
            }

            /// <summary>A tower on one or two of the high places.</summary>
            private void Lookouts()
            {
                int count = dice.Between(1, 2), kind = dice.Below(2);
                foreach (int n in Shuffled(hills.Count))
                {
                    if (count == 0) return;
                    Hill hill = hills[n];
                    int best = No, bx = 0, bz = 0;
                    for (int z = hill.Z - 44; z <= hill.Z + 44; z += Side)
                    for (int x = hill.X - 44; x <= hill.X + 44; x += Side)
                    {
                        int c = At(x, z);
                        if (walk[c] == Never || shore[c] < 250 || Slope(c) > 80 || !Room(x, z, 12) || h[c] - Slope(c) * 4 <= best) continue;
                        best = h[c] - Slope(c) * 4;
                        bx = x;
                        bz = z;
                    }
                    if (best == No) continue;
                    Put(kind == 0 ? PlaceType.RadioTower : PlaceType.Lighthouse, bx, bz, Yaw(homeX - bx, homeZ - bz), 12, 0);
                    kind = 1 - kind;
                    count--;
                }
            }

            /// <summary>Levels were read from the plan, which starts at the meadow: from here on they are true heights.</summary>
            private void OnTheMeadow(int from)
            {
                for (int i = from; i < pads.Count; i++)
                {
                    Pad pad = pads[i];
                    pad.Level += Meadow;
                    pads[i] = pad;
                }
            }

            /// <summary>Is this a place one comes upon, and that has a front to come to?</summary>
            private static bool Faces(PlaceType type) =>
                type == PlaceType.Ruin || type == PlaceType.Camp || type == PlaceType.RadioTower || type == PlaceType.Lighthouse;

            /// <summary>
            /// Turns ruins, camps and towers so that one comes upon their front, with something behind them: a lake if
            /// there is one, else land that falls away. Yaw is the way in; one looks against it.
            /// </summary>
            private void Turn()
            {
                for (int i = 0; i < spots.Count; i++)
                {
                    MapPlace p = spots[i];
                    int x = (int)p.X + Mid, z = (int)p.Z + Mid, c = At(x, z);
                    if (!Faces(p.Type) || walk[c] == Never) continue;
                    for (int far = 0; far < (int)p.Radius + 16 && back[c] != c; c = back[c]) far = Far(x, z, Middle(back[c] % C), Middle(back[c] / C));
                    int cameX = Middle(c % C) - x, cameZ = Middle(c / C) - z, came = Math.Max(1, Far(0, 0, cameX, cameZ));
                    int best = No, bestX = 0, bestZ = 1024;
                    for (int turn = 0; turn < 16; turn++)
                    {
                        Way(turn, out int wx, out int wz);
                        int met = (wx * cameX + wz * cameZ) / came;
                        // At most 60 degrees aside from the way one comes.
                        if (met < 500) continue;
                        int view = 0;
                        for (int far = 24; far <= 144; far += 20)
                            if (lake[At(x - wx * far / 1024, z - wz * far / 1024)] < -10) view += 190;
                        for (int far = 30; far <= 70; far += 20)
                            view += Math.Max(-250, Math.Min(150, (h[At(x, z)] - h[At(x - wx * far / 1024, z - wz * far / 1024)]) / 10));
                        if (Hidden(p, x, z, wx, wz)) view -= 900;
                        if (met + view <= best) continue;
                        best = met + view;
                        bestX = wx;
                        bestZ = wz;
                    }
                    if (best == No) continue;
                    p.Yaw = Yaw(bestX, bestZ);
                    spots[i] = p;
                }
            }

            /// <summary>Does a hump of the land hide a place from someone fifteen metres before its rim?</summary>
            private bool Hidden(MapPlace p, int x, int z, int wx, int wz)
            {
                int rim = (int)p.Radius, far = rim + 15, foot = h[At(x, z)] + M / 2, eye = h[At(x + wx * far / 1024, z + wz * far / 1024)] + 420;
                for (int s = rim; s < far; s += 3)
                    if (h[At(x + wx * s / 1024, z + wz * s / 1024)] > foot + (eye - foot) * s / far) return true;
                return false;
            }

            /// <summary>The front of a place, 1024 long, to the nearest degree or so.</summary>
            private static void Front(MapPlace p, out int fx, out int fz)
            {
                double turn = p.Yaw * Math.PI / 180;
                fx = (int)Math.Round(Math.Sin(turn) * 1024);
                fz = (int)Math.Round(Math.Cos(turn) * 1024);
            }

            /// <summary>Old footpaths: from the yard to every place somebody once walked to. They share their first part.</summary>
            private void Ways()
            {
                foreach (MapPlace p in spots)
                    if (Faces(p.Type) || p.Type == PlaceType.Cave) Trail(p);
            }

            private void Trail(MapPlace p)
            {
                int x = (int)p.X + Mid, z = (int)p.Z + Mid, c = At(x, z), rim = (int)p.Radius + 5;
                if (walk[c] == Never) return;
                Front(p, out int fx, out int fz);
                // It comes in from the front, whatever way it came till then.
                var path = new List<(int x, int z)> { (x * 10 + fx * 30 / 1024, z * 10 + fz * 30 / 1024), (x * 10 + fx * rim * 10 / 1024, z * 10 + fz * rim * 10 / 1024) };
                Follow(path, c, (rim + 3) * 10, 5);
                Yard(105, -8, out int yardX, out int yardZ);
                path.Add((yardX, yardZ));
                trails.Add(path);
            }

            /// <summary>The way of Walks from a square to the yard, softened, from so far (tenths of a metre) round the last point of the path.</summary>
            private void Follow(List<(int x, int z)> path, int c, int from, int sway)
            {
                (int fromX, int fromZ) = path[0];
                int had = path.Count;
                var steps = new List<(int x, int z)>();
                for (; back[c] != c; c = back[c]) steps.Add((Middle(c % C) * 10, Middle(c / C) * 10));
                const int soft = 5;
                for (int k = 0; k < steps.Count; k++)
                {
                    if (path.Count == had && Far(steps[k].x, steps[k].z, fromX, fromZ) < from) continue;
                    // Near the yard it is not softened: the corner of the house is near.
                    int sx, sz, wide = Math.Min(soft, steps.Count - 1 - k);
                    for (;; wide--)
                    {
                        sx = sz = 0;
                        for (int j = -wide; j <= wide; j++)
                        {
                            (int px, int pz) = steps[Math.Max(0, k + j)];
                            sx += px;
                            sz += pz;
                        }
                        sx /= 2 * wide + 1;
                        sz /= 2 * wide + 1;
                        // Nor where it would cut through a bay or the house.
                        if (wide <= 0 || shore[At(sx / 10, sz / 10)] >= 40 && !House(sx / 10, sz / 10)) break;
                    }
                    // It wanders a little more; two paths that run together wander together.
                    path.Add((sx + (Noise(sx, sz, 340, salt + 72) - 2048) * wide * sway / 2048, sz + (Noise(sx, sz, 340, salt + 73) - 2048) * wide * sway / 2048));
                }
            }
        }
    }
}
