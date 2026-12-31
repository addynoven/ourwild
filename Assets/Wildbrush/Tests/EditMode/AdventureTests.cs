using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class AdventureTests
    {
        [Test]
        public void ABagHoldsStacksAndGivesThemBack()
        {
            var bag = new Bag(2);
            Assert.AreEqual(25, bag.Add("wood", 25));
            Assert.AreEqual(2, bag.Used);
            Assert.AreEqual(15, bag.Room("wood"));
            Assert.AreEqual(0, bag.Add("stone"));
            Assert.AreEqual(10, bag.Take("wood", 10));
            Assert.AreEqual(1, bag.Used);
            Assert.AreEqual(1, bag.Add("stone"));
        }

        [Test]
        public void MorePlayersPayMoreButLessEach()
        {
            var state = new AdventureState();
            Assert.AreEqual(10, state.Cost(new Need("wood", 10)));
            state.Players.Add(new Player());
            Assert.AreEqual(15, state.Cost(new Need("wood", 10)));
            state.Players.Add(new Player());
            state.Players.Add(new Player());
            Assert.AreEqual(22, state.Cost(new Need("wood", 10)));
        }

        [Test]
        public void TheStateComesBackAsItWas()
        {
            var state = new AdventureState { Code = "fern-lantern-4821", Day = 7, Played = 1234.5 };
            state.Me.Bag.Add("wood", 31);
            state.Me.Held = "axe";
            state.Store.Add("plank", 4);
            state.Built.Add("kitchen_1");
            state.Known.Add("blueprint_glass");
            state.Note("pike", 2);
            state.Numbers["fox"] = .4;
            AdventureState back = AdventureState.Read(state.Write());
            Assert.AreEqual("fern-lantern-4821", back.Code);
            Assert.AreEqual(7, back.Day);
            Assert.AreEqual(31, back.Me.Bag.Count("wood"));
            Assert.AreEqual("axe", back.Me.Held);
            Assert.AreEqual(4, back.Store.Count("plank"));
            Assert.IsTrue(back.Built.Contains("kitchen_1") && back.Known.Contains("blueprint_glass"));
            Assert.AreEqual(2, back.Find("pike").Count);
            Assert.AreEqual(.4, back.Number("fox"), 1e-9);
        }

        [Test]
        public void ASmallWorldKeepsItsBlocksAndAPlainOneStaysAsOld()
        {
            string path = Path.Combine(Path.GetTempPath(), "wb-small-" + System.Guid.NewGuid() + ".wild");
            try
            {
                var world = new WorldData(5);
                world.Cabins.Add(new Cabin { X = 12f, Z = -7f, Yaw = 30f });
                WorldStore.Save(world, path);
                Assert.AreEqual(7, Version(path), "nothing new in it: older games open it");
                world.Blocks["cards"] = new byte[] { 4, 2 };
                WorldStore.Save(world, path);
                Assert.AreEqual(9, Version(path));
                WorldData back = WorldStore.Load(path);
                Assert.IsFalse(back.Big);
                CollectionAssert.AreEqual(new byte[] { 4, 2 }, back.Blocks["cards"]);
                CollectionAssert.AreEqual(world.Land, back.Land);
                for (int i = 0; i < world.Maps.Length; i++) CollectionAssert.AreEqual(world.Maps[i], back.Maps[i]);
                Assert.AreEqual(12f, back.Cabins[0].X);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".old");
            }
        }

        private static int Version(string path)
        {
            using (var from = new BinaryReader(new System.IO.Compression.GZipStream(File.OpenRead(path), System.IO.Compression.CompressionMode.Decompress)))
            {
                from.ReadInt32();
                return from.ReadInt32();
            }
        }

        [Test]
        public void ABigWorldKeepsItsPlacesAndBlocks()
        {
            string path = Path.Combine(Path.GetTempPath(), "adventure-" + System.Guid.NewGuid() + ".wild");
            try
            {
                var world = new WorldData(5, WorldData.BigSize);
                world.Spots.Add(new MapPlace { Type = PlaceType.Cave, X = 100f, Z = -300f, Yaw = 40f, Radius = 12f, Look = 3 });
                world.Blocks["part.later"] = new byte[] { 1, 2, 3 };
                WorldStore.Save(world, path);
                WorldData back = WorldStore.Load(path);
                Assert.AreEqual(1, back.Spots.Count);
                Assert.AreEqual(world.Spots[0], back.Spots[0]);
                CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, back.Blocks["part.later"]);
            }
            finally { File.Delete(path); }
        }

        [Test]
        public void APlanIsAHouseOneCanWalkInAnyWayItIsTurned()
        {
            Plan plan = Plan.Read("{\"floors\":[{\"name\":\"room\",\"x0\":-2,\"x1\":2,\"z0\":-1,\"z1\":1,\"y\":0.4}]," +
                "\"walls\":[{\"name\":\"w\",\"x0\":-2,\"x1\":2,\"z0\":1,\"z1\":1.2,\"y0\":0,\"y1\":2.5}]," +
                "\"plugs\":[{\"name\":\"plug\",\"x0\":1.9,\"x1\":2.1,\"z0\":-1,\"z1\":1,\"y0\":0,\"y1\":2.5}]," +
                "\"furniture\":[{\"name\":\"bench\",\"x0\":-2,\"x1\":-1.5,\"z0\":-1,\"z1\":0,\"y0\":0.4,\"y1\":1.3,\"step\":2}]," +
                "\"stations\":[{\"name\":\"bed_1\",\"kind\":\"plant\",\"x\":1,\"y\":0.4,\"z\":0,\"yaw\":90,\"step\":1,\"pots\":[[1,0.9,0.5]]}]}");
            foreach (float yaw in new[] { 0f, 90f, 217f })
            {
                var house = new PlanBuilding(new Vector3(100f, 5f, -30f), yaw);
                house.Set("room", plan, 1);
                Vector3 middle = house.Out(new Vector3(0f, .4f, 0f));
                Assert.IsTrue(house.Indoors(middle));
                Assert.AreEqual(5.4f, house.Support(middle.x, middle.z, middle.y), 1e-3f);
                Assert.IsFalse(house.Blocked(middle, .3f, false));
                Assert.IsTrue(house.Blocked(house.Out(new Vector3(0f, .4f, .9f)), .3f, false));
                Vector3 door = house.Out(new Vector3(1.8f, .4f, 0f)), bench = house.Out(new Vector3(-1.7f, .4f, -.5f));
                Assert.IsTrue(house.Blocked(door, .3f, false));
                house.Gone.Add("plug");
                Assert.IsFalse(house.Blocked(door, .3f, false));
                Assert.IsFalse(house.Blocked(bench, .3f, false));
                var beds = new System.Collections.Generic.List<(string room, PlanPlace place)>(house.Each(p => p.Stations));
                Assert.AreEqual(1, beds.Count);
                Assert.AreEqual(0f, (beds[0].place.Pots[0] - house.Out(new Vector3(1f, .9f, .5f))).magnitude, 1e-4f);
                house.Set("room", plan, 2);
                Assert.IsTrue(house.Blocked(bench, .3f, false));
                Assert.IsEmpty(new System.Collections.Generic.List<(string, PlanPlace)>(house.Each(p => p.Stations)));
            }
        }

        [Test]
        public void EveryIdOfTheListIsKnownAndNamed()
        {
            Assert.AreEqual("ItemMushBolete", Items.Of("mush_bolete").Model);
            Assert.AreEqual("IconMushBolete", Items.Of("mush_bolete").Icon);
            Assert.AreEqual("FishPike", Items.Of("fish_pike").Model);
            Assert.AreEqual("FishingRod", Items.Of("rod").Model);
            string table = File.ReadAllText("docs/adventure-parts.md");
            table = table.Substring(table.IndexOf("## 4. Items"));
            foreach (ItemInfo item in Items.All)
            {
                StringAssert.Contains("`" + item.Id + "`", table);
                Assert.IsNotEmpty(item.Name);
            }
        }

        [Test]
        public void TheSameSeedMakesTheSameMapWithOneCabin()
        {
            WorldData one = AdventureMaker.Whole(77), two = AdventureMaker.Whole(77);
            Assert.IsTrue(one.SameAs(two));
            CollectionAssert.AreEqual(one.Spots, two.Spots);
            int cabins = 0, starts = 0;
            foreach (MapPlace place in one.Spots)
            {
                if (place.Type == PlaceType.Cabin) cabins++;
                if (place.Type == PlaceType.Start) starts++;
            }
            Assert.AreEqual(1, cabins);
            Assert.AreEqual(1, starts);
        }
    }
}
