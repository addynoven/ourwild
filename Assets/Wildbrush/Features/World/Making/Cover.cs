using System;
using System.Collections.Generic;
using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class WorldMaker
    {
        private sealed partial class Plan
        {
            private readonly byte[] woods = new byte[Cells], flowers = new byte[Cells], stones = new byte[Cells], ground = new byte[Cells];

            /// <summary>Metres of rise in a metre, in 256ths.</summary>
            private int Slope(int i) =>
                Root((long)(h[i + 1] - h[i - 1]) * (h[i + 1] - h[i - 1]) + (long)(h[i + Field.N] - h[i - Field.N]) * (h[i + Field.N] - h[i - Field.N])) / 2;

            /// <summary>0 to 1024: how much of this spot lies in the view from the start.</summary>
            private int InView(int x, int z)
            {
                if (!marked) return 0;
                long dx = markX - startX, dz = markZ - startZ, px = x - startX, pz = z - startZ;
                long whole = dx * dx + dz * dz;
                if (whole == 0) return 0;
                long t = (px * dx + pz * dz) * 1024 / whole;
                if (t < 0 || t > 1024) return 0;
                int aside = (int)(Math.Abs(px * dz - pz * dx) / Math.Max(1, Root(whole)));
                // Ragged edges, and farther off only thinned: a glade, not a ruled cut.
                aside += (Noise(x, z, 15, salt + 105) - 2048) / 260;
                int wide = 5 + (int)(6 * t / 1024);
                return Smooth(wide + 9, wide - 2, aside) * (1024 - (int)(t / 3)) >> 10;
            }

            /// <summary>How much this dry spot wants to be wood: more by water, less on steep and high ground.</summary>
            private int Woodiness(int x, int z, int treeLine)
            {
                int i = z * Field.N + x;
                // Few sizes of noise and wide ones: woods in shapes, not in crumbs.
                int period = kind == WorldKind.Lakes || kind == WorldKind.DeepWoods ? 72 : 54;
                int noise = (Noise(x, z, period, salt + 102) * 5 + Noise(x, z, period / 3, salt + 106)) / 6;
                return noise + Smooth(220, 40, toWater[i]) * 420 / 1024
                    - Smooth(110, 260, Slope(i)) * 900 / 1024 - Smooth(treeLine - 6 * Metre, treeLine, h[i]) * 2200 / 1024;
            }

            private int Clearing(int x, int z) => (Noise(x, z, 40, salt + 103) * 4 + Noise(x, z, 17, salt + 107)) / 5;

            private readonly List<(int x, int z, int r)> meadows = new List<(int x, int z, int r)>();

            /// <summary>A few meadows, each where one would be: by the cabin, on a shore, in a sunny clearing.</summary>
            private void Meadows(int treeLine)
            {
                int count;
                if (code.Flowers == Amount.None) return;
                if (code.Flowers == Amount.Few) count = 1;
                else if (code.Flowers == Amount.Many) count = 7;
                // Some worlds are nearly all green.
                else count = dice.Below(100) < 18 ? 0 : dice.Between(2, 4);
                if (count > 0)
                {
                    Way(dice.Below(16), out int x, out int z);
                    meadows.Add((homeX + x * 12 / 1024, homeZ + z * 12 / 1024, dice.Between(14, 19)));
                }
                while (meadows.Count < count)
                {
                    int r = dice.Between(15, 27), best = int.MinValue, bx = 0, bz = 0;
                    bool shore = dice.Below(2) == 0;
                    for (int t = 0; t < 200; t++)
                    {
                        int x = Mid + dice.Between(-135, 135), z = Mid + dice.Between(-135, 135), i = z * Field.N + x;
                        if (Wet(i) || toSea[i] < 150 || Slope(i) > 100) continue;
                        bool near = false;
                        foreach (var m in meadows)
                            if (Far(x, z, m.x, m.z) < r + m.r + 30) near = true;
                        if (near) continue;
                        int score = 4096 - Woodiness(x, z, treeLine);
                        if (shore && toWater[i] >= 50 && toWater[i] <= 180) score += 4000;
                        if (score <= best) continue;
                        best = score;
                        bx = x;
                        bz = z;
                    }
                    if (best == int.MinValue) break;
                    meadows.Add((bx, bz, r));
                }
                foreach (var f in finds)
                    if (f.kind == SightKind.Meadow) meadows.Add((f.x, f.z, 17));
            }

            /// <summary>0 to 1024: how much of a meadow this spot is.</summary>
            private int Bloom(int x, int z)
            {
                int most = 0, ragged = (Noise(x, z, 14, salt + 104) - 2048) / 260;
                foreach (var m in meadows)
                {
                    int d = Far(x, z, m.x, m.z) + ragged;
                    if (d < m.r) most = Math.Max(most, Smooth(m.r, m.r - 6, d));
                }
                return most;
            }

            /// <summary>Patches of wood too small to be a wood go, and in thick woods so do pinholes.</summary>
            private IEnumerable<bool> Crumbs(bool fill)
            {
                var seen = new bool[Cells];
                var line = new int[Cells];
                // Cells gone through since the last pause.
                int done = 0;
                for (int from = 0; from < Cells; from++)
                {
                    if (done >= 6000 || (from & 16383) == 16383)
                    {
                        done = 0;
                        yield return true;
                    }
                    bool tree = woods[from] >= 100;
                    if (seen[from] || !tree && !fill) continue;
                    seen[from] = true;
                    line[0] = from;
                    int end = 1;
                    for (int at = 0; at < end; at++)
                    {
                        if (++done >= 6000)
                        {
                            done = 0;
                            yield return true;
                        }
                        int c = line[at];
                        foreach (int m in new[] { c - 1, c + 1, c - Field.N, c + Field.N })
                        {
                            if (m < 0 || m >= Cells || seen[m] || woods[m] >= 100 != tree) continue;
                            seen[m] = true;
                            line[end++] = m;
                        }
                    }
                    if (end >= 220) continue;
                    for (int at = 0; at < end; at++)
                    {
                        int c = line[at];
                        if (tree) woods[c] = 0;
                        else if (!Wet(c) && toSea[c] >= 90) woods[c] = 220;
                    }
                }
            }

            /// <summary>The level of <see cref="Woodiness"/> that leaves a fair share of the land wooded.</summary>
            private int Enough(int treeLine, int percent)
            {
                var wants = new List<int>();
                for (int z = 2; z < Field.N - 2; z += 3)
                for (int x = 2; x < Field.N - 2; x += 3)
                {
                    int i = z * Field.N + x;
                    if (Wet(i) || Far(Mid, Mid, x, z) > 165) continue;
                    bool clearing = Clearing(x, z) < 1300;
                    wants.Add(clearing || toSea[i] < 90 ? -10000 : Woodiness(x, z, treeLine));
                }
                if (wants.Count == 0) return 4096;
                wants.Sort();
                // The highest so many in a hundred are trees.
                return wants[wants.Count * (100 - percent) / 100] - 100;
            }

            /// <summary>The cabins with open ground round them: all but the hermit's.</summary>
            private IEnumerable<(int x, int z, int yaw)> Homes
            {
                get
                {
                    foreach (var c in cabins)
                        if (!finds.Exists(f => f.kind == SightKind.Hermit && f.x == c.x && f.z == c.z))
                            yield return c;
                }
            }

            public IEnumerable<bool> Cover()
            {
                // How full of trees: the noise above this is wood.
                int from = kind == WorldKind.DeepWoods ? 1250 : kind == WorldKind.Island || kind == WorldKind.Coast ? 2300 : 2200;
                if (code.Trees == Amount.Few) from = 2750;
                else if (code.Trees == Amount.Many) from = Math.Min(from - 450, 1700);
                int treeLine = kind == WorldKind.Mountains ? 17 * Metre : 24 * Metre;
                int stony = code.Rocks == Amount.Many ? 2500 : 3250;

                if (code.Trees == Amount.Auto) from = Math.Min(from, Enough(treeLine, kind == WorldKind.DeepWoods ? 68 : 25));
                yield return true;
                Meadows(treeLine);
                yield return true;

                for (int z = 2; z < Field.N - 2; z++)
                for (int x = 2; x < Field.N - 2; x++)
                {
                    if (x == 2 && (z & 7) == 7) yield return true;
                    int i = z * Field.N + x;
                    if (Wet(i) || Far(Mid, Mid, x, z) > 170) continue;
                    int slope = Slope(i), high = h[i], near = toWater[i];
                    bool top = !lighthouse && marked && Far(x, z, markX, markZ) < 20;

                    int bare = kind == WorldKind.Mountains ? 215 : 260;
                    // Rock shows in patches, with grass and scree between, not as one band round a hill.
                    if ((slope > bare || high > treeLine + 6 * Metre) && Noise(x, z, 17, salt + 108) > (kind == WorldKind.Mountains ? 1900 : 900))
                        ground[i] = GroundPaint.Pack(GroundKind.Rock, Math.Min(GroundPaint.Strongest, 24 + Math.Max(0, slope - bare) / 3));
                    else if (top && Far(x, z, markX, markZ) < 7)
                        ground[i] = GroundPaint.Pack(GroundKind.Rock, 40);

                    int homes = 1024;
                    foreach (var c in Homes) homes = Math.Min(homes, Smooth(11, 22, Far(x, z, c.x, c.z)));
                    // The hermit's cabin and the stone ring have only a small room among the trees.
                    int hidden = 1000;
                    foreach (var f in finds)
                        if (f.kind == SightKind.Hermit || f.kind == SightKind.StoneRing)
                        {
                            int d = Far(x, z, f.x, f.z);
                            if (d > 36) continue;
                            hidden = Math.Min(hidden, d);
                        }
                    homes = Math.Min(homes, Smooth(6, 14, Far(x, z, startX, startZ)));
                    int view = InView(x, z);

                    if (code.Rocks != Amount.None)
                    {
                        int rock = Smooth(150, 300, slope) * 200 / 1024;
                        int scatter = Fractal(x, z, 26, salt + 101);
                        rock = Math.Max(rock, Smooth(stony, stony + 250, scatter) * 190 / 1024);
                        if (top) rock = Math.Max(rock, 90);
                        stones[i] = (byte)(rock * homes / 1024);
                    }

                    int bloom = toSea[i] < 100 || slope > 150 ? 0 : Bloom(x, z);
                    int tree = 0;
                    if (code.Trees != Amount.None && !top)
                    {
                        int clearing = Smooth(1450, 1150, Clearing(x, z));
                        tree = Smooth(from - 150, from + 300, Woodiness(x, z, treeLine));
                        tree = tree * (1024 - clearing) >> 10;
                        // Trees stand close round what is hidden.
                        if (hidden < 36 && slope < 200) tree = Math.Max(tree, Smooth(36, 24, hidden) * 900 >> 10);
                        if (hidden < 1000) tree = tree * Smooth(8, 14, hidden) >> 10;
                        tree = tree * homes >> 10;
                        tree = tree * (1024 - view) >> 10;
                        tree = tree * (1024 - bloom) >> 10;
                        if (toSea[i] < 90) tree = 0;
                        woods[i] = (byte)Math.Min(255, tree * 255 / 1024);
                    }

                    // Not on the doorstep.
                    foreach (var c in cabins)
                        if (Far(x, z, c.x, c.z) < 6) bloom = 0;
                    flowers[i] = (byte)(bloom * 225 / 1024);
                }
                foreach (bool pause in Crumbs(kind == WorldKind.DeepWoods || kind == WorldKind.Lakes)) yield return pause;
            }

            public IEnumerable<bool> Finish(Made made)
            {
                var world = new WorldData((int)(dice.Raw() % 99999) + 1);
                world.Season = (Season)code.Season;
                world.MadeFrom = code.ToString();
                switch (code.Time)
                {
                    case CodeTime.Dawn: world.Hour = 6.5f; break;
                    case CodeTime.Noon: world.Hour = 12f; break;
                    case CodeTime.Evening: world.Hour = 17.5f; break;
                    case CodeTime.Night: world.Hour = 22.5f; break;
                    default: world.Hour = new[] { 8f, 11f, 15f, 17f }[dice.Below(4)]; break;
                }
                yield return true;
                byte[] toSeaMap = world.Maps[(int)Layer.Sea];
                for (int i = 0; i < Cells; i++)
                {
                    if (sea[i]) toSeaMap[i] = 255;
                    else world.Land[i] = (short)Shaping.Mark((h[i] + 8) / 16);
                }
                yield return true;
                Array.Copy(water, world.Maps[(int)Layer.Water], Cells);
                Array.Copy(cliff, world.Maps[(int)Layer.Cliff], Cells);
                Array.Copy(ground, world.Maps[(int)Layer.Ground], Cells);
                yield return true;
                Paint(world, BrushRecipe.Forest, woods);
                yield return true;
                Paint(world, BrushRecipe.Meadow, flowers);
                yield return true;
                Paint(world, BrushRecipe.Rocks, stones);
                yield return true;
                world.Coast.Dirty();
                world.CliffChanged();

                yield return true;
                // The shore, which the heights below ask for.
                foreach (bool pause in world.Coast.Working()) yield return pause;
                yield return true;
                foreach (var c in cabins) world.Cabins.Add(new Cabin { X = At(c.x), Z = At(c.z), Yaw = c.yaw });
                if (lighthouse)
                    world.Things.Add(new Thing
                    {
                        Kind = ThingKind.Lighthouse, X = At(markX), Z = At(markZ), Yaw = Yaw(markX - homeX, markZ - homeZ)
                    });
                foreach (var rock in hillRocks)
                    world.Things.Add(new Thing
                    {
                        Kind = ThingKind.Boulder, X = At(rock.x), Z = At(rock.z), Yaw = dice.Below(360),
                        Size = 1f + dice.Below(5) * .25f, Seed = dice.Below(100000)
                    });
                foreach (var found in finds)
                {
                    var f = found;
                    if (f.kind == SightKind.Boat) Afloat(world, ref f.x, ref f.z);
                    made.Sights.Add(new Sight { Kind = f.kind, X = At(f.x), Z = At(f.z) });
                    if (f.kind == SightKind.Boat)
                        world.Things.Add(new Thing { Kind = ThingKind.Boat, X = At(f.x), Z = At(f.z), Yaw = dice.Below(360) });
                    if (f.kind != SightKind.StoneRing) continue;
                    for (int k = 0; k < 8; k++)
                    {
                        Way(k * 2, out int wx, out int wz);
                        world.Things.Add(new Thing
                        {
                            Kind = ThingKind.Boulder, X = At(f.x + wx * 6 / 1024), Z = At(f.z + wz * 6 / 1024), Yaw = k * 45,
                            Size = .75f + dice.Below(3) * .25f, Seed = dice.Below(100000)
                        });
                    }
                }
                if (boatX >= 0) Afloat(world, ref boatX, ref boatZ);
                if (boatX >= 0) world.Things.Add(new Thing { Kind = ThingKind.Boat, X = At(boatX), Z = At(boatZ), Yaw = boatYaw });

                int yaw = marked ? Yaw(markX - startX, markZ - startZ) : 0;
                world.Left = new Departure
                {
                    X = At(startX), Y = world.Height(At(startX), At(startZ)), Z = At(startZ), Yaw = yaw, Pitch = -3f
                };

                made.World = world;
                made.Code = code;
                made.Kind = kind;
                made.StartX = At(startX);
                made.StartZ = At(startZ);
                made.LandmarkX = At(markX);
                made.LandmarkZ = At(markZ);
                made.Lighthouse = lighthouse;
            }

            /// <summary>A shore can come out a little higher than planned: move a boat to the nearest real water.</summary>
            private static void Afloat(WorldData world, ref int x, ref int z)
            {
                bool Under(int a, int b) => world.Underwater(At(a), At(b));
                for (int r = 0; r <= 16; r++)
                for (int b = z - r; b <= z + r; b++)
                for (int a = x - r; a <= x + r; a++)
                {
                    if (Math.Max(Math.Abs(a - x), Math.Abs(b - z)) != r) continue;
                    if (!Under(a, b) || !Under(a - 1, b) || !Under(a + 1, b) || !Under(a, b - 1) || !Under(a, b + 1)) continue;
                    x = a;
                    z = b;
                    return;
                }
            }

            private static float At(int cell) => cell + .5f - (N / 2f);

            private static void Paint(WorldData world, BrushRecipe recipe, byte[] strength)
            {
                PaintLayer layer = null;
                for (int z = 0, i = 0; z < Field.N; z++)
                for (int x = 0; x < Field.N; x++, i++)
                {
                    // A trace grows nothing and only swells the file.
                    if (strength[i] < 8) continue;
                    if (layer == null) world.Painted.Add(layer = new PaintLayer(recipe));
                    layer.Set(x, z, strength[i]);
                }
            }
        }
    }
}
