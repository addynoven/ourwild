using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>A day begins at six in the morning, slept or not, and never twice.</summary>
    public sealed class DawnTests
    {
        private static int Run(Dawn dawn, WorldData world, DayClock clock, float seconds)
        {
            int days = 0;
            for (float t = 0f; t < seconds; t += .05f)
            {
                clock.Tick(world, .05f);
                if (dawn.Runs(world.Hour)) days++;
            }
            return days;
        }

        [Test]
        public void WhoSitsUpGetsEachDayOnce()
        {
            var world = new WorldData(5) { Hour = 17.5f };
            var clock = new DayClock { Pace = 10f };
            var dawn = new Dawn();
            Assert.IsFalse(dawn.Runs(world.Hour), "the first look is no new day");
            Assert.AreEqual(0, Run(dawn, world, clock, 120f), "midnight is still the night of that day");
            Assert.AreEqual(1, Run(dawn, world, clock, 10f));
            Assert.AreEqual(2, Run(dawn, world, clock, 480f));
        }

        [Test]
        public void TheTKeyBringsTheDayToo()
        {
            var world = new WorldData(5) { Hour = 23f };
            var clock = new DayClock();
            var dawn = new Dawn();
            dawn.Runs(world.Hour);
            clock.Next(world);
            Assert.AreEqual(1, Run(dawn, world, clock, 6f), "from night to dawn");
            clock.Next(world);
            Assert.AreEqual(0, Run(dawn, world, clock, 6f), "from dawn to noon");
        }

        [Test]
        public void ANightInBedIsOneDay()
        {
            var dawn = new Dawn();
            dawn.Runs(22f);
            Assert.IsTrue(dawn.Sleeps(7f), "slept through six");
            Assert.IsFalse(dawn.Runs(7.01f), "and not again when up");
            Assert.IsTrue(dawn.Sleeps(7f), "round the clock is a day");

            dawn = new Dawn();
            dawn.Runs(5.99f);
            Assert.IsTrue(dawn.Runs(6.01f), "it turns six while the eyes are closing");
            Assert.IsFalse(dawn.Sleeps(7f), "then waking at seven is the same day");

            dawn = new Dawn();
            dawn.Runs(9f);
            Assert.IsFalse(dawn.Sleeps(12f), "a nap");
        }

        [Test]
        public void AnHourSetFromOutsideIsNoDay()
        {
            var dawn = new Dawn();
            dawn.Runs(17f);
            Assert.IsFalse(dawn.Runs(9f));
            Assert.IsFalse(dawn.Runs(8.9f));
        }

        [Test]
        public void AMealLastsItsHoursOverSixInTheMorning()
        {
            var state = new AdventureState();
            state.Numbers["kind.walk"] = .1;
            state.Numbers["kind.walk.hours"] = 6;
            state.Numbers["kind.walk.till"] = state.Clock(4f) + 6;
            Assert.AreEqual(.1f, state.Kind("walk", 5.9f), 1e-5f);
            state.Day++;
            Assert.AreEqual(.1f, state.Kind("walk", 6.1f), 1e-5f, "the new day takes nothing away");
            Assert.AreEqual(0f, state.Kind("walk", 10.1f), 1e-5f);
        }
    }
}
