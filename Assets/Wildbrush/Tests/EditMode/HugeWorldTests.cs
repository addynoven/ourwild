using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Core;
using Wildbrush.Land;
using Wildbrush.Scenery;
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
        public void ThePaperMapIsDrawnWithoutLayingTheWorld()
        {
            WorldData world = Huge();
            var painter = new MapPainter(world, new MapOptions { Width = 512, Half = world.Half - 16f, Names = world.Names });
            var watch = Stopwatch.StartNew();
            painter.Paint();
            TestContext.WriteLine($"paper map of 4 km: {Clock(watch):0} ms");
            Assert.AreEqual(0, world.Chunks.Laid);
            Assert.AreEqual(1024, painter.Field.N);
            Assert.AreEqual(4096, painter.Field.N * painter.Field.Cell);

            // Water drawn far out is remembered, shows on the sheet, and lays only what it was drawn on.
            var memory = new MapMemory();
            memory.Changed(world);
            var stroke = new MapStroke(new Painting(world));
            stroke.Begin(MapTool.River, -900f, -900f);
            stroke.Extend(-860f, -900f);
            stroke.End();
            Area area = memory.Changed(world);
            Assert.That(!area.Empty && area.MinX <= -900f && area.MaxX >= -860f && area.MaxX < -500f, $"what changed: {area.MinX} {area.MinZ} to {area.MaxX} {area.MaxZ}");
            int laid = world.Chunks.Laid;
            painter.Update(area);
            Assert.AreEqual(laid, world.Chunks.Laid);
            Assert.That(painter.Field.Of(painter.Field.Wet, -880f, -900f), Is.GreaterThan(0f));
            Assert.That(memory.Changed(world).Empty);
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
            world.Find(BrushRecipe.Forest.Id).Set(4000, 4000, 180);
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

        [Test]
        public void TheChunkBringsItsPaintAndOnlyChangedPaintIsKept()
        {
            WorldData world = Huge();
            Assert.AreEqual(3, world.Painted.Count);
            PaintLayer woods = world.Find(BrushRecipe.Forest.Id);
            // A spot with woods, found from afar: nothing is laid for that.
            PaintLayer far = world.Afar().Find(BrushRecipe.Forest.Id);
            int x = 0, z = 0;
            for (int i = 1000; i < 3000 && x == 0; i += 7)
                if (far.At(i, i) > 100) x = z = i;
            Assert.AreNotEqual(0, x);
            Assert.AreEqual(0, world.Chunks.Laid);
            byte was = woods.At(x, z);
            Assert.AreEqual(far.At(x, z), was, "the far view paints as the land does");
            Assert.That(woods.Touches(x - world.Half, z - world.Half, x - world.Half + 1, z - world.Half + 1));
            var trees = new List<Plant>();
            Scatter.Trees(world, x - world.Half - 16, z - world.Half - 16, 32f, trees);
            Assert.Greater(trees.Count, 0, "the woods grow");
            Assert.Greater(ForestRules.Wood(world, x - world.Half, z - world.Half), 0f);

            WorldStore.Save(world, path);
            long untouched = new FileInfo(path).Length;
            Assert.Less(untouched, 2000, "the plan's paint is not in the file");

            // Wiped by the player: stays wiped, though the plan says otherwise.
            for (int j = 0; j < 32; j++)
            for (int i = 0; i < 32; i++)
                woods.Set(x / 32 * 32 + i, z / 32 * 32 + j, 0);
            Assert.That(!world.SameAs(Huge()));
            WorldStore.Save(world, path);
            WorldData back = WorldStore.Load(path);
            Assert.AreEqual(3, back.Painted.Count);
            Assert.AreEqual(0, back.Find(BrushRecipe.Forest.Id).At(x, z));
            Assert.AreEqual(0, back.Afar().Find(BrushRecipe.Forest.Id).At(x, z));
            Assert.That(back.SameAs(world) && world.Clone().SameAs(world) && world.Beside().SameAs(world));
            back.Clear();
            Assert.AreEqual(0, back.Find(BrushRecipe.Forest.Id)?.At(x + 40, z) ?? 0);
        }

        [Test]
        public void GatheringAndTheFarWoodsReadTheChunksPaint()
        {
            WorldData world = Huge();
            var far = new List<Plant>();
            Scatter.Trees(world.Afar(), -256f, -256f, 512f, far);
            Assert.Greater(far.Count, 0);
            Assert.AreEqual(0, world.Chunks.Laid, "far woods lay nothing");
            var growth = new Wildbrush.Adventure.Play.Growth(world);
            var grown = new List<Grown>();
            int trees = 0;
            for (int cx = -8; cx < 8; cx++)
            for (int cz = -8; cz < 8; cz++)
            {
                growth.Fill(cx, cz, 0, grown);
                trees += grown.FindAll(g => g.Living).Count;
            }
            Assert.Greater(trees, 0);
        }

        [Test]
        public void TheShoreOfAHugeWorldIsTheSameWhateverWasAskedBefore()
        {
            WorldData one = Huge(), other = Huge();
            var spots = new List<(float, float)>();
            for (float x = 850f; x < 1100f; x += 7.3f)
            for (float z = -300f; z < 300f; z += 61f)
                spots.Add((x, z));
            var first = new List<float>();
            foreach ((float x, float z) in spots) first.Add(one.Shore(x, z));
            for (int i = spots.Count - 1; i >= 0; i--) Assert.AreEqual(first[i], other.Shore(spots[i].Item1, spots[i].Item2));
            Assert.That(first.Exists(d => d > 4f) && first.Exists(d => d < -4f), "both sea and land");
            Assert.AreEqual(0, other.Chunks.Laid, "the shore lays nothing");
            // Across the edges of its blocks the shore runs on.
            for (float x = -1024f; x < 1500f; x += 128f)
            for (float z = -500f; z < 500f; z += 9f)
                Assert.LessOrEqual(Math.Abs(one.Shore(x - .5f, z) - one.Shore(x + .5f, z)), 2.5f);
            Assert.Less(one.Height(1500f, 0f), WorldData.WaterLevel, "out at sea");
            Assert.Greater(one.Coast.Horizon[32], .9f, "the sea goes on to the east");
        }

        [Test]
        public void EveryToolWorksOnAHugeWorldAndUndoTakesItBack()
        {
            WorldData world = StandInPlan.Trial(77);
            float x = world.Left.Value.X, z = world.Left.Value.Z;
            var brush = new Painting(world);
            var tools = new List<Tool>(Tool.Bar);
            foreach ((string _, IReadOnlyList<Tool> group) in Tool.Groups) tools.AddRange(group);
            foreach (Tool tool in tools)
            {
                WorldData before = world.Clone();
                Assert.DoesNotThrow(() =>
                {
                    brush.Begin(tool, 8f, x, z);
                    for (int i = 0; i < 10; i++) brush.Hold(tool, x, z, Shaping.Tick);
                    brush.Extend(x + 20f, z);
                    brush.End();
                    world.Height(x, z);
                }, tool.ToString());
                WorldStore.Save(world, path);
                Assert.That(WorldStore.Load(path).SameAs(world), tool + " is kept");
                if (!world.SameAs(before))
                {
                    brush.Undo();
                    Assert.That(world.SameAs(before), tool + " is taken back");
                    brush.Redo();
                }
            }
        }

        [Test]
        public void AHillRaisedOnAHugeWorldStandsWhereItWasRaised()
        {
            var world = Huge();
            var brush = new Painting(world);
            foreach (float at in new[] { -1500f, 600f })
            {
                float before = world.LandAt(at, at);
                brush.Begin(Tool.Raise, 10f, at, at);
                for (int i = 0; i < 30; i++) brush.Hold(Tool.Raise, at, at, Shaping.Tick);
                brush.End();
                Assert.Greater(world.LandAt(at, at), before + 1f);
            }
        }

        [Test]
        public void WhatIsBeingSavedDoesNotChangeWhenTheGameGoesOn()
        {
            WorldData world = Huge();
            world.Chunks.SetLand(100, 100, 400);
            WorldData beside = world.Beside();
            IEnumerator<bool> writing = WorldStore.Writing(beside, path).GetEnumerator();
            writing.MoveNext();
            world.Chunks.SetLand(100, 100, -400);
            world.Chunks.SetLand(3000, 3000, 40);
            world.Height(500f, 500f);
            world.Chunks.Trim(2048f, 2048f);
            while (writing.MoveNext()) { }
            writing.Dispose();
            WorldData back = WorldStore.Load(path);
            Assert.AreEqual(1, back.Chunks.Laid);
            Assert.AreEqual(400, back.LandCell(100, 100));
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

            Asking(lines);
            Directory.CreateDirectory("/storage/tmp-wildbrush");
            File.WriteAllLines("/storage/tmp-wildbrush/huge-timing.txt", lines);
        }

        /// <summary>What is asked of a world often, at 4096 beside 1536.</summary>
        private static void Asking(List<string> lines)
        {
            WorldData world = Huge();
            var watch = new Stopwatch();
            var painted = new List<Plant>();
            // Once unmeasured: the chunks are then laid.
            for (int i = 0; i < 64; i++) Scatter.Trees(world, -1500f + i * 32f, 0f, 32f, painted);
            painted.Clear();
            watch.Restart();
            for (int i = 0; i < 64; i++) Scatter.Trees(world, -1500f + i * 32f, 0f, 32f, painted);
            lines.Add($"4096: trees of one patch {Clock(watch) / 64:0.00} ms ({painted.Count} trees in 64)");
            var usual = new List<Plant>();
            WorldData whole = AdventureMaker.Whole(77);
            for (int i = 0; i < 40; i++) Scatter.Trees(whole, -640f + i * 32f, 0f, 32f, usual);
            usual.Clear();
            watch.Restart();
            for (int i = 0; i < 40; i++) Scatter.Trees(whole, -640f + i * 32f, 0f, 32f, usual);
            lines.Add($"1536: trees of one patch {Clock(watch) / 40:0.00} ms ({usual.Count} trees in 40)");

            watch.Restart();
            for (int i = 0; i < 100000; i++) world.Cover(-200f + i % 300, i / 300 * .5f);
            lines.Add($"4096: woods at a spot, 100000 times {Clock(watch):0} ms");
            watch.Restart();
            for (int i = 0; i < 100000; i++) whole.Cover(-200f + i % 300, i / 300 * .5f);
            lines.Add($"1536: woods at a spot, 100000 times {Clock(watch):0} ms");

            watch.Restart();
            for (int i = 0; i < 20; i++) world.Shore(960f, -1900f + i * 128f);
            lines.Add($"4096: the shore of one block on the coast {Clock(watch) / 20:0.00} ms");
        }
    }
}
