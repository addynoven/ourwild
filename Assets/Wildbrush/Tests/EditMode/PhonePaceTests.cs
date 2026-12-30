using NUnit.Framework;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    public class PhonePaceTests
    {
        [Test]
        public void AVerySlowPhoneGoesStraightToTheCoarsestAndStaysThere()
        {
            var pace = new PhonePace();
            Assert.That(pace.Measured(3f), Is.True);
            Assert.That(pace.Step, Is.EqualTo(PhonePace.Steps.Length - 1));
            Assert.That(pace.Measured(5f), Is.False);
            Assert.That(pace.Step, Is.EqualTo(PhonePace.Steps.Length - 1));
        }

        [Test]
        public void ItDrawsFinerOnlyAfterALongSteadyStretchNearThirty()
        {
            var pace = new PhonePace();
            for (int i = 0; i < 20; i++) pace.Measured(28f);
            Assert.That(pace.Step, Is.EqualTo(PhonePace.Start), "28 is not steady enough");
            for (int i = 0; i < 5; i++) Assert.That(pace.Measured(30f), Is.False);
            Assert.That(pace.Measured(30f), Is.True);
            Assert.That(pace.Step, Is.EqualTo(PhonePace.Start - 1));
        }

        [Test]
        public void AStepThatWasTooSlowIsNotTriedAgain()
        {
            var pace = new PhonePace();
            pace.Measured(20f);
            for (int i = 0; i < 30; i++) pace.Measured(30f);
            Assert.That(pace.Step, Is.EqualTo(PhonePace.Start + 1));
        }
    }
}
