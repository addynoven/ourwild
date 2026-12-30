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
                return Fractal(x, z, 44, salt + 102) + Smooth(220, 40, toWater[i]) * 420 / 1024
                    - Smooth(110, 260, Slope(i)) * 900 / 1024 - Smooth(treeLine - 6 * Metre, treeLine, h[i]) * 2200 / 1024;
            }

            /// <summary>The level of <see cref="Woodiness"/> that leaves a fair share of the land wooded.</summary>
            private int Enough(int treeLine)
            {
                var wants = new List<int>();
                for (int z = 2; z < Field.N - 2; z += 3)
                for (int x = 2; x < Field.N - 2; x += 3)
                {
                    int i = z * Field.N + x;
                    if (Wet(i) || Far(Mid, Mid, x, z) > 165) continue;
                    bool clearing = Fractal(x, z, 30, salt + 103) < 1350;
                    wants.Add(clearing || toSea[i] < 90 ? -10000 : Woodiness(x, z, treeLine));
                }
                if (wants.Count == 0) return 4096;
                wants.Sort();
                // The highest sixth are trees.
                return wants[wants.Count * 5 / 6] - 100;
            }

            public void Cover()
            {
                // How full of trees: the noise above this is wood.
                int from = kind == WorldKind.DeepWoods ? 1250 : kind == WorldKind.Island || kind == WorldKind.Coast ? 2300 : 2200;
                if (code.Trees == Amount.Few) from = 2750;
                else if (code.Trees == Amount.Many) from = Math.Min(from - 450, 1700);
                int treeLine = kind == WorldKind.Mountains ? 17 * Metre : 24 * Metre;
                int bloom = code.Flowers == Amount.Many ? 1900 : code.Flowers == Amount.Few ? 3000 : 2500;
                int stony = code.Rocks == Amount.Many ? 2500 : 3250;

                if (code.Trees == Amount.Auto) from = Math.Min(from, Enough(treeLine));

                for (int z = 2; z < Field.N - 2; z++)
                for (int x = 2; x < Field.N - 2; x++)
                {
                    int i = z * Field.N + x;
                    if (Wet(i) || Far(Mid, Mid, x, z) > 170) continue;
                    int slope = Slope(i), high = h[i], near = toWater[i];
                    bool top = !lighthouse && marked && Far(x, z, markX, markZ) < 20;

                    int bare = kind == WorldKind.Mountains ? 215 : 260;
                    if (slope > bare || high > treeLine + 6 * Metre)
                        ground[i] = GroundPaint.Pack(GroundKind.Rock, Math.Min(GroundPaint.Strongest, 24 + Math.Max(0, slope - bare) / 3));
                    else if (top && Far(x, z, markX, markZ) < 7)
                        ground[i] = GroundPaint.Pack(GroundKind.Rock, 40);

                    int homes = 1024;
                    foreach (var c in cabins) homes = Math.Min(homes, Smooth(11, 22, Far(x, z, c.x, c.z)));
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

                    // Clearings open in the woods, and flowers come up in them.
                    int clearing = Smooth(1500, 1200, Fractal(x, z, 30, salt + 103));
                    int tree = 0;
                    if (code.Trees != Amount.None && !top)
                    {
                        int n = Woodiness(x, z, treeLine);
                        tree = Smooth(from - 150, from + 300, n);
                        tree = tree * (1024 - clearing) >> 10;
                        tree = tree * homes >> 10;
                        tree = tree * (1024 - view) >> 10;
                        if (toSea[i] < 90) tree = 0;
                        woods[i] = (byte)Math.Min(255, tree * 255 / 1024);
                    }

                    if (code.Flowers == Amount.None || toSea[i] < 100 || slope > 150) continue;
                    int drift = Fractal(x, z, 28, salt + 104);
                    int flower = Smooth(bloom, bloom + 400, drift);
                    flower = Math.Max(flower, clearing * (code.Flowers == Amount.Few ? 300 : 900) >> 10);
                    // Round the cabin and along the view there is always something to see.
                    int door = 1024;
                    foreach (var c in cabins) door = Math.Min(door, Far(x, z, c.x, c.z) < 7 ? 0 : 1024);
                    if (homes < 1024 || view > 0) flower = Math.Max(flower, Smooth(bloom - 800, bloom - 300, drift));
                    flower = flower * (1024 - tree) >> 10;
                    flowers[i] = (byte)Math.Min(255, (flower * door >> 10) * 230 / 1024);
                }
            }

            public void Finish(Made made)
            {
                var world = new WorldData((int)(dice.Raw() % 99999) + 1);
                switch (code.Time)
                {
                    case CodeTime.Dawn: world.Hour = 6.5f; break;
                    case CodeTime.Noon: world.Hour = 12f; break;
                    case CodeTime.Evening: world.Hour = 17.5f; break;
                    case CodeTime.Night: world.Hour = 22.5f; break;
                    default: world.Hour = new[] { 8f, 11f, 15f, 17f }[dice.Below(4)]; break;
                }
                byte[] toSeaMap = world.Maps[(int)Layer.Sea];
                for (int i = 0; i < Cells; i++)
                {
                    if (sea[i]) toSeaMap[i] = 255;
                    else world.Land[i] = (short)Shaping.Mark((h[i] + 8) / 16);
                }
                Array.Copy(water, world.Maps[(int)Layer.Water], Cells);
                Array.Copy(cliff, world.Maps[(int)Layer.Cliff], Cells);
                Array.Copy(ground, world.Maps[(int)Layer.Ground], Cells);
                Paint(world, BrushRecipe.Forest, woods);
                Paint(world, BrushRecipe.Meadow, flowers);
                Paint(world, BrushRecipe.Rocks, stones);
                world.Coast.Dirty();
                world.CliffChanged();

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

            private static float At(int cell) => cell + .5f - WorldData.Half;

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
