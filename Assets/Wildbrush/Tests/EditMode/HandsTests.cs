using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;

namespace Wildbrush.Tests
{
    public class HandsTests
    {
        private const float Dt = 1f / 60f;

        private static float Until(HandWork work, string wanted, System.Func<bool> reached, bool walking = false)
        {
            for (float t = 0f; t < 20f; t += Dt)
            {
                if (reached()) return t;
                work.Tick(Dt, wanted, walking);
            }
            Assert.Fail("never came");
            return 0f;
        }

        [Test]
        public void EmptyHandsStayAwayAndToolsChangeInAThirdOfASecond()
        {
            var work = new HandWork();
            for (int i = 0; i < 60; i++) work.Tick(Dt, null, true);
            Assert.AreEqual(0f, work.Raised);
            Until(work, "axe", () => work.Shown == "axe" && work.Raised >= 1f);
            float last = work.Raised, took = Until(work, "rod", () =>
            {
                Assert.Less(Mathf.Abs(work.Raised - last), .2f, "it popped");
                last = work.Raised;
                return work.Shown == "rod" && work.Raised >= 1f;
            });
            Assert.AreEqual(.35f, took, .05f);
            Until(work, null, () => work.Shown == null && work.Raised <= 0f);
        }

        [Test]
        public void ChoppingMeetsTheWoodThreeTimesThenIsDone()
        {
            var work = new HandWork();
            var said = new List<string>();
            work.Met += deed => said.Add(deed.Noise);
            Assert.IsTrue(work.Begin(Deed.Of("chop"), () => said.Add("touch"), () => said.Add("done")));
            Assert.IsFalse(work.Begin(Deed.Of("pickup")), "one deed at a time");
            Assert.IsTrue(work.Rooted);
            float took = Until(work, "axe", () => !work.Busy, true);
            CollectionAssert.AreEqual(new[] { "chop", "touch", "chop", "touch", "chop", "touch", "done" }, said);
            Assert.AreEqual(Deed.Of("chop").Length, took, .1f);
            Assert.AreEqual("axe", work.Shown);

            said.Clear();
            work.Begin(Deed.Of("chop"), () => said.Add("touch"), null, .25f);
            Assert.Less(Until(work, "axe", () => !work.Busy), took * .75f, "strong arms need two strokes");
            Assert.AreEqual(4, said.Count);
        }

        [Test]
        public void TheLanternGoesDownForAPickAndComesBack()
        {
            var work = new HandWork();
            Until(work, "lantern", () => work.Raised >= 1f);
            string atTouch = "?";
            work.Begin(Deed.Of("pickup"), () => atTouch = work.Shown);
            Until(work, "lantern", () => !work.Busy);
            Assert.IsNull(atTouch);
            Until(work, "lantern", () => work.Shown == "lantern" && work.Raised >= 1f);
        }

        [Test]
        public void OnlyWarmingAndReadingAreLeftByWalkingAndDoneAlwaysRuns()
        {
            foreach (Deed deed in Deed.All)
            {
                var work = new HandWork();
                int done = 0;
                work.Begin(deed, null, () => done++);
                float took = Until(work, null, () => !work.Busy, true);
                Assert.AreEqual(1, done, deed.Id);
                Assert.AreEqual(deed.Leaves, took < deed.Length - .1f, deed.Id);
                Assert.AreEqual(deed.Leaves, deed.Id == "warmhands" || deed.Id == "readmap", deed.Id);
            }
        }

        [Test]
        public void EveryDeedMeetsItsThingWithinItsTimeAndTheNextMayFollowAtOnce()
        {
            foreach (Deed deed in Deed.All)
            {
                Assert.Greater(deed.Hits.Length, 0, deed.Id);
                foreach (float hit in deed.Hits) Assert.That(hit, Is.GreaterThan(deed.From).And.LessThan(deed.End), deed.Id);
                Assert.Less(deed.Length, 4.5f, deed.Id);
            }
            var work = new HandWork();
            int turns = 0;
            void Again()
            {
                if (++turns < 3) Assert.IsTrue(work.Begin(Deed.Of("reelrod"), null, Again));
            }
            work.Begin(Deed.Of("reelrod"), null, Again);
            Until(work, "rod", () => work.Weight >= 1f);
            Until(work, "rod", () =>
            {
                Assert.IsTrue(!work.Busy || work.Weight >= 1f, "reeling goes on without a seam");
                return !work.Busy;
            });
            Assert.AreEqual(3, turns);
        }

        [Test]
        public void ADigitTakesPutsAwayAndNeedsTheTool()
        {
            Assert.AreEqual("rod", Tools.Press("rod", "axe", true));
            Assert.IsNull(Tools.Press("rod", "rod", true));
            Assert.AreEqual("axe", Tools.Press("pick", "axe", false));
            Assert.AreEqual(5, Tools.Order.Length);
        }

        [Test]
        public void WhatIsHeldGivesWithTheWalkButStaysInTheHand()
        {
            var feel = new HandFeel();
            Vector3 last = Vector3.zero;
            float stride = 0f, yaw = 350f, widest = 0f;
            for (int i = 0; i < 1200; i++)
            {
                bool runs = i > 300 && i < 600;
                float speed = i < 60 ? 0f : runs ? 5.5f : 2.8f;
                stride += speed * Dt * 3.4f;
                if (i > 700) yaw = (yaw + 3f) % 360f;
                feel.Tick(Dt, speed, stride, yaw, 0f, 0f, i > 1000 ? .1f : 1f, 0f);
                Assert.Less((feel.Offset - last).magnitude, .02f, "it jumped");
                Assert.Less(feel.Offset.magnitude, .3f);
                Assert.Less(feel.Swing.magnitude, 40f);
                last = feel.Offset;
                widest = Mathf.Max(widest, feel.Swing.magnitude);
                if (i == 599) Assert.Less(feel.Offset.y, -.05f, "lower in a run");
                if (i == 990) Assert.Less(feel.Turn.y, -1f, "behind a turn to the right");
            }
            Assert.Less(feel.Offset.z, -.1f, "drawn back from the wall");
            Assert.Greater(widest, 3f, "the lantern swings");
        }

        [Test]
        public void ALanternsArmSwingsWithTheStepsAndTrailsATurn()
        {
            var bare = new HandFeel();
            var lantern = new HandFeel();
            float stride = 0f, yaw = 0f, swung = 0f, trailed = 0f;
            for (int i = 0; i < 600; i++)
            {
                stride += 2.8f * Dt * 3.4f;
                if (i > 300 && i < 360) yaw += 3f;
                bare.Tick(Dt, 2.8f, stride, yaw, 0f, 0f, 1f, 0f);
                lantern.Tick(Dt, 2.8f, stride, yaw, 0f, 0f, 1f, 0f, false, true);
                swung = Mathf.Max(swung, Mathf.Abs(lantern.Offset.z - bare.Offset.z));
                if (i > 320 && i < 360) trailed = Mathf.Min(trailed, lantern.Turn.y - bare.Turn.y);
            }
            Assert.Greater(swung, .02f, "stiff");
            Assert.Less(trailed, -4f, "does not trail");
        }

        [Test]
        public void TheHandTurnsTowardsTheThingButNotOutOfItsShoulder()
        {
            var meets = new Vector3(0f, -.4f, .5f);
            Vector3 aim = HandFeel.Aim(new Vector3(.4f, -.4f, 1f), meets, 30f);
            Assert.Greater(aim.y, 10f);
            Assert.Less(aim.x, -10f);
            Assert.AreEqual(.18f, aim.z, 1e-4f);
            Assert.AreEqual(30f, HandFeel.Aim(new Vector3(5f, 0f, -1f), meets, 30f).y, 1e-3f);
            Assert.AreEqual(0f, HandFeel.Aim(meets, meets, 30f).magnitude, 1e-3f);
            Assert.AreEqual(1f, HandFeel.Nod(.07f), 1e-3f);
            Assert.Less(HandFeel.Nod(.6f), .01f);
        }

        [Test]
        public void AMealIsInTheHandWhileOneEatsItAndTheLanternComesBack()
        {
            var work = new HandWork();
            Until(work, "lantern", () => work.Raised >= 1f);
            var seen = new List<string>();
            Assert.IsTrue(work.Begin(Deed.Of("eat"), () => seen.Add(work.Shown), null, 0f, "berry_pie"));
            Until(work, "lantern", () => !work.Busy);
            CollectionAssert.AreEqual(new[] { "berry_pie" }, seen);
            Until(work, "lantern", () => work.Shown == "lantern" && work.Raised >= 1f);
            // The next deed does not get the last one's meal.
            work.Begin(Deed.Of("drink"), () => seen.Add(work.Shown));
            Until(work, "lantern", () => !work.Busy);
            Assert.AreEqual("mug", seen[1]);
        }

        [Test]
        public void EatingIsCalmAndASpoonIsOnlyForWhatNeedsOne()
        {
            Assert.That(Deed.Of("eat").Length, Is.InRange(3f, 4f));
            Assert.IsTrue(Meal.Spooned("mushroom_soup"));
            Assert.IsFalse(Meal.Spooned("grilled_fish"));
        }

        [Test]
        public void StrokingTouchesOnceAndKnockingThreeTimes()
        {
            foreach ((string id, int times) in new[] { ("pet", 1), ("pickup", 1), ("water", 1), ("opendoor", 1), ("castrod", 1), ("knock", 3), ("mine", 3) })
            {
                var work = new HandWork();
                int touched = 0;
                Assert.AreEqual(id, Deed.Of(id).Id);
                work.Begin(Deed.Of(id), () => touched++);
                Until(work, null, () => !work.Busy);
                Assert.AreEqual(times, touched, id);
            }
        }

        [Test]
        public void TheRodBendsSoftlyAfterItsLineAndSpringsWhenLetGo()
        {
            Vector3 way = new Vector3(0f, .6f, .8f), tip = way * 2f, fish = new Vector3(0f, -1.5f, 9f);
            var bow = new RodBow(2f);
            float last = 0f;
            for (int i = 0; i < 90; i++)
            {
                bow.Tick(Dt, way, tip, fish, 1f);
                Assert.Less(Mathf.Abs(bow.By.magnitude - last), .1f, "it jumped");
                last = bow.By.magnitude;
            }
            Assert.That(last, Is.GreaterThan(.4f).And.LessThan(.9f));
            Assert.Less(Vector3.Distance(bow.Tip(tip, way), fish), Vector3.Distance(tip, fish), "towards the fish");
            Assert.AreEqual(0f, Vector3.Dot(bow.By, way), 1e-4f, "aside, not longer");
            Assert.LessOrEqual(bow.Tip(tip, way).magnitude, 2.02f);

            Vector3 bent = bow.By;
            float over = 0f;
            for (int i = 0; i < 240; i++)
            {
                bow.Tick(Dt, way, tip, fish, 0f);
                over = Mathf.Max(over, -Vector3.Dot(bow.By, bent.normalized));
            }
            Assert.That(over, Is.GreaterThan(.03f).And.LessThan(bent.magnitude), "a little spring");
            Assert.Less(bow.By.magnitude, .01f, "and then still");
            Assert.AreEqual(0f, bow.Wanted(way, tip, way * 9f, 1f).magnitude, 1e-3f, "pointed at the fish it stays straight");
        }

        [Test]
        public void CreepingBendsTheKneesAndTheFeetStillStep()
        {
            Gait still = Gait.Of(0f, 1f).Creeping(0f), along = Gait.Of(1.4f, 1f).Creeping(1.4f), upright = Gait.Of(2.8f, 0f).Creeping(2.8f);
            Assert.AreEqual(1f, still.Crouch, 1e-4f);
            Assert.That(along.Walk, Is.GreaterThan(.1f).And.LessThan(.3f));
            Assert.AreEqual(1f, along.Idle + along.Walk + along.Run + along.Crouch, 1e-4f);
            Assert.AreEqual(Gait.Of(2.8f, 0f).Walk, upright.Walk, 1e-4f);
        }
    }
}
