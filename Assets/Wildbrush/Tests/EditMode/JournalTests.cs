using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class JournalTests
    {
        private static WorldData Land()
        {
            var world = new WorldData(5);
            world.Spots.Add(new MapPlace { Type = PlaceType.Cabin, Radius = 10f });
            world.Spots.Add(new MapPlace { Type = PlaceType.Ruin, X = 60f, Radius = 8f });
            world.Spots.Add(new MapPlace { Type = PlaceType.Cave, Z = 80f, Radius = 8f });
            return world;
        }

        [Test]
        public void WhatIsToldIsDrawnOnce()
        {
            var state = AdventureState.Begin("77");
            WorldData world = Land();
            state.Note("fish_trout");
            JournalRules.Heard(state, world, "gained", "fish_trout", 1f, 0f, 0f);
            JournalRules.Heard(state, world, "caught", "fish_trout", 2.4f, 0f, 0f);
            JournalRules.Heard(state, world, "caught", "fish_trout", 1f, 0f, 0f);
            // The first pike: seen at the rod, counted when it goes into the bag.
            JournalRules.Heard(state, world, "caught", "fish_pike", 3f, 0f, 0f);
            Assert.IsNotNull(state.Find("fish_pike"));
            state.Note("fish_pike");
            Assert.AreEqual(1, state.Find("fish_pike").Count);
            JournalRules.Heard(state, world, "met", "Fox", 1f, 0f, 0f);
            JournalRules.Heard(state, world, "met", "Fox", 1f, 0f, 0f);
            Assert.AreEqual(1, state.Find("fish_trout").Count);
            Assert.AreEqual(2.4, JournalRules.Pages(state).Find(s => s.Id == "fish_trout").Best, 1e-6);
            Sketch fox = JournalRules.Pages(state).Find(s => s.Id == "fox");
            Assert.IsTrue(fox.Found);
            Assert.AreEqual(2, fox.Count);
        }

        [Test]
        public void TheBookHasEveryThingAndTwentyFourFinds()
        {
            var state = AdventureState.Begin("77");
            var empty = JournalRules.Pages(state);
            foreach (ItemInfo item in Items.All)
                if (item.Kind == ItemKind.Fish || item.Kind == ItemKind.Mushroom || item.Kind == ItemKind.Plant)
                    Assert.IsTrue(empty.Exists(s => s.Id == item.Id && !s.Found), item.Id);
            int blank = empty.FindAll(s => s.Chapter == Chapter.Finds && s.Id == "").Count;
            Assert.AreEqual(Goals.AllFinds, blank);
            Goals.Heard(state, Land(), "found", "tin_whistle", 0f, 0f);
            var later = JournalRules.Pages(state);
            Assert.AreEqual("Tin whistle", later.Find(s => s.Id == "tin_whistle").Name);
            Assert.AreEqual(blank - 1, later.FindAll(s => s.Chapter == Chapter.Finds && s.Id == "").Count);
            Assert.AreEqual(empty.Count, later.Count);
            state.Note("carving");
            Goals.Heard(state, Land(), "found", "carving_3", 0f, 0f);
            var numbered = JournalRules.Pages(state);
            Assert.AreEqual("Carving", numbered.Find(s => s.Id == "carving_3").Name);
            Assert.IsFalse(numbered.Exists(s => s.Id == "carving"));
        }

        [Test]
        public void TheMapShowsOnlyWhereOneHasBeen()
        {
            var state = AdventureState.Begin("77");
            WorldData world = Land();
            Assert.AreEqual(1, JournalRules.Marks(state, world).Count);
            Goals.Heard(state, world, "found", "Ruin", 58f, 2f);
            JournalRules.Heard(state, world, "found", "Ruin", 1f, 58f, 2f);
            Assert.AreEqual(2, JournalRules.Marks(state, world).Count);
            Assert.AreEqual(2, state.Number(JournalRules.LastPlace));
            Assert.IsTrue(JournalRules.Pages(state).Find(s => s.Id == "Ruin").Found);
            state.Note("place_2");
            Assert.AreEqual(3, JournalRules.Marks(state, world).Count);
            // Seen from the mended tower: with its name, without having been there.
            world.Spots.Add(new MapPlace { Type = PlaceType.Camp, X = 0f, Z = 95f, Radius = 8f });
            state.Known.Add("seen_" + (world.Spots.Count - 1));
            Assert.AreEqual(4, JournalRules.Marks(state, world).Count);
            Assert.IsFalse(JournalRules.Marks(state, world)[3].faint);
            world.Spots.Add(new MapPlace { Type = PlaceType.Quarry, X = -90f, Radius = 8f });
            state.Known.Add("map_wide");
            var wide = JournalRules.Marks(state, world);
            Assert.AreEqual(5, wide.Count);
            Assert.IsTrue(wide[4].faint);
        }

        [Test]
        public void WalkingUncoversTheSheetWithoutPaintingItAnew()
        {
            var world = new WorldData(5);
            var options = new MapOptions { Width = 480, FieldStep = 2 };
            options.Seen = world.WasSeen;
            var painter = new MapPainter(world, options);
            painter.Paint();
            var before = (byte[])painter.Pixels.Clone();
            world.See(0f, 0f);
            painter.Reveal(Area.Around(0f, 0f, WorldData.SeenReach));
            Assert.IsTrue(painter.Busy);
            while (painter.Busy) painter.Work(1000);
            CollectionAssert.AreNotEqual(before, painter.Pixels);
        }

        [Test]
        public void TheTitleSaysWhatThereIsToDo()
        {
            Assert.AreEqual(TitleWord.NewAdventure, TitleRules.Words(false)[0]);
            Assert.AreEqual(3, TitleRules.Words(false).Count);
            Assert.AreEqual(TitleWord.GoOn, TitleRules.Words(true)[0]);
            Assert.AreEqual(4, TitleRules.Words(true).Count);
            Assert.AreEqual("Day 3, 1 h 20", TitleRules.Kept(3, 4800));
            Assert.AreEqual("Day 1, 12 min", TitleRules.Kept(1, 730));
            Assert.AreEqual(0f, TitleRules.Sway(0f), 1e-4);
            Assert.AreEqual(4f, TitleRules.Sway(20f), 1e-4);
        }

        [Test]
        public void TheTitleLooksFromAnywhereButNotFromInsideSomething()
        {
            int low = 0, high = 0;
            for (int seed = 0; seed < 6; seed++)
            {
                var random = new System.Random(seed);
                WorldData world = WorldMaker.Make(TitleView.Code(random));
                for (int i = 0; i < 10; i++)
                {
                    TitleView view = TitleView.Pick(world, random);
                    view.Where(world, out float x, out float y, out float z);
                    Assert.IsTrue(TitleView.Free(world, x, y, z), $"world {seed}, view {i}");
                    if (view.Low) low++;
                    else high++;
                }
            }
            Assert.Greater(low, 10);
            Assert.Greater(high, 10);
        }

        [Test]
        public void TheCompassKnowsItsWay()
        {
            Assert.AreEqual(0f, JournalRules.Bearing(0f, 0f, 0f, 10f), 1e-4);
            Assert.AreEqual(90f, JournalRules.Bearing(0f, 0f, 10f, 0f), 1e-4);
            Assert.IsTrue(JournalRules.OnStrip(0f, 350f, out float at));
            Assert.AreEqual(10f / 90f, at, 1e-4);
            Assert.IsFalse(JournalRules.OnStrip(180f, 10f, out at));
            Assert.AreEqual(1f, System.Math.Abs(at));
        }

        [Test]
        public void ACodeIsReadOrRefused()
        {
            Assert.IsTrue(StartRules.Read("", 4321, out int number, out string code));
            Assert.AreEqual(4321, number);
            Assert.IsTrue(StartRules.Read(" " + code + " ", 9, out int again, out _));
            Assert.AreEqual(number, again);
            Assert.IsFalse(StartRules.Read("no such map", 9, out _, out _));
            Assert.AreEqual("raising the hills", StartRules.Making(0f));
            Assert.AreEqual("lighting a window", StartRules.Making(1f));
        }

        [Test]
        public void ALetterAlwaysHasWords()
        {
            Assert.AreEqual("Plan of a kitchen", LetterWords.Of("plan_kitchen").title);
            Assert.IsNotEmpty(LetterWords.Of("nothing_known").words);
        }
    }
}
