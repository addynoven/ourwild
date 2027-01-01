using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Sums = Wildbrush.Adventure.Play.FriendsPersonSums;

namespace Wildbrush.Tests
{
    public sealed class FriendsPersonTests
    {
        [Test]
        public void ThereAreFourToBeAndASpareColourForEverySeat()
        {
            Assert.AreEqual(4, Sums.People.Length);
            Assert.AreEqual(4, Sums.Sizes.Length);
            CollectionAssert.AllItemsAreUnique(Sums.People);
            CollectionAssert.AllItemsAreUnique(Sums.Spare);
            Assert.AreEqual(2, Sums.Person(2, 0));
            Assert.AreEqual(1, Sums.Person(-1, 1));
            Assert.AreEqual(3, Sums.Person(9, 3));
        }

        [Test]
        public void TheGaitGoesFromStandingOverWalkingToRunning()
        {
            Assert.AreEqual(0f, Sums.Going(0f));
            Assert.AreEqual(1f, Sums.Going(1f));
            Assert.AreEqual(0f, Sums.Running(1.2f));
            Assert.AreEqual(1f, Sums.Running(5.5f));
            Assert.That(Sums.Running(2.8f), Is.InRange(.5f, .95f));
            Assert.Less(Sums.Stride(0, 1f, 1.267f, .767f), Sums.Stride(0, 5.5f, 1.267f, .767f));
        }

        [Test]
        public void TheFriendsAxeBitesWhenTheirOwnDoes()
        {
            // build.py's blow is at 0.93 s of the stroke; Deed "chop" has it there, played at 1.35.
            var chop = Sums.Deed("chop");
            Assert.AreEqual(Sums.Chop, chop.Move);
            Assert.AreEqual(1.35f, chop.Rate);
            Assert.IsTrue(chop.Loops);
        }

        [Test]
        public void AFriendsFistStaysOutOfTheirFace()
        {
            var head = new Vector3(1f, 1.6f, 2f);
            Vector3 clear = head + new Vector3(0f, -.1f, .3f);
            Assert.AreEqual(clear, Sums.KeptOff(clear, head, .15f, Vector3.forward));
            Assert.AreEqual(.15f, Vector3.Distance(head, Sums.KeptOff(head + new Vector3(0f, -.02f, .04f), head, .15f, Vector3.forward)), 1e-4f);
            Assert.AreEqual(head + Vector3.forward * .15f, Sums.KeptOff(head, head, .15f, Vector3.forward));
        }

        [Test]
        public void SittingAndSleepingComeBeforeTheDeedAndARodIsFished()
        {
            Assert.AreEqual(Sums.Sit, Sums.Resting(TogetherFlags.Sitting, "warmhands", ""));
            Assert.AreEqual(Sums.Sit, Sums.Resting(TogetherFlags.Boat, "", "rod"));
            Assert.AreEqual(Sums.Sleep, Sums.Resting(TogetherFlags.Asleep, "chop", "axe"));
            Assert.AreEqual(Sums.Warm, Sums.Resting(TogetherFlags.None, "warmhands", ""));
            Assert.AreEqual(Sums.Fish, Sums.Resting(TogetherFlags.None, "", "rod"));
            Assert.AreEqual(Sums.Stand, Sums.Resting(TogetherFlags.None, "", "axe"));
        }
    }
}
