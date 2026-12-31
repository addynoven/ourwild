using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Game = Wildbrush.Tests.ValleyGames.Game;

namespace Wildbrush.Tests
{
    public sealed class ValleyLeadTests
    {
        internal static readonly string[] Changes = { "left", "cut", "silent", "back", "two together", "all four" };

        internal static UpgradeCard[] Cards() =>
            Book.Cards.Where(c => c.Needs.All(n => !ValleyGames.Items.Contains(n.Item)) && c.After.Length == 0).Take(6).ToArray();

        internal sealed class Books
        {
            public readonly int[] Made = new int[4];
            public readonly HashSet<int> Picked = new HashSet<int>();
            public readonly HashSet<string> Built = new HashSet<string>();
            public int Key;
        }

        /// <summary>One deed of one who plays: gather, build, use the store and the bag.</summary>
        private static void Act(ValleyGames valley, Game who, Random random, Books books, UpgradeCard[] cards)
        {
            if (!who.Playing) return;
            string item = ValleyGames.Items[who.Slot];
            AdventureState state = who.State;
            switch (random.Next(8))
            {
                case 0:
                case 1:
                    books.Made[who.Slot] += state.Me.Bag.Add(item, 1);
                    break;
                case 2:
                    int key = ++books.Key;
                    who.Picked.Add(key);
                    books.Picked.Add(key);
                    break;
                case 3:
                case 4:
                    int stored = state.Store.Add(item, state.Me.Bag.Count(item) > 0 ? 1 : 0);
                    state.Me.Bag.Take(item, stored);
                    break;
                case 5:
                    if (state.Store.Count(item) > 0 && state.Me.Bag.Room(item) > 0) state.Me.Bag.Add(item, state.Store.Take(item, 1));
                    break;
                case 6:
                    if (random.Next(20) != 0) break;
                    UpgradeCard card = cards[random.Next(cards.Length)];
                    if (state.Build(state.Me, card)) books.Built.Add(card.Id);
                    break;
            }
        }

        internal static void Play(ValleyGames valley, float seconds, Random random, Books books, UpgradeCard[] cards)
        {
            for (float t = 0; t < seconds; t += .2f)
            {
                Act(valley, valley.Players[random.Next(4)], random, books, cards);
                valley.Run(.2f);
            }
        }

        internal static void Change(ValleyGames valley, Random random, Books books, UpgradeCard[] cards, int what)
        {
            Game lead = valley.Leader ?? valley.Players[random.Next(4)];
            Game other = valley.Players[(lead.Slot + 1 + random.Next(3)) % 4];
            switch (what)
            {
                case 0:
                    lead.Session?.Leave();
                    break;
                case 1:
                    lead.Cut();
                    break;
                case 2:
                    lead.Silent = true;
                    Play(valley, 1.5f + (float)random.NextDouble() * 2f, random, books, cards);
                    lead.Silent = false;
                    break;
                case 3:
                    foreach (Game game in valley.Players)
                        if (game.Session == null || game.Session.Phase == TogetherPhase.Over) valley.Enter(game);
                    break;
                case 4:
                    if (random.Next(2) == 0) lead.Cut();
                    else lead.Session?.Leave();
                    if (random.Next(2) == 0) other.Cut();
                    else other.Session?.Leave();
                    break;
                default:
                    if (random.Next(2) == 0)
                        foreach (Game game in valley.Players) game.Cut();
                    else
                    {
                        foreach (Game game in valley.Players) game.Session?.Leave();
                        valley.Run(4f);
                        // Some come back one after another, into an empty valley first.
                        foreach (Game game in valley.Players.OrderBy(_ => random.Next()))
                        {
                            valley.Enter(game);
                            valley.Run(.3f + (float)random.NextDouble());
                        }
                    }
                    break;
            }
        }

        internal static void Check(ValleyGames valley, Books books, UpgradeCard[] cards, string when)
        {
            valley.Settle();
            valley.AssertSame(when);
            AdventureState state = valley.Players[0].State;
            for (int i = 0; i < 4; i++)
            {
                string item = ValleyGames.Items[i];
                int there = state.Store.Count(item) + valley.Players[i].State.Me.Bag.Count(item);
                Assert.That(there, Is.EqualTo(books.Made[i]), when + ": " + item + " in " + valley.Players[i].Name + "'s bag and the store");
                Game lead = valley.Leader;
                var kept = new Bag(12);
                TogetherBags.Unpack(lead.Session.Bags.Of(i.ToString()), kept);
                if (lead.Slot != i)
                    Assert.That(kept.Count(item), Is.EqualTo(valley.Players[i].State.Me.Bag.Count(item)), when + ": the leader's copy of " + item);
            }
            Assert.That(valley.Players[0].Picked, Is.SupersetOf(books.Picked), when + ": nothing gathered is gone");
            Assert.That(state.Built, Is.SupersetOf(books.Built), when + ": nothing built is gone");
        }

        [Test]
        public void ThreeHundredChangesOfTheLead([Values(1, 2, 3, 4, 5, 6)] int seed)
        {
            var random = new Random(seed);
            UpgradeCard[] cards = Cards();
            var books = new Books();
            var watch = Stopwatch.StartNew();
            using var valley = new ValleyGames(state =>
            {
                foreach (UpgradeCard card in cards)
                {
                    if (card.Behind != null) state.Known.Add(card.Behind);
                    foreach (Need need in card.Needs) TogetherRules.PutInStore(state.Store, need.Item, need.Count * 3);
                }
            });
            var counts = new int[Changes.Length];
            int first = valley.Table.TurnOf(valley.Code);
            for (int round = 1; round <= 100; round++)
            {
                int what = random.Next(Changes.Length);
                counts[what]++;
                string when = "seed " + seed + ", change " + round + " (" + Changes[what] + ")";
                Play(valley, .4f + (float)random.NextDouble() * 2f, random, books, cards);
                Change(valley, random, books, cards, what);
                Play(valley, .2f + (float)random.NextDouble() * 3f, random, books, cards);
                Check(valley, books, cards, when);
            }
            Check(valley, books, cards, "seed " + seed + ", the end");
            TestContext.Progress.WriteLine("seed " + seed);
            File.AppendAllText(Path.Combine(Path.GetDirectoryName(valley.Root), "valley-random.log"),
                "seed " + seed + ": " + string.Join(", ", counts.Select((n, i) => n + " " + Changes[i])) + "; turns " + (valley.Table.TurnOf(valley.Code) - first)
                + ", made " + books.Made.Sum() + ", picked " + books.Picked.Count + ", built " + books.Built.Count + ", " + watch.ElapsedMilliseconds + " ms\n");
        }

        [Test]
        public void TheLeadIsTakenInOneUpdate()
        {
            using var valley = new ValleyGames(state =>
            {
                // A long played adventure.
                state.Day = 200;
                foreach (UpgradeCard card in Book.Cards) state.Built.Add(card.Id);
                for (int i = 0; i < 300; i++) state.Known.Add("known_" + i);
                for (int i = 0; i < 300; i++) state.Found.Add(new Entry { Id = "found_" + i, Day = i, Count = i + 1 });
                for (int i = 0; i < 600; i++) state.Numbers["number." + i] = i;
                state.Store.Places = 200;
                for (int i = 0; i < 200; i++) state.Store.Add(ValleyGames.Items[i % 4], 20);
            });
            var times = new List<double>();
            for (int i = 0; i < 40; i++)
            {
                Game lead = valley.Leader;
                lead.Cut();
                Game next = null;
                // The server has moved the lead already: the next update of its game takes it.
                next = valley.Players[valley.Table.LeadOf(valley.Code)];
                next.State.Me.Bag.Add(ValleyGames.Items[next.Slot], 1);
                Assert.That(next.Session.IsHost, Is.False);
                var watch = Stopwatch.StartNew();
                next.Session.Update(ValleyGames.Step);
                watch.Stop();
                Assert.That(next.Session.IsHost, "in one update");
                times.Add(watch.Elapsed.TotalMilliseconds);
                valley.Run(3f);
            }
            times.Sort();
            File.AppendAllText(Path.Combine(Path.GetDirectoryName(valley.Root), "valley-random.log"),
                "taking the lead: median " + times[20].ToString("0.00") + " ms, worst " + times[39].ToString("0.00") + " ms of 40\n");
            Assert.That(times[20], Is.LessThan(8.0));
        }

        [Test]
        public void ASilentLeaderIsReplacedAndLosesNothing()
        {
            using var valley = new ValleyGames();
            Game ana = valley.Players[0];
            Assert.That(valley.Leader, Is.SameAs(ana));
            ana.State.Store.Add("resin", 3);
            ana.Silent = true;
            valley.Run(2f);
            Assert.That(valley.Table.LeadOf(valley.Code), Is.Not.EqualTo(0));
            ana.Silent = false;
            valley.Run(3f);
            valley.AssertSame("after the silence");
            Assert.That(ana.State.Store.Count("resin"), Is.EqualTo(3), "what nobody had heard of");
            Assert.That(ana.Session.IsHost, Is.False);
        }

        // ---- every way saving can break off ----

        private static void Gathered(ValleyGames valley, int count)
        {
            valley.Leader.State.Store.Add("resin", count);
            valley.Run(1f);
        }

        private static void All(ValleyGames valley, Action<Game> what)
        {
            foreach (Game game in valley.Players) what(game);
        }

        private static int Again(ValleyGames valley)
        {
            foreach (Game game in valley.Players) game.Session = null;
            valley.Enter(valley.Players[0]);
            valley.Run(3f);
            Assert.That(valley.Players[0].Playing, valley.Players[0].Session.Phase + " " + valley.Players[0].Session.Why);
            return valley.Players[0].State.Store.Count("resin");
        }

        [Test]
        public void ClosedByAllAtOnce()
        {
            using var valley = new ValleyGames();
            Gathered(valley, 4);
            All(valley, g => g.Session.Leave());
            valley.Run(4f);
            All(valley, g => Assert.That(g.Session.Phase, Is.EqualTo(TogetherPhase.Over)));
            Assert.That(Again(valley), Is.EqualTo(4));
        }

        [Test]
        public void NoLineAtAllAndTheCopyIsOffered()
        {
            using var valley = new ValleyGames();
            Gathered(valley, 4);
            valley.Run(21f); // everybody has its own copy
            All(valley, g => g.Cut());
            All(valley, g => g.Session.Dispose());
            Assert.That(Again(valley), Is.EqualTo(4));
        }

        [Test]
        public void TheServerRefusesEverySave()
        {
            using var valley = new ValleyGames();
            valley.Table.Saving = false;
            Gathered(valley, 4);
            All(valley, g => g.Session.Leave());
            valley.Run(4f);
            All(valley, g => Assert.That(g.Session.Phase, Is.EqualTo(TogetherPhase.Over), "left all the same"));
            valley.Table.Saving = true;
            Assert.That(Again(valley), Is.EqualTo(4), "from the copy on disk");
        }

        [Test]
        public void ACrashBetweenTwoWritesLeavesAValleyThatOpens([Values] bool halfBeside)
        {
            using var valley = new ValleyGames();
            Gathered(valley, 4);
            valley.Run(21f);
            string copy = Path.Combine(valley.Players[0].Files.Folder(valley.Code), "state.bin");
            byte[] whole = File.ReadAllBytes(copy);
            byte[] half = whole.Take(whole.Length / 2).ToArray();
            if (halfBeside) File.WriteAllBytes(copy + ".new", half);
            else
            {
                File.WriteAllBytes(copy + ".new", whole);
                File.WriteAllBytes(copy, half);
            }
            All(valley, g => g.Cut());
            All(valley, g => g.Session.Dispose());
            Assert.That(Again(valley), Is.EqualTo(4));
        }

        [Test]
        public void ALoneReturnDoesNotWriteOverWhatOthersPlayed()
        {
            UpgradeCard card = Cards()[0];
            using var valley = new ValleyGames(state =>
            {
                if (card.Behind != null) state.Known.Add(card.Behind);
                foreach (Need need in card.Needs) TogetherRules.PutInStore(state.Store, need.Item, need.Count * 3);
            });
            Game ana = valley.Players[0], ben = valley.Players[1], cleo = valley.Players[2];
            foreach (Game game in new[] { ben, cleo, valley.Players[3] }) game.Session.Leave();
            valley.Run(4f);
            // A bed ripe for the others to harvest.
            ana.Craft.BedAt("bed3").Sow(Garden.Seeds[0]);
            ana.Craft.BedAt("bed3").Grown = 1f;
            valley.Run(25f);
            // Ana alone loses the line and plays on.
            ana.Cut();
            ana.State.Store.Add("resin", 3);
            ana.Picked.Add(1);
            ana.Craft.BedAt("bed2").Sow(Garden.Seeds[1]);
            ana.Craft.FireAt("fire2").Feed();
            valley.Enter(ben);
            valley.Run(3f);
            valley.Enter(cleo);
            valley.Run(3f);
            Assert.That(ben.State.Build(ben.State.Me, card));
            ben.State.Store.Add("reed", 2);
            ben.Picked.Add(2);
            ben.Craft.BedAt("bed1").Sow(Garden.Seeds[0]);
            foreach (Need crop in ben.Craft.BedAt("bed3").Harvest(0, 1)) ben.State.Store.Add(crop.Item, crop.Count);
            cleo.Picked.Add(3);
            cleo.Craft.FireAt("fire1").Feed();
            valley.Run(2f);
            ben.Session.Leave();
            cleo.Session.Leave();
            valley.Run(4f);
            valley.Run(20f); // Ana's line is back
            Assert.That(valley.Table.LeadOf(valley.Code), Is.EqualTo(0), "alone");
            Assert.That(ana.Playing, ana.Session.Phase + " " + ana.Session.Why);
            foreach (Game game in new[] { ben, cleo, valley.Players[3] }) valley.Enter(game);
            valley.Run(5f);
            valley.AssertSame("Ana is back");
            foreach (Game game in valley.Players)
            {
                Assert.That(game.State.Built, Does.Contain(card.Id), game.Name);
                Assert.That(game.State.Store.Count("reed"), Is.EqualTo(2), game.Name);
                Assert.That(game.State.Store.Count("resin"), Is.EqualTo(3), game.Name);
                Assert.That(game.Picked, Is.SupersetOf(new[] { 1, 2, 3 }), game.Name);
                Assert.That(game.Craft.BedAt("bed3").Seed, Is.Null, game.Name + ": harvested");
                Assert.That(game.State.Store.Count(Garden.Crop(Garden.Seeds[0])), Is.EqualTo(3), game.Name);
                Assert.That(game.Craft.BedAt("bed1").Seed, Is.EqualTo(Garden.Seeds[0]), game.Name);
                Assert.That(game.Craft.BedAt("bed2").Seed, Is.EqualTo(Garden.Seeds[1]), game.Name);
                Assert.That(game.Craft.FireAt("fire1").Burning && game.Craft.FireAt("fire2").Burning, game.Name);
            }
        }

        /// <summary>Ana plays without a line and closes the game; the others play on or stay in.</summary>
        [Test]
        public void PlayedWithoutALineThenClosedComesInOnce([Values] bool othersStay, [Values] bool diesInTheMiddle)
        {
            UpgradeCard card = Cards()[0];
            using var valley = new ValleyGames(state =>
            {
                if (card.Behind != null) state.Known.Add(card.Behind);
                foreach (Need need in card.Needs) TogetherRules.PutInStore(state.Store, need.Item, need.Count * 3);
            });
            Game ana = valley.Players[0], ben = valley.Players[1];
            foreach (Game game in new[] { ben, valley.Players[2], valley.Players[3] }) game.Session.Leave();
            valley.Run(25f);
            ana.Cut();
            var gone = ana.Session;
            // The line stays away while she plays on.
            ana.Offline(() =>
            {
                ana.State.Store.Add("resin", 3);
                ana.State.Me.Bag.Add("resin", 2);
                Assert.That(ana.State.Build(ana.State.Me, card));
                ana.Picked.Add(1);
                ana.Craft.BedAt("bed1").Sow(Garden.Seeds[1]);
                ana.Craft.FireAt("fire1").Feed();
            }, 25f);
            // Closed, the line still gone.
            gone.Dispose();
            ana.Session = null;
            string file = Path.Combine(ana.Files.Folder(valley.Code), "offline.bin");
            Assert.That(File.Exists(file), "kept on disk");
            byte[] kept = File.ReadAllBytes(file);
            valley.Enter(ben);
            valley.Run(3f);
            ben.State.Store.Add("reed", 2);
            ben.Picked.Add(2);
            valley.Run(2f);
            if (!othersStay) ben.Session.Leave();
            valley.Run(4f);
            valley.Enter(ana);
            valley.Run(diesInTheMiddle ? 3f : 45f);
            if (diesInTheMiddle)
            {
                // Dead right after its things went in, or before: the file is still there.
                ana.Cut();
                ana.Session = null;
                File.WriteAllBytes(file, kept);
                valley.Run(5f);
                valley.Enter(ana);
                valley.Run(45f);
            }
            if (!othersStay) valley.Enter(ben);
            valley.Run(3f);
            // What was sown and picked is taken again by the others: a second time must not bring it back.
            ben.Craft.BedAt("bed1").Seed = null;
            valley.Run(1f);
            foreach (Game game in new[] { valley.Players[2], valley.Players[3] }) valley.Enter(game);
            valley.Run(5f);
            valley.AssertSame("after");
            foreach (Game game in valley.Players)
            {
                Assert.That(game.State.Store.Count("resin"), Is.EqualTo(3), game.Name);
                Assert.That(game.State.Store.Count("reed"), Is.EqualTo(2), game.Name);
                Assert.That(game.State.Built, Does.Contain(card.Id), game.Name);
                Assert.That(game.Picked, Is.SupersetOf(new[] { 1, 2 }), game.Name);
                Assert.That(game.Craft.BedAt("bed1").Seed, Is.Null, game.Name);
                Assert.That(game.Craft.FireAt("fire1").Fuel, Is.EqualTo(Fire.HoursPerWood).Within(.01f), game.Name);
            }
            Assert.That(ana.State.Me.Bag.Count("resin"), Is.EqualTo(2));
            Assert.That(File.Exists(file), Is.False, "deleted when through");
        }

        /// <summary>The same for one who was a guest, while the leader plays on.</summary>
        [Test]
        public void AGuestsPlayWithoutALineOutlivesTheGame()
        {
            using var valley = new ValleyGames();
            Game ana = valley.Players[0], ben = valley.Players[1];
            ben.Cut();
            var gone = ben.Session;
            ben.Offline(() =>
            {
                ben.State.Store.Add("reed", 2);
                ben.Picked.Add(7);
                ben.Craft.FireAt("fire1").Feed();
            }, 25f);
            gone.Dispose();
            ben.Session = null;
            ana.State.Store.Add("resin", 1);
            valley.Run(3f);
            valley.Enter(ben);
            valley.Run(45f);
            valley.AssertSame("Ben is back");
            Assert.That(ana.State.Store.Count("reed"), Is.EqualTo(2));
            Assert.That(ana.State.Store.Count("resin"), Is.EqualTo(1));
            Assert.That(ana.Picked, Does.Contain(7));
            Assert.That(ana.Craft.FireAt("fire1").Fuel, Is.EqualTo(Fire.HoursPerWood).Within(.01f));
            Assert.That(File.Exists(Path.Combine(ben.Files.Folder(valley.Code), "offline.bin")), Is.False);
        }

        /// <summary>A killed game says nothing more; what it carried is with who leads after it.</summary>
        [Test]
        public void ALeadersBagOutlivesItsGame()
        {
            using var valley = new ValleyGames();
            Game ana = valley.Players[0];
            ana.State.Me.Bag.Add("resin", 4);
            valley.Run(3f);
            ana.Cut();
            ana.Session = null;
            valley.Run(5f);
            valley.Enter(ana);
            valley.Run(20f);
            Assert.That(ana.State.Me.Bag.Count("resin"), Is.EqualTo(4));
        }

        [Test]
        public void TheOwnAdventureIsNotTouched()
        {
            string own = ValleyGames.Scratch() + ".wild";
            File.WriteAllText(own, "mine");
            try
            {
                using var valley = new ValleyGames();
                Gathered(valley, 2);
                All(valley, g => g.Session.Leave());
                valley.Run(4f);
                Assert.That(File.ReadAllText(own), Is.EqualTo("mine"));
                foreach (string file in Directory.GetFiles(valley.Root, "*", SearchOption.AllDirectories))
                    Assert.That(file, Does.Not.EndWith("adventure.wild"));
            }
            finally { File.Delete(own); }
        }
    }
}
