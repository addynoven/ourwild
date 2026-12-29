using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>
    /// What grows where. Every plant has a fixed spot on a grid of its kind and is decided by a hash
    /// of the seed and that spot, so painting elsewhere never moves or changes it.
    /// </summary>
    public static class Scatter
    {
        private const float TreeGap = 3.3f, FarTreeGap = 5.2f, BushGap = 2.6f, FernGap = 1.7f, FlowerGap = 1.15f,
            GrassGap = .62f, RockGap = 2.8f;
        private const float WoodsFrom = WorldData.WalkRadius + 8f;
        public const float WoodsTo = WorldData.WalkRadius + 115f;

        private const int LooksOfPine = 10, LooksOfGrass = 4, LooksOfFern = 2;
        private const int RedBush = 0, GreenBush = 1, GoldBush = 2;

        private struct Spot
        {
            public float X, Z;
            public long Id;
            private ulong state;

            public static Spot At(int seed, int kind, int gx, int gz, float gap)
            {
                var s = new Spot { Id = ((long)kind << 48) ^ ((long)(gx + 100000) << 24) ^ (uint)(gz + 100000) };
                s.state = (ulong)s.Id * 0x9E3779B97F4A7C15UL ^ (ulong)(seed + 1) * 0xBF58476D1CE4E5B9UL;
                s.X = (gx + .5f + (s.Next() - .5f) * .95f) * gap;
                s.Z = (gz + .5f + (s.Next() - .5f) * .95f) * gap;
                return s;
            }

            public float Next()
            {
                state += 0x9E3779B97F4A7C15UL;
                ulong z = state;
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return (uint)((z ^ (z >> 31)) >> 40) / 16777216f;
            }

            public float Range(float a, float b) => a + (b - a) * Next();
        }

        /// <summary>Spots of one kind whose grid cell starts inside the square.</summary>
        private static IEnumerable<Spot> Spots(int seed, int kind, float gap, float x0, float z0, float size)
        {
            int fromX = (int)Math.Ceiling(x0 / gap), toX = (int)Math.Ceiling((x0 + size) / gap);
            int fromZ = (int)Math.Ceiling(z0 / gap), toZ = (int)Math.Ceiling((z0 + size) / gap);
            for (int gz = fromZ; gz < toZ; gz++)
            for (int gx = fromX; gx < toX; gx++)
                yield return Spot.At(seed, kind, gx, gz, gap);
        }

        /// <summary>Is there room beside the cabins? Distance in metres from the nearest one's walls.</summary>
        private static bool Clear(WorldData world, float x, float z, float margin)
        {
            foreach (Cabin c in world.Cabins)
            {
                float dx = x - c.X, dz = z - c.Z;
                if (dx * dx + dz * dz > (margin + 6f) * (margin + 6f)) continue;
                double turn = c.Yaw * Math.PI / 180;
                float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
                float lx = dx * cos - dz * sin, lz = dx * sin + dz * cos;
                if (Math.Abs(lx) < 3.6f + margin && lz > -5.2f - margin && lz < 2.6f + margin) return false;
            }
            return true;
        }

        private static bool Dry(WorldData world, float x, float z, float above, out float height)
        {
            height = world.Height(x, z);
            return height > WorldData.WaterLevel + above;
        }

        private static Plant Make(PlantKind kind, int look, in Spot s, float y, float width, float height) =>
            new Plant { Kind = kind, Look = look, X = s.X, Y = y, Z = s.Z, Width = width, Height = height, R = 1, G = 1, B = 1, Id = s.Id };

        /// <summary>Painted pines.</summary>
        public static void Trees(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            foreach (Spot spot in Spots(world.Seed, 1, TreeGap, x0, z0, size))
            {
                Spot s = spot;
                if (s.X * s.X + s.Z * s.Z >= WoodsFrom * WoodsFrom) continue;
                float forest = world.Sample(Layer.Forest, s.X, s.Z) / 255f;
                if (forest <= .05f || s.Next() > forest * .92f) continue;
                if (!Dry(world, s.X, s.Z, .3f, out float y) || !Clear(world, s.X, s.Z, 2.5f)) continue;
                into.Add(Pine(ref s, y));
            }
        }

        /// <summary>The woods around the walking ground, which frame the meadow and are never painted.</summary>
        public static void FarTrees(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            foreach (Spot spot in Spots(world.Seed, 8, FarTreeGap, x0, z0, size))
            {
                Spot s = spot;
                float r = (float)Math.Sqrt(s.X * s.X + s.Z * s.Z);
                if (r < WoodsFrom || r > WoodsTo) continue;
                float patch = Noise.Value(s.X * .045f + world.Seed % 31, s.Z * .045f);
                if (s.Next() > .15f + patch * 1.15f * Noise.Smooth(WoodsFrom, WoodsFrom + 25, r)) continue;
                if (!Dry(world, s.X, s.Z, .3f, out float y)) continue;
                into.Add(Pine(ref s, y));
            }
        }

        private static Plant Pine(ref Spot s, float ground)
        {
            float h = s.Range(9f, 20f) * (s.Next() < .18f ? .55f : 1f);
            int look = (int)(s.Next() * LooksOfPine);
            Plant p = Make(PlantKind.Pine, look, s, ground - .3f, h * .417f * s.Range(.9f, 1.15f), h);
            p.R = s.Range(.85f, 1.1f);
            p.G = s.Range(.9f, 1.12f);
            p.B = s.Range(.9f, 1.08f);
            return p;
        }

        /// <summary>Bushes, ferns and flowers.</summary>
        public static void Plants(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            foreach (Spot spot in Spots(world.Seed, 2, BushGap, x0, z0, size))
            {
                Spot s = spot;
                float forest = world.Sample(Layer.Forest, s.X, s.Z) / 255f, meadow = world.Sample(Layer.Meadow, s.X, s.Z) / 255f;
                float chance = forest * .16f + meadow * .10f + .006f;
                if (s.Next() > chance) continue;
                if (!Dry(world, s.X, s.Z, .25f, out float y) || !Clear(world, s.X, s.Z, 1.2f)) continue;
                float kind = s.Next();
                int look = kind < .16f ? RedBush : kind < .2f + meadow * .45f ? GoldBush : GreenBush;
                float w = s.Range(1.2f, 2.9f);
                into.Add(Make(PlantKind.Bush, look, s, y - .08f, w, w * .68f));
            }
            foreach (Spot spot in Spots(world.Seed, 3, FernGap, x0, z0, size))
            {
                Spot s = spot;
                float forest = world.Sample(Layer.Forest, s.X, s.Z) / 255f, meadow = world.Sample(Layer.Meadow, s.X, s.Z) / 255f;
                if (s.Next() > forest * .34f + meadow * .06f + .008f) continue;
                if (!Dry(world, s.X, s.Z, .12f, out float y) || !Clear(world, s.X, s.Z, .5f)) continue;
                float h = s.Range(.5f, 1.05f);
                Plant p = Make(PlantKind.Fern, (int)(s.Next() * LooksOfFern), s, y - .06f, h * 1.8f, h);
                p.R = s.Range(.75f, 1.1f);
                p.G = s.Range(.8f, 1.1f);
                p.B = s.Range(.85f, 1.1f);
                into.Add(p);
            }
            foreach (Spot spot in Spots(world.Seed, 4, FlowerGap, x0, z0, size))
            {
                Spot s = spot;
                float meadow = world.Sample(Layer.Meadow, s.X, s.Z) / 255f;
                if (meadow <= .05f) continue;
                // Flowers gather in drifts.
                float drift = Noise.Smooth(.45f, .65f, Noise.Value(s.X * .22f + world.Seed % 53, s.Z * .22f));
                if (s.Next() > meadow * (.12f + drift * .75f)) continue;
                if (!Dry(world, s.X, s.Z, .12f, out float y) || !Clear(world, s.X, s.Z, .2f)) continue;
                float h = s.Range(.45f, .8f);
                into.Add(Make(PlantKind.Flower, 0, s, y - .06f, h * 1.15f, h));
            }
        }

        /// <summary>Grass clumps, everywhere it is dry.</summary>
        public static void Grass(WorldData world, float x0, float z0, float size, List<Plant> into)
        {
            foreach (Spot spot in Spots(world.Seed, 5, GrassGap, x0, z0, size))
            {
                Spot s = spot;
                float patch = .5f + .5f * (float)(Math.Sin(s.X * .5 + Math.Cos(s.Z * .6) * 2) * Math.Cos(s.Z * .45 + s.X * .1));
                float meadow = world.Sample(Layer.Meadow, s.X, s.Z) / 255f, forest = world.Sample(Layer.Forest, s.X, s.Z) / 255f;
                if (s.Next() > .3f + patch * .7f + meadow * .4f - forest * .35f) continue;
                if (!Dry(world, s.X, s.Z, .08f, out float y) || !Clear(world, s.X, s.Z, -.4f)) continue;
                float h = (.2f + .5f * patch + meadow * .18f) * s.Range(.65f, 1.25f);
                Plant p = Make(PlantKind.Grass, (int)(s.Next() * LooksOfGrass), s, y - .06f, s.Range(.9f, 1.6f), h);
                p.Yaw = s.Range(-.5f, .5f);
                into.Add(p);
            }
        }

        public static void Rocks(WorldData world, float x0, float z0, float size, List<Rock> into)
        {
            foreach (Spot spot in Spots(world.Seed, 6, RockGap, x0, z0, size))
            {
                Spot s = spot;
                float painted = world.Sample(Layer.Rocks, s.X, s.Z) / 255f;
                // A few stones also lie along the water.
                float water = world.Sample(Layer.Water, s.X, s.Z) / 255f;
                float chance = painted * .55f + (water > .08f && water < .6f ? .12f : 0f);
                if (chance <= 0f || s.Next() > chance) continue;
                if (!Clear(world, s.X, s.Z, 1.5f)) continue;
                float big = painted > .3f && s.Next() < .18f ? s.Range(1.6f, 3f) : s.Range(.4f, 1.2f);
                float tall = big * s.Range(.55f, .75f);
                float y = Math.Max(world.Height(s.X, s.Z), WorldData.WaterLevel);
                into.Add(new Rock { X = s.X, Y = y + tall * .12f, Z = s.Z, Sx = big, Sy = tall, Sz = big * .8f, R = .44f, G = .40f, B = .50f, Turn = s.Range(0, 6.28f) });
            }
        }
    }
}
