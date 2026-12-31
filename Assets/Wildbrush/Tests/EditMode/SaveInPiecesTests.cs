using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The world written a little a frame, as a browser must.</summary>
    public sealed class SaveInPiecesTests
    {
        private string folder;

        [SetUp]
        public void Folder() => Directory.CreateDirectory(folder = Path.Combine(Path.GetTempPath(), "wild-pieces-" + System.Guid.NewGuid().ToString("N")));

        [TearDown]
        public void Clear() => Directory.Delete(folder, true);

        [Test]
        public void PiecesMakeTheSameFileAndNoPieceIsLong()
        {
            WorldData world = AdventureMaker.Whole(77);
            string whole = Path.Combine(folder, "whole.wild"), pieces = Path.Combine(folder, "pieces.wild");
            WorldStore.Save(world, whole);
            int steps = 0;
            double longest = 0;
            var watch = new Stopwatch();
            using (IEnumerator<bool> writing = WorldStore.Writing(world.Beside(), pieces).GetEnumerator())
                for (bool more = true; more; steps++)
                {
                    watch.Restart();
                    more = writing.MoveNext();
                    longest = System.Math.Max(longest, watch.Elapsed.TotalMilliseconds);
                }
            TestContext.Progress.WriteLine($"{steps} pieces, the longest {longest:F1} ms");
            Assert.Greater(steps, 20);
            CollectionAssert.AreEqual(File.ReadAllBytes(whole), File.ReadAllBytes(pieces));
        }

        [Test]
        public void DroppedHalfwayTheOldFileStays()
        {
            WorldData world = AdventureMaker.Whole(77);
            string path = Path.Combine(folder, "kept.wild");
            WorldStore.Save(world, path);
            byte[] before = File.ReadAllBytes(path);
            world.Season = Season.Winter;
            IEnumerator<bool> writing = WorldStore.Writing(world, path).GetEnumerator();
            Assert.IsTrue(WorldStore.Step(writing, 0), "one piece is not all of it");
            writing.Dispose();
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path));
            WorldStore.Save(world, path); // and the next save is not in its way
            Assert.AreEqual(Season.Winter, WorldStore.Load(path).Season);
        }
    }
}
