using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Sums = Wildbrush.Adventure.Play.FriendsPersonSums;

namespace Wildbrush.Tests
{
    public sealed class FriendsPersonTests
    {
        [Test]
        public void EverySeatHasItsOwnColours()
        {
            Assert.AreEqual(4, Sums.Looks.Length);
            for (int i = 0; i < 4; i++)
                for (int j = i + 1; j < 4; j++)
                    Assert.AreNotEqual(Sums.Looks[i].Jacket, Sums.Looks[j].Jacket);
        }

        [Test]
        public void TheGaitGoesFromStandingOverWalkingToRunning()
        {
            Assert.AreEqual(0f, Sums.Going(0f));
            Assert.AreEqual(1f, Sums.Going(1f));
            Assert.AreEqual(0f, Sums.Running(1.2f));
            Assert.AreEqual(1f, Sums.Running(5.5f));
            Assert.That(Sums.Running(2.8f), Is.InRange(.5f, .95f));
            Assert.Less(Sums.Stride(1f, 1.267f, .767f), Sums.Stride(5.5f, 1.267f, .767f));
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
        public void SittingAndSleepingComeBeforeTheDeedAndARodIsFished()
        {
            Assert.AreEqual(Sums.Sit, Sums.Resting(TogetherFlags.Sitting, "warmhands", ""));
            Assert.AreEqual(Sums.Sit, Sums.Resting(TogetherFlags.Boat, "", "rod"));
            Assert.AreEqual(Sums.Stand, Sums.Resting(TogetherFlags.Asleep, "chop", "axe"));
            Assert.AreEqual(Sums.Warm, Sums.Resting(TogetherFlags.None, "warmhands", ""));
            Assert.AreEqual(Sums.Fish, Sums.Resting(TogetherFlags.None, "", "rod"));
            Assert.AreEqual(Sums.Stand, Sums.Resting(TogetherFlags.None, "", "axe"));
        }
    }
}
