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
            Count = 9, NeedsName = true, NeedsPerson = true, HasOwn = true, Why = "full", Code = "KFMRTWXB", Phase = ValleyPhase.Loading,
            Who = new[] { "Ana", "Ben", "Cora", "Dan" },
        };

        private static IEnumerable<ValleyView> Views => (ValleyView[])Enum.GetValues(typeof(ValleyView));

        [Test]
        public void EverySheetFitsAlsoUnderAFinger()
        {
            foreach (float finger in new[] { 52f, 70f, 85f, 95f, 100f })
            foreach (ValleyView view in Views)
            foreach (int count in new[] { 0, 1, 9 })
            foreach (string why in new[] { "", "full" })
            foreach (int person in new[] { -1, 2 })
            foreach (bool needs in new[] { false, true })
            {
                ValleySheet sheet = Full;
                sheet.Count = count;
                sheet.Why = why;
                sheet.Person = person;
                sheet.NeedsName = sheet.NeedsPerson = needs;
                Assert.LessOrEqual(ValleyPageRules.Tall(ValleyPageRules.Rows(view, sheet, finger)), ValleyPageRules.Most,
                    $"{view} at {finger}, {count} valleys, '{why}', person {person}, asked {needs}");
            }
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
                ValleySheet sheet = Full;
                do
                {
                    sheet.Count = count;
                    sheet.Page = page;
                    foreach (ValleyRow row in ValleyPageRules.Rows(ValleyView.List, sheet, finger))
                        if (row.Kind == ValleyRowKind.Entry)
                            Assert.IsTrue(found.Add(row.Index), "once");
                    page = ValleyPageRules.NextPage(page, count, finger, sheet.Person >= 0);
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

        [Test]
        public void WhoYouAreIsAskedWithTheNameAndWhileNeverChosen()
        {
            foreach (ValleyView view in new[] { ValleyView.Code, ValleyView.Start, ValleyView.Mine })
            {
                ValleySheet sheet = Full;
                sheet.Person = -1;
                List<ValleyRow> rows = ValleyPageRules.Rows(view, sheet, 52f);
                Assert.IsTrue(rows.Exists(r => r.Kind == ValleyRowKind.People), view.ToString());
                Assert.IsTrue(rows.Exists(r => r.Text == ValleyPageRules.PersonLabel), view.ToString());
                sheet.NeedsPerson = false;
                Assert.IsFalse(ValleyPageRules.Rows(view, sheet, 52f).Exists(r => r.Kind == ValleyRowKind.People), view.ToString());
                // A name from before, but never chosen: asked alone.
                sheet.NeedsName = false;
                sheet.NeedsPerson = true;
                Assert.IsTrue(ValleyPageRules.Rows(view, sheet, 52f).Exists(r => r.Kind == ValleyRowKind.People), view.ToString());
            }
        }

        [Test]
        public void WhoYouAreCanBeChangedOnTheListAndInside()
        {
            ValleySheet sheet = Full;
            sheet.Person = 2;
            foreach (ValleyView view in new[] { ValleyView.List, ValleyView.Inside })
                Assert.IsTrue(ValleyPageRules.Rows(view, sheet, 52f).Exists(r => r.Button == ValleyButton.Who && r.Text == "You are the explorer"), view.ToString());
            sheet.Person = -1;
            Assert.IsFalse(ValleyPageRules.Rows(ValleyView.List, sheet, 52f).Exists(r => r.Button == ValleyButton.Who && r.Kind == ValleyRowKind.Button));
            Assert.IsTrue(ValleyPageRules.Rows(ValleyView.Who, sheet, 52f).Exists(r => r.Kind == ValleyRowKind.People));

            Assert.AreEqual(ValleyView.Who, ValleyPageRules.View(ValleyView.Who, ValleyPhase.Playing, false, true, true));
            Assert.AreEqual(ValleyView.Who, ValleyPageRules.View(ValleyView.Who, ValleyPhase.None, false, false, false));
            Assert.AreEqual(ValleyView.Inside, ValleyPageRules.Before(ValleyView.Who, true));
            Assert.AreEqual(ValleyView.List, ValleyPageRules.Before(ValleyView.Who, false));
            Assert.AreEqual(4, ValleyPageRules.People.Length);
        }

        [Test]
        public void TheSheetWithAMouseKeepsItsLinesAndFourValleys()
        {
            Assert.AreEqual(4, ValleyPageRules.PerPage(4, 52f, true));
            Assert.AreEqual(3, ValleyPageRules.PerPage(9, 52f, true), "and \"More valleys\", as before the row was there");
            List<ValleyRow> code = ValleyPageRules.Rows(ValleyView.Code, Full, 52f);
            Assert.IsTrue(code.Exists(r => r.Text == ValleyPageRules.CodeLabel) && code.Exists(r => r.Text == ValleyPageRules.NameLabel));
            Assert.IsTrue(ValleyPageRules.Rows(ValleyView.List, Full, 52f).Exists(r => r.Kind == ValleyRowKind.Title));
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
