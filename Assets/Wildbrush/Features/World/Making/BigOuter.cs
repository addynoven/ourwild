using System;
using System.Collections.Generic;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class BigMaker
    {
        private sealed partial class Plan
        {
            /// <summary>Metres a square of the track map is wide (as the country's), and nodes each way.</summary>
            private const int Node = Wide, Nodes = Squares;

            private static readonly PlaceType[] Kinds =
                { PlaceType.Ruin, PlaceType.Camp, PlaceType.BerryPatch, PlaceType.Clearing, PlaceType.Cave, PlaceType.MushroomWood, PlaceType.FoxDen };

            /// <summary>Another house far out: a plain cabin of the world itself.</summary>
            private readonly List<Cabin> cabins = new List<Cabin>();
            /// <summary>The old forest tracks, a piece at a time, in tenths of the plan's metres.</summary>
            private readonly List<(int ax, int az, int bx, int bz)> tracks = new List<(int, int, int, int)>();
            /// <summary>Where the tracks lead, in cells.</summary>
            private readonly List<(int x, int z)> far = new List<(int, int)>();

            /// <summary>Something to find in every kilometre round the valley, where there is land for it.</summary>
            private void Outer()
            {
                const int km = 1024;
                int next = dice.Below(Kinds.Length);
                for (int row = 0; row < WorldData.HugeSize / km; row++)
                for (int column = 0; column < WorldData.HugeSize / km; column++)
                for (int n = 0; n < 2; n++)
                {
                    bool second = cabins.Count == 0 && (row + column) % 3 == 1;
                    PlaceType type = Kinds[next % Kinds.Length];
                    for (int t = 0; t < 80; t++)
                    {
                        int x = column * km + dice.Between(60, km - 60), z = row * km + dice.Between(60, km - 60);
                        int out_ = Math.Max(Math.Abs(x - WorldData.HugeSize / 2), Math.Abs(z - WorldData.HugeSize / 2));
                        if (out_ < 800 || Far(x, z, WorldData.HugeSize / 2, WorldData.HugeSize / 2) > 1700) continue;
                        if (Coarse(country[Lake], x, z) < 300 || !Gentle(x, z) || Crowded(x, z, 160)) continue;
                        if (second)
                        {
                            cabins.Add(new Cabin
                            {
                                X = x - WorldData.HugeSize / 2, Z = z - WorldData.HugeSize / 2,
                                Yaw = Yaw(homeX + Off - x, homeZ + Off - z)
                            });
                            Stand(PlaceType.Camp, x + 14, z + 6, 9, dice.Below(3), true);
                            Cleared(x, z, 14);
                        }
                        else
                        {
                            int look = type == PlaceType.Ruin ? dice.Below(6) : type == PlaceType.Camp ? dice.Below(3) : type == PlaceType.FoxDen ? 1 : dice.Below(3);
                            int radius = type == PlaceType.Ruin ? look == 0 || look == 4 ? 14 : look == 5 ? 8 : 12
                                : type == PlaceType.Camp || type == PlaceType.Cave ? 9 : type == PlaceType.FoxDen ? 6
                                : type == PlaceType.Clearing ? 20 : type == PlaceType.MushroomWood ? 17 : 12;
                            Stand(type, x, z, radius, look, type != PlaceType.BerryPatch && type != PlaceType.MushroomWood);
                            next++;
                        }
                        break;
                    }
                }
            }

            /// <summary>Is the ground about a cell level enough to build on?</summary>
            private bool Gentle(int x, int z)
            {
                int low = int.MaxValue, high = int.MinValue;
                for (int dz = -24; dz <= 24; dz += 24)
                for (int dx = -24; dx <= 24; dx += 24)
                {
                    int h_ = Coarse(country[Height], x + dx, z + dz);
                    low = Math.Min(low, h_);
                    high = Math.Max(high, h_);
                }
                return high - low < 7 * M;
            }

            private bool Crowded(int x, int z, int within)
            {
                foreach ((int fx, int fz) in far)
                    if (Far(x, z, fx, fz) < within)
                        return true;
                return false;
            }

            private void Stand(PlaceType type, int x, int z, int radius, int look, bool level)
            {
                int px = x - Off, pz = z - Off, high = Coarse(country[Height], x, z);
                // A cave looks down the land, all else looks back the way one comes.
                int wx = Coarse(country[Height], x - 16, z) - Coarse(country[Height], x + 16, z);
                int wz = Coarse(country[Height], x, z - 16) - Coarse(country[Height], x, z + 16);
                if (type != PlaceType.Cave || wx == 0 && wz == 0)
                {
                    wx = homeX - px;
                    wz = homeZ - pz;
                }
                long length = Math.Max(1, Root((long)wx * wx + (long)wz * wz));
                int fx = (int)(wx * 1024L / length), fz = (int)(wz * 1024L / length);
                spots.Add(new MapPlace { Type = type, X = px - Mid, Z = pz - Mid, Yaw = Yaw(fx, fz), Radius = radius, Look = look });
                far.Add((x, z));
                if (type == PlaceType.Cave)
                {
                    Hillside(x, z, fx, fz, high);
                    pads.Add(new Pad { X = px + fx * 5 / 1024, Z = pz + fz * 5 / 1024, Flat = 8, Soft = 15, Level = high + Meadow });
                }
                else if (level) pads.Add(new Pad { X = px, Z = pz, Flat = radius, Soft = radius + 6 + radius * 3 / 4, Level = high + Meadow });
                Cleared(x, z, radius);
                if (type == PlaceType.MushroomWood || type == PlaceType.Clearing) Within(x, z, radius, (i, share) =>
                {
                    if (type == PlaceType.Clearing) country[6][i] = Math.Max(country[6][i], share * 190 >> 10);
                    else country[4][i] = Math.Max(country[4][i], share * 215 >> 10);
                });
            }

            /// <summary>The squares of the country about a cell, and how much each is within, 0 to 1024.</summary>
            private static void Within(int x, int z, int radius, Action<int, int> with)
            {
                for (int j = Math.Max(0, (z - radius - 32) / Wide); j <= Math.Min(Squares - 1, (z + radius + 32) / Wide); j++)
                for (int k = Math.Max(0, (x - radius - 32) / Wide); k <= Math.Min(Squares - 1, (x + radius + 32) / Wide); k++)
                {
                    int share = Smooth(radius + 28, radius + 4, Far(k * Wide + Wide / 2, j * Wide + Wide / 2, x, z));
                    if (share > 0) with(j * Squares + k, share);
                }
            }

            /// <summary>No wood stands on a place.</summary>
            private void Cleared(int x, int z, int radius) => Within(x, z, radius, (i, share) =>
            {
                for (int field = Woods; field < Woods + 3; field++) country[field][i] = country[field][i] * (1024 - share) >> 10;
                country[7][i] = country[7][i] * (1024 - share) >> 10;
            });

            /// <summary>As <see cref="Spur"/> in the country: the hill goes on behind a cave's mouth.</summary>
            private void Hillside(int x, int z, int fx, int fz, int level)
            {
                for (int j = Math.Max(0, (z - 112) / Wide); j <= Math.Min(Squares - 1, (z + 112) / Wide); j++)
                for (int k = Math.Max(0, (x - 112) / Wide); k <= Math.Min(Squares - 1, (x + 112) / Wide); k++)
                {
                    int dx = k * Wide + Wide / 2 - x, dz = j * Wide + Wide / 2 - z;
                    int behind = -(dx * fx + dz * fz) >> 10, aside = Math.Abs((dx * fz - dz * fx) >> 10);
                    if (behind < 0 || aside > 56) continue;
                    int share = Smooth(56, 24, aside) * Smooth(108, 84, behind) >> 10;
                    int wanted = level + Math.Min(behind, 40) * 44, i = j * Squares + k;
                    if (country[Height][i] < wanted) country[Height][i] = Mix(country[Height][i], wanted, share);
                }
            }

            /// <summary>
            /// From the yard to every far place the gentlest dry way, as a vehicle once took: ways that start out
            /// together stay one track.
            /// </summary>
            private void Tracks()
            {
                const int count = Nodes * Nodes, rings = 256, steepest = Node * 80;
                var high = new int[count];
                var open = new bool[count];
                var cost = new int[count];
                var back = new int[count];
                for (int j = 0, i = 0; j < Nodes; j++)
                for (int k = 0; k < Nodes; k++, i++)
                {
                    int x = k * Node + Node / 2, z = j * Node + Node / 2, share = Share(x, z);
                    high[i] = Value(Height, x, z, share);
                    open[i] = Value(Lake, x, z, share) >= 30 && Far(x, z, WorldData.HugeSize / 2, WorldData.HugeSize / 2) < 1900
                              && Far(x - Off, z - Off, homeX, homeZ) > 10;
                    cost[i] = int.MaxValue;
                }
                Yard(105, -25, out int yardX, out int yardZ);
                int home = (yardZ / 10 + Off) / Node * Nodes + (yardX / 10 + Off) / Node;
                var ring = new List<int>[rings];
                for (int i = 0; i < rings; i++) ring[i] = new List<int>();
                cost[home] = 0;
                back[home] = home;
                ring[0].Add(home);
                for (int at = 0, left = 1; left > 0; at++)
                {
                    List<int> now = ring[at % rings];
                    for (int n = 0; n < now.Count; n++)
                    {
                        int c = now[n], x = c % Nodes, z = c / Nodes;
                        left--;
                        if (cost[c] != at) continue;
                        for (int s = 0; s < 8; s++)
                        {
                            int nx = x + StepX[s], nz = z + StepZ[s], to = nz * Nodes + nx;
                            if (nx < 0 || nz < 0 || nx >= Nodes || nz >= Nodes || !open[to]) continue;
                            int rise = Math.Abs(high[to] - high[c]);
                            if (rise > steepest) continue;
                            int sum = at + (s < 4 ? 16 : 23) + rise / 24;
                            if (sum >= cost[to]) continue;
                            cost[to] = sum;
                            back[to] = c;
                            ring[sum % rings].Add(to);
                            left++;
                        }
                    }
                    now.Clear();
                }

                // In tenths of the plan's metres, a little off the node so that no track is ruled.
                (int x, int z) At_(int i)
                {
                    int x = (i % Nodes * Node + Node / 2 - Off) * 10, z = (i / Nodes * Node + Node / 2 - Off) * 10;
                    return i == home ? (yardX, yardZ) : (x + (Noise(x, z, 370, salt + 140) - 2048) / 70, z + (Noise(x, z, 370, salt + 141) - 2048) / 70);
                }
                var made = new bool[count];
                made[home] = true;
                foreach ((int fx, int fz) in far)
                {
                    int c = fz / Node * Nodes + fx / Node;
                    if (cost[c] == int.MaxValue) continue;
                    for (; !made[c]; c = back[c])
                    {
                        made[c] = true;
                        (int ax, int az) = At_(c);
                        (int bx, int bz) = At_(back[c]);
                        tracks.Add((ax, az, bx, bz));
                    }
                }
            }

            /// <summary>Two ruts in a gap through the wood, wide enough for a slow car.</summary>
            private void Track(LandChunk into, int cx, int cz, int z0, int z1)
            {
                const int reach = 8;
                int x0 = cx * LandChunk.Size, x1 = x0 + LandChunk.Size;
                byte[] wet = into.Maps[(int)Layer.Water], sea = into.Maps[(int)Layer.Sea], bared = into.Maps[(int)Layer.Ground];
                foreach ((int ax_, int az_, int bx_, int bz_) in tracks)
                {
                    int fromX = ax_ + Off * 10, fromZ = az_ + Off * 10, toX = bx_ + Off * 10, toZ = bz_ + Off * 10;
                    int left = Math.Max(x0, Math.Min(fromX, toX) / 10 - reach), right = Math.Min(x1 - 1, Math.Max(fromX, toX) / 10 + reach);
                    int low = Math.Max(z0, Math.Min(fromZ, toZ) / 10 - reach), top = Math.Min(z1 - 1, Math.Max(fromZ, toZ) / 10 + reach);
                    if (left > right || low > top) continue;
                    long dx = toX - fromX, dz = toZ - fromZ, whole = Math.Max(1, dx * dx + dz * dz);
                    for (int z = low; z <= top; z++)
                    for (int x = left; x <= right; x++)
                    {
                        int px = x * 10 + 5, pz = z * 10 + 5, c = (z - cz * LandChunk.Size) * LandChunk.Size + x - x0;
                        long t = Math.Max(0, Math.Min(1024, ((px - fromX) * dx + (pz - fromZ) * dz) * 1024 / whole));
                        int d = Far(px, pz, fromX + (int)(dx * t >> 10), fromZ + (int)(dz * t >> 10));
                        if (d >= 75 || wet[c] > 140 || sea[c] > 140 || Built(x - Off, z - Off)) continue;
                        int keep = Smooth(48, 75, d);
                        for (int brush = 0; brush < Fields - Woods; brush++)
                        {
                            // All but the meadow goes: woods and rocks.
                            if (brush == 3) continue;
                            byte was = into.Paint[brush][c];
                            if (was > 0) into.Paint[brush][c] = (byte)(was * keep >> 10);
                        }
                        int worn = d >= 6 && d <= 15 ? 30 : d < 6 ? 13 : 0;
                        if (worn > 0 && bared[c] == 0) bared[c] = GroundPaint.Pack(GroundKind.Sand, worn);
                    }
                }
            }
        }
    }
}
