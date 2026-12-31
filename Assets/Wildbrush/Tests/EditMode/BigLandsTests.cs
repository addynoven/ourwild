using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class BigLandsTests
    {
        private const int Seeds = 20;
        /// <summary>Metres a cell of the walk and a pixel of the picture.</summary>
        private const int Step = 2, N = WorldData.BigSize / Step;
        /// <summary>Where the maps are drawn, to be looked at.</summary>
        private static readonly string Pictures = Path.Combine(
            Directory.Exists("/storage/tmp-wildbrush") ? "/storage/tmp-wildbrush" : Path.GetTempPath(), "r8-lands");

        private static WorldData Made(int seed)
        {
            var world = new WorldData(seed, WorldData.BigSize);
            foreach (float _ in BigMaker.Steps(seed, world)) { }
            return world;
        }

        private static float At(int i) => i * Step + Step / 2f - WorldData.BigSize / 2;

        [Test]
        public void EveryKindOfLandComesUp()
        {
            CollectionAssert.AreEquivalent((LandKind[])Enum.GetValues(typeof(LandKind)), Enumerable.Range(0, Seeds).Select(BigMaker.LandOf).Distinct().ToArray());
        }

        [Test]
        public void EveryLandHasItsCabinLightTowerBoatAndCanBeWalked()
        {
            var wrong = new List<string>();
            Directory.CreateDirectory(Pictures);
            File.Delete(Path.Combine(Pictures, "times.txt"));
            for (int seed = 0; seed < Seeds; seed++)
            {
                var clock = System.Diagnostics.Stopwatch.StartNew();
                WorldData world = Made(seed);
                long took = clock.ElapsedMilliseconds;
                string who = $"seed {seed} {BigMaker.LandOf(seed)}";
                var height = new float[N * N];
                for (int z = 0, i = 0; z < N; z++)
                for (int x = 0; x < N; x++, i++)
                    height[i] = world.Height(At(x), At(z));
                Draw(world, height, Path.Combine(Pictures, $"{BigMaker.LandOf(seed)}-{seed:00}.ppm"));

                int Count(PlaceType type) => Spots.Of(world, type).Count();
                foreach ((PlaceType type, int least, int most) in new[]
                {
                    (PlaceType.Cabin, 1, 1), (PlaceType.Start, 1, 1), (PlaceType.Lighthouse, 1, 1), (PlaceType.RadioTower, 1, 1),
                    (PlaceType.Cave, 1, 4), (PlaceType.BearDen, 1, 3), (PlaceType.Camp, 2, 5), (PlaceType.Ruin, 3, 6),
                    (PlaceType.Quarry, 2, 2), (PlaceType.FoxDen, 1, 2), (PlaceType.Clearing, 2, 6), (PlaceType.BerryPatch, 2, 6),
                    (PlaceType.MushroomWood, 2, 6), (PlaceType.Lake, 1, 8)
                })
                    // River land has one ruin more: the mill on its bank.
                    if (Count(type) < least || Count(type) > (type == PlaceType.Ruin && BigMaker.LandOf(seed) == LandKind.River ? most + 1 : most)) wrong.Add($"{who}: {Count(type)} of {type}");

                Spots.First(world, PlaceType.Start, out MapPlace start);
                Spots.First(world, PlaceType.Cabin, out MapPlace cabin);
                bool[] afoot = Flood(height, start.X, start.Z, false);
                foreach (MapPlace p in world.Spots)
                    if (p.Type != PlaceType.Lake && p.Type != PlaceType.Lighthouse && !Near(afoot, p.X, p.Z, p.Radius + 6f))
                        wrong.Add($"{who}: no way to {p.Type} at {p.X}, {p.Z}");

                List<Thing> boats = world.Things.Where(t => t.Kind == ThingKind.Boat).ToList();
                if (boats.Count == 0) wrong.Add($"{who}: no boat");
                foreach (Thing boat in boats)
                    if (!Things.Floats(world, boat.X, boat.Z, boat.Yaw)) wrong.Add($"{who}: boat aground at {boat.X}, {boat.Z}");
                // 2.8 m is how far Explorer reaches for a boat; a cell of the walk is 2 m.
                if (boats.Count > 0 && !boats.Any(b => Near(afoot, b.X, b.Z, 4f))) wrong.Add($"{who}: no boat one can get to on foot, the first at {boats[0].X}, {boats[0].Z}, cabin {cabin.X}, {cabin.Z}");

                if (Spots.First(world, PlaceType.Lighthouse, out MapPlace light) && !Near(afoot, light.X, light.Z, light.Radius + 4f))
                {
                    // Over the water then: from a boat by the home shore to a boat by the light.
                    Thing home = boats.Where(b => Near(afoot, b.X, b.Z, 4f)).OrderBy(b => Math.Abs(b.X - cabin.X) + Math.Abs(b.Z - cabin.Z)).FirstOrDefault();
                    bool[] water = Flood(height, home.X, home.Z, true), ashore = Flood(height, light.X, light.Z, false);
                    if (!boats.Any(b => Near(water, b.X, b.Z, 4f) && Near(ashore, b.X, b.Z, 4f)))
                        wrong.Add($"{who}: the lighthouse at {light.X}, {light.Z} cannot be reached");
                }
                File.AppendAllText(Path.Combine(Pictures, "times.txt"), $"{who}: {took} ms\n");
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void TheSameSeedMakesTheSameLandOfEveryKind()
        {
            foreach (int seed in Enum.GetValues(typeof(LandKind)).Cast<LandKind>().Select(k => Enumerable.Range(0, Seeds).First(s => BigMaker.LandOf(s) == k)))
            {
                WorldData one = Made(seed), two = Made(seed);
                Assert.IsTrue(one.SameAs(two), "seed " + seed);
                CollectionAssert.AreEqual(one.Spots, two.Spots);
            }
        }

        /// <summary>Everything one can walk to from here, or row to.</summary>
        private static bool[] Flood(float[] height, float fromX, float fromZ, bool rowing)
        {
            var seen = new bool[N * N];
            var open = new Queue<int>();
            int first = Cell(fromX, fromZ);
            seen[first] = true;
            open.Enqueue(first);
            while (open.Count > 0)
            {
                int c = open.Dequeue();
                foreach (int n in new[] { c - 1, c + 1, c - N, c + N })
                {
                    if (n < 0 || n >= N * N || seen[n]) continue;
                    float depth = WorldData.WaterLevel - height[n];
                    if (rowing ? depth < Things.Draught : depth > .25f || Math.Abs(height[n] - height[c]) > 1.5f) continue;
                    seen[n] = true;
                    open.Enqueue(n);
                }
            }
            return seen;
        }

        private static int Cell(float x, float z) =>
            Math.Max(0, Math.Min(N - 1, (int)(z + WorldData.BigSize / 2) / Step)) * N + Math.Max(0, Math.Min(N - 1, (int)(x + WorldData.BigSize / 2) / Step));

        private static bool Near(bool[] seen, float x, float z, float within)
        {
            for (float dz = -within; dz <= within; dz += Step)
            for (float dx = -within; dx <= within; dx += Step)
                if (dx * dx + dz * dz <= within * within && seen[Cell(x + dx, z + dz)])
                    return true;
            return false;
        }

        /// <summary>A map from above, north up: water, height, trees and the places.</summary>
        private static void Draw(WorldData world, float[] height, string path)
        {
            const int side = N / 2;
            var picture = new byte[side * side * 3];
            void Dot(int x, int y, int r, int g, int b)
            {
                if (x < 0 || y < 0 || x >= side || y >= side) return;
                int i = ((side - 1 - y) * side + x) * 3;
                picture[i] = (byte)Math.Max(0, Math.Min(255, r));
                picture[i + 1] = (byte)Math.Max(0, Math.Min(255, g));
                picture[i + 2] = (byte)Math.Max(0, Math.Min(255, b));
            }
            for (int y = 0; y < side; y++)
            for (int x = 0; x < side; x++)
            {
                float h = height[y * 2 * N + x * 2], west = height[y * 2 * N + Math.Max(0, x * 2 - 2)];
                float wx = At(x * 2), wz = At(y * 2);
                if (h < WorldData.WaterLevel)
                {
                    bool sea = world.Coast.At(wx, wz) >= 0f;
                    Dot(x, y, sea ? 35 : 60, sea ? 75 : 125, sea ? 140 : 200);
                    continue;
                }
                int light = (int)(Math.Max(-3f, Math.Min(3f, h - west)) * 18f), up = (int)Math.Min(120f, h * 2.6f);
                float trees = world.Sample("forest", wx, wz) + world.Sample("old-wood", wx, wz) + world.Sample("birch-wood", wx, wz);
                int wood = (int)(Math.Min(1f, trees) * 100f);
                Dot(x, y, 150 + up + light - wood, 170 + up / 2 + light - wood / 2, 100 + up + light - wood);
                if (world.Coast.At(wx, wz) > -13f) Dot(x, y, 225 + light, 205 + light, 150 + light);
            }
            void Mark(float x, float z, int size, int r, int g, int b)
            {
                int cx = (int)(x + WorldData.BigSize / 2) / 4, cy = (int)(z + WorldData.BigSize / 2) / 4;
                for (int dy = -size - 1; dy <= size + 1; dy++)
                for (int dx = -size - 1; dx <= size + 1; dx++)
                {
                    bool rim = Math.Abs(dx) > size || Math.Abs(dy) > size;
                    Dot(cx + dx, cy + dy, rim ? 0 : r, rim ? 0 : g, rim ? 0 : b);
                }
            }
            foreach (MapPlace p in world.Spots)
                switch (p.Type)
                {
                    case PlaceType.Cabin: Mark(p.X, p.Z, 4, 255, 30, 30); break;
                    case PlaceType.Lighthouse: Mark(p.X, p.Z, 4, 255, 255, 255); break;
                    case PlaceType.RadioTower: Mark(p.X, p.Z, 3, 255, 0, 255); break;
                    case PlaceType.Cave: Mark(p.X, p.Z, 2, 20, 20, 20); break;
                    case PlaceType.Ruin: Mark(p.X, p.Z, 2, 170, 170, 170); break;
                    case PlaceType.Camp: Mark(p.X, p.Z, 2, 255, 150, 0); break;
                    case PlaceType.BearDen: Mark(p.X, p.Z, 2, 120, 70, 20); break;
                }
            foreach (Thing t in world.Things)
                if (t.Kind == ThingKind.Boat) Mark(t.X, t.Z, 2, 255, 240, 0);
            using (var to = new FileStream(path, FileMode.Create))
            {
                byte[] head = System.Text.Encoding.ASCII.GetBytes($"P6\n{side} {side}\n255\n");
                to.Write(head, 0, head.Length);
                to.Write(picture, 0, picture.Length);
            }
        }
    }
}
