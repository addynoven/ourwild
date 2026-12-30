using System;
using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    /// <summary>The look on foot: four moods that glide into each other, and a look.json that can set every number.</summary>
    public sealed class LookTests
    {
        private static float[] At(float hour)
        {
            var shares = new float[Look.Moods.Length];
            Look.Weights(hour, shares);
            return shares;
        }

        [TestCase(6.6f, Look.Morning)]
        [TestCase(12f, Look.Day)]
        [TestCase(18f, Look.Evening)]
        [TestCase(23f, Look.Night)]
        [TestCase(2f, Look.Night)]
        public void EachHourHasItsMood(float hour, int mood)
        {
            float[] shares = At(hour);
            Assert.That(shares[mood], Is.EqualTo(1f).Within(.001f), "at " + hour);
        }

        [Test]
        public void TheMoodsGlideAndNeverJump()
        {
            float[] before = At(0f);
            for (int i = 1; i <= 24 * 60; i++)
            {
                // The last step goes round midnight.
                float[] now = At(i / 60f);
                float sum = 0f;
                for (int m = 0; m < now.Length; m++)
                {
                    sum += now[m];
                    Assert.That(now[m], Is.InRange(0f, 1f));
                    Assert.That(Math.Abs(now[m] - before[m]), Is.LessThan(.03f), "a jump at minute " + i);
                }
                Assert.That(sum, Is.EqualTo(1f).Within(.001f));
                before = now;
            }
        }

        [Test]
        public void TheFourMoodsAreClearlyDifferent()
        {
            var look = new Look();
            float[] morning = At(6.6f), day = At(12f), evening = At(18f), night = At(23f);
            // Morning: the thickest fog, pale gold. Day: clear, little haze. Evening: orange. Night: blue, with stars.
            Assert.That(look.Mood("fogDensity", morning), Is.GreaterThan(look.Mood("fogDensity", evening) * 1.3f));
            Assert.That(look.Mood("fogDensity", day), Is.LessThan(look.Mood("fogDensity", evening) * .7f));
            Assert.That(look.Mood("mist", day), Is.LessThan(look.Mood("mist", night) * .5f));
            Assert.That(look.Mood("air", morning, 0), Is.GreaterThan(look.Mood("air", morning, 2) + .2f));
            Assert.That(look.Mood("air", morning, 1), Is.GreaterThan(look.Mood("air", evening, 1) + .2f), "morning is paler than evening");
            Assert.That(look.Mood("air", evening, 0), Is.GreaterThan(look.Mood("air", evening, 2) * 2f));
            Assert.That(look.Mood("air", night, 2), Is.GreaterThan(look.Mood("air", night, 0) * 1.5f));
            Assert.That(look.Mood("stars", night), Is.GreaterThan(0f));
            Assert.That(look.Mood("stars", evening), Is.EqualTo(0f));
            Assert.That(look.Mood("window", night), Is.GreaterThan(look.Mood("window", evening)));
            Assert.That(look.Mood("window", day), Is.EqualTo(0f));
        }

        [Test]
        public void TheFrontStaysDarkButKeepsItsGreen()
        {
            var look = new Look();
            foreach (float hour in new[] { 6.6f, 12f, 18f, 23f })
            {
                float[] shares = At(hour);
                Assert.That(look.Mood("front", shares), Is.InRange(.2f, .85f), "the front at " + hour);
                Assert.That(look.Mood("frontColour", shares, 1), Is.GreaterThan(.5f), "green at " + hour);
                Assert.That(look.Mood("frontColour", shares, 2), Is.GreaterThan(look.Mood("frontColour", shares, 0)), "the front is blue");
            }
            Assert.That(look.Get("front.down"), Is.GreaterThan(.5f), "looking down shows the boots");
            Assert.That(look.Get("fire.reach"), Is.GreaterThanOrEqualTo(8f));
        }

        [Test]
        public void ALookFileSetsWhatItNamesAndKeepsTheRest()
        {
            var look = new Look();
            var unknown = new List<string>();
            const string file = @"{
                // a thicker evening
                ""evening"": { ""fogStart"": 12.5, ""air"": [0.9, 0.5, 0.2, 0.6] },
                ""fire.fog"": 0.75,
                ""night.rim"": [1, 2],
                ""dragon"": 3,
                ""note"": ""a plain text is passed over"", ""on"": true
            }";
            Assert.That(look.Read(file, unknown), Is.True);
            Assert.That(look.Get("evening.fogStart"), Is.EqualTo(12.5f));
            Assert.That(look.Get("evening.air", 3), Is.EqualTo(.6f));
            Assert.That(look.Get("fire.fog"), Is.EqualTo(.75f));
            Assert.That(look.Get("morning.fogStart"), Is.EqualTo(new Look().Get("morning.fogStart")));
            // A colour of the wrong length and a name that is not ours change nothing and are told.
            Assert.That(look.Get("night.rim", 0), Is.EqualTo(new Look().Get("night.rim", 0)));
            Assert.That(unknown, Is.EquivalentTo(new[] { "night.rim", "dragon" }));
            Assert.That(look.Get("no.such.name"), Is.EqualTo(0f));
        }

        [TestCase("")]
        [TestCase("fog")]
        [TestCase("{ \"evening.fogStart\": 3, \"fire.fog\": }")]
        [TestCase("{ \"evening.fogStart\": 3")]
        [TestCase("{ \"evening.fogStart\": [3, ] }")]
        [TestCase("{ \"evening.fogStart\": NaN }")]
        public void ABrokenLookFileChangesNothing(string file)
        {
            var look = new Look();
            Assert.That(look.Read(file), Is.False);
            Assert.That(look.ToJson(), Is.EqualTo(new Look().ToJson()));
        }

        [Test]
        public void ALookWrittenOutReadsBackTheSame()
        {
            var changed = new Look();
            Assert.That(changed.Read("{ \"day.fogDensity\": 0.0205, \"morning.air\": [0.9, 0.8, 0.7, 0.25] }"), Is.True);
            var back = new Look();
            var unknown = new List<string>();
            Assert.That(back.Read(changed.ToJson(), unknown), Is.True);
            Assert.That(unknown, Is.Empty);
            Assert.That(back.ToJson(), Is.EqualTo(changed.ToJson()));
            Assert.That(back.Get("day.fogDensity"), Is.EqualTo(.0205f).Within(.00001f));
            Assert.That(back.Keys.Count, Is.GreaterThan(60), "every number of the look can be set");
        }

        [Test]
        public void ALampFadesOutAndNeverPops()
        {
            Assert.That(Look.Fade(0f), Is.EqualTo(1f));
            Assert.That(Look.Fade(60f), Is.EqualTo(0f));
            Assert.That(Look.Fade(200f), Is.EqualTo(0f));
            float before = Look.Fade(40f);
            for (float far = 40f; far <= 62f; far += .25f)
            {
                float now = Look.Fade(far);
                Assert.That(now, Is.LessThanOrEqualTo(before));
                Assert.That(before - now, Is.LessThan(.05f), "a pop at " + far);
                before = now;
            }
        }
    }
}
