using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play.PaperPages;

namespace Wildbrush.Tests
{
    /// <summary>The rules behind the paper pages of the adventure.</summary>
    public sealed class ScreensTests
    {
        private static AdventureState With(params (string item, int count)[] things)
        {
            var state = new AdventureState();
            foreach ((string item, int count) in things) state.Me.Bag.Add(item, count);
            return state;
        }

        [Test]
        public void MovingNeverLosesOrMakesAnything()
        {
            var bag = new Bag(3);
            var small = new Bag(1);
            bag.Add("wood", 45);
            Assert.AreEqual(1, Carrying.Move(bag, small, "wood", 1));
            // Only one stack fits; the rest stays in the bag.
            Assert.AreEqual(19, Carrying.Move(bag, small, "wood", int.MaxValue));
            Assert.AreEqual(0, Carrying.Move(bag, small, "wood", 5));
            Assert.AreEqual(25, bag.Count("wood"));
            Assert.AreEqual(20, small.Count("wood"));
            Assert.AreEqual(0, Carrying.Move(bag, small, "stone", 1));
        }

        [Test]
        public void TheBagShowsOneCellForEachPlaceAndToolsFirst()
        {
            AdventureState state = With(("wood", 45), ("berry_blue", 3), ("axe", 1));
            var piles = new List<Pile>();
            Carrying.Places(state.Me.Bag, piles);
            Assert.AreEqual(state.Me.Bag.Used, piles.Count);
            Assert.AreEqual("axe", piles[0].Item);
            Assert.AreEqual(20, piles[1].Count);
            Assert.AreEqual(5, piles[3].Count);
            Assert.AreEqual("berry_blue", piles[4].Item);
        }

        [Test]
        public void PuttingAwayKeepsWhatADayOutsideNeeds()
        {
            AdventureState state = With(("axe", 1), ("herb_tea", 2), ("wood", 30), ("seed_carrot", 4));
            Carrying.PutAway(state, state.Me);
            Assert.AreEqual(30, state.Store.Count("wood"));
            Assert.AreEqual(4, state.Store.Count("seed_carrot"));
            Assert.AreEqual(1, state.Me.Bag.Count("axe"));
            Assert.AreEqual(2, state.Me.Bag.Count("herb_tea"));
            // With beds to sow in, seeds stay with me.
            state.Built.Add("greenhouse_1");
            state.Me.Bag.Add("seed_carrot", 4);
            Assert.AreEqual(0, Carrying.PutAway(state, state.Me).Count);
        }

        [Test]
        public void WhatCanBeMadeStandsFirstAndTheStoreCountsOnlyAtHome()
        {
            AdventureState state = With(("fish_perch", 1));
            state.Store.Add("potato", 1);
            List<Recipe> away = Workshop.List(state, state.Me, Station.Campfire, false);
            Assert.AreEqual("grilled_fish", away[0].Id);
            Recipe baked = Book.Recipe("baked_potato");
            Assert.IsFalse(Workshop.Can(state, state.Me, baked, false));
            Assert.IsFalse(Workshop.Pay(state, state.Me, baked, false));
            Assert.AreEqual(1, state.Store.Count("potato"));
            Assert.IsTrue(Workshop.Can(state, state.Me, baked, true));
            // Not learned yet, so not shown; and no room is ever hidden for good.
            Assert.IsFalse(Workshop.List(state, state.Me, Station.Stove, true).Exists(r => r.Id == "berry_jam"));
            state.Known.Add("berry_jam");
            Assert.IsTrue(Workshop.List(state, state.Me, Station.Stove, true).Exists(r => r.Id == "berry_jam"));
        }

        [Test]
        public void WhenNobodyHearsItIsMadeHereAndPaidOnce()
        {
            AdventureState state = With(("reed", 7));
            Recipe rope = Book.Recipe("rope");
            var making = new Making(state, state.Me);
            Assert.IsTrue(making.Begin(rope, false, true));
            Assert.IsFalse(making.Begin(rope, false, true), "one at a time");
            making.Tick(.5f);
            Assert.AreEqual(7, state.Me.Bag.Count("reed"));
            making.Tick(.6f);
            Assert.AreEqual(Making.Hand.Ours, making.By);
            Assert.AreEqual(4, state.Me.Bag.Count("reed"));
            int done = 0;
            for (int i = 0; i < 20; i++)
                if (making.Tick(.5f))
                    done++;
            Assert.AreEqual(1, done);
            Assert.IsTrue(making.Ready);
            making.Placed(rope.Count);
            Assert.IsFalse(making.Busy);
            Assert.AreEqual(4, state.Me.Bag.Count("reed"));
        }

        [Test]
        public void WhenItIsRefusedNothingIsPaidAndNothingMade()
        {
            var state = new AdventureState();
            Recipe recipe = null;
            foreach (Recipe one in Book.Recipes)
                if (one.Behind == null && one.Gives != null && one.Needs.Length > 0)
                {
                    recipe = one;
                    break;
                }
            foreach (Need need in recipe.Needs) state.Me.Bag.Add(need.Item, need.Count);
            var making = new Making(state, state.Me);
            Assert.IsFalse(making.Refused(), "nobody was asked");
            Assert.IsTrue(making.Begin(recipe, false, true));
            making.Tick(.05f);
            Assert.IsTrue(making.Refused());
            for (int i = 0; i < 100; i++) Assert.IsFalse(making.Tick(.05f));
            Assert.IsFalse(making.Busy);
            foreach (Need need in recipe.Needs) Assert.AreEqual(need.Count, state.Me.Bag.Count(need.Item));
        }

        [Test]
        public void WhenSomebodyElsePaysItIsLeftToThem()
        {
            AdventureState state = With(("reed", 6));
            Recipe rope = Book.Recipe("rope");
            var making = new Making(state, state.Me);
            making.Begin(rope, false, true);
            state.Pay(state.Me, rope.Needs, false);
            for (int i = 0; i < 12; i++) Assert.IsFalse(making.Tick(.4f));
            Assert.AreEqual(Making.Hand.Theirs, making.By);
            Assert.AreEqual(3, state.Me.Bag.Count("reed"));
            making.Done("rope");
            Assert.IsFalse(making.Busy);
        }

        [Test]
        public void ThePlanShowsFogThenAnOutlineThenARoom()
        {
            var state = new AdventureState();
            RoomPlan kitchen = House.Of(state).Find(r => r.Id == "kitchen");
            Assert.AreEqual(6, House.Of(state).Count);
            Assert.AreEqual(3, kitchen.Cards.Count);
            Assert.AreEqual(RoomLook.Fog, kitchen.Look);
            StringAssert.Contains("plan", House.Before(state, kitchen.Next));
            state.Known.Add("plan_kitchen");
            House.See(state, kitchen);
            Assert.AreEqual(RoomLook.Possible, kitchen.Look);
            Assert.IsNull(House.Before(state, kitchen.Next));
            StringAssert.Contains("berry jam", House.Opens(kitchen.Next)[0]);
            foreach (Need need in kitchen.Next.Needs) state.Store.Add(need.Item, need.Count);
            Assert.IsTrue(state.Build(state.Me, kitchen.Next));
            House.See(state, kitchen);
            Assert.AreEqual(RoomLook.Built, kitchen.Look);
            Assert.AreEqual("kitchen_2", kitchen.Next.Id);
            Assert.AreEqual("First: the workshop.", House.Before(state, kitchen.Next));
        }

        [Test]
        public void ArrowsGoToTheNearestStraightAhead()
        {
            // Two rows of three, and a button far to the right between the rows.
            var spots = new List<Box>();
            for (int i = 0; i < 6; i++) spots.Add(new Box(i % 3 * 110f, i / 3 * 110f, 100f, 100f));
            spots.Add(new Box(500f, 90f, 200f, 60f));
            Assert.AreEqual(1, Arrows.Next(spots, spots[0], 1, 0));
            Assert.AreEqual(3, Arrows.Next(spots, spots[0], 0, 1));
            Assert.AreEqual(6, Arrows.Next(spots, spots[2], 1, 0));
            Assert.AreEqual(-1, Arrows.Next(spots, spots[0], -1, 0));
        }
    }
}
