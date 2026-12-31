using System;
using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>The rules of the pages of the shared valley.</summary>
    public sealed class ValleyPageTests
    {
        private static ValleySheet Full => new ValleySheet
        {
            Count = 9, NeedsName = true, HasOwn = true, Why = "full", Code = "KFMRTWXB", Phase = ValleyPhase.Loading,
            Who = new[] { "Ana", "Ben", "Cora", "Dan" },
        };

        private static IEnumerable<ValleyView> Views => (ValleyView[])Enum.GetValues(typeof(ValleyView));

        [Test]
        public void EverySheetFitsAlsoUnderAFinger()
        {
            foreach (float finger in new[] { 52f, 70f, 85f, 100f })
            foreach (ValleyView view in Views)
                Assert.LessOrEqual(ValleyPageRules.Tall(ValleyPageRules.Rows(view, Full, finger)), 720f, view + " at " + finger);
            Assert.LessOrEqual(ValleyPageRules.Wide, 1180f);
        }

        [Test]
        public void EveryValleyIsOnSomePage()
        {
            foreach (float finger in new[] { 52f, 100f })
            for (int count = 0; count <= 11; count++)
            {
                var found = new HashSet<int>();
                int page = 0;
                do
                {
                    ValleySheet sheet = Full;
                    sheet.Count = count;
                    sheet.Page = page;
                    foreach (ValleyRow row in ValleyPageRules.Rows(ValleyView.List, sheet, finger))
                        if (row.Kind == ValleyRowKind.Entry)
                            Assert.IsTrue(found.Add(row.Index), "once");
                    page = ValleyPageRules.NextPage(page, count, finger);
                } while (page != 0);
                Assert.AreEqual(count, found.Count);
            }
        }

        [Test]
        public void EverySheetHasAWayBackAndNoWordOfTheMachinery()
        {
            foreach (ValleyView view in Views)
            {
                List<ValleyRow> rows = ValleyPageRules.Rows(view, Full, 52f);
                Assert.IsTrue(rows.Exists(r => r.Kind == ValleyRowKind.Button && r.Button == ValleyButton.Back), view.ToString());
                foreach (ValleyRow row in rows) Plain(row.Text);
            }
            foreach (string why in new[] { "code", "full", "version", "name", "busy", "rate", "size", "bad", "empty", "", null })
                Plain(ValleyPageRules.Why(why));
            foreach (ValleyPhase phase in (ValleyPhase[])Enum.GetValues(typeof(ValleyPhase))) Plain(ValleyPageRules.Coming(phase, .5f));
            Plain(ValleyPageRules.Invitation("KFMRTWXB"));
        }

        private static void Plain(string text)
        {
            foreach (string word in new[] { "host", "server", "sync", "session" })
                StringAssert.DoesNotContain(word, (text ?? "").ToLowerInvariant());
        }

        [Test]
        public void TheSheetFollowsTheValley()
        {
            View(ValleyView.Code, ValleyPhase.None, false, false, ValleyView.Code);
            View(ValleyView.Coming, ValleyPhase.Entering, true, false, ValleyView.Code);
            View(ValleyView.Coming, ValleyPhase.Loading, true, false, ValleyView.List);
            View(ValleyView.Unreachable, ValleyPhase.Lost, true, false, ValleyView.List);
            View(ValleyView.Unreachable, ValleyPhase.Over, true, false, ValleyView.List);
            View(ValleyView.List, ValleyPhase.Over, false, false, ValleyView.List);
            View(ValleyView.Mine, ValleyPhase.None, false, true, ValleyView.List);
            View(ValleyView.Coming, ValleyPhase.Sharing, true, true, ValleyView.List);
            View(ValleyView.Unreachable, ValleyPhase.Over, true, true, ValleyView.List);
            View(ValleyView.Inside, ValleyPhase.Playing, false, true, ValleyView.List);
            Assert.AreEqual(ValleyView.Inside, ValleyPageRules.View(ValleyView.List, ValleyPhase.Lost, false, true, true), "one plays on");

            static void View(ValleyView expected, ValleyPhase phase, bool trying, bool inAdventure, ValleyView chosen) =>
                Assert.AreEqual(expected, ValleyPageRules.View(chosen, phase, trying, inAdventure, false), phase + " " + trying + " " + inAdventure);
        }

        [Test]
        public void BackGoesOneStep()
        {
            Assert.AreEqual(ValleyView.List, ValleyPageRules.Before(ValleyView.Code, false));
            Assert.AreEqual(ValleyView.Start, ValleyPageRules.Before(ValleyView.Land, false));
            Assert.IsNull(ValleyPageRules.Before(ValleyView.List, false));
            Assert.IsNull(ValleyPageRules.Before(ValleyView.Inside, true));
        }

        [Test]
        public void TheNameIsAskedOnceAndMyOwnAdventureOnlyWhenThereIsOne()
        {
            ValleySheet sheet = Full;
            sheet.NeedsName = false;
            sheet.HasOwn = false;
            Assert.IsFalse(ValleyPageRules.Rows(ValleyView.Code, sheet, 52f).Exists(r => r.Kind == ValleyRowKind.NameLine));
            List<ValleyRow> start = ValleyPageRules.Rows(ValleyView.Start, sheet, 52f);
            Assert.IsFalse(start.Exists(r => r.Button == ValleyButton.FromMine && r.Kind == ValleyRowKind.Button));
            Assert.IsTrue(ValleyPageRules.Rows(ValleyView.Start, Full, 52f).Exists(r => r.Text == ValleyPageRules.Stays));
        }

        [TestCase("kfmrtwxb", "KFMRTWXB")]
        [TestCase(" kfmr twxb ", "KFMRTWXB")]
        [TestCase("KFMR-TWXB", "KFMRTWXB")]
        [TestCase("kfmr-tw", "KFMRTW")]
        [TestCase("a1oilb", "AB")]
        [TestCase("", "")]
        [TestCase(null, "")]
        [TestCase("See you there, the code is kfmr-twxb, bring a mug", "KFMRTWXB")]
        public void TheCodeIsSifted(string typed, string code) => Assert.AreEqual(code, ValleyPageRules.Code(typed));

        [Test]
        public void APastedInvitationFindsItsCode()
        {
            string invitation = ValleyPageRules.Invitation("KFMRTWXB");
            StringAssert.Contains("KFMR-TWXB", invitation);
            Assert.AreEqual("KFMRTWXB", ValleyPageRules.Code(invitation));
            Assert.AreEqual("KFMRTWXB", ValleyPageRules.Code("AB" + invitation), "pasted behind what stood there");
            Assert.AreEqual("KFMR", ValleyPageRules.Shown("KFMR"));
        }

        [Test]
        public void WhoIsInOrWhenItWasPlayed()
        {
            DateTime now = new DateTime(2030, 5, 20, 12, 0, 0, DateTimeKind.Local);
            long Ago(int days) => new DateTimeOffset(now.AddDays(-days)).ToUnixTimeSeconds();
            Assert.AreEqual("last played today", ValleyPageRules.Last(Ago(0), now));
            Assert.AreEqual("last played yesterday", ValleyPageRules.Last(Ago(1), now));
            Assert.AreEqual("last played 5 days ago", ValleyPageRules.Last(Ago(5), now));
            Assert.AreEqual("last played 3 weeks ago", ValleyPageRules.Last(Ago(22), now));
            Assert.AreEqual("not played yet", ValleyPageRules.Last(0, now));
            var seen = new Seen { Names = new[] { "Ana", "Ben" }, Here = new[] { false, true } };
            Assert.AreEqual("Ben is playing now", ValleyPageRules.When(seen, Ago(1), now));
            seen.Here = new[] { true, true };
            Assert.AreEqual("Ana and Ben are playing now", ValleyPageRules.When(seen, Ago(1), now));
            seen.Here = new[] { false, false };
            Assert.AreEqual("last played yesterday", ValleyPageRules.When(seen, Ago(1), now));
            seen.Here = new[] { true, false };
            CollectionAssert.AreEqual(new[] { "Ana", "Ben (not here)" }, ValleyPageRules.Who(seen));
        }

        [Test]
        public void GoOnLeadsToWhatWasPlayedLast()
        {
            Assert.IsFalse(ValleyPageRules.GoesToValley(100, 0, 0));
            Assert.IsFalse(ValleyPageRules.GoesToValley(100, 90, 1));
            Assert.IsTrue(ValleyPageRules.GoesToValley(100, 110, 1));
            Assert.IsTrue(ValleyPageRules.GoesToValley(0, 0, 1));
        }

        [Test]
        public void LongNamesAreCut()
        {
            Assert.AreEqual("Ana's valley", ValleyPageRules.Short(ValleyPageRules.TitleOf("Ana")));
            Assert.LessOrEqual(ValleyPageRules.Short(new string('w', 90)).Length, 28);
            Assert.AreEqual("A valley", ValleyPageRules.Short(null));
        }
    }
}
