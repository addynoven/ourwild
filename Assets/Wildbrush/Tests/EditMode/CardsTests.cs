using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class CardsTests
    {
        private static CardProgress Reread(CardProgress from)
        {
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes)) from.Write(to);
            var back = new CardProgress();
            back.Read(new BinaryReader(new MemoryStream(bytes.ToArray())));
            return back;
        }

        [Test]
        public void ACardTakesWhatOneHasAndBuildsWhenAllIsThere()
        {
            var book = new CardBook();
            MakerCard card = book.Add("Bridge", 0, 0);
            CardBook.Want(card.Steps[0], "wood", 3);
            CardBook.Want(card.Steps[0], "rope", 2);
            var progress = new CardProgress();
            var bag = new Bag(12);
            bag.Add("wood", 5);
            bag.Add("rope", 1);
            Assert.AreEqual(4, progress.Give(card, bag));
            Assert.AreEqual(2, bag.Count("wood"), "only what is asked for is taken");
            Assert.AreEqual((4, 5), progress.Count(book, card));
            Assert.IsFalse(progress.TryBuild(book, card));
            progress = Reread(progress);
            bag.Add("rope", 4);
            Assert.AreEqual(1, progress.Give(card, bag));
            Assert.IsTrue(progress.TryBuild(book, card));
            Assert.IsTrue(Reread(progress).Done(card));
            Assert.AreEqual(0, progress.Give(card, bag));
        }

        [Test]
        public void TheCampGrowsAndTheHutStandsWhereTheTentStood()
        {
            var book = new CardBook();
            Assert.IsTrue(CardExamples.Put(book, CardExample.Camp, 10f, 20f, 90f));
            MakerCard camp = book.Cards.Single();
            var progress = new CardProgress();
            var bag = new Bag(30);
            foreach (CardStep step in camp.Steps)
            {
                foreach (Need need in step.Needs) bag.Add(need.Item, need.Count);
                progress.Give(camp, bag);
                Assert.IsTrue(progress.TryBuild(book, camp));
            }
            CollectionAssert.AreEqual(new[] { "campfire", "hut" }, progress.Standing(camp).Select(s => s.Thing).ToArray());
        }

        [Test]
        public void EveryExampleCanBeFinishedFromWhatItLetsLie()
        {
            foreach (CardExample example in (CardExample[])Enum.GetValues(typeof(CardExample)))
            {
                var book = new CardBook();
                Assert.IsTrue(CardExamples.Put(book, example, 0f, 0f, 0f));
                foreach (CardStep step in book.Cards.Single().Steps)
                    Assert.IsNotNull(CardThings.Of(step.Thing), step.Thing);
                foreach (var asked in book.Cards.Single().Steps.SelectMany(s => s.Needs).GroupBy(n => n.Item))
                    Assert.GreaterOrEqual(book.Finds.Where(f => f.Item == asked.Key).Sum(f => f.Count), asked.Sum(n => n.Count), example + " " + asked.Key);
            }
        }

        [Test]
        public void ACardMayWaitForAnotherButNeverInARing()
        {
            var book = new CardBook();
            MakerCard first = book.Add("First", 0, 0), second = book.Add("Second", 5, 0);
            Assert.IsTrue(book.MayAfter(second, first.Id));
            second.Steps[0].After = first.Id;
            Assert.IsFalse(book.MayAfter(first, second.Id));
            var progress = new CardProgress();
            Assert.AreSame(first, progress.WaitsFor(book, second));
            Assert.IsFalse(progress.TryBuild(book, second));
            Assert.IsTrue(progress.TryBuild(book, first));
            Assert.IsTrue(progress.TryBuild(book, second));
            book.Remove(first);
            Assert.AreEqual(0, second.Steps[0].After);
        }

        [Test]
        public void TheWorldKeepsCardsAndFindsAndNoMoreThanForty()
        {
            var world = new WorldData(7, WorldData.BigSize);
            var book = new CardBook();
            for (int i = 0; i < CardBook.MostCards; i++) Assert.IsNotNull(book.Add("Post " + i, i, -i));
            Assert.IsNull(book.Add("One too many", 0, 0));
            book.Drop("wood", 3, 2, 4f, 5f);
            book.Put(world);
            CardBook back = CardBook.Of(world);
            Assert.AreEqual(CardBook.MostCards, back.Cards.Count);
            Assert.AreEqual("Post 3", back.Cards[3].Name);
            Assert.AreEqual("campfire", back.Cards[3].Steps[0].Thing);
            Assert.AreEqual(("wood", 3, 2), (back.Finds[0].Item, back.Finds[0].Count, back.Finds[0].Days));
            new CardBook().Put(world);
            Assert.IsFalse(world.Blocks.ContainsKey(CardBook.Block));
        }

        [Test]
        public void APaintedWorldFindsItsCardsAgainThoughItsFileKeepsNoBlocks()
        {
            string folder = Path.Combine(Path.GetTempPath(), "wildbrush-cards-" + Guid.NewGuid().ToString("N"));
            try
            {
                var painted = new WorldData(7);
                var book = new CardBook();
                book.Add("By the water", 1, 2);
                Assert.IsTrue(CardShelf.Save(book, painted, folder));
                string file = Path.Combine(folder, "world.wild");
                WorldStore.Save(painted, file);
                CardBook back = CardShelf.Load(WorldStore.Load(file), folder);
                Assert.AreEqual("By the water", back.Cards.Single().Name);
                back.Remove(back.Cards[0]);
                CardShelf.Save(back, painted, folder);
                Assert.AreEqual(0, CardShelf.Load(new WorldData(7), folder).Cards.Count);
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }
        }

        [Test]
        public void UnknownThingsAndBrokenBlocksNeverBreakAWorld()
        {
            var book = new CardBook();
            MakerCard card = book.Add("Odd", 0, 0);
            card.Steps[0].Thing = "spaceship";
            CardBook.Want(card.Steps[0], "moon_cheese", 4);
            CardBook.Want(card.Steps[0], "wood", 1);
            byte[] block = book.Write();
            MakerCard back = CardBook.Read(block).Cards.Single();
            Assert.IsNull(CardThings.Of(back.Steps[0].Thing));
            Assert.AreEqual((0, 1), new CardProgress().Count(book, back), "an unknown thing is not asked for");
            for (int cut = 0; cut < block.Length; cut++) Assert.DoesNotThrow(() => CardBook.Read(block.Take(cut).ToArray()));
            var newer = CardBook.Read(new byte[] { 200, 1, 2, 3 });
            var world = new WorldData(7, WorldData.BigSize);
            world.Blocks[CardBook.Block] = new byte[] { 200 };
            newer.Put(world);
            Assert.IsTrue(newer.Foreign);
            Assert.AreEqual(new byte[] { 200 }, world.Blocks[CardBook.Block], "a newer block is left alone");
        }

        [Test]
        public void AFindComesBackAfterItsDaysOrNever()
        {
            var book = new CardBook();
            CardFind often = book.Drop("wood", 2, 2, 0, 0), once = book.Drop("glass", 1, 0, 1, 1);
            var progress = new CardProgress();
            progress.Take(often, 3);
            progress.Take(once, 3);
            progress = Reread(progress);
            Assert.IsFalse(progress.Lies(often, 4));
            Assert.IsTrue(progress.Lies(often, 5));
            Assert.IsFalse(progress.Lies(once, 99));
        }
    }
}
