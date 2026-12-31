using System.Collections.Generic;
using System.Diagnostics;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>The time that passed while nobody was in a shared valley.</summary>
    public sealed class TimeAwayTests
    {
        private const float Hour = TimeAway.SecondsPerHour;

        [TestCase(12f, 0f, 0f, 0, 12f)]
        [TestCase(12f, 300f, 1f, 0, 13f)]
        [TestCase(12f, 71f * Hour, 71f, 3, 11f)]
        [TestCase(12f, 72f * Hour, 72f, 3, 12f)]
        [TestCase(12f, 168f * Hour, 72f, 3, 12f, Description = "a week is three days")]
        [TestCase(12f, -50f, 0f, 0, 12f, Description = "a clock set wrong")]
        public void SoMuchPasses(float from, float seconds, float hours, int dawns, float hour)
        {
            TimeAway away = TimeAway.Of(from, seconds);
            Assert.AreEqual(hours, away.Hours, 1e-3f);
            Assert.AreEqual(dawns, away.Dawns);
            Assert.AreEqual(hour, away.Hour, 1e-3f);
        }

        [Test]
        public void FiveMinutesAreOneHourAndAcrossMidnightIsStillTheSameDay()
        {
            TimeAway away = TimeAway.Of(23.5f, 5f * 60f);
            Assert.AreEqual(0.5f, away.Hour, 1e-3f);
            Assert.AreEqual(0, away.Dawns, "the day turns at six");
            Assert.AreEqual(1, TimeAway.Of(5.5f, Hour).Dawns);
            Assert.AreEqual(0, TimeAway.Of(6f, 23f * Hour).Dawns, "who stood at six has had that morning");
            Assert.AreEqual(1, TimeAway.Of(6f, 24f * Hour).Dawns);
        }

        [Test]
        public void TwiceInARowIsAsOnce()
        {
            TimeAway first = TimeAway.Of(20f, 15f * Hour), second = TimeAway.Of(first.Hour, 15f * Hour), once = TimeAway.Of(20f, 30f * Hour);
            Assert.AreEqual(once.Dawns, first.Dawns + second.Dawns);
            Assert.AreEqual(once.Hour, second.Hour, 1e-3f);
        }

        [Test]
        public void FiresBurnDownBedsGrowAsWateredAndTheHoursAreNotCountedTwice()
        {
            var data = new CraftData { Hour = 12f, Day = 1 };
            data.FireAt("a").Feed();
            data.BedAt("b").Sow("seed_carrot");
            TimeAway away = TimeAway.Of(12f, 72f * Hour);
            data.Away(away.Hour, away.Hours, away.Dawns, 1 + away.Dawns, false);
            Assert.IsFalse(data.FireAt("a").Burning);
            Assert.IsFalse(data.FireAt("a").Embers);
            Assert.IsTrue(data.BedAt("b").Ripe, "three watered nights");
            Assert.IsTrue(data.BedAt("b").Empty == false, "nothing is lost");
            Assert.AreEqual(4, data.Day);
            Assert.AreEqual(0f, data.Pass(away.Hour), 1e-3f);
        }

        [Test]
        public void AShortWhileOnlyTakesAnHourOfWood()
        {
            var data = new CraftData { Hour = 23.5f, Day = 2 };
            data.FireAt("a").Feed();
            data.BedAt("b").Sow("seed_carrot");
            data.Away(.5f, 1f, 0, 2, false);
            Assert.AreEqual(Fire.HoursPerWood - 1f, data.FireAt("a").Fuel, 1e-3f);
            Assert.AreEqual(0f, data.BedAt("b").Grown);
            data.Away(1.5f, 1f, 0, 2, false);
            Assert.AreEqual(Fire.HoursPerWood - 2f, data.FireAt("a").Fuel, 1e-3f);
        }

        [Test]
        public void DaysAwayAreNoSleptNight()
        {
            var state = AdventureState.Begin("a");
            state.Known.Add("goal_cook");
            state.Day = 4;
            state.Numbers[AdventureState.DaysAway] = 3;
            Assert.IsFalse(Goals.Reach(state).Exists(g => g.Id == "sleep"));
            state.Day = 5;
            Assert.IsTrue(Goals.Reach(state).Exists(g => g.Id == "sleep"), "one night was slept");
        }

        [Test]
        public void AFullLateGameTakesNoTimeToSpeakOf()
        {
            var data = new CraftData { Hour = 12f, Day = 100 };
            var picks = new Picks();
            for (int i = 0; i < 200; i++)
            {
                data.FireAt("f" + i).Feed();
                data.BedAt("b" + i).Sow("seed_tomato");
            }
            for (int key = 0; key < 60000; key++) picks.Take(key, 99);
            var watch = Stopwatch.StartNew();
            data.Away(12f, 72f, 3, 103, true);
            picks.Tidy(103);
            watch.Stop();
            Assert.Less(watch.ElapsedMilliseconds, 50);
            var left = new List<int>();
            picks.Each((key, day, used) => left.Add(key));
            Assert.Less(left.Count, 60000, "what is due is back");
        }
    }
}
