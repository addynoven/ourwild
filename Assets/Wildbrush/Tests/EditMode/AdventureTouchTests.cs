using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public class AdventureTouchTests
    {
        /// <summary>A phone: pixels, dots to the inch, and what the notch and the home stroke take.</summary>
        private static IEnumerable<TestCaseData> Phones()
        {
            yield return new TestCaseData(2400f, 1080f, 420f, 100f, 0f, 0f);
            yield return new TestCaseData(2400f, 1080f, 420f, 0f, 100f, 40f);
            yield return new TestCaseData(1600f, 720f, 320f, 80f, 0f, 0f);
            yield return new TestCaseData(1600f, 720f, 270f, 80f, 80f, 30f);
        }

        /// <summary>The safe area in points, y from the top, as the overlay has it.</summary>
        private static Rect Safe(float wide, float high, float dpi, float left, float right, float bottom)
        {
            float point = TouchSums.Point(dpi, wide - left - right, high - bottom);
            return new Rect(left / point, 0f, (wide - left - right) / point, (high - bottom) / point);
        }

        [TestCaseSource(nameof(Phones))]
        public void ButtonsAreLargeInsideAndApart(float wide, float high, float dpi, float left, float right, float bottom)
        {
            Rect safe = Safe(wide, high, dpi, left, right, bottom);
            var always = new List<Rect>(TouchSums.Walking(safe));
            var strip = new List<Rect>();
            for (int i = 0; i < 6; i++) strip.Add(TouchSums.Tool(safe, i, 6));
            var list = new List<Rect>();
            for (int i = 0; i < 4; i++) list.Add(TouchSums.Book(safe, i));
            foreach (List<Rect> group in new[] { always, strip, list })
                for (int i = 0; i < group.Count; i++)
                {
                    Rect one = group[i];
                    Assert.GreaterOrEqual(one.width, TouchSums.Least, one.ToString());
                    Assert.GreaterOrEqual(one.height, TouchSums.Least, one.ToString());
                    Assert.IsTrue(one.xMin >= safe.xMin && one.xMax <= safe.xMax && one.yMin >= safe.yMin && one.yMax <= safe.yMax, one.ToString());
                    for (int j = 0; j < i; j++) Assert.IsFalse(one.Overlaps(group[j]), one + " on " + group[j]);
                }
            // The left lower part is the stick's.
            foreach (Rect one in always) Assert.Greater(one.xMin, safe.x + safe.width * .45f, one.ToString());
        }

        [TestCaseSource(nameof(Phones))]
        public void RowsAndPlacesOfThePaperPagesAreLarge(float wide, float high, float dpi, float left, float right, float bottom)
        {
            float point = TouchSums.Point(dpi, wide - left - right, high - bottom), unit = TouchSums.PaperScale(wide, high) / point;
            Assert.GreaterOrEqual(TouchSums.Row * unit, TouchSums.Least - .1f);
            Assert.GreaterOrEqual(TouchSums.Place * unit, TouchSums.Least - .1f);
        }

        [Test]
        public void ASmallThingReachesAsFarAsAFinger()
        {
            var spots = new List<Rect> { new Rect(0f, 0f, 100f, 20f), new Rect(0f, 24f, 100f, 20f) };
            Assert.AreEqual(0, TouchSums.Pick(spots, new Vector2(50f, -20f), 60f));
            // Both reach here: the nearer as drawn wins.
            Assert.AreEqual(0, TouchSums.Pick(spots, new Vector2(50f, 21f), 60f));
            Assert.AreEqual(1, TouchSums.Pick(spots, new Vector2(50f, 23f), 60f));
            Assert.AreEqual(-1, TouchSums.Pick(spots, new Vector2(50f, 90f), 60f));
            // Scrolled away, it is not there at all.
            Assert.AreEqual(-1, TouchSums.Pick(new List<Rect> { new Rect(-9999f, -9999f, 0f, 0f) }, new Vector2(-9999f, -9999f), 60f));
            // Two on one place: the one drawn later lies on top.
            Assert.AreEqual(1, TouchSums.Pick(new List<Rect> { new Rect(0f, 0f, 50f, 50f), new Rect(0f, 0f, 50f, 50f) }, new Vector2(10f, 10f), 44f));
        }

        [Test]
        public void AQuickPressLastsAFrame()
        {
            var keys = new TouchSums();
            keys.Tap("E");
            Assert.IsTrue(keys.Step());
            Assert.AreEqual("E", keys.Down);
            Assert.IsTrue(keys.Step());
            Assert.AreEqual("", keys.Down);
            Assert.IsFalse(keys.Step());
        }

        [Test]
        public void AHeldKeyStaysUntilLetGo()
        {
            var keys = new TouchSums();
            keys.Press("C");
            Assert.IsTrue(keys.Step());
            Assert.IsFalse(keys.Step());
            keys.Tap("E");
            Assert.IsTrue(keys.Step());
            Assert.AreEqual("C E", keys.Down);
            // E was a tap and lifts by itself; C is let go.
            keys.Release("C");
            Assert.IsTrue(keys.Step());
            Assert.AreEqual("", keys.Down);
        }
    }
}
