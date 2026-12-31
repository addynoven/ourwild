using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Core;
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

        [Test]
        public void OneSetsOutWithTheLitCabinAcrossTheWaterAndAPathLeadingThere()
        {
            var wrong = new List<string>();
            for (int seed = 1; seed <= 20; seed++) wrong.AddRange(FirstView(AdventureMaker.Whole(seed * 6007), out _));
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>From the cabin's own metres (CabinPlan.json: door in the right wall, lake ahead) to the map's.</summary>
        private static (float x, float z) Out(MapPlace place, float right, float ahead)
        {
            double turn = place.Yaw * Math.PI / 180;
            float sin = (float)Math.Sin(turn), cos = (float)Math.Cos(turn);
            return (place.X + right * cos + ahead * sin, place.Z + ahead * cos - right * sin);
        }

        private static float Turned(float yaw, float from) => ((yaw - from) % 360f + 540f) % 360f - 180f;
        private static float YawTo(float x, float z, (float x, float z) to) => (float)(Math.Atan2(to.x - x, to.z - z) * 180 / Math.PI);

        /// <summary>What is wrong with the first picture of a map; and where the sun stands in it, in degrees from its middle.</summary>
        private static List<string> FirstView(WorldData world, out float sun)
        {
            var wrong = new List<string>();
            void Check(bool right, string what)
            {
                if (!right) wrong.Add($"seed {world.Seed}: {what}");
            }
            Spots.First(world, PlaceType.Cabin, out MapPlace cabin);
            Spots.First(world, PlaceType.Start, out MapPlace start);
            float far = Far(start, cabin.X, cabin.Z);
            Check(far >= 50f && far <= 85f, $"the start is {far:F1} m from the cabin");
            float dx = (cabin.X - start.X) / far, dz = (cabin.Z - start.Z) / far;
            // The lit glass front looks this way.
            float front = Math.Abs(Turned(YawTo(cabin.X, cabin.Z, (start.X, start.Z)), cabin.Yaw));
            Check(front < 72f, $"one sees the front of the cabin from {front:F0} degrees aside");
            float place = Turned(YawTo(start.X, start.Z, (cabin.X, cabin.Z)), start.Yaw);
            Check(place > 1f && place < 8f, $"the cabin stands {place:F0} degrees right of the middle");
            sun = Turned(-23f + (world.Hour - DayClock.Start) * 15f, start.Yaw);
            Check(world.Hour == 17.5f && !world.Stopped, $"the clock says {world.Hour}");

            float ground = world.Height(start.X, start.Z), low = ground, high = ground, eye = ground + 1.65f, floor = world.Height(cabin.X, cabin.Z);
            for (int k = 0; k < 8; k++)
            {
                float h = world.Height(start.X + 2f * (float)Math.Sin(k * Math.PI / 4), start.Z + 2f * (float)Math.Cos(k * Math.PI / 4));
                low = Math.Min(low, h);
                high = Math.Max(high, h);
            }
            Check(high - low < .7f && low > WorldData.WaterLevel + .1f, $"the ground at the start goes from {low:F2} to {high:F2}");
            int wet = 0, all = 0;
            for (float d = 1f; d < far - 7f; d += 1f, all++)
            {
                float x = start.X + dx * d, z = start.Z + dz * d;
                if (world.Underwater(x, z)) wet++;
                else if (world.Height(x, z) > eye + (floor + 1f - eye) * d / far) Check(false, $"the land hides the cabin {d:F0} m ahead");
            }
            Check(!Goals.WaterAhead(world) || wet * 3 >= all, $"only {wet} of {all} m to the cabin are water");

            // All that grows between here and there.
            var plants = new List<Plant>();
            var rocks = new List<Rock>();
            float midX = (start.X + cabin.X) / 2f, midZ = (start.Z + cabin.Z) / 2f;
            Scatter.Plants(world, midX - 75f, midZ - 75f, 150f, plants);
            plants.RemoveAll(p => p.Kind != PlantKind.Bush && p.Height < .8f);
            Scatter.Trees(world, midX - 75f, midZ - 75f, 150f, plants);
            Scatter.Rocks(world, midX - 75f, midZ - 75f, 150f, rocks);
            rocks.RemoveAll(p => p.Sy < .4f);
            void Hides(string what, float x, float z, float half, float top)
            {
                float ox = x - start.X, oz = z - start.Z, ahead = ox * dx + oz * dz, beside = Math.Abs(ox * dz - oz * dx), gap = (float)Math.Sqrt(ox * ox + oz * oz) - half;
                if (gap < 6f && ahead > beside * .6f) Check(false, $"{what} {gap:F1} m before the eye");
                else if (ahead > 0f && ahead < far - 9f && top > eye + (floor + 1f - eye) * ahead / far && beside - half < .5f + 4f * ahead / far) Check(false, $"{what} in the line to the cabin, {ahead:F0} of {far:F0} m ahead, {beside - half:F1} m beside it, {top - eye - (floor + 1f - eye) * ahead / far:F1} m too high");
            }
            foreach (Plant p in plants) Hides(p.Kind.ToString(), p.X, p.Z, p.Kind == PlantKind.Pine ? .3f : p.Width / 2f, p.Y + p.Height);
            foreach (Rock p in rocks) Hides("a rock", p.X, p.Z, Math.Max(p.Sx, p.Sz) / 2f, p.Y + p.Sy);

            float walked = Footpath(world, start, Out(cabin, 4.7f, -1.2f), plants, rocks);
            if (walked < 0f)
            {
                string why = "";
                foreach (string but in new[] { "things on it", "gaps", "water", "cliffs" })
                    why += $" {but}: {Footpath(world, start, Out(cabin, 4.7f, -1.2f), plants, rocks, but):F0}";
                Check(false, "no trodden and open way from the start to the steps of the deck; without" + why);
            }
            Check(walked <= 122f, $"the way to the deck is {walked:F0} m long");

            // Ruins, camps and towers are seen from the way in.
            foreach (MapPlace p in world.Spots)
            {
                if (p.Type != PlaceType.Ruin && p.Type != PlaceType.Camp && p.Type != PlaceType.RadioTower && p.Type != PlaceType.Lighthouse) continue;
                for (float d = 4f; d < p.Radius + 18f; d += 3f)
                {
                    (float x, float z) = Out(p, 0f, d);
                    if (world.Cover(x, z) > .2f) wrong.Add($"seed {world.Seed}: trees {d:F0} m before {p.Type} at {p.X}, {p.Z}");
                }
            }
            return wrong;
        }

        /// <summary>
        /// How long the trodden way is from the start to a spot, or -1: never more than a step from worn ground, never
        /// deeper than the knee, no cliff, and nothing on it that one runs into.
        /// </summary>
        private static float Footpath(WorldData world, MapPlace start, (float x, float z) to, List<Plant> plants, List<Rock> rocks, string but = null)
        {
            const int half = 110, wide = 2 * half + 1;
            var shut = new bool[wide * wide];
            var worn = new bool[wide * wide];
            void Mark(bool[] where, float x, float z, float reach)
            {
                int cx = (int)Math.Round(x - start.X) + half, cz = (int)Math.Round(z - start.Z) + half, r = (int)reach + 1;
                for (int iz = Math.Max(0, cz - r); iz <= Math.Min(wide - 1, cz + r); iz++)
                for (int ix = Math.Max(0, cx - r); ix <= Math.Min(wide - 1, cx + r); ix++)
                {
                    float ox = ix - half + start.X - x, oz = iz - half + start.Z - z;
                    if (ox * ox + oz * oz <= reach * reach) where[iz * wide + ix] = true;
                }
            }
            foreach (Plant p in plants) if (p.Kind == PlantKind.Pine) Mark(shut, p.X, p.Z, .6f);
            foreach (Rock p in rocks) Mark(shut, p.X, p.Z, Math.Max(p.Sx, p.Sz) / 2f + .2f);
            var heights = new float[wide * wide];
            for (int z = 0; z < wide; z++)
            for (int x = 0; x < wide; x++)
            {
                float wx = x - half + start.X, wz = z - half + start.Z;
                heights[z * wide + x] = world.Height(wx, wz);
                if (GroundPaint.Kind(world.GroundCell(wx, wz)) == GroundKind.Sand) Mark(worn, wx, wz, 1.5f);
            }
            var far = new float[wide * wide];
            for (int i = 0; i < far.Length; i++) far[i] = float.MaxValue;
            var open = new SortedSet<(float far, int cell)>();
            int goalX = (int)Math.Round(to.x - start.X) + half, goalZ = (int)Math.Round(to.z - start.Z) + half;
            far[half * wide + half] = 0f;
            open.Add((0f, half * wide + half));
            while (open.Count > 0)
            {
                (float gone, int c) = open.Min;
                open.Remove(open.Min);
                int x = c % wide, z = c / wide;
                if (Math.Abs(x - goalX) <= 1 && Math.Abs(z - goalZ) <= 1) return gone;
                for (int sz = -1; sz <= 1; sz++)
                for (int sx = -1; sx <= 1; sx++)
                {
                    int nx = x + sx, nz = z + sz, n = nz * wide + nx;
                    if (nx < 0 || nz < 0 || nx >= wide || nz >= wide || shut[n] && but != "things on it" || !worn[n] && but != "gaps" || heights[n] < WorldData.WaterLevel - .4f && but != "water") continue;
                    float step = (float)Math.Sqrt(sx * sx + sz * sz), next = gone + step;
                    if (next >= far[n] || Math.Abs(heights[n] - heights[c]) > .75f * step && but != "cliffs") continue;
                    open.Remove((far[n], n));
                    far[n] = next;
                    open.Add((next, n));
                }
            }
            return -1f;
        }

        /// <summary>After a change to the maker: maps it was not made with in mind.</summary>
        [Test, Explicit]
        public void FortyStrangeMapsHaveAllTheyNeed() => AllRight(1001, 1040);

        /// <summary>For each land, on how many of its first 200 seeds every place is in reach on foot.</summary>
        [Test, Explicit]
        public void HowManyMapsOfEachLandHaveEveryPlaceInReach()
        {
            var of = new int[5];
            var right = new int[5];
            string told = Path.Combine(Directory.Exists("/storage/tmp-wildbrush") ? "/storage/tmp-wildbrush" : Path.GetTempPath(), "r8-reach.txt");
            File.Delete(told);
            var seeds = new List<(int seed, int land)>();
            for (int seed = 0, full = 0; full < 5; seed++)
            {
                int land = (int)BigMaker.LandOf(seed);
                if (of[land] == 200) continue;
                seeds.Add((seed, land));
                if (++of[land] == 200) full++;
            }
            var seen = new int[5];
            System.Threading.Tasks.Parallel.ForEach(seeds, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, one =>
            {
                WorldData world = AdventureMaker.Whole(one.seed);
                Spots.First(world, PlaceType.Cabin, out MapPlace cabin);
                int[] steps = Reach(Heights(world), cabin.X, cabin.Z);
                string lost = "";
                foreach (MapPlace p in world.Spots)
                    if (p.Type != PlaceType.Lake && steps[Cell(p.X, p.Z)] < 0) lost += " " + p.Type;
                lock (right)
                {
                    seen[one.land]++;
                    if (lost.Length == 0) right[one.land]++;
                    File.AppendAllText(told, $"{(LandKind)one.land} seed {one.seed}: {(lost.Length == 0 ? "all" : "no way to" + lost)}; {right[one.land]} of {seen[one.land]}\n");
                }
            });
        }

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
            LandKind land = BigMaker.LandOf(world.Seed);
            foreach ((PlaceType type, int least, int most) in Counts)
            {
                int n = new List<MapPlace>(Spots.Of(world, type)).Count;
                // The other four lands promise less of some: one water may be all, and there is less ground.
                int fewest = land == LandKind.Valley ? least : type == PlaceType.Lake || type == PlaceType.Cave ? 1
                    : type == PlaceType.Clearing || type == PlaceType.BerryPatch || type == PlaceType.MushroomWood ? 2 : least;
                // The river land has its mill besides.
                int top = type == PlaceType.Lake ? 8 : type == PlaceType.Ruin && land == LandKind.River ? most + 1 : most;
                Check(n >= fewest && n <= top, $"{n} of {type}");
            }
            int towers = new List<MapPlace>(Spots.Of(world, PlaceType.RadioTower)).Count + new List<MapPlace>(Spots.Of(world, PlaceType.Lighthouse)).Count;
            Check(towers >= 1 && towers <= 2, $"{towers} lookouts");

            Spots.First(world, PlaceType.Cabin, out MapPlace cabin);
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
                if (p.Type == PlaceType.Lake || q.Type == PlaceType.Lake || p.Type == PlaceType.Start || q.Type == PlaceType.Start) continue;
                Check(Far(p, q.X, q.Z) >= p.Radius + q.Radius + 20f, $"{p.Type} and {q.Type} are too near");
            }

            // The cabin: level ground under house and deck, water before it.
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
            // In the mountains and in a clearing the cabin stands away from the water.
            for (float ahead = 12f; ahead <= 40f && Goals.WaterAhead(world); ahead += 4f)
                Check(At(0f, ahead) < WorldData.WaterLevel - .3f, $"no water {ahead:F0} m before the cabin");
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
            Check(ground > (land == LandKind.Valley || land == LandKind.Mountains ? 12600 : 4000), $"only {ground * 48 / 10000} hectares to walk on");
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
            // Sea lands are open to the horizon; only the inland ones are closed by mountains.
            for (int k = 0; k < 72 && land != LandKind.Coast && land != LandKind.Islands && land != LandKind.River; k++)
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

        /// <summary>For the eye: top views of some maps and what is on them. tools/check.sh --only PicturesOfSomeMaps</summary>
        [Test, Explicit]
        public void PicturesOfSomeMaps()
        {
            const string folder = "/storage/tmp-wildbrush/maps";
            Directory.CreateDirectory(folder);
            var words = new StringBuilder();
            foreach (int seed in new[] { 77, 1, 2, 3 })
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
                List<string> seen = FirstView(world, out float sun);
                foreach (string fault in seen) words.AppendLine("  FAULT " + fault);
                words.AppendLine($"  the sun stands {sun:F0} degrees from the middle of the first picture");
                foreach (string fault in Faults(world)) words.AppendLine("  FAULT " + fault);
                Picture(world, $"{folder}/{seed}.ppm", 0f, 0f, WorldData.BigSize);
                Spots.First(world, PlaceType.Cabin, out MapPlace home);
                Picture(world, $"{folder}/{seed}-home.ppm", home.X, home.Z, 120f);
                Spots.First(world, PlaceType.Start, out MapPlace start);
                Look(world, $"{folder}/{seed}-look.ppm", start.X, start.Z, start.Yaw, 1.65f);
                int n = 0;
                foreach (MapPlace p in world.Spots)
                {
                    if (n >= 3 || p.Type != PlaceType.Ruin && p.Type != PlaceType.Camp && p.Type != PlaceType.RadioTower) continue;
                    (float x, float z) = Out(p, 0f, p.Radius + 14f);
                    Look(world, $"{folder}/{seed}-place{++n}.ppm", x, z, p.Yaw + 180f, 1.65f);
                }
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
            const int width = 640, height = 360;
            var pixels = new byte[width * height * 3];
            float from = Math.Max(world.Height(x, z), WorldData.WaterLevel) + eye;
            Spots.First(world, PlaceType.Cabin, out MapPlace cabin);
            float sin = (float)Math.Sin(cabin.Yaw * Math.PI / 180), cos = (float)Math.Cos(cabin.Yaw * Math.PI / 180), floor = world.Height(cabin.X, cabin.Z);
            float sun = Turned(-15.5f, yaw);
            int sunAt = Math.Abs(sun) < 60f ? width / 2 + (int)(Math.Tan(sun * Math.PI / 180) * 312) : -999, sunHigh = height / 2 - 50;
            for (int column = 0; column < width; column++)
            {
                double turn = yaw * Math.PI / 180 + Math.Atan((column - width / 2) / 312.0);
                float dx = (float)Math.Sin(turn), dz = (float)Math.Cos(turn);
                int top = height;
                for (float d = 1f; d < 900f && top > 0; d += .06f + d * .008f)
                {
                    float wx = x + dx * d, wz = z + dz * d, at = world.Height(wx, wz);
                    (float r, float g, float b) = Ground(world, wx, wz);
                    float ox = wx - cabin.X, oz = wz - cabin.Z, right = ox * cos - oz * sin, ahead = ox * sin + oz * cos;
                    bool house = Math.Abs(right) < 4.03f && Math.Abs(ahead) < 3.03f;
                    MapPlace stands = world.Spots.Find(p => Far(p, wx, wz) < 2f && p.Type != PlaceType.Start && p.Type != PlaceType.Lake);
                    if (house)
                    {
                        // Red the walls, yellow the door, orange the front to the lake, dark the back.
                        bool door = right > 3.8f && ahead > 1.5f && ahead < 2.45f;
                        (at, r, g, b) = door ? (floor + 2.7f, 255f, 220f, 120f) : ahead > 2.8f ? (floor + 4.95f - .3f * Math.Abs(right), 240f, 150f, 70f)
                            : ahead < -2.8f ? (floor + 4.95f - .3f * Math.Abs(right), 70f, 40f, 40f) : (floor + 4.95f - .3f * Math.Abs(right), 150f, 70f, 50f);
                    }
                    else if (right > -4.2f && right < 5.4f && ahead < 6.8f && (ahead > 3f || right > 4f && ahead > .3f)) (at, r, g, b) = (floor + .56f, 205f, 170f, 125f);
                    else if (at < WorldData.WaterLevel) (at, r, g, b) = (WorldData.WaterLevel, 90f, 130f, 160f);
                    else if (stands.Radius > 0f) (at, r, g, b) = (at + (stands.Type == PlaceType.RadioTower ? 25f : 4f), 150f, 80f, 200f);
                    else
                    {
                        float wood = Math.Max(world.Sample("forest", wx, wz), Math.Max(world.Sample("old-wood", wx, wz), world.Sample("birch-wood", wx, wz)));
                        // One tree in each square of four metres, or none.
                        int hash = ((int)Math.Floor(wx / 4f) * 7349 ^ (int)Math.Floor(wz / 4f) * 9151) & 255;
                        float mx = wx / 4f - (float)Math.Floor(wx / 4f) - .5f, mz = wz / 4f - (float)Math.Floor(wz / 4f) - .5f;
                        if (hash < wood * .8f) at += Math.Max(0f, (10f + hash % 9) * (1f - 2.2f * (float)Math.Sqrt(mx * mx + mz * mz)));
                    }
                    int y = (int)(height * .5f - (at - from) / d * 312f);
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
                    bool disc = (column - sunAt) * (column - sunAt) + (row - sunHigh) * (row - sunHigh) < 200;
                    (pixels[i], pixels[i + 1], pixels[i + 2]) = disc ? ((byte)255, (byte)250, (byte)200) : ((byte)244, (byte)224, (byte)206);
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
