using NUnit.Framework;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    public sealed class GrassTrailTests
    {
        [Test]
        public void PressedGrassHoldsAndThenRisesBack()
        {
            float press = 1f, hold = GrassTrailRules.Hold;
            for (int i = 0; i < 90; i++) GrassTrailRules.Step(ref press, ref hold, 1f / 30f);
            Assert.AreEqual(1f, press, "it stays down for the first three seconds");
            float last = press;
            for (int i = 0; i < 300; i++)
            {
                GrassTrailRules.Step(ref press, ref hold, 1f / 30f);
                Assert.LessOrEqual(press, last);
                Assert.Less(last - press, .02f, "no jump");
                last = press;
            }
            Assert.AreEqual(0f, press);
        }

        [Test]
        public void APauseLeavesThePictureStill()
        {
            float press = .6f, hold = 0f;
            GrassTrailRules.Step(ref press, ref hold, 0f);
            Assert.AreEqual(.6f, press);
            Assert.AreEqual(0f, hold);
        }

        [Test]
        public void TheWindowGoesInWholePixelsAndKeepsTheGroundInPlace()
        {
            int from = GrassTrailRules.Corner(3f);
            for (float eye = 3f; eye < 5f; eye += .013f)
            {
                int corner = GrassTrailRules.Corner(eye), shift = corner - from;
                // The same spot of ground, as a pixel of the window before and of the window now.
                int then = 300, now = then - shift;
                Assert.AreEqual(then, GrassTrailRules.Before(now, shift));
                Assert.AreEqual((from + then) * GrassTrailRules.Pixel, (corner + now) * GrassTrailRules.Pixel);
            }
        }

        [Test]
        public void GroundThatComesIntoTheWindowHasNoOldTrail()
        {
            Assert.AreEqual(-1, GrassTrailRules.Before(GrassTrailRules.Side - 1, 1));
            Assert.AreEqual(-1, GrassTrailRules.Before(0, -1));
            Assert.AreEqual(-1, GrassTrailRules.Before(10, GrassTrailRules.Side));
        }

        [Test]
        public void AStampHasASoftEdge()
        {
            Assert.AreEqual(1f, GrassTrailRules.Soft(0f, .4f));
            Assert.AreEqual(.5f, GrassTrailRules.Soft(.34f, .4f), 1e-4f);
            Assert.AreEqual(0f, GrassTrailRules.Soft(.4f, .4f), 1e-4f);
        }
    }
}
