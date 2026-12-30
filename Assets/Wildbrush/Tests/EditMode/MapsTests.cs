using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The maps of an adventure: whatever the seed, all that a game needs is there and can be walked to.</summary>
    public sealed class MapsTests
    {
        private const float Steepest = .7f; // 35 degrees
        private const int Grid = 4, Side = WorldData.BigSize / Grid;

        /// <summary>Type, least and most of it.</summary>
        private static readonly (PlaceType type, int least, int most)[] Counts =
        {
            (PlaceType.Cabin, 1, 1), (PlaceType.Start, 1, 1), (PlaceType.Lake, 2, 5), (PlaceType.Cave, 2, 4), (PlaceType.Ruin, 3, 6),
            (PlaceType.Camp, 2, 5), (PlaceType.BearDen, 1, 3), (PlaceType.FoxDen, 1, 2), (PlaceType.Clearing, 3, 6),
            (PlaceType.Quarry, 1, 2), (PlaceType.BerryPatch, 3, 6), (PlaceType.MushroomWood, 3, 6)
        };

        [Test]
        public void EveryMapHasAllItNeedsWithinReach() => AllRight(1, 20);

        [Test]
        public void EveryFurtherMapHasAllItNeedsWithinReach() => AllRight(21, 40);

        /// <summary>After a change to the maker: maps it was not made with in mind.</summary>
        [Test, Explicit]
        public void FortyStrangeMapsHaveAllTheyNeed() => AllRight(1001, 1040);

        private static void AllRight(int first, int last)
        {
            var wrong = new List<string>();
            for (int seed = first; seed <= last; seed++) wrong.AddRange(Faults(AdventureMaker.Whole(seed * 7919)));
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        [Test]
        public void TheSameMapEveryTimeForAnyNumberOfPlayersAndThroughTheFile()
        {
            WorldData one = AdventureMaker.Whole(4821), two = AdventureMaker.Whole(4821, 4), other = AdventureMaker.Whole(4822);
            Assert.IsTrue(one.SameAs(two));
            CollectionAssert.AreEqual(one.Spots, two.Spots);
            CollectionAssert.AreNotEqual(one.Spots, other.Spots);
            string path = Path.Combine(Path.GetTempPath(), "map-" + Guid.NewGuid() + ".wild");
            try
            {
                WorldStore.Save(one, path);
                WorldData back = WorldStore.Load(path);
                Assert.IsTrue(one.SameAs(back));
                foreach (PaintLayer layer in back.Painted) Assert.IsNotNull(layer.Recipe, layer.Id);
            }
            finally { File.Delete(path); }
        }

        [Test]
        public void ACodeIsTwoWordsAndANumberAndLeadsBackToItsSeed()
        {
            var seen = new HashSet<string>();
            foreach (int seed in new[] { 0, 1, 2, 77, 99999, 1234567, AdventureMaker.Seeds - 1, AdventureMaker.Seeds + 5, -3, int.MaxValue, int.MinValue })
            {
                string code = AdventureMaker.Code(seed);
                StringAssert.IsMatch("^[a-z]+-[a-z]+-[0-9]{4}$", code);
                Assert.IsTrue(seen.Add(code));
                Assert.IsTrue(AdventureMaker.Seed(code, out int back), code);
                Assert.AreEqual(AdventureMaker.Fold(seed), back);
                Assert.IsTrue(AdventureMaker.Seed("  " + code.Replace('-', ' ').ToUpperInvariant(), out back));
                Assert.AreEqual(AdventureMaker.Fold(seed), back);
                Assert.IsFalse(WorldCode.TryParse(code, out _), "a painted world has this code too");
            }
            foreach (string no in new[] { null, "", "river", "river-lantern", "xx-yy-0001", "river-lantern-12a4", "river-lantern-12345", new WorldCode().ToString() })
                Assert.IsFalse(AdventureMaker.Seed(no, out _), no);
        }

        [Test]
        public void TheMakerWorksInSmallPieces()
        {
            var world = new WorldData(5, WorldData.BigSize);
            var watch = Stopwatch.StartNew();
            TimeSpan began = Process.GetCurrentProcess().TotalProcessorTime;
            var steps = new List<double>();
            double last = 0;
            float before = 0f;
            foreach (float share in AdventureMaker.Make(5, 1, world))
            {
                double now = watch.Elapsed.TotalMilliseconds;
                steps.Add(now - last);
                last = now;
                Assert.GreaterOrEqual(share, before);
                Assert.LessOrEqual(share, 1f);
                before = share;
            }
            Assert.AreEqual(1f, before);
            steps.Sort();
            // This PC does other work too: nearly all of them, not the very longest.
            Assert.Less(steps[steps.Count * 98 / 100], 12.0);
            // Work done, not time gone by: the machine may stop a test for a while.
            Assert.Less((Process.GetCurrentProcess().TotalProcessorTime - began).TotalSeconds, 8.0);
        }

        private static List<string> Faults(WorldData world)
        {
            var wrong = new List<string>();
            void Check(bool right, string what)
            {
                if (!right) wrong.Add($"seed {world.Seed}: {what}");
            }
            foreach ((PlaceType type, int least, int most) in Counts)
            {
                int n = new List<MapPlace>(Spots.Of(world, type)).Count;
                Check(n >= least && n <= most, $"{n} of {type}");
            }
            int towers = new List<MapPlace>(Spots.Of(world, PlaceType.RadioTower)).Count + new List<MapPlace>(Spots.Of(world, PlaceType.Lighthouse)).Count;
            Check(towers >= 1 && towers <= 2, $"{towers} lookouts");

            Spots.First(world, PlaceType.Cabin, out MapPlace cabin);
            Spots.First(world, PlaceType.Start, out MapPlace start);
            float From(MapPlace p) => Far(p, cabin.X, cabin.Z);
            Check(From(start) >= 60f && From(start) <= 90f, $"the start is {From(start):F0} m from the cabin");
            Spots.Nearest(world, PlaceType.Cave, cabin.X, cabin.Z, out MapPlace cave, out float near);
            Check(near >= 150f && near <= 300f && cave.Look != 0, $"the nearest cave is {near:F0} m away, look {cave.Look}");
            Spots.Nearest(world, PlaceType.BearDen, cabin.X, cabin.Z, out _, out near);
            Check(near >= 250f, $"a bear {near:F0} m from the cabin");
            Spots.Nearest(world, PlaceType.FoxDen, cabin.X, cabin.Z, out _, out near);
            Check(near >= 80f && near <= 160f, $"the fox lives {near:F0} m from the cabin");
            for (int a = 0; a < world.Spots.Count; a++)
            for (int b = 0; b < a; b++)
            {
                MapPlace p = world.Spots[a], q = world.Spots[b];
                if (p.Type == PlaceType.Lake || q.Type == PlaceType.Lake) continue;
                Check(Far(p, q.X, q.Z) >= p.Radius + q.Radius + 20f, $"{p.Type} and {q.Type} are too near");
            }

            // The cabin: level ground under house and deck, water before it, and between it and the start.
            double turn = cabin.Yaw * Math.PI / 180;
            float fx = (float)Math.Sin(turn), fz = (float)Math.Cos(turn);
            float At(float side, float ahead) => world.Height(cabin.X + fx * ahead + fz * side, cabin.Z + fz * ahead - fx * side);
            float floor = At(0f, 0f), low = floor, high = floor;
            for (float ahead = -13f; ahead <= 5f; ahead += 1.5f)
            for (float side = -9f; side <= 9f; side += 1.5f)
            {
                if (ahead * ahead + side * side > 14f * 14f) continue;
                low = Math.Min(low, At(side, ahead));
                high = Math.Max(high, At(side, ahead));
            }
            Check(high - low < .3f && floor > WorldData.WaterLevel + .3f, $"the ground under the cabin goes from {low:F2} to {high:F2}");
            for (float ahead = 12f; ahead <= 40f; ahead += 4f)
                Check(At(0f, ahead) < WorldData.WaterLevel - .3f, $"no water {ahead:F0} m before the cabin");
            int wet = 0;
            for (int k = 1; k < 20; k++)
                if (world.Underwater(start.X + (cabin.X - start.X) * k / 20f, start.Z + (cabin.Z - start.Z) * k / 20f)) wet++;
            Check(wet >= 10, $"only {wet} of 19 steps from the start to the cabin are water");

            // Behind a cave the land hides the tunnel.
            foreach (MapPlace p in Spots.Of(world, PlaceType.Cave))
            {
                double way = p.Yaw * Math.PI / 180;
                float cx = (float)Math.Sin(way), cz = (float)Math.Cos(way), mouth = world.Height(p.X, p.Z), least = float.MaxValue;
                for (float behind = 8f; behind <= 70f; behind += 4f)
                for (float side = -14f; side <= 14f; side += 7f)
                    least = Math.Min(least, world.Height(p.X - cx * behind + cz * side, p.Z - cz * behind - cx * side) - mouth);
                Check(least > -.6f, $"a cave's land lies {least:F1} m to its mouth");
            }

            float[] heights = Heights(world);
            int[] steps = Reach(heights, cabin.X, cabin.Z);
            foreach (MapPlace p in world.Spots)
                if (p.Type != PlaceType.Lake)
                    Check(steps[Cell(p.X, p.Z)] >= 0, $"no way to {p.Type} at {p.X}, {p.Z}");
            int ground = 0, empty = 0;
            for (int i = 0; i < steps.Length; i += 3)
            {
                if (steps[i] < 0) continue;
                float x = Middle(i % Side), z = Middle(i / Side);
                if (x * x + z * z > 560f * 560f) continue;
                ground++;
                float nearest = float.MaxValue;
                foreach (MapPlace p in world.Spots) nearest = Math.Min(nearest, Far(p, x, z) - (p.Type == PlaceType.Lake ? p.Radius : 0f));
                if (nearest > 250f) empty++;
            }
            Check(ground > 12600, $"only {ground * 48 / 10000} hectares to walk on");
            Check(empty * 50 < ground, $"{empty * 100 / Math.Max(1, ground)} % of the land has nothing within 250 m");

            // No spike and no hole: no metre stands out from its neighbours; and mountains all round.
            float sharpest = 0f;
            for (int z = 60; z < world.Size - 60; z += 3)
            for (int x = 60; x < world.Size - 60; x += 3)
            {
                int c = world.Cell(x, z);
                sharpest = Math.Max(sharpest, Math.Abs(world.Land[c] - (world.Land[c - 1] + world.Land[c + 1] + world.Land[c - world.Size] + world.Land[c + world.Size]) / 4f));
            }
            Check(sharpest * WorldData.LandStep < 1f, $"a spike of {sharpest * WorldData.LandStep:F1} m");
            for (int k = 0; k < 72; k++)
            {
                double a = k * Math.PI / 36;
                float top = 0f;
                for (float r = 700f; r < 766f; r += 6f) top = Math.Max(top, world.LandAt((float)Math.Sin(a) * r, (float)Math.Cos(a) * r));
                Check(top > 45f, $"the mountains are only {top:F0} m high at {k * 5} degrees");
            }
            return wrong;
        }

        private static float Far(MapPlace p, float x, float z) => (float)Math.Sqrt((p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z));
        private static float Middle(int i) => (i + .5f) * Grid - WorldData.BigSize / 2f;
        private static int Cell(float x, float z) => (int)((z + WorldData.BigSize / 2f) / Grid) * Side + (int)((x + WorldData.BigSize / 2f) / Grid);

        private static float[] Heights(WorldData world)
        {
            var all = new float[Side * Side];
            for (int i = 0; i < all.Length; i++)
            {
                float x = Middle(i % Side), z = Middle(i / Side);
                // Up in the mountains nobody needs a way.
                all[i] = x * x + z * z < 650f * 650f ? world.Height(x, z) : -99f;
            }
            return all;
        }

        /// <summary>Steps on foot from here, dry and never steeper than 35 degrees; -1 where no way leads.</summary>
        private static int[] Reach(float[] heights, float x, float z)
        {
            var steps = new int[heights.Length];
            for (int i = 0; i < steps.Length; i++) steps[i] = -1;
            var line = new Queue<int>();
            line.Enqueue(Cell(x, z));
            steps[Cell(x, z)] = 0;
            while (line.Count > 0)
            {
                int c = line.Dequeue();
                foreach (int n in new[] { c - 1, c + 1, c - Side, c + Side })
                {
                    if (n < Side || n >= heights.Length - Side || n % Side == 0 || n % Side == Side - 1 || steps[n] >= 0) continue;
                    if (heights[n] < WorldData.WaterLevel || Math.Abs(heights[n] - heights[c]) > Steepest * Grid) continue;
                    steps[n] = steps[c] + 1;
                    line.Enqueue(n);
                }
            }
            return steps;
        }

        /// <summary>For the eye: top views of six maps and what is on them. tools/check.sh --only PicturesOfSixMaps</summary>
        [Test, Explicit]
        public void PicturesOfSixMaps()
        {
            const string folder = "/storage/tmp-wildbrush/maps";
            Directory.CreateDirectory(folder);
            var words = new StringBuilder();
            foreach (int seed in new[] { 1, 2, 3, 77, 4821, 99 })
            {
                var watch = Stopwatch.StartNew();
                var world = new WorldData(seed, WorldData.BigSize);
                double last = 0, longest = 0;
                foreach (float _ in AdventureMaker.Make(seed, 1, world))
                {
                    longest = Math.Max(longest, watch.Elapsed.TotalMilliseconds - last);
                    last = watch.Elapsed.TotalMilliseconds;
                }
                words.AppendLine($"{seed} {AdventureMaker.Code(seed)}: {last:F0} ms, longest step {longest:F1} ms, {world.Spots.Count} places");
                foreach (MapPlace p in world.Spots) words.AppendLine($"  {p.Type} {p.X:F0} {p.Z:F0} yaw {p.Yaw:F0} r {p.Radius:F0} look {p.Look} height {world.Height(p.X, p.Z):F1}");
                foreach (string fault in Faults(world)) words.AppendLine("  FAULT " + fault);
                Picture(world, $"{folder}/{seed}.ppm", 0f, 0f, WorldData.BigSize);
                Spots.First(world, PlaceType.Cabin, out MapPlace home);
                Picture(world, $"{folder}/{seed}-home.ppm", home.X, home.Z, 300f);
                Spots.First(world, PlaceType.Start, out MapPlace start);
                Look(world, $"{folder}/{seed}-look.ppm", start.X, start.Z, start.Yaw, 1.65f);
                foreach (MapPlace tower in world.Spots)
                    if (tower.Type == PlaceType.RadioTower || tower.Type == PlaceType.Lighthouse)
                        Look(world, $"{folder}/{seed}-tower.ppm", tower.X, tower.Z, tower.Yaw, 15f);
            }
            File.WriteAllText(folder + "/maps.txt", words.ToString());
        }

        private static void Picture(WorldData world, string path, float midX, float midZ, float wide)
        {
            const int size = 900;
            float scale = wide / size, half = wide / 2f;
            var pixels = new byte[size * size * 3];
            void Dot(int x, int y, int r, int g, int b)
            {
                if (x < 0 || y < 0 || x >= size || y >= size) return;
                int i = (y * size + x) * 3;
                pixels[i] = (byte)Math.Max(0, Math.Min(255, r));
                pixels[i + 1] = (byte)Math.Max(0, Math.Min(255, g));
                pixels[i + 2] = (byte)Math.Max(0, Math.Min(255, b));
            }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float wx = (x + .5f) * scale - half + midX, wz = half - (y + .5f) * scale + midZ;
                float height = world.Height(wx, wz);
                float light = (world.LandAt(wx + 1.5f, wz) - world.LandAt(wx - 1.5f, wz) - world.LandAt(wx, wz + 1.5f) + world.LandAt(wx, wz - 1.5f)) * 24f;
                (float r, float g, float b) = Ground(world, wx, wz);
                if (height < WorldData.WaterLevel) Dot(x, y, 58, 104, 140);
                else Dot(x, y, (int)(r - light), (int)(g - light), (int)(b - light));
            }
            foreach (MapPlace p in world.Spots)
            {
                if (p.Type == PlaceType.Lake) continue;
                (int r, int g, int b) = Colour(p.Type);
                int cx = (int)((p.X - midX + half) / scale), cy = (int)((half - p.Z + midZ) / scale), round = p.Type == PlaceType.Start ? 5 : 8;
                for (int y = -round; y <= round; y++)
                for (int x = -round; x <= round; x++)
                {
                    int d = x * x + y * y;
                    if (d <= round * round) Dot(cx + x, cy + y, d > (round - 2) * (round - 2) ? 255 : r, d > (round - 2) * (round - 2) ? 255 : g, d > (round - 2) * (round - 2) ? 255 : b);
                }
                double turn = p.Yaw * Math.PI / 180;
                for (int k = round; k < round + 9; k++) Dot(cx + (int)(Math.Sin(turn) * k), cy - (int)(Math.Cos(turn) * k), 255, 255, 255);
            }
            Keep(path, pixels, size, size);
        }

        private static void Keep(string path, byte[] pixels, int width, int height)
        {
            using (var file = File.Create(path))
            {
                byte[] head = Encoding.ASCII.GetBytes($"P6 {width} {height} 255\n");
                file.Write(head, 0, head.Length);
                file.Write(pixels, 0, pixels.Length);
            }
        }

        private static (float r, float g, float b) Ground(WorldData world, float wx, float wz)
        {
            float r = 178f, g = 186f, b = 120f;
            void Over(float share, float r1, float g1, float b1)
            {
                r += (r1 - r) * share;
                g += (g1 - g) * share;
                b += (b1 - b) * share;
            }
            Over(world.Sample("meadow", wx, wz) / 255f, 236f, 190f, 90f);
            Over(world.Sample("forest", wx, wz) / 255f, 62f, 104f, 62f);
            Over(world.Sample("birch-wood", wx, wz) / 255f, 134f, 172f, 84f);
            Over(world.Sample("old-wood", wx, wz) / 255f, 28f, 62f, 52f);
            Over(world.Sample("rocks", wx, wz) / 400f, 150f, 145f, 140f);
            byte cell = world.GroundCell(wx, wz);
            if (GroundPaint.Kind(cell) == GroundKind.Rock) Over(.75f, 140f, 134f, 132f);
            if (GroundPaint.Kind(cell) == GroundKind.Sand) Over(.9f, 240f, 226f, 180f);
            return (r, g, b);
        }

        /// <summary>What one sees from a spot, roughly: land, woods as a rough roof of trees, the cabin a red box, mist.</summary>
        private static void Look(WorldData world, string path, float x, float z, float yaw, float eye)
        {
            const int width = 640, height = 300;
            var pixels = new byte[width * height * 3];
            float from = Math.Max(world.Height(x, z), WorldData.WaterLevel) + eye;
            Spots.First(world, PlaceType.Cabin, out MapPlace cabin);
            for (int column = 0; column < width; column++)
            {
                double turn = yaw * Math.PI / 180 + Math.Atan((column - width / 2) / 420.0);
                float dx = (float)Math.Sin(turn), dz = (float)Math.Cos(turn);
                int top = height;
                for (float d = 1f; d < 900f && top > 0; d += .4f + d * .006f)
                {
                    float wx = x + dx * d, wz = z + dz * d, at = world.Height(wx, wz);
                    (float r, float g, float b) = Ground(world, wx, wz);
                    if (at < WorldData.WaterLevel) (at, r, g, b) = (WorldData.WaterLevel, 90f, 130f, 160f);
                    else if (Far(cabin, wx, wz) < 4f) (at, r, g, b) = (at + 5f, 170f, 60f, 40f);
                    else
                    {
                        float wood = Math.Max(world.Sample("forest", wx, wz), Math.Max(world.Sample("old-wood", wx, wz), world.Sample("birch-wood", wx, wz)));
                        // One tree in each square of four metres, or none.
                        int hash = ((int)Math.Floor(wx / 4f) * 7349 ^ (int)Math.Floor(wz / 4f) * 9151) & 255;
                        float mx = wx / 4f - (float)Math.Floor(wx / 4f) - .5f, mz = wz / 4f - (float)Math.Floor(wz / 4f) - .5f;
                        if (hash < wood * .8f) at += Math.Max(0f, (10f + hash % 9) * (1f - 2.2f * (float)Math.Sqrt(mx * mx + mz * mz)));
                    }
                    int y = (int)(height * .55f - (at - from) / d * 420f);
                    if (y >= top) continue;
                    float mist = 1f - (float)Math.Exp(-d / 420f);
                    for (int row = Math.Max(0, y); row < top; row++)
                    {
                        int i = (row * width + column) * 3;
                        pixels[i] = (byte)(r + (222f - r) * mist);
                        pixels[i + 1] = (byte)(g + (206f - g) * mist);
                        pixels[i + 2] = (byte)(b + (196f - b) * mist);
                    }
                    top = Math.Max(0, y);
                }
                for (int row = 0; row < top; row++)
                {
                    int i = (row * width + column) * 3;
                    (pixels[i], pixels[i + 1], pixels[i + 2]) = (244, 224, 206);
                }
            }
            Keep(path, pixels, width, height);
        }

        private static (int, int, int) Colour(PlaceType type)
        {
            switch (type)
            {
                case PlaceType.Cabin: return (230, 40, 40);
                case PlaceType.Start: return (255, 255, 0);
                case PlaceType.Cave: return (10, 10, 10);
                case PlaceType.Ruin: return (150, 80, 200);
                case PlaceType.RadioTower: case PlaceType.Lighthouse: return (0, 220, 255);
                case PlaceType.Camp: return (255, 140, 0);
                case PlaceType.BearDen: return (110, 60, 20);
                case PlaceType.FoxDen: return (255, 90, 30);
                case PlaceType.Quarry: return (120, 120, 120);
                case PlaceType.BerryPatch: return (200, 0, 90);
                case PlaceType.MushroomWood: return (240, 220, 200);
                default: return (90, 220, 60);
            }
        }
    }
}
