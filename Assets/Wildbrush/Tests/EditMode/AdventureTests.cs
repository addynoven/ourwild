using System.IO;
using NUnit.Framework;
using Wildbrush.Adventure;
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
