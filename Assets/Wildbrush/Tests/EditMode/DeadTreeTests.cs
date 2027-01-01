using System;
using System.IO;
using NUnit.Framework;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class DeadTreeTests
    {
        [Test]
        public void TheTrunkNeverGoesBackButForItsOneBounce()
        {
            foreach (float final in new[] { 70f, 90f, 110f })
            {
                float was = 0f;
                for (float t = 0f; t <= DeadTree.Land; t += .01f)
                {
                    float now = DeadTree.Angle(t, final);
                    Assert.GreaterOrEqual(now, was, "at " + t);
                    was = now;
                }
                Assert.AreEqual(0f, DeadTree.Angle(DeadTree.Shake, final));
                Assert.AreEqual(final, DeadTree.Angle(DeadTree.Land, final), .01f);
                float middle = DeadTree.Angle((DeadTree.Land + DeadTree.Total) / 2f, final);
                Assert.Less(middle, final);
                Assert.Greater(middle, final - 6f);
                for (float t = DeadTree.Land; t < DeadTree.Total + 1f; t += .01f) Assert.LessOrEqual(DeadTree.Angle(t, final), final + .001f);
                Assert.AreEqual(final, DeadTree.Angle(DeadTree.Total, final));
            }
            for (float t = 0f; t < DeadTree.Total; t += .01f) Assert.LessOrEqual(Math.Abs(DeadTree.Tremble(t)), 1f);
        }

        private static float Apart(float a, float b) => Math.Abs(((a - b) % 360f + 540f) % 360f - 180f);

        [Test]
        public void ItFallsAwayThirtyToFortyDegreesAsideAndNeverAtThePlayer()
        {
            for (float away = -180f; away < 360f; away += 1f)
            {
                foreach (bool left in new[] { true, false })
                {
                    float way = DeadTree.Side(away, _ => 5f, left);
                    Assert.That(Apart(way, away), Is.InRange(30f, 40f), "away " + away);
                    // What is kept in the save is the way it was chosen.
                    int used = DeadTree.Next(DeadTree.Next(DeadTree.Next(0, 0f), 0f), way);
                    Assert.AreEqual(way, DeadTree.Way(used), .01f);
                }
                Assert.AreNotEqual(DeadTree.Side(away, _ => 5f, true), DeadTree.Side(away, _ => 5f, false));
            }
        }

        [Test]
        public void ItTakesTheSideWithMoreRoom()
        {
            // Water all to the east of a player who stands south of the tree.
            float Room(float way) => DeadTree.Free(0f, 0f, way, 11f, (x, z) => x > 2f);
            foreach (bool left in new[] { true, false })
            {
                float way = DeadTree.Side(0f, Room, left);
                Assert.That(way, Is.InRange(320f, 330f));
            }
            Assert.AreEqual(12f, DeadTree.Free(0f, 0f, 0f, 11f, (x, z) => false), .01f);
            Assert.AreEqual(3f, DeadTree.Free(0f, 0f, 90f, 11f, (x, z) => x >= 3f), .01f);
        }

        [Test]
        public void ThreePressesStandingAndTwoLyingAndTheCountOnlyGrows()
        {
            int used = 0;
            for (int press = 1; press <= DeadTree.Standing + DeadTree.Lying; press++)
            {
                Assert.IsFalse(DeadTree.IsGone(used));
                Assert.AreEqual(press > DeadTree.Standing, DeadTree.Felled(used), "before press " + press);
                // Whichever way: the next count is larger, so two who chop at once count once.
                int least = DeadTree.Next(used, 0f), most = DeadTree.Next(used, 354f);
                Assert.Greater(least, used);
                Assert.Greater(most, used);
                Assert.LessOrEqual(most, byte.MaxValue);
                used = press == DeadTree.Standing ? most : least;
            }
            Assert.IsTrue(DeadTree.IsGone(used));
        }

        [Test]
        public void AnOlderSavesTreesStayAsTheyWere()
        {
            Assert.IsFalse(DeadTree.IsGone(0));
            for (int used = 1; used <= 3; used++)
            {
                Assert.IsTrue(DeadTree.Old(used), "begun: finished the old way");
                Assert.IsFalse(DeadTree.IsGone(used));
                Assert.IsFalse(DeadTree.Felled(used));
            }
            Assert.IsTrue(DeadTree.IsGone(4), "felled and emptied stays so");
        }

        [Test]
        public void TheWoodInAllIsTheSameAsBefore()
        {
            foreach (float yield in new[] { 1f, 1.25f, 1.5f, 2.4f })
                Assert.AreEqual(4 * 3 * yield, DeadTree.Lying * DeadTree.Wood(3, yield), .001f);
            Assert.AreEqual(6f, DeadTree.Wood(3, 1f));
        }

        [Test]
        public void ASaveInTheMiddleKeepsWhereItWas()
        {
            const int Key = (10 << 20) | (10 << 12) | (18 * 64);
            var picks = new Picks();
            int used = 0;
            for (int press = 0; press < DeadTree.Standing; press++)
            {
                used = DeadTree.Next(used, 66f);
                picks.Set(Key, 3, used);
                var file = new MemoryStream();
                picks.Write(new BinaryWriter(file));
                file.Position = 0;
                picks = new Picks();
                picks.Read(new BinaryReader(file));
                Assert.AreEqual(used, picks.Used(Key, 3));
            }
            Assert.IsTrue(DeadTree.Felled(used));
            Assert.AreEqual(66f, DeadTree.Way(used), .01f);
            // A friend's older word of it changes nothing, and after its days it stands again.
            picks.Merge(Key, 3, DeadTree.Next(0, 200f), 3);
            Assert.AreEqual(used, picks.Used(Key, 3));
            Assert.AreEqual(0, picks.Used(Key, 3 + Wildbrush.Adventure.Play.Growth.Back(Key)));
        }

        [Test]
        public void TheCutEndLeavesTheStumpAndRestsJustOffIt()
        {
            DeadTree.CutEnd(0f, DeadTree.EndRest, out float out_, out float up);
            Assert.AreEqual(0f, out_);
            Assert.AreEqual(DeadTree.CutHeight, up, .0001f, "on the stump as the fall begins");
            float wasOut = 0f, wasUp = up;
            for (float over = .05f; over <= 1.001f; over += .05f)
            {
                DeadTree.CutEnd(over, DeadTree.EndRest, out out_, out up);
                Assert.GreaterOrEqual(out_, wasOut);
                Assert.LessOrEqual(up, wasUp);
                wasOut = out_;
                wasUp = up;
            }
            Assert.AreEqual(DeadTree.EndOut, out_, .001f);
            Assert.AreEqual(DeadTree.EndRest, up, .001f);
            // The trunk is .6 thick at the cut: the end is past the stump's side and not far from it.
            Assert.That(DeadTree.EndOut - .6f, Is.InRange(.1f, .5f));
            Assert.AreEqual(.6f, .5f * DeadTree.StumpWide, .05f);
        }

        [Test]
        public void TheCutDeepensWithEveryStroke()
        {
            float was = 0f;
            for (int press = 0; press < DeadTree.Standing; press++)
            for (int hit = 1; hit <= 3; hit++)
            {
                float depth = DeadTree.Depth(press, hit, 3);
                Assert.Greater(depth, was);
                was = depth;
            }
            Assert.AreEqual(1f, was, .001f);
            Assert.AreEqual(0f, DeadTree.Depth(0, 0, 3));
        }
    }
}
