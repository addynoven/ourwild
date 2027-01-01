using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    public sealed class FriendsViewTests
    {
        [Test]
        public void ASleepersLightIsLowAndDim()
        {
            Assert.Less(FriendsViewSums.Height(TogetherFlags.Asleep), FriendsViewSums.Height(TogetherFlags.Sitting));
            Assert.Less(FriendsViewSums.Height(TogetherFlags.Sitting), FriendsViewSums.Height(TogetherFlags.None));
            Assert.Less(FriendsViewSums.Strength(TogetherFlags.Asleep | TogetherFlags.Inside), .3f);
            Assert.Less(FriendsViewSums.Strength(TogetherFlags.Inside), FriendsViewSums.Strength(TogetherFlags.None));
            // Found from afar, no blinding beside one.
            Assert.AreEqual(1f, FriendsViewSums.Found(40f, 0f), .001f);
            Assert.Less(FriendsViewSums.Found(6f, 1f), .3f);
            Assert.Less(FriendsViewSums.Found(6f, 0f), FriendsViewSums.Found(6f, 1f));
        }

        [Test]
        public void ANameFadesOutByAboutTwentyFiveMetres()
        {
            Assert.AreEqual(1f, FriendsViewSums.Name(3f));
            Assert.AreEqual(1f, FriendsViewSums.Name(FriendsViewSums.NameClear));
            Assert.That(FriendsViewSums.Name(25f), Is.InRange(.05f, .5f));
            Assert.AreEqual(0f, FriendsViewSums.Name(40f));
        }

        [Test]
        public void ALightGoesOutSoftly()
        {
            float level = FriendsViewSums.Level(1f, false, .1f);
            Assert.That(level, Is.InRange(.5f, .99f));
            Assert.AreEqual(0f, FriendsViewSums.Level(level, false, 10f));
            Assert.AreEqual(1f, FriendsViewSums.Level(0f, true, 10f));
        }

        [Test]
        public void TheLanternSwingsOnlyWhileOneWalksAndTheToolOnlyAtADeed()
        {
            Assert.AreEqual(0f, FriendsViewSums.Sway(.5f, 0f));
            Assert.AreNotEqual(0f, FriendsViewSums.Sway(.5f, 1f));
            Assert.AreEqual(0f, FriendsViewSums.Deed("", 1f));
            Assert.AreNotEqual(0f, FriendsViewSums.Deed("chop", 1f));
        }

        [Test]
        public void OnlyTheNearestGetALamp()
        {
            var taken = new bool[4];
            Assert.AreEqual(2, FriendsViewSums.Nearest(new[] { 30f, -1f, 2f, 9f }, FriendsViewSums.Lit, taken));
            CollectionAssert.AreEqual(new[] { false, false, true, true }, taken);
            Assert.AreEqual(0, FriendsViewSums.Nearest(new[] { -1f, -1f, -1f, -1f }, FriendsViewSums.Lit, taken));
        }

        [Test]
        public void NoNameShowsThroughAHill()
        {
            Assert.IsTrue(FriendsViewSums.Seen(0f, 2f, 0f, 10f, 2f, 0f, (x, z) => 0f));
            Assert.IsFalse(FriendsViewSums.Seen(0f, 2f, 0f, 10f, 2f, 0f, (x, z) => x > 4f && x < 6f ? 5f : 0f));
            Assert.IsFalse(FriendsViewSums.Seen(0f, 2f, 0f, 100f, 2f, 0f, (x, z) => 0f));
            // In a cave the ground is overhead: only near ones are named.
            Assert.IsTrue(FriendsViewSums.Seen(0f, 2f, 0f, 5f, 2f, 0f, (x, z) => 20f));
            Assert.IsFalse(FriendsViewSums.Seen(0f, 2f, 0f, 15f, 2f, 0f, (x, z) => 20f));
        }
    }
}
