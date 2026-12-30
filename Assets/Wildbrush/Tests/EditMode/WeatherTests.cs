using NUnit.Framework;
using Wildbrush.Adventure.Play;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The plan of the weather: from the map's seed and the day, the same every time.</summary>
    public sealed class WeatherTests
    {
        private static readonly int[] Seeds = { 7, 77, 1234, -5, 90210 };

        [Test]
        public void TheFirstEveningStaysGoldenAndTheSameDayIsTheSameEveryTime()
        {
            foreach (int seed in Seeds)
            {
                // The first two days: the evening of the first pictures, its night and the fog morning.
                for (int day = 1; day <= 2; day++)
                    for (float hour = 0f; hour < 24f; hour += .25f)
                    {
                        WeatherNow now = WeatherPlan.At(seed, day, hour);
                        Assert.That(now.Rain + now.Clouds + now.Wet, Is.EqualTo(0f), "seed " + seed + " day " + day + " at " + hour);
                    }
                for (int day = 1; day < 40; day++)
                {
                    Spell one = WeatherPlan.Of(seed, day), again = WeatherPlan.Of(seed, day);
                    Assert.That(one.Any, Is.EqualTo(again.Any));
                    Assert.That(one.From, Is.EqualTo(again.From));
                    Assert.That(one.Hours, Is.EqualTo(again.Hours));
                }
            }
        }

        [Test]
        public void AboutEveryFourthDayHasOneSoftRainOftenAtDuskOrNight()
        {
            int rains = 0, late = 0, days = 0;
            foreach (int seed in Seeds)
            {
                int last = 1;
                for (int day = 1; day <= 200; day++, days++)
                {
                    Spell s = WeatherPlan.Of(seed, day);
                    if (!s.Any) continue;
                    rains++;
                    Assert.That(s.Hours, Is.InRange(WeatherPlan.MinHours, WeatherPlan.MaxHours));
                    Assert.That(s.From, Is.InRange(2f, 20f), "between 9 in the morning and 3 at night");
                    Assert.That(day - last, Is.GreaterThan(1), "never two days running, seed " + seed + " day " + day);
                    Assert.That(day - last, Is.LessThan(21), "never three weeks without, seed " + seed + " day " + day);
                    if (s.From >= 10f) late++;
                    last = day;
                }
            }
            Assert.That(rains / (float)days, Is.InRange(.18f, .27f), "about every fourth day");
            Assert.That(late / (float)rains, Is.GreaterThan(.6f), "often at dusk or in the night");
        }

        [Test]
        public void CloudsComeBeforeTheRainAndThingsDryAnHourAfterIt()
        {
            int seed = 77, day = 0;
            for (int d = 3; d < 60 && day == 0; d++)
                if (WeatherPlan.Of(seed, d).Any) day = d;
            Assert.That(day, Is.GreaterThan(0));
            Spell s = WeatherPlan.Of(seed, day);
            WeatherNow At(float since) => since < 24f
                ? WeatherPlan.At(seed, day, (WeatherPlan.Wake + since) % 24f)
                : WeatherPlan.At(seed, day + 1, (WeatherPlan.Wake + since - 24f) % 24f);

            WeatherNow before = At(s.From - .25f), early = At(s.From - 1f), middle = At(s.From + s.Hours * .5f);
            Assert.That(early.Clouds, Is.EqualTo(0f).Within(.001f));
            Assert.That(before.Clouds, Is.GreaterThan(.3f), "clouds come half an hour before");
            Assert.That(before.Rain, Is.EqualTo(0f));
            Assert.That(middle.Rain, Is.EqualTo(1f).Within(.001f));
            Assert.That(middle.Wet, Is.EqualTo(1f).Within(.001f));
            Assert.That(middle.Wind, Is.GreaterThan(0f), "rain leans a little");

            WeatherNow after = At(s.End + .3f), dry = At(s.End + WeatherPlan.DryHours + .05f);
            Assert.That(after.Rain, Is.EqualTo(0f));
            Assert.That(after.Wet, Is.InRange(.5f, .9f), "drying");
            Assert.That(after.Break, Is.GreaterThan(.8f), "the warm break in the clouds");
            Assert.That(dry.Wet, Is.EqualTo(0f));

            // Nothing pops: no value moves much within a minute of the game, over the rain and the day after.
            WeatherNow last = At(0f);
            for (float since = 1f / 60f; since < 47f; since += 1f / 60f)
            {
                WeatherNow now = At(since);
                // Waking is a new day: the night was slept through, and the mist of the morning is there.
                if (since < 24f || since > 24.02f)
                {
                    Assert.That(System.Math.Abs(now.Rain - last.Rain), Is.LessThan(.08f), "rain at " + since);
                    Assert.That(System.Math.Abs(now.Clouds - last.Clouds), Is.LessThan(.08f), "clouds at " + since);
                    Assert.That(System.Math.Abs(now.Wet - last.Wet), Is.LessThan(.12f), "wet at " + since);
                    Assert.That(System.Math.Abs(now.Break - last.Break), Is.LessThan(.1f), "break at " + since);
                }
                last = now;
            }
            Assert.That(WeatherPlan.At(seed, day + 1, 7.5f).Mist, Is.EqualTo(1f).Within(.001f), "thick mist on the morning after");
            Assert.That(WeatherPlan.At(seed, day + 1, 12f).Mist, Is.EqualTo(0f).Within(.001f));
            Assert.That(WeatherPlan.At(seed, day + 2, 7.5f).Mist, Is.EqualTo(0f));
        }

        [Test]
        public void TheMorningSaysItRainedOnlyWhenItDid()
        {
            int said = 0;
            foreach (int seed in Seeds)
                for (int day = 2; day < 120; day++)
                {
                    Morning summer = Mornings.Pick(seed, day, Season.Summer, true), winter = Mornings.Pick(seed, day, Season.Winter, true);
                    Assert.That(winter.Id, Is.Not.EqualTo("rain"), "in winter it snowed");
                    if (summer.Id != "rain") continue;
                    said++;
                    Assert.That(WeatherPlan.RainedBeforeDawn(seed, day), Is.True, "seed " + seed + " day " + day);
                    Spell s = WeatherPlan.Of(seed, day - 1);
                    // It fell between nine in the evening and half past six.
                    Assert.That(s.Any && s.From < 23.5f && s.End > 14f, Is.True);
                    for (int back = 1; back < 7; back++)
                        Assert.That(Mornings.Pick(seed, day - back, Season.Summer, true)?.Id, Is.Not.EqualTo("rain"), "not twice in a week");
                }
            Assert.That(said, Is.GreaterThan(10), "the line is still heard");
        }

        [Test]
        public void HoursCountFromTheMorning()
        {
            Assert.That(WeatherPlan.Since(7f), Is.EqualTo(0f));
            Assert.That(WeatherPlan.Since(17f), Is.EqualTo(10f));
            Assert.That(WeatherPlan.Since(0f), Is.EqualTo(17f));
            Assert.That(WeatherPlan.Since(6.5f), Is.EqualTo(23.5f));
            Assert.That(WeatherPlan.Since(31f), Is.EqualTo(0f));
        }

        [Test]
        public void NowAndThenAWindyHour()
        {
            int windy = 0, days = 0;
            foreach (int seed in Seeds)
                for (int day = 2; day < 60; day++, days++)
                {
                    float most = 0f, hours = 0f;
                    for (float hour = 7f; hour < 31f; hour += .1f)
                    {
                        if (WeatherPlan.Of(seed, day).Any || WeatherPlan.Of(seed, day - 1).Any) continue;
                        float wind = WeatherPlan.At(seed, day, hour % 24f).Wind;
                        most = System.Math.Max(most, wind);
                        if (wind > .5f) hours += .1f;
                    }
                    if (most > .9f) windy++;
                    Assert.That(hours, Is.LessThan(1.1f), "an hour, not a day");
                }
            Assert.That(windy / (float)days, Is.InRange(.08f, .4f));
        }
    }
}
