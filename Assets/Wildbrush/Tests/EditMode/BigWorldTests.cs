using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class BigWorldTests
    {
        private string path;

        [SetUp]
        public void Place() => path = Path.Combine(Path.GetTempPath(), "wildbrush-big-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void Remove() => File.Delete(path);

        private static WorldData Big(int seed = 11) => new WorldData(seed, WorldData.BigSize);

        /// <summary>Something of everything, far out, where a small world has no land.</summary>
        private static WorldData Painted()
        {
            WorldData world = Big();
            world.Land[world.Cell(1500, 40)] = -33;
            world.Maps[(int)Layer.Water][world.Cell(0, 0)] = 200;
            world.Maps[(int)Layer.Sea][world.Cell(1535, 1535)] = 255;
            var layer = new PaintLayer(BrushRecipe.Forest, world.Size);
            layer.Set(1400, 1400, 180);
            world.Painted.Add(layer);
            world.Cabins.Add(new Cabin { X = 600f, Z = -500f, Yaw = 10f });
            world.Things.Add(new Thing { Kind = ThingKind.Rock, X = -700f, Z = 700f, Size = 1f, Seed = 4 });
            world.Names.Add(new PlaceName { Kind = PlaceKind.Hill, X = 720f, Z = -720f, Text = "Far Knoll" });
            world.See(700f, 700f);
            world.Left = new Departure { X = 650f, Y = 3f, Z = -640f };
            return world;
        }

        private static int Number(string file, int at)
        {
            using (var zip = new GZipStream(File.OpenRead(file), CompressionMode.Decompress))
            using (var from = new BinaryReader(zip))
            {
                for (int i = 0; i < at; i++) from.ReadInt32();
                return from.ReadInt32();
            }
        }

        [Test]
        public void EachWorldHasItsOwnSize()
        {
            var small = new WorldData(1);
            WorldData big = Big();
            Assert.AreEqual(384, small.Size);
            Assert.AreEqual(165f, small.WalkRadius);
            Assert.AreEqual(48, small.SeenSize);
            Assert.AreEqual(1536, big.Size);
            Assert.AreEqual(741f, big.WalkRadius);
            Assert.AreEqual(192, big.SeenSize);
        }

        [Test]
        public void ASmallWorldIsStillWrittenAsVersionSeven()
        {
            WorldStore.Save(new WorldData(5), path);
            Assert.AreEqual(7, Number(path, 1));
            Assert.AreEqual(384, Number(path, 2));
        }

        [Test]
        public void ABigWorldComesBackAsItWas()
        {
            WorldData world = Painted();
            WorldStore.Save(world, path);
            Assert.AreEqual(9, Number(path, 1));
            Assert.IsFalse(WorldStore.IsNewer(path));
            WorldData read = WorldStore.Load(path);
            Assert.AreEqual(WorldData.BigSize, read.Size);
            Assert.IsTrue(world.SameAs(read));
            CollectionAssert.AreEqual(world.Seen, read.Seen);
            Assert.AreEqual(world.Left, read.Left);
        }

        [Test]
        public void WrittenBesideTheGameItIsTheWorldOfThatMoment()
        {
            WorldData world = Painted();
            world.Spots.Add(new MapPlace { Type = PlaceType.Ruin, X = 30f, Z = 40f, Radius = 9f });
            world.Blocks["game"] = new byte[] { 1, 2, 3 };
            world.MadeFrom = "still-river-7";
            world.Hour = 17.25f;
            world.Stopped = true;
            world.Season = Season.Autumn;
            WorldStore.Save(world, path);
            byte[] then = File.ReadAllBytes(path);

            WorldData beside = world.Beside();
            Assert.AreSame(world.Land, beside.Land, "no copy of the big maps");
            // The walk goes on while the thread writes.
            world.Left = new Departure { X = 1f, Y = 2f, Z = 3f };
            world.See(-600f, 200f);
            world.Things[0] = new Thing { Kind = ThingKind.Boat, X = 5f, Z = 5f, Size = 1f };
            world.Things.Add(new Thing { Kind = ThingKind.Rock, X = 6f, Z = 6f, Size = 1f });
            world.Cabins.Clear();
            world.Names.Clear();
            world.Spots.Clear();
            world.Blocks["game"] = new byte[] { 9 };
            world.Blocks["other"] = new byte[] { 9 };
            world.MadeFrom = "";
            world.Hour = 3f;
            world.Stopped = false;
            world.Season = Season.Winter;
            WorldStore.Save(beside, path);
            CollectionAssert.AreEqual(then, File.ReadAllBytes(path));
        }

        [Test]
        public void EmptyLandCostsAlmostNothing()
        {
            WorldStore.Save(Big(), path);
            Assert.Less(new FileInfo(path).Length, 2048);
        }

        [Test]
        public void ASmallWorldOpenedIntoABigOneTakesItsSize()
        {
            WorldData world = Big();
            world.CopyFrom(new WorldData(3));
            Assert.AreEqual(WorldData.SmallSize, world.Size);
            Assert.AreEqual(384 * 384, world.Land.Length);
        }

        [Test]
        public void VersionEightIsRefusedAsNewer()
        {
            using (var zip = new GZipStream(File.Create(path), CompressionLevel.Fastest))
            using (var to = new BinaryWriter(zip))
            {
                to.Write(0x57494c44);
                to.Write(8);
                to.Write(384);
                to.Write(1);
            }
            Assert.IsTrue(WorldStore.IsNewer(path));
            Assert.Throws<InvalidDataException>(() => WorldStore.Load(path));
        }

        [Test]
        public void ATileGivenTwiceIsRefused()
        {
            using (var zip = new GZipStream(File.Create(path), CompressionLevel.Fastest))
            using (var to = new BinaryWriter(zip))
            {
                to.Write(0x57494c44);
                to.Write(9);
                to.Write(WorldData.BigSize);
                to.Write(1);
                to.Write(2);
                for (int i = 0; i < 2; i++)
                {
                    to.Write((ushort)0);
                    to.Write(new byte[PaintLayer.TileCells * 2]);
                }
            }
            Assert.Throws<InvalidDataException>(() => WorldStore.Load(path));
        }

        [TestCase(WorldData.SmallSize)]
        [TestCase(WorldData.BigSize)]
        public void TheBrushReachesTheEdgeOfTheWalkingGroundAndNoFartherThanTheGrid(int size)
        {
            var world = new WorldData(2, size);
            var painting = new Painting(world);
            float edge = world.WalkRadius - 2f;
            painting.Begin(Tool.Forest, 30f, edge, 0f);
            painting.End();
            painting.Begin(Tool.Water, 30f, world.Half - 1f, world.Half - 1f);
            painting.End();
            Assert.Greater(world.Sample("forest", edge, 0f), 0f);
            Assert.Greater(world.Maps[(int)Layer.Water][world.Cell(size - 1, size - 1)], 0);
            Assert.AreEqual(0f, world.Sample(Layer.Water, world.Half + 5f, 0f));
            WorldStore.Save(world, path);
            Assert.IsTrue(world.SameAs(WorldStore.Load(path)));
            painting.Undo();
            painting.Undo();
            Assert.IsTrue(world.SameAs(new WorldData(2, size)));
        }

        [Test]
        public void TheHillsRiseOutsideTheWalkingGround()
        {
            WorldData big = Big();
            Assert.Less(big.Height(400f, 0f), 2f);
            Assert.Greater(big.Height(900f, 0f), 5f);
        }

        [Test]
        public void SeaNearTheEdgeOfABigWorldGoesOnToTheHorizon()
        {
            WorldData world = Big();
            byte[] sea = world.Maps[(int)Layer.Sea];
            for (int z = 0; z < world.Size; z++)
            for (int x = world.Size - 200; x < world.Size; x++)
                sea[world.Cell(x, z)] = 255;
            world.Coast.Dirty();
            Assert.Greater(world.Shore(700f, 0f), 0f);
            Assert.Less(world.Shore(0f, 0f), 0f);
            Assert.AreEqual(1f, world.Coast.Horizon[Coast.Around / 4], .01f);
        }

        [Test]
        public void UndoInABigWorldHoldsNoMoreThanItsLimit()
        {
            WorldData world = Big();
            var painting = new Painting(world);
            for (int i = 0; i < 5; i++) painting.Replace(Big(i));
            Assert.LessOrEqual(painting.HistoryBytes, Painting.BigHistoryBytes);
            Assert.IsTrue(painting.CanUndo);
        }

        // Walking, flying and crossing from one corner to the other.
        [TestCase(5.5f, 1f, 0f)]
        [TestCase(30f, .7071f, .7071f)]
        public void PatchesComeAndGoAlongAWalkAcrossTheLand(float speed, float wayX, float wayZ)
        {
            var streaming = new Streaming(WorldData.BigSize);
            var opened = new List<int>();
            var closed = new List<int>();
            var held = new HashSet<int>();
            int dropped = 0;
            for (float along = -760f; along <= 760f; along += speed * .1f)
            {
                float x = along * wayX, z = along * wayZ;
                streaming.Look(x, z, speed * wayX, speed * wayZ, opened, closed);
                foreach (int b in closed) Assert.IsTrue(held.Remove(b));
                foreach (int b in opened) Assert.IsTrue(held.Add(b));
                dropped += closed.Count;
                Assert.LessOrEqual(streaming.OpenCount, Streaming.MostBlocks);
                // Where one stands, and where one will be in two seconds, is open.
                for (float on = 0f; on <= 2f; on += 1f)
                {
                    float px = x + speed * wayX * on, pz = z + speed * wayZ * on;
                    if (Math.Abs(px) >= 768f || Math.Abs(pz) >= 768f) continue;
                    int patch = (int)((pz + 768f) / 32f) * streaming.Across + (int)((px + 768f) / 32f);
                    Assert.IsTrue(streaming.IsOpen(streaming.BlockOf(patch)), $"at {along}");
                    Assert.IsTrue(streaming.Full(patch, false), $"at {along}");
                }
            }
            Assert.Greater(dropped, 10);
        }

        [Test]
        public void BlocksAndPatchesAgree()
        {
            var streaming = new Streaming(WorldData.BigSize);
            var seen = new HashSet<int>();
            for (int b = 0; b < streaming.Blocks * streaming.Blocks; b++)
            for (int n = 0; n < Streaming.PatchesInBlock; n++)
            {
                int patch = streaming.PatchOf(b, n);
                Assert.IsTrue(seen.Add(patch));
                Assert.AreEqual(b, streaming.BlockOf(patch));
            }
            Assert.AreEqual(48 * 48, seen.Count);
        }

        [Test]
        public void BuildingStopsWhenItsTimeIsUsedUp()
        {
            double now = 0;
            Assert.AreEqual(2, Streaming.Spend(2.0, () => now, () => { now += 1.0; return true; }));
            Assert.AreEqual(1, Streaming.Spend(2.0, () => now, () => { now += 9.0; return true; }));
            Assert.AreEqual(0, Streaming.Spend(2.0, () => now, () => false));
        }

        [Test, Explicit("writes server/test/worlds/big.wild")]
        public void WriteTheServersBigSample()
        {
            WorldStore.Save(Painted(), "server/test/worlds/big.wild");
        }
    }
}
