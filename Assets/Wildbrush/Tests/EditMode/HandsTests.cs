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
    }
}
