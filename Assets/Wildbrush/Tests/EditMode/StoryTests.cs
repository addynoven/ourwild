using System;
using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class StoryTests
    {
        [Test]
        public void EveryLetterIsThereAndShort()
        {
            Assert.AreEqual(34, Letters.All.Count);
            int names = 0;
            foreach (Letter letter in Letters.All)
            {
                string[] words = letter.Text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                Assert.That(words.Length, Is.InRange(40, 90), letter.Id);
                Assert.IsFalse((letter.Title + letter.Text).Contains("!"), letter.Id);
                if (letter.Text.Contains("Ida")) names++;
            }
            Assert.AreEqual(1, names);
            for (int i = 1; i <= Letters.Last; i++) Assert.AreEqual(Letters.Numbered(i), Letters.Of(Letters.Numbered(i)).Id);
            foreach (string room in new[] { "kitchen", "workshop", "reading", "pier", "greenhouse", "bedroom", "forge", "glasshouse", "stars" })
                Assert.AreNotEqual("A faded note", Letters.Of("plan_" + room).Title, room);
            Assert.AreEqual("A faded note", Letters.Of("letter_99").Title);
        }

        [Test]
        public void AFoundLetterNeverRepeatsALetterOfTheDays()
        {
            var days = new HashSet<string>();
            for (int i = 1; i <= Letters.Last; i++) days.Add(Letters.Of(Letters.Numbered(i)).Text);
            // As many as a map can hold.
            for (int i = 1; i <= 10; i++)
            {
                Letter found = Letters.Of(Letters.Found(Letters.Numbered(i)));
                Assert.AreNotEqual("A faded note", found.Title, found.Id);
                Assert.IsTrue(days.Add(found.Text), found.Id);
            }
            Assert.AreEqual("plan_kitchen", Letters.Found("plan_kitchen"));
        }

        [Test]
        public void TheFirstEveningSaysEachLineOnceAndSkipsWhatIsDone()
        {
            var said = new HashSet<string>();
            var facts = new EveningFacts { Day = 1, Hour = 17.5f };
            Assert.AreEqual("walk", FirstEvening.Due(facts, said.Contains));
            said.Add("walk");
            Assert.IsNull(FirstEvening.Due(facts, said.Contains));
            // Straight to the berries, without the note or a fire.
            facts.Walked = 40f;
            facts.Berries = 6;
            var order = new List<string>();
            for (string due; (due = FirstEvening.Due(facts, said.Contains)) != null; said.Add(due)) order.Add(due);
            CollectionAssert.DoesNotContain(order, "berries");
            CollectionAssert.Contains(order, "rod");
            Assert.IsNotNull(FirstEvening.Words("rod"));
            facts.Kitchen = true;
            facts.Hour = 22f;
            said.Clear();
            Assert.IsNull(FirstEvening.Due(facts, said.Contains));
        }

        [Test]
        public void TheSecondMorningIsFogAndAMorningIsTheSameEveryTime()
        {
            Assert.IsNull(Mornings.Pick(7, 1, Season.Summer, false));
            Assert.AreEqual("fog", Mornings.Pick(7, 2, Season.Winter, false).Id);
            Assert.AreEqual("snow", Mornings.Pick(7, 5, Season.Winter, false).Id);
            Assert.AreNotEqual("snow", Mornings.Pick(7, 6, Season.Winter, true).Id);
            Assert.AreSame(Mornings.Pick(7, 9, Season.Autumn, false), Mornings.Pick(7, 9, Season.Autumn, false));
            Assert.AreEqual(20, Mornings.All.Count);
            var seen = new HashSet<string>();
            for (int day = 3; day < 10; day++)
            {
                Morning one = Mornings.Pick(7, day, Season.Summer, false);
                Assert.IsTrue(one.Only == null || one.Only == Season.Summer, one.Id);
                Assert.IsTrue(seen.Add(one.Id), one.Id);
            }
        }

        [Test]
        public void NoEveningLineComesTwiceInAWeek()
        {
            for (int day = 1; day < 30; day++)
                for (int later = 1; later < 7; later++)
                    Assert.AreNotEqual(Evenings.Line(-3, day), Evenings.Line(-3, day + later));
        }

        [Test]
        public void TheLastLetterWaitsForTheFinishedCabin()
        {
            var state = new AdventureState();
            Assert.AreEqual("letter_01", Tale.Waiting(state));
            state.Known.Add("letter_01");
            Assert.IsNull(Tale.Waiting(state));
            state.Day = 3;
            Assert.AreEqual("letter_02", Tale.Waiting(state));
            foreach (string room in new[] { "kitchen", "workshop", "reading", "pier", "greenhouse", "bedroom" }) state.Built.Add(room + "_3");
            Assert.IsFalse(Tale.Finished(state));
            state.Known.Add("radio");
            Assert.IsTrue(Tale.Finished(state));
            Assert.AreEqual("letter_15", Tale.Waiting(state));
            state.Known.Add("letter_15");
            Assert.AreEqual("letter_02", Tale.Waiting(state));
        }
    }
}
