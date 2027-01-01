using System;
using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Adventure;

namespace Wildbrush.Tests
{
    public sealed class TogetherStateTests
    {
        private sealed class Guest
        {
            public AdventureState State;
            public TogetherGuestCopy Copy;
            public readonly Queue<TogetherWish> Up = new Queue<TogetherWish>();
            public readonly Queue<(TogetherChanges changes, int mine, List<Need> given)> Down = new Queue<(TogetherChanges, int, List<Need>)>();
        }

        private AdventureState host;
        private TogetherHostCopy copy;
        private List<Guest> guests;
        /// <summary>Taken from the store by two at once: each keeps it.</summary>
        private int shortfall;

        [SetUp]
        public void Sit()
        {
            host = AdventureState.Begin("x", 3);
            copy = new TogetherHostCopy(host);
            guests = new List<Guest>();
            for (int i = 0; i < 2; i++)
            {
                var guest = new Guest { State = AdventureState.Begin("x", 3) };
                guest.Copy = new TogetherGuestCopy(guest.State);
                guests.Add(guest);
            }
        }

        private void Tell(TogetherChanges changes, Guest from, int number, List<Need> given)
        {
            foreach (Guest g in guests) g.Down.Enqueue((changes, g == from ? number : 0, g == from ? given : null));
        }

        private void Look()
        {
            TogetherChanges changes = copy.Compare(host);
            if (changes != null) Tell(changes, null, 0, null);
        }

        private void Look(Guest g)
        {
            TogetherWish wish = g.Copy.Compare(g.State);
            if (wish != null) g.Up.Enqueue(wish);
        }

        private void Up(Guest g)
        {
            TogetherWish wish = g.Up.Dequeue();
            Look();
            foreach (Need need in wish.Changes.Store)
                if (need.Count < 0)
                    shortfall += Math.Max(0, -need.Count - host.Store.Count(need.Item));
            TogetherChanges taken = copy.Take(host, wish.Changes, wish.Players, out List<Need> given);
            Tell(taken, g, wish.Number, given);
        }

        private void Down(Guest g)
        {
            Look(g);
            (TogetherChanges changes, int mine, List<Need> given) = g.Down.Dequeue();
            g.Copy.Answer(g.State, changes, mine, given);
        }

        private void Settle()
        {
            for (bool more = true; more;)
            {
                more = false;
                Look();
                foreach (Guest g in guests)
                {
                    Look(g);
                    while (g.Up.Count > 0) { Up(g); more = true; }
                    while (g.Down.Count > 0) { Down(g); more = true; }
                }
            }
        }

        private void Stock(string item, int count)
        {
            host.Store.Add(item, count);
            Settle();
        }

        private void SameEverywhere()
        {
            TogetherShared truth = TogetherShared.Of(host);
            foreach (Guest g in guests)
            {
                Assert.That(TogetherShared.Of(g.State).Since(truth).Empty, "differs: more than the host");
                Assert.That(truth.Since(TogetherShared.Of(g.State)).Empty, "differs: less than the host");
                Assert.That(g.Copy.Pending, Is.Empty);
            }
        }

        [Test]
        public void TwoTakeTheLastLog()
        {
            Stock("wood", 1);
            foreach (Guest g in guests)
            {
                g.State.Me.Bag.Add("wood", g.State.Store.Take("wood"));
                Look(g);
            }
            Settle();
            foreach (Guest g in guests) Assert.That(g.State.Me.Bag.Count("wood"), Is.EqualTo(1));
            Assert.That(host.Store.Count("wood"), Is.Zero);
            SameEverywhere();
        }

        [Test]
        public void TwoBuildTheSameCard()
        {
            UpgradeCard card = Book.Cards[0];
            host.Known.Add(card.Behind);
            foreach (Need need in card.Needs) host.Store.Add(need.Item, host.Cost(need) - 2);
            Settle();
            foreach (Guest g in guests)
                foreach (Need need in card.Needs)
                    g.State.Me.Bag.Add(need.Item, 2);
            foreach (Guest g in guests)
            {
                Assert.That(g.State.Build(g.State.Me, card));
                Look(g);
            }
            Settle();
            SameEverywhere();
            Assert.That(host.Built, Does.Contain(card.Id));
            foreach (Need need in card.Needs)
            {
                Assert.That(guests[0].State.Me.Bag.Count(need.Item), Is.Zero, "the first one paid");
                Assert.That(guests[1].State.Me.Bag.Count(need.Item), Is.EqualTo(2), "the second one has it all back");
                Assert.That(host.Store.Count(need.Item), Is.Zero, "the store paid once");
            }
        }

        [Test]
        public void TheSecondBuilderGetsTheStoreBackToo()
        {
            UpgradeCard card = Book.Cards[0];
            host.Known.Add(card.Behind);
            foreach (Need need in card.Needs) host.Store.Add(need.Item, host.Cost(need) * 2);
            Settle();
            foreach (Guest g in guests)
            {
                Assert.That(g.State.Build(g.State.Me, card));
                Look(g);
            }
            Settle();
            SameEverywhere();
            foreach (Need need in card.Needs) Assert.That(host.Store.Count(need.Item), Is.EqualTo(host.Cost(need)));
        }

        [Test]
        public void AnAnswerThatComesLateOverwritesNothing()
        {
            Stock("wood", 10);
            Guest g = guests[0];
            g.State.Store.Take("wood", 3);
            Look(g);
            host.Store.Add("stone", 4);
            Look();
            g.State.Store.Take("wood", 2); // done while waiting, not yet looked at
            Down(g);
            Assert.That(g.State.Store.Count("wood"), Is.EqualTo(5));
            Assert.That(g.State.Store.Count("stone"), Is.EqualTo(4));
            Settle();
            Assert.That(host.Store.Count("wood"), Is.EqualTo(5));
            SameEverywhere();
        }

        [Test]
        public void ManyRandomStepsEndTheSame([Range(1, 20)] int seed)
        {
            var random = new Random(seed);
            string[] items = { "wood", "stone", "clay" };
            var states = new List<AdventureState> { host, guests[0].State, guests[1].State };
            var had = new Dictionary<string, int>();
            foreach (string item in items) had[item] = 0;
            UpgradeCard card = Book.Cards[0];
            host.Known.Add(card.Behind);
            Settle();
            shortfall = 0;
            int counted = 0, noted = 0;
            for (int step = 0; step < 600; step++)
            {
                int who = random.Next(3);
                AdventureState state = states[who];
                string item = items[random.Next(items.Length)];
                int count = 1 + random.Next(4);
                switch (random.Next(9))
                {
                    case 0:
                        had[item] += state.Me.Bag.Add(item, count);
                        break;
                    case 1:
                        state.Store.Add(item, state.Me.Bag.Take(item, count));
                        break;
                    case 2:
                        state.Me.Bag.Add(item, state.Store.Take(item, Math.Min(count, state.Me.Bag.Room(item))));
                        break;
                    case 3:
                        state.Build(state.Me, card);
                        break;
                    case 4:
                        state.Numbers["did.fed"] = state.Number("did.fed") + 1;
                        counted++;
                        break;
                    case 5:
                        state.Note("pike");
                        noted++;
                        break;
                    default:
                        // The net moves on.
                        if (who == 0) break;
                        Guest g = guests[who - 1];
                        if (random.Next(2) == 0 && g.Up.Count > 0)
                        {
                            Up(g);
                        }
                        else if (g.Down.Count > 0) Down(g);
                        break;
                }
                if (who == 0) Look();
                else Look(guests[who - 1]);
            }
            Settle();
            SameEverywhere();
            Assert.That(host.Number("did.fed"), Is.EqualTo(counted));
            Assert.That(host.Find("pike")?.Count ?? 0, Is.EqualTo(noted));
            foreach (string item in items)
            {
                int paid = 0;
                if (host.Built.Contains(card.Id))
                    foreach (Need need in card.Needs)
                        if (need.Item == item)
                            paid = AdventureState.Cost(need, 3);
                int now = host.Store.Count(item);
                foreach (AdventureState state in states) now += state.Me.Bag.Count(item);
                Assert.That(now, Is.GreaterThanOrEqualTo(had[item] - paid), item + " was lost");
                Assert.That(now, Is.LessThanOrEqualTo(had[item] - paid + shortfall), item + " was doubled");
            }
        }
    }
}
