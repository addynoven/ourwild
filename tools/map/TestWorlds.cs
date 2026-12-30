using System;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.MapTool
{
    /// <summary>Worlds made in code to look at the map with, painted with the same brushes a player has.</summary>
    public static class TestWorlds
    {
        /// <summary>A valley between two ranges, two lakes and the river that joins them.</summary>
        public static WorldData Valley()
        {
            var world = new WorldData(815);
            for (int cz = 0; cz < WorldData.Size; cz++)
            for (int cx = 0; cx < WorldData.Size; cx++)
            {
                float x = cx + .5f - WorldData.Half, z = cz + .5f - WorldData.Half;
                float ragged = (Noise.Fbm(x * .03f, z * .03f) - .5f) * 34f;
                float side = Noise.Smooth(34f, 100f, Math.Abs(x + 14f * (float)Math.Sin(z * .022f)) + ragged);
                float peaks = 0f;
                foreach ((float px, float pz, float high, float wide) in new[]
                         {
                             (-84f, 48f, 26f, 30f), (-96f, -52f, 19f, 34f), (88f, 8f, 30f, 36f), (70f, 92f, 17f, 26f), (78f, -86f, 21f, 30f)
                         })
                {
                    float d = (x - px) * (x - px) + (z - pz) * (z - pz);
                    peaks = Math.Max(peaks, high * (float)Math.Exp(-d / (wide * wide)));
                }
                float high2 = side * (7f + 5f * Noise.Fbm(x * .025f + 3f, z * .025f)) + peaks;
                world.Land[WorldData.Cell(cx, cz)] = (short)((int)(high2 * 4f) * 4);
                if (side > .9f && peaks > 12f && Noise.Fbm(x * .05f, z * .05f) > .46f)
                    world.Maps[(int)Layer.Ground][WorldData.Cell(cx, cz)] = GroundPaint.Pack(GroundKind.Rock, 55);
            }
            var brush = new Painting(world);
            Stroke(brush, Tool.Water, 25f, -12f, 76f, 4f, 84f, 14f, 90f);
            Stroke(brush, Tool.Water, 21f, 14f, -58f, -2f, -72f, -10f, -84f);
            Stroke(brush, Tool.Water, 7f, -4f, 62f, -18f, 44f, -4f, 20f, 12f, 4f, 2f, -20f, 14f, -40f, 10f, -52f);
            Stroke(brush, Tool.Water, 6f, -12f, -96f, -26f, -116f, -20f, -140f, -34f, -175f);
            Stroke(brush, Tool.Forest, 20f, -56f, 112f, -52f, 76f, -46f, 44f, -52f, 10f, -44f, -26f, -52f, -60f);
            Stroke(brush, Tool.Forest, 18f, 52f, 60f, 44f, 30f, 50f, -4f, 46f, -38f, 56f, -60f);
            Stroke(brush, Tool.Forest, 14f, 38f, 114f, 56f, 130f);
            Stroke(brush, Tool.Meadow, 14f, 22f, 30f, 24f, 8f, 20f, -10f);
            Stroke(brush, Tool.Meadow, 12f, -30f, -44f, -24f, -60f);
            world.Cabins.Add(new Cabin { X = -34f, Z = 66f, Yaw = 30f });
            world.Cabins.Add(new Cabin { X = 30f, Z = -74f, Yaw = -60f });
            Pier(world, -22f, 80f);
            return world;
        }

        /// <summary>Woods nearly everywhere: a few clearings, a brook, two ponds and a hidden cabin.</summary>
        public static WorldData Woods()
        {
            var world = new WorldData(2203);
            var brush = new Painting(world);
            for (float z = -150f; z <= 150f; z += 24f)
                Stroke(brush, Tool.Forest, 21f, -140f, z, -70f, z + 9f, 0f, z - 7f, 70f, z + 6f, 140f, z);
            foreach ((float x, float z, float r) in new[] { (-48f, 30f, 17f), (36f, -22f, 22f), (64f, 74f, 12f), (-70f, -66f, 14f), (6f, 58f, 8f) })
            {
                Stroke(brush, Tool.Erase, r, x, z, x + r * .6f, z + r * .25f);
                Stroke(brush, Tool.Erase, r, x, z, x + r * .6f, z + r * .25f);
                Stroke(brush, Tool.Erase, r, x, z, x + r * .6f, z + r * .25f);
                Stroke(brush, Tool.Meadow, r * .7f, x, z, x + r * .4f, z);
            }
            Stroke(brush, Tool.Water, 13f, -52f, 36f, -44f, 33f);
            Stroke(brush, Tool.Water, 9f, 44f, -28f, 46f, -27f);
            Stroke(brush, Tool.Water, 5f, -120f, 96f, -84f, 72f, -66f, 48f, -54f, 40f);
            for (int cz = 0; cz < WorldData.Size; cz++)
            for (int cx = 0; cx < WorldData.Size; cx++)
            {
                float x = cx + .5f - WorldData.Half, z = cz + .5f - WorldData.Half;
                float Top(float px, float pz, float high, float wide) => high * (float)Math.Exp(-((x - px) * (x - px) + (z - pz) * (z - pz)) / (wide * wide));
                float h = Math.Max(Top(20f, 96f, 16f, 30f), Top(-20f, -96f, 12f, 26f));
                world.Land[WorldData.Cell(cx, cz)] += (short)((int)(h * 4f) * 4);
            }
            world.Cabins.Add(new Cabin { X = 34f, Z = -12f, Yaw = 10f });
            return world;
        }

        private static void Pier(WorldData world, float x, float z)
        {
            if (Things.Pier(world, x, z, 0f, out Thing pier)) world.Things.Add(pier);
        }

        private static void Stroke(Painting brush, Tool tool, float radius, params float[] path)
        {
            brush.Begin(tool, radius, path[0], path[1]);
            for (int i = 2; i < path.Length; i += 2)
                brush.Extend(path[i], path[i + 1]);
            brush.End();
        }
    }
}
