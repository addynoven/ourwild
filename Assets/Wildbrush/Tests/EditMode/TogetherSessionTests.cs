using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class TogetherSessionTests
    {
        private Table table;
        private TogetherSession host;
        private AdventureState state;
        private TogetherBags bags;
        private readonly List<TogetherSession> all = new List<TogetherSession>();
        private byte[] world;

        [SetUp]
        public void Open()
        {
            table = new Table();
            state = AdventureState.Begin("x");
            bags = new TogetherBags();
            // Large enough for several pieces; the state stands for the world file.
            host = TogetherSession.Start(table.Wire(), "", "Ana", Key('a'), state, bags, () =>
            {
                byte[] block = state.Write();
                world = new byte[150_000];
                block.CopyTo(world, 0);
                return Task.FromResult(world);
            });
            all.Clear();
            all.Add(host);
            Run(1f);
        }

        private static string Key(char c) => new string(c, 32);

        private void Run(float seconds)
        {
            for (float t = 0; t < seconds; t += .05f)
                foreach (TogetherSession one in all)
                    one.Update(.05f);
        }

        private TogetherSession Guest(string name, char key, out TableWire wire)
        {
            wire = table.Wire();
            TogetherSession guest = TogetherSession.Join(wire, "", host.Code.ToLowerInvariant(), name, Key(key));
            all.Add(guest);
            Run(2f);
            Assert.That(guest.World, Is.EqualTo(world), "the world came whole");
            guest.Bind(AdventureState.Read(guest.World));
            Run(1f);
            return guest;
        }

        [Test]
        public void AGuestSharesStoreAndHasItsOwnBag()
        {
            state.Me.Bag.Add("wood", 9);
            state.Store.Add("stone", 5);
            TogetherSession ben = Guest("Ben", 'b', out _);
            Assert.That(ben.State.Me.Bag.Count("wood"), Is.Zero, "not the host's bag");
            Assert.That(ben.State.Me.Bag.Count("axe"), Is.EqualTo(1));
            Assert.That(ben.State.Players.Count, Is.EqualTo(2));
            Assert.That(state.Players.Count, Is.EqualTo(2));
            ben.State.Me.Bag.Add("stone", ben.State.Store.Take("stone", 2));
            state.Store.Add("clay", 3);
            Run(2f);
            Assert.That(state.Store.Count("stone"), Is.EqualTo(3));
            Assert.That(ben.State.Store.Count("clay"), Is.EqualTo(3));

            ben.Leave();
            Run(1f);
            Assert.That(state.Players.Count, Is.EqualTo(1));
            all.Remove(ben);
            TogetherSession back = Guest("Ben", 'b', out _);
            Assert.That(back.State.Me.Bag.Count("stone"), Is.EqualTo(2), "finds the bag again");
        }

        [Test]
        public void ACardOfAGuestComesToAll()
        {
            UpgradeCard card = Book.Cards[0];
            state.Known.Add(card.Behind);
            foreach (Need need in card.Needs) state.Store.Add(need.Item, 100);
            TogetherSession ben = Guest("Ben", 'b', out _);
            TogetherSession cleo = Guest("Cleo", 'c', out _);
            var came = new List<string>();
            host.CardCame += id => came.Add("Ana " + id);
            cleo.CardCame += id => came.Add("Cleo " + id);
            ben.CardCame += id => came.Add("Ben " + id);
            var told = new List<string>();
            cleo.Told += t => told.Add(t.What);
            Assert.That(ben.State.Build(ben.State.Me, card));
            ben.Tell(new TogetherTold { What = "lit", Which = "stove" });
            Run(1f);
            Assert.That(came, Is.EquivalentTo(new[] { "Ana " + card.Id, "Cleo " + card.Id }));
            Assert.That(told, Is.EqualTo(new[] { "lit" }));
            Assert.That(cleo.State.Built, Does.Contain(card.Id));
        }

        [Test]
        public void WhatWasDoneWhileTheLineWasCutArrives()
        {
            state.Store.Add("wood", 10);
            TogetherSession ben = Guest("Ben", 'b', out TableWire wire);
            ben.State.Me.Bag.Add("wood", ben.State.Store.Take("wood", 4));
            ben.Flush(); // on its way when the line breaks
            wire.Cut();
            ben.State.Me.Bag.Add("wood", ben.State.Store.Take("wood", 1));
            state.Store.Add("stone", 2);
            Run(6f);
            Assert.That(state.Store.Count("wood"), Is.EqualTo(5), "each taken once");
            Assert.That(ben.State.Store.Count("wood"), Is.EqualTo(5));
            Assert.That(ben.State.Store.Count("stone"), Is.EqualTo(2));
            Assert.That(ben.State.Me.Bag.Count("wood"), Is.EqualTo(5));
        }

        [Test]
        public void TheNightPassesWhenAllLie()
        {
            TogetherSession ben = Guest("Ben", 'b', out _);
            host.Asleep = true;
            Run(2.5f);
            Assert.That(host.AllAsleep, Is.False);
            Assert.That(ben.AllAsleep, Is.False);
            ben.Asleep = true;
            ben.Pose(new TogetherPose { Flags = TogetherFlags.Asleep });
            Run(1f);
            Assert.That(host.AllAsleep);
            Assert.That(ben.AllAsleep);
            // The host has dozed off before the guest looked: the night is not forgotten.
            host.Asleep = false;
            Run(1f);
            Assert.That(ben.TakeNight());
            Assert.That(ben.TakeNight(), Is.False);
        }

        [Test]
        public void ThreePlayingWithCutLinesEndTheSame([Range(1, 8)] int seed)
        {
            var random = new Random(seed);
            state.Store.Add("wood", 40);
            TogetherSession ben = Guest("Ben", 'b', out TableWire one);
            TogetherSession cleo = Guest("Cleo", 'c', out TableWire two);
            TogetherSession[] players = { host, ben, cleo };
            for (int step = 0; step < 400; step++)
            {
                TogetherSession who = players[random.Next(3)];
                if (random.Next(2) == 0)
                {
                    who.State.Me.Bag.Add("wood", who.State.Store.Take("wood"));
                }
                else
                {
                    who.State.Store.Add("wood", who.State.Me.Bag.Take("wood"));
                }
                if (random.Next(60) == 0) one.Cut();
                if (random.Next(60) == 0) two.Cut();
                Run(.1f * random.Next(4));
            }
            Run(20f);
            foreach (TogetherSession guest in new[] { ben, cleo })
            {
                Assert.That(guest.Phase, Is.EqualTo(TogetherPhase.Playing));
                Assert.That(guest.State.Store.Count("wood"), Is.EqualTo(state.Store.Count("wood")), "differs");
            }
            int all = state.Store.Count("wood");
            foreach (TogetherSession player in players) all += player.State.Me.Bag.Count("wood");
            Assert.That(all, Is.GreaterThanOrEqualTo(40), "nothing is lost");
        }

        [Test]
        public void FriendsAreWhereTheySay()
        {
            TogetherSession ben = Guest("Ben", 'b', out _);
            ben.Pose(new TogetherPose { X = 4, Y = 1, Z = 2, Yaw = 90, Held = "axe" });
            Run(1.5f);
            Friend friend = host.Friends[0];
            Assert.That(friend.Name, Is.EqualTo("Ben"));
            Assert.That(friend.Seen);
            Assert.That(friend.X, Is.EqualTo(4f).Within(.01f));
            Assert.That(friend.Held, Is.EqualTo("axe"));
        }

        [Test]
        public void TheRoomEndsWithItsHost()
        {
            TogetherSession ben = Guest("Ben", 'b', out _);
            host.Leave();
            Run(1f);
            Assert.That(ben.Phase, Is.EqualTo(TogetherPhase.Over));
            Assert.That(ben.Why, Is.EqualTo("host left"));
            Assert.That(state.Players.Count, Is.EqualTo(1));
        }
    }
}
