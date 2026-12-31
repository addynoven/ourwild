using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class HugeWorldTests
    {
        private string path;

        [SetUp]
        public void Place() => path = Path.Combine(Path.GetTempPath(), "wildbrush-huge-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void Remove() => File.Delete(path);

        private static WorldData Huge(int seed = 77) => new WorldData(seed, WorldData.HugeSize, WorldPlans.StandIn);

        private static double Clock(Stopwatch watch) => watch.Elapsed.TotalMilliseconds;

        private static ulong Print(LandChunk chunk)
        {
            ulong h = 1469598103934665603UL;
            unchecked
            {
                foreach (short v in chunk.Land) h = (h ^ (ushort)v) * 1099511628211UL;
                foreach (byte[] map in chunk.Maps)
                foreach (byte v in map)
                    h = (h ^ v) * 1099511628211UL;
            }
            return h;
        }

        [Test]
        public void AHugeWorldKeepsNoWholeArrays()
        {
            WorldData world = Huge();
            Assert.That(world.Huge && world.Big);
            Assert.AreEqual(4096, world.Size);
            Assert.AreEqual(0, world.Land.Length);
            Assert.AreEqual(0, world.Chunks.Laid, "nothing is laid before it is asked for");
            world.Height(10f, 10f);
            Assert.That(world.Chunks.Laid, Is.InRange(1, 4));
        }

        [Test]
        public void TheOrderOfLayingMakesNoDifference()
        {
            WorldData forwards = Huge(), backwards = Huge();
            int[] asked = { 0, 33, 34, 65, 500, 1023 };
            var first = new List<ulong>();
            foreach (int i in asked) first.Add(Print(forwards.Chunks.At(i)));
            // The other way round, and some of them a few rows at a time.
            var watch = Stopwatch.StartNew();
            while (!backwards.Chunks.Ready(200f, 200f, 200f, 200f, 0.0, () => Clock(watch))) { }
            for (int n = asked.Length - 1; n >= 0; n--)
            {
                Assert.AreEqual(first[n], Print(backwards.Chunks.At(asked[n])), "chunk " + asked[n]);
                Assert.AreEqual(first[n], Print(backwards.Chunks.Plan.Chunk(asked[n] % 32, asked[n] / 32)), "straight from the plan");
            }
        }

        /// <summary>A change of what the stand-in lays would change kept worlds: it needs a new maker number.</summary>
        [Test]
        public void TheStandInLaysWhatItAlwaysLaid()
        {
            IWorldPlan plan = WorldPlans.Of(WorldPlans.StandIn, 77);
            Assert.AreEqual(Print(plan.Chunk(16, 16)), Print(WorldPlans.Of(WorldPlans.StandIn, 77).Chunk(16, 16)));
            Assert.AreNotEqual(Print(plan.Chunk(16, 16)), Print(WorldPlans.Of(WorldPlans.StandIn, 78).Chunk(16, 16)));
        }

        [Test]
        public void ChunksMeetWithoutASeam()
        {
            WorldData world = Huge();
            for (int edge = 128; edge < 4096; edge += 128 * 5)
            for (int along = 3; along < 4095; along += 11)
            {
                Assert.LessOrEqual(Math.Abs(world.LandCell(edge, along) - world.LandCell(edge - 1, along)), 16, "a step of a metre");
                Assert.LessOrEqual(Math.Abs(world.LandCell(along, edge) - world.LandCell(along, edge - 1)), 16);
            }
        }

        [Test]
        public void TheFarViewLaysNothingAndIsCloseToTheLand()
        {
            WorldData world = Huge(), far = world.Afar();
            var heights = new List<float>();
            for (int i = -1500; i <= 1500; i += 97) heights.Add(far.Height(i, i * .7f));
            Assert.AreEqual(0, world.Chunks.Laid);
            for (int i = -1500, n = 0; i <= 1500; i += 97, n++) Assert.AreEqual(world.Height(i, i * .7f), heights[n], 1f);
            world.Chunks.SetLand(2048, 2048, 400);
            Assert.AreEqual(400, world.Afar().LandCell(2048, 2048), "what was changed is seen from afar");
        }

        [Test]
        public void TheLandAheadIsThereAtFifteenMetresASecond()
        {
            WorldData world = Huge();
            var watch = Stopwatch.StartNew();
            float z = 2048f, x = 100f;
            while (!world.Chunks.Ready(x, z, x + 45f, z, 2.0, () => Clock(watch))) { }
            int most = 0;
            for (int frame = 0; x < 4000f; frame++, x += 15f / 60f)
            {
                world.Chunks.Ready(x, z, x + 45f, z, 2.0, () => Clock(watch));
                if (frame % 512 == 0) world.Chunks.Trim(x, z);
                if (frame % 60 != 0) continue;
                int laid = world.Chunks.Laid;
                // As far as patches are built in full (Streaming.OpenFar), and a block more.
                for (float on = 0f; on <= Streaming.OpenFar + Streaming.Block && x + on < 4096f; on += 64f) world.LandCell((int)(x + on), (int)z);
                Assert.AreEqual(laid, world.Chunks.Laid, "the land was not there at x " + x);
                most = Math.Max(most, laid);
            }
            Assert.Less(most, 80, "what is left behind is let go");
        }

        [Test]
        public void OnlyChangedChunksAreKeptAndSaved()
        {
            WorldData world = Huge();
            world.Chunks.SetLand(3000, 100, -321);
            world.Chunks.SetMap(Layer.Water, 3001, 100, 200);
            world.Cabins.Add(new Cabin { X = 1900f, Z = -1900f, Yaw = 5f });
            var layer = new PaintLayer(BrushRecipe.Forest, world.Size);
            layer.Set(4000, 4000, 180);
            world.Painted.Add(layer);
            world.See(1900f, 1900f);
            world.Height(-2000f, -2000f);
            world.Chunks.Trim(2048f, 2048f);
            Assert.AreEqual(1, world.Chunks.Laid, "the changed one stays, far off as it is");
            WorldStore.Save(world, path);
            Assert.IsFalse(WorldStore.IsNewer(path));
            WorldData back = WorldStore.Load(path);
            Assert.AreEqual(WorldData.HugeSize, back.Size);
            Assert.AreEqual(WorldPlans.StandIn, back.Chunks.Maker);
            Assert.AreEqual(1, back.Chunks.Laid);
            Assert.AreEqual(-321, back.LandCell(3000, 100));
            Assert.AreEqual(200, back.MapCell(Layer.Water, 3001, 100));
            CollectionAssert.AreEqual(world.Seen, back.Seen);
            Assert.That(back.SameAs(world) && world.SameAs(back));
            Assert.That(world.Clone().SameAs(world));
            Assert.That(!world.SameAs(Huge()));
            Assert.That(Keeping.HasPainting(Huge()));
        }

        [Test]
        public void AMakerThisGameDoesNotKnowIsNotLaidByAnother()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new WorldData(1, WorldData.HugeSize, 9));
            using (var zip = new System.IO.Compression.GZipStream(File.Create(path), System.IO.Compression.CompressionMode.Compress))
            using (var to = new BinaryWriter(zip))
            {
                to.Write(0x57494c44);
                to.Write(10);
                to.Write(WorldData.HugeSize);
                to.Write(1);
                to.Write(9);
                to.Write(0);
            }
            Assert.IsTrue(WorldStore.IsNewer(path));
            Assert.Throws<InvalidDataException>(() => WorldStore.Load(path));
        }

        /// <summary>Run by name: tools/check.sh --only Timing. Writes to /storage/tmp-wildbrush/huge-timing.txt.</summary>
        [Test, Explicit]
        public void Timing()
        {
            var lines = new List<string>();
            long Memory() => GC.GetTotalMemory(true);
            double Mb(long bytes) => bytes / 1048576.0;

            // 1536 as it is today: the whole map is made before one sets out.
            long before = Memory();
            var watch = Stopwatch.StartNew();
            WorldData big = AdventureMaker.Whole(77);
            big.Height(0f, 0f);
            lines.Add($"1536: setting out (whole map made) {Clock(watch):0} ms");
            lines.Add($"1536: memory of the world {Mb(Memory() - before):0.0} MB");
            WorldStore.Save(big, path);
            lines.Add($"1536: save {new FileInfo(path).Length / 1024.0:0} KB");
            GC.KeepAlive(big);
            big = null;

            // 4096: the plan and the chunks round the start.
            before = Memory();
            watch.Restart();
            WorldData world = Huge();
            float x = 48f, z = 2048f;
            world.Chunks.Ready(x, z, x, z, double.MaxValue, () => Clock(watch));
            world.Height(x - world.Half, z - world.Half);
            lines.Add($"4096: setting out (plan and {world.Chunks.Laid} chunks) {Clock(watch):0} ms");

            var each = new List<double>();
            IWorldPlan plan = world.Chunks.Plan;
            for (int cz = 0; cz < 32; cz++)
            for (int cx = 0; cx < 32; cx++)
            {
                watch.Restart();
                plan.Chunk(cx, cz);
                each.Add(Clock(watch));
            }
            each.Sort();
            lines.Add($"4096: one chunk, typical {each[each.Count / 2]:0.00} ms, 99 in 100 under {each[each.Count * 99 / 100]:0.00} ms, worst {each[each.Count - 1]:0.00} ms");

            watch.Restart();
            int frames = 0;
            double worst = 0;
            for (; x < 4048f; x += 5f / 60f, frames++)
            {
                double from = Clock(watch);
                world.Chunks.Ready(x, z, x + 15f, z, 2.0, () => Clock(watch));
                worst = Math.Max(worst, Clock(watch) - from);
                if (frames % 1536 == 0) world.Chunks.Trim(x, z);
                world.Height(x - world.Half, z - world.Half);
            }
            lines.Add($"4096: after 4 km straight {world.Chunks.Laid} chunks, memory of the world {Mb(Memory() - before):0.0} MB, worst frame of laying {worst:0.0} ms");

            for (int n = 0; n < 50; n++) world.Chunks.SetLand(n % 10 * 384 + 5, n / 10 * 768 + 5, 40);
            watch.Restart();
            WorldStore.Save(world, path);
            lines.Add($"4096: save with 50 changed chunks {new FileInfo(path).Length / 1024.0:0} KB, written in {Clock(watch):0} ms");
            watch.Restart();
            WorldStore.Load(path);
            lines.Add($"4096: and read in {Clock(watch):0} ms");

            Directory.CreateDirectory("/storage/tmp-wildbrush");
            File.WriteAllLines("/storage/tmp-wildbrush/huge-timing.txt", lines);
        }
    }
}
