using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The season, names on the map, the generator's code, where one has been; and undoing a whole new world.</summary>
    public sealed class VersionSevenTests
    {
        private static WorldData Sample()
        {
            var world = new WorldData(707) { Season = Season.Winter, MadeFrom = "isle-7F3A" };
            world.Names.Add(new PlaceName { Kind = PlaceKind.Lake, X = -40f, Z = 25.5f, Text = "Stillwater", Own = true });
            world.Names.Add(new PlaceName { Kind = PlaceKind.Pier, X = 12f, Z = -90f, Text = "Old Landing" });
            world.See(0f, 0f);
            world.See(-191f, 191f);
            return world;
        }

        private static string Temp() => Path.Combine(Path.GetTempPath(), "wildbrush-seven-" + System.Guid.NewGuid().ToString("N"));

        private static WorldData ThereAndBack(WorldData world)
        {
            string path = Temp();
            try
            {
                WorldStore.Save(world, path);
                return WorldStore.Load(path);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void SeasonNamesCodeAndSeenComeBack()
        {
            WorldData world = Sample(), read = ThereAndBack(world);
            Assert.IsTrue(world.SameAs(read));
            Assert.AreEqual(Season.Winter, read.Season);
            Assert.AreEqual("isle-7F3A", read.MadeFrom);
            Assert.AreEqual(world.Names, read.Names);
            Assert.AreEqual(world.Seen, read.Seen);
            Assert.IsTrue(read.WasSeen(24, 24));
            Assert.IsTrue(read.WasSeen(0, 47));
            Assert.IsFalse(read.WasSeen(10, 10));
        }

        [Test]
        public void WhatIsTooLongOrTooManyIsCutSoThatTheFileStillOpens()
        {
            var world = new WorldData(8) { MadeFrom = new string('m', 200), Season = (Season)9 };
            // The 32nd character would be half of a pair.
            string name = new string('é', 31) + "\U0001F332" + "tail";
            for (int i = 0; i < WorldData.MostNames + 5; i++)
                world.Names.Add(new PlaceName { Kind = (PlaceKind)99, X = 9999f, Z = float.NaN, Text = name });
            WorldData read = ThereAndBack(world);
            Assert.AreEqual(WorldData.MostNames, read.Names.Count);
            Assert.AreEqual(new string('é', 31), read.Names[0].Text);
            Assert.AreEqual(WorldData.Half, read.Names[0].X);
            Assert.AreEqual(0f, read.Names[0].Z);
            Assert.AreEqual(PlaceKind.Land, read.Names[0].Kind);
            Assert.AreEqual(WorldData.LongestMadeFrom, read.MadeFrom.Length);
            Assert.AreEqual(Season.Summer, read.Season);
        }

        /// <summary>A file of an empty world, unpacked, changed and packed again.</summary>
        private static void Refused(System.Action<byte[]> change)
        {
            string path = Temp();
            try
            {
                var world = new WorldData(5);
                world.Names.Add(new PlaceName { Text = "ab" });
                WorldStore.Save(world, path);
                var bytes = new MemoryStream();
                using (var zip = new GZipStream(File.OpenRead(path), CompressionMode.Decompress)) zip.CopyTo(bytes);
                byte[] all = bytes.ToArray();
                change(all);
                using (var zip = new GZipStream(File.Create(path), CompressionLevel.Fastest)) zip.Write(all, 0, all.Length);
                Assert.Throws<InvalidDataException>(() => WorldStore.Load(path));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void ValuesOutOfBoundsAreRefused()
        {
            // From the end: seen (288), no code (4), own (1), "ab" (4 + 2), z, x, kind, count, season.
            const int code = 288 + 4, text = code + 1 + 2 + 4, kind = text + 4 + 4 + 1, count = kind + 4, season = count + 1;
            Refused(b => b[b.Length - season] = 4);
            Refused(b => b[b.Length - count] = 65);
            Refused(b => b[b.Length - kind] = (byte)WorldData.PlaceKinds);
            Refused(b => b[b.Length - text] = 200);
            Refused(b => b[b.Length - code] = 200);
        }

        [Test]
        public void AnOlderWorldIsSummerWithoutNames()
        {
            string path = Temp();
            const int cells = WorldData.Size * WorldData.Size;
            try
            {
                using (var zip = new GZipStream(File.Create(path), CompressionLevel.Fastest))
                using (var to = new BinaryWriter(zip))
                {
                    to.Write(0x57494c44);
                    to.Write(6);
                    to.Write(WorldData.Size);
                    to.Write(11);
                    to.Write(new byte[cells * 6]);
                    to.Write(0); // brushes
                    to.Write(0); // cabins
                    to.Write(false);
                    to.Write(17f);
                    to.Write(false);
                    to.Write(0); // things
                    to.Write(0); // boat
                }
                WorldData world = WorldStore.Load(path);
                Assert.AreEqual(Season.Summer, world.Season);
                Assert.IsEmpty(world.Names);
                Assert.AreEqual("", world.MadeFrom);
                Assert.AreEqual(new byte[288], world.Seen);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void TheWalkerSeesAboutTwentyFourMetresRound()
        {
            var world = new WorldData(1);
            world.See(0f, 0f);
            Assert.IsTrue(world.WasSeen(26, 24)); // its middle is 20 m east
            Assert.IsFalse(world.WasSeen(27, 24)); // 28 m
            Assert.IsFalse(world.WasSeen(26, 26)); // the corner, 28 m
            world.See(-192f, -192f);
            Assert.IsTrue(world.WasSeen(0, 0));
        }

        [Test]
        public void OneUndoTakesAWholeNewWorldBack()
        {
            var world = Sample();
            var brush = new Painting(world);
            brush.Begin(Tool.Hills, 14f, -40f, -30f);
            brush.End();
            WorldData before = world.Clone(), made = new WorldData(99) { MadeFrom = "other", Season = Season.Spring };
            made.Land[WorldData.Cell(10, 10)] = 80;
            made.Things.Add(new Thing { Kind = ThingKind.Rock, X = 3f, Z = 3f, Size = 1f });

            Assert.IsFalse(brush.Replace(made).Empty);
            Assert.IsTrue(brush.WasWhole);
            Assert.IsTrue(world.SameAs(made));
            Assert.IsFalse(world.WasSeen(24, 24));

            brush.Undo();
            Assert.IsTrue(brush.WasWhole);
            Assert.IsTrue(world.SameAs(before));
            Assert.AreEqual(before.Seen, world.Seen);
            brush.Redo();
            Assert.IsTrue(world.SameAs(made));
            brush.Undo();

            // The stroke from before is still there to take back.
            brush.Undo();
            Assert.IsFalse(brush.WasWhole);
            Assert.AreEqual(0, world.Land[WorldData.Cell(152, 162)]);
            Assert.IsFalse(world.SameAs(before));
        }

        /// <summary>Run by name after a format change: tools/check.sh --only WriteTheServersSevenSample</summary>
        [Test, Explicit]
        public void WriteTheServersSevenSample()
        {
            Directory.CreateDirectory("server/test/worlds");
            WorldStore.Save(Sample(), "server/test/worlds/seven.wild");
        }
    }
}
