using NUnit.Framework;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    public class PhoneDetailTests
    {
        [Test]
        public void TheFinestStepCutsNothingAndTallThingsAreNeverCut()
        {
            foreach (float tall in new[] { .2f, 1.9f, 2f, 20f })
            {
                Assert.That(PhoneDetail.Reach(400f, tall, PhoneTier.High), Is.EqualTo(400f));
                Assert.That(PhoneDetail.Coarser(tall, PhoneTier.High), Is.EqualTo(1f));
            }
            foreach (PhoneTier tier in new[] { PhoneTier.Low, PhoneTier.Middle })
            {
                Assert.That(PhoneDetail.Reach(400f, PhoneDetail.Small, tier), Is.EqualTo(400f));
                Assert.That(PhoneDetail.Coarser(PhoneDetail.Middling, tier), Is.EqualTo(1f));
            }
        }

        [Test]
        public void SmallThingsStayAtLeastFortyMetresAndNeverReachFurtherThanAsked()
        {
            Assert.That(PhoneDetail.Reach(400f, .5f, PhoneTier.Middle), Is.EqualTo(60f));
            Assert.That(PhoneDetail.Reach(400f, .5f, PhoneTier.Low), Is.EqualTo(40f));
            Assert.That(PhoneDetail.Reach(25f, .5f, PhoneTier.Low), Is.EqualTo(25f));
        }

        [Test]
        public void ThePaceMovesTheThreeSteps()
        {
            var pace = new PhonePace();
            Assert.That(PhoneDetail.Tier, Is.EqualTo(PhoneTier.Middle));
            pace.Measured(3f);
            Assert.That(PhoneDetail.Tier, Is.EqualTo(PhoneTier.Low));
            new PhonePace(FrameRate.SaveBattery);
            Assert.That(PhoneDetail.Tier, Is.EqualTo(PhoneTier.High));
            PhoneDetail.Tier = PhoneTier.Middle;
        }

        [Test]
        public void TheWindowHoldsEveryPatchWithinReach()
        {
            const float size = 24f, keep = 40f, half = 768f;
            const int side = 65;
            foreach (float at in new[] { -800f, -768f, -3.5f, 0f, 11.9f, 300f, 767f, 800f })
            {
                PatchWindow.Of(at, keep, size, half, side, out int from, out int to);
                Assert.That(to - from, Is.LessThanOrEqualTo(4));
                for (int i = 0; i < side; i++)
                    if (System.Math.Abs((i + .5f) * size - half - at) <= keep)
                        Assert.That(i, Is.InRange(from, to), $"at {at}");
            }
        }
    }
}
