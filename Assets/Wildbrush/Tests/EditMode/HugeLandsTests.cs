using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class HugeLandsTests
    {
        /// <summary>A seed of each kind of land.</summary>
        private static int Seed(LandKind kind)
        {
            int seed = 1;
            while (BigMaker.LandOf(seed) != kind) seed++;
            return seed;
        }

        private static int Cell(float metres) => (int)Math.Floor(metres) + WorldData.HugeSize / 2;

        [Test]
        public void EachLandHasItsCabinLighthouseAndBoat([Values] LandKind kind)
        {
            int seed = Seed(kind);
            WorldData world = BigMaker.SetOut(seed);
            Assert.AreEqual(WorldPlans.Lands, world.Chunks.Maker);
            MapPlace Of(PlaceType type) => world.Spots.Single(p => p.Type == type);
            MapPlace cabin = Of(PlaceType.Cabin), start = Of(PlaceType.Start);
            Of(PlaceType.Lighthouse);
            Assert.That(world.Things.Count(t => t.Kind == ThingKind.Boat), Is.GreaterThanOrEqualTo(1));
            foreach (Thing boat in world.Things)
                Assert.That(world.Height(boat.X, boat.Z), Is.LessThan(WorldData.WaterLevel), "afloat");
            Assert.That(world.Height(start.X, start.Z), Is.GreaterThan(WorldData.WaterLevel));
            Assert.That(world.Height(cabin.X, cabin.Z), Is.GreaterThan(WorldData.WaterLevel - 1f));
            Assert.AreEqual(kind == LandKind.Coast || kind == LandKind.Islands, world.Chunks.Plan.Sea);
        }

        /// <summary>
        /// What is said from afar is what is laid: the shore is worked out from the far sea, and nothing is drawn or
        /// grown where the plan says there is none. Looked at by the cabin, where the plan fades into the country,
        /// and far out.
        /// </summary>
        [Test]
        public void FromAfarItIsWhatIsLaid([Values] LandKind kind)
        {
            WorldData world = BigMaker.SetOut(Seed(kind));
            IWorldPlan plan = world.Chunks.Plan;
            MapPlace cabin = world.Spots.Single(p => p.Type == PlaceType.Cabin);
            var chunks = new[] { (Cell(cabin.X) / 128, Cell(cabin.Z) / 128), (21, 16), (16, 10), (2, 29) };
            foreach ((int cx, int cz) in chunks)
            {
                LandChunk whole = plan.Chunk(cx, cz), sliced = new LandChunk(whole.Paint.Length);
                for (int row = LandChunk.Size - 8; row >= 0; row -= 8) plan.Rows(sliced, cx, cz, row, row + 8);
                CollectionAssert.AreEqual(whole.Land, sliced.Land, "a few rows at a time");
                for (int m = 0; m < WorldData.Layers; m++) CollectionAssert.AreEqual(whole.Maps[m], sliced.Maps[m]);
                for (int b = 0; b < whole.Paint.Length; b++) CollectionAssert.AreEqual(whole.Paint[b], sliced.Paint[b]);

                for (int i = 0; i < LandChunk.Cells; i++)
                {
                    int x = cx * 128 + i % 128, z = cz * 128 + i / 128;
                    if (plan.FarLand(x, z) != whole.Land[i]) Assert.Fail($"land at {x} {z}");
                    if (plan.FarMap(Layer.Sea, x, z) != whole.Maps[(int)Layer.Sea][i]) Assert.Fail($"sea at {x} {z}");
                    if (whole.Maps[(int)Layer.Sea][i] > 0 && !plan.SeaWithin(x, z, x, z)) Assert.Fail($"sea unsaid at {x} {z}");
                    for (int b = 0; b < whole.Paint.Length; b++)
                        if (whole.Paint[b][i] > 0 && !plan.PaintWithin(b, x, z, x, z)) Assert.Fail($"paint {b} unsaid at {x} {z}");
                }
            }
        }

        [Test]
        public void ChunksMeetWithoutAStep([Values] LandKind kind)
        {
            IWorldPlan plan = BigMaker.SetOut(Seed(kind)).Chunks.Plan;
            int worst = 0;
            // Along a line east through the middle, over the fade into the country and on.
            for (int x = 1; x < WorldData.HugeSize; x++)
                worst = Math.Max(worst, Math.Abs(plan.FarLand(x, 2300) - plan.FarLand(x - 1, 2300)));
            TestContext.WriteLine($"steepest step east: {worst / 64f:0.00} m in a metre");
            Assert.Less(worst, 4 * 64);
        }

        [Test]
        public void ItIsSavedAndReadAgain()
        {
            string path = Path.Combine(Path.GetTempPath(), "wildbrush-lands-" + Guid.NewGuid().ToString("N"));
            try
            {
                WorldData world = BigMaker.SetOut(Seed(LandKind.Coast));
                var brush = new Painting(world);
                brush.Begin(Tool.Water, 4f, 900f, 900f);
                brush.End();
                WorldStore.Save(world, path);
                Assert.That(new FileInfo(path).Length, Is.LessThan(200_000));
                WorldData back = WorldStore.Load(path);
                Assert.AreEqual(WorldPlans.Lands, back.Chunks.Maker);
                Assert.That(back.SameAs(world));
                Assert.AreEqual(world.Things.Count, back.Things.Count);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test, Explicit("measures")]
        public void TimingOfTheHugeLands()
        {
            foreach (LandKind kind in (LandKind[])Enum.GetValues(typeof(LandKind)))
            {
                int seed = Seed(kind) + 5 * 40;
                while (BigMaker.LandOf(seed) != kind) seed++;
                long before = GC.GetTotalMemory(true);
                var watch = Stopwatch.StartNew();
                WorldData world = BigMaker.SetOut(seed);
                double setting = watch.Elapsed.TotalMilliseconds;
                var times = new List<double>();
                for (int n = 0; n < 160; n++)
                {
                    int index = (n * 37 + 11) % 1024;
                    if (n % 2 == 0) index = (12 + n / 2 % 8) * 32 + 12 + n / 16;
                    watch.Restart();
                    world.Chunks.Plan.Chunk(index % 32, index / 32);
                    times.Add(watch.Elapsed.TotalMilliseconds);
                }
                times.Sort();
                for (int k = 0; k < 24; k++) world.Height(k * 128f - 1500f, 100f);
                long held = GC.GetTotalMemory(true) - before;
                TestContext.WriteLine($"{kind} seed {seed}: setting out {setting:0} ms; chunk typical {times[times.Count / 2]:0.0}, " +
                                      $"99% {times[times.Count * 99 / 100]:0.0}, worst {times[times.Count - 1]:0.0} ms; {held / 1048576f:0.0} MB with {world.Chunks.Laid} chunks laid");
                GC.KeepAlive(world);
            }
        }
    }
}
