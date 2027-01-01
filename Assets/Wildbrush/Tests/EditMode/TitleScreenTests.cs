using NUnit.Framework;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public class TitleScreenTests
    {
        private const float Wide = 1920f, High = 1080f;

        [Test]
        public void ThePictureStartsAsTheLoadingPageShowsIt()
        {
            (float x, float y, float wide, float high) = TitleRules.Cover(2400f, 1080f, Wide, High, 0f);
            Assert.AreEqual(0f, x, 1e-3);
            Assert.AreEqual(2400f, wide, 1e-2);
            Assert.AreEqual(1350f, high, 1e-2);
            Assert.AreEqual(-135f, y, 1e-2);
        }

        [TestCase(2400f, 1080f)]
        [TestCase(1024f, 768f)]
        [TestCase(720f, 1600f)]
        [TestCase(1920f, 1080f)]
        public void ThePictureCoversEveryShapeWithoutStretching(float screenWide, float screenHigh)
        {
            for (float since = 0f; since < 320f; since += 3f)
            {
                (float x, float y, float wide, float high) = TitleRules.Cover(screenWide, screenHigh, Wide, High, since);
                Assert.AreEqual(Wide / High, wide / high, 1e-4);
                Assert.LessOrEqual(x, .01f);
                Assert.LessOrEqual(y, .01f);
                Assert.GreaterOrEqual(x + wide, screenWide - .01f);
                Assert.GreaterOrEqual(y + high, screenHigh - .01f);
            }
        }

        [Test]
        public void TheStillPictureDrifts()
        {
            Assert.AreNotEqual(TitleRules.Cover(1920f, 1080f, Wide, High, 0f), TitleRules.Cover(1920f, 1080f, Wide, High, 10f));
        }

        [Test]
        public void FiveWordsAFingerHighFitOnTheSmallestPhone()
        {
            // In points: the screen is at least 340 high (TouchMath.Point), a finger 44.
            const float high = 340f, pitch = 46f, under = 20f;
            float top = TitleRules.Top(0f, high, 5, pitch, under);
            Assert.LessOrEqual(top + 5 * pitch + under, high);
            Assert.GreaterOrEqual(top, 44f, "the name needs room over the words");
        }

        [Test]
        public void TheMarkStaysClearOfTheWordsAndTheEdge()
        {
            // A PC: as tall as wanted, about where the name stood.
            (float y, float high) = TitleRules.Mark(0f, 497f, 319f, 182f, 6f);
            Assert.AreEqual(182f, high);
            Assert.AreEqual(228f, y);
            // A low wide phone: smaller, between the edge and the first word.
            float top = TitleRules.Top(0f, 340f, 5, 46f, 20f);
            (y, high) = TitleRules.Mark(0f, top, top, 101f, 4f);
            Assert.GreaterOrEqual(y, 4f);
            Assert.LessOrEqual(y + high, top - 4f);
            Assert.Greater(high, 60f);
        }

        [Test]
        public void TheFirstEveningNamesNoKeyUnderFingers()
        {
            foreach (string id in new[] { "walk", "lantern", "e", "kitchen" })
            {
                string words = FirstEvening.Words(id, true);
                Assert.AreNotEqual(FirstEvening.Words(id), words, id);
                StringAssert.DoesNotContain("key", words, id);
                StringAssert.DoesNotContain("W A S D", words, id);
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(words, @"\b[EUF]\b"), id);
            }
            Assert.AreEqual(FirstEvening.Words("rod"), FirstEvening.Words("rod", true));
        }

        [Test]
        public void TheFriendsSheetsTwoColumnsKeepALabelWithItsLine()
        {
            var rows = new System.Collections.Generic.List<ValleyRow>();
            foreach (ValleyRowKind kind in new[] { ValleyRowKind.Title, ValleyRowKind.Small, ValleyRowKind.CodeLine, ValleyRowKind.Small,
                ValleyRowKind.NameLine, ValleyRowKind.Button, ValleyRowKind.Button })
                rows.Add(new ValleyRow { Kind = kind, High = kind == ValleyRowKind.Small ? 22f : 52f });
            int split = ValleyPageRules.Split(rows);
            Assert.That(split, Is.InRange(2, 5));
            Assert.AreNotEqual(ValleyRowKind.Small, rows[split - 1].Kind);
        }

        [Test]
        public void NoWordOfTheLastReleaseIsLost()
        {
            CollectionAssert.AreEqual(new[] { TitleWord.GoOn, TitleWord.NewAdventure, TitleWord.Friends, TitleWord.BuildWorld, TitleWord.Leave },
                TitleRules.Words(true, true));
        }
    }
}
