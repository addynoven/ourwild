using System;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class BigMaker
    {
        private sealed partial class Plan
        {
            /// <summary>
            /// What one remembers a land by, made of things of the world: they are saved with it, so a map made
            /// before has none and stays as it was.
            /// </summary>
            private void Sights(WorldData world)
            {
                if (kind == LandKind.Coast)
                {
                    // Sea stacks off the shore by the bay.
                    for (int n = 0; n < 5; n++)
                        if (Spot(n, -600, -250, 90, 380, false, out int x, out int z))
                            Stand(world, ThingKind.SeaStack, x, z, 110 + n * 29 % 90, n);
                    // A wreck: its ribs and timbers lie in a row on the beach.
                    if (Spot(7, 20, 70, 50, 260, false, out int wx, out int wz))
                    {
                        Front(wx, wz, out int fx, out int fz);
                        for (int n = -3; n <= 3; n++)
                            Stand(world, ThingKind.Driftwood, wx + (fz * n * 2 + fx * (n & 1) * 2) / 1024, wz + (-fx * n * 2 + fz * (n & 1) * 2) / 1024, 330 - Math.Abs(n) * 40, n + 3);
                    }
                }
                else if (kind == LandKind.Islands)
                {
                    foreach (MapPlace p in spots)
                    {
                        if (p.Type != PlaceType.Lighthouse) continue;
                        int lx = (int)p.X + Mid, lz = (int)p.Z + Mid, far = Math.Max(1, Far(homeX, homeZ, lx, lz));
                        // A rope of small rocks over the water towards the light, with room for a boat between them.
                        for (int at = 20, n = 0; at < far - 40; at += 6, n++)
                        {
                            int x = homeX + (lx - homeX) * at / far, z = homeZ + (lz - homeZ) * at / far;
                            if (lake[At(x, z)] < -40 && lake[At(x, z)] > -600) Stand(world, ThingKind.Rock, x, z, 90 + n * 37 % 50, n);
                        }
                        // The bird rock: one great crag beside the light's own.
                        int sx = lx + (lz - homeZ) * 95 / far, sz = lz - (lx - homeX) * 95 / far;
                        if (lake[At(sx, sz)] < -80) Stand(world, ThingKind.SeaStack, sx, sz, 230, 3);
                    }
                }
                else if (kind == LandKind.River)
                    Bridge(world);
                else if (kind == LandKind.Valley && Giant(out int gx, out int gz))
                    // An old tree much taller than all the others, to stand under.
                    Stand(world, ThingKind.Tree, gx, gz, 270, 1);
            }

            /// <summary>
            /// A wooden bridge over the water near the cabin: decks of piers end to end, from dry ground to dry
            /// ground, where the way over is short.
            /// </summary>
            private void Bridge(WorldData world)
            {
                const int most = 70;
                int best = int.MaxValue, fromX = 0, fromZ = 0, turned = 0, across = 0;
                for (int z = 6; z < C - 6; z++)
                for (int x = 6; x < C - 6; x++)
                {
                    int c = z * C + x, mx = Middle(x), mz = Middle(z), far = Far(mx, mz, homeX, homeZ);
                    if (lake[c] < 10 || lake[c] > 60 || walk[c] == Never || far < 70 || far > 300 || !Room(mx, mz, 4)) continue;
                    for (int turn = 0; turn < 16; turn++)
                    {
                        Way(turn, out int wx, out int wz);
                        int wet = 0, length = 0;
                        for (int s = 2; s <= most; s += 2)
                        {
                            int e = lake[At(mx + wx * s / 1024, mz + wz * s / 1024)];
                            if (e < -5) wet += 2;
                            else if (wet > 0 && e > 10)
                            {
                                length = s + 2;
                                break;
                            }
                        }
                        // Over real water, not a puddle; and the shorter and nearer the better.
                        int score = length * 6 + far;
                        if (length == 0 || wet < 16 || score >= best || OffLine(mx, mz, homeX, homeZ, startX, startZ) < 40) continue;
                        best = score;
                        fromX = mx;
                        fromZ = mz;
                        turned = turn;
                        across = length;
                    }
                }
                if (best == int.MaxValue) return;
                Way(turned, out int ux, out int uz);
                const int piece = (int)Things.LongestPier;
                for (int at = 0; at < across; at += piece)
                    world.Things.Add(new Thing
                    {
                        Kind = ThingKind.Pier, X = fromX + ux * at / 1024 - Mid, Z = fromZ + uz * at / 1024 - Mid,
                        Yaw = Field.Yaw(ux, uz), Length = Math.Min(piece, across - at)
                    });
            }

            private void Stand(WorldData world, ThingKind what, int x, int z, int percent, int n) =>
                world.Things.Add(new Thing
                {
                    Kind = what, X = x - Mid, Z = z - Mid, Size = percent / 100f,
                    Yaw = (n * 77 + (int)(salt % 360)) % 360,
                    // For a tree the low bits say its sort: 1 is a pine.
                    Seed = (int)((salt + (uint)n * 7919u) & 0xfff8) | 1
                });

            /// <summary>A spot so far from a shore (tenths of a metre) and from the cabin, aside from the first view.</summary>
            private bool Spot(int n, int low, int high, int near, int far, bool walked, out int bx, out int bz)
            {
                int best = No;
                bx = bz = 0;
                for (int z = 6; z < C - 6; z += 2)
                for (int x = 6; x < C - 6; x += 2)
                {
                    int c = z * C + x, mx = Middle(x), mz = Middle(z), from = Far(mx, mz, homeX, homeZ);
                    if (lake[c] < low || lake[c] > high || from < near || from > far || walked && walk[c] == Never) continue;
                    if (OffLine(mx, mz, homeX, homeZ, startX, startZ) < 30 || !Room(mx, mz, 6)) continue;
                    int score = Drift(mx + n * 311, mz - n * 173, 70, salt + 71) - from / 2;
                    if (score <= best) continue;
                    best = score;
                    bx = mx;
                    bz = mz;
                }
                return best != No;
            }

            /// <summary>Where the valley's giant stands, 0 for none. Chosen once, when the woods are cleared about it.</summary>
            private int giantX, giantZ;

            private bool Giant(out int x, out int z)
            {
                if (giantX == 0 && Spot(11, 250, 4000, 80, 220, true, out x, out z)) (giantX, giantZ) = (x, z);
                (x, z) = (giantX, giantZ);
                return giantX != 0;
            }
        }
    }
}
