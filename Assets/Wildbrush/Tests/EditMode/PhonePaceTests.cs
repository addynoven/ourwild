using NUnit.Framework;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    public class PhonePaceTests
    {
        private static void Run(PhonePace pace, float rate, int times)
        {
            for (int i = 0; i < times; i++) pace.Measured(rate);
        }

        [Test]
        public void AutomaticStartsInTheMiddleAimingAtSixtyAndClimbsWhileItHolds()
        {
            var pace = new PhonePace();
            Assert.That((pace.Step, pace.Target), Is.EqualTo((PhonePace.Middle, 60)));
            Run(pace, 60f, 100);
            Assert.That((pace.Step, pace.Target), Is.EqualTo((0, 60)));
        }

        [Test]
        public void WhereSixtyCannotBeHeldItIsThirtyAtTheFinestForGood()
        {
            var pace = new PhonePace();
            Run(pace, 45f, 4);
            Assert.That((pace.Step, pace.Target), Is.EqualTo((0, 30)));
            Run(pace, 30f, 100);
            Assert.That((pace.Step, pace.Target), Is.EqualTo((0, 30)), "no way back to 60");
        }

        [Test]
        public void OneSlowStretchAtSixtyIsForgiven()
        {
            var pace = new PhonePace();
            pace.Measured(50f);
            pace.Measured(60f);
            pace.Measured(50f);
            Assert.That((pace.Step, pace.Target), Is.EqualTo((PhonePace.Middle, 60)));
        }

        [Test]
        public void AFinerStepThatWasTooSlowIsNotTriedAgain()
        {
            var pace = new PhonePace();
            Run(pace, 60f, 6); // one finer
            Run(pace, 50f, 2); // too fine
            Run(pace, 60f, 100);
            Assert.That((pace.Step, pace.Target), Is.EqualTo((PhonePace.Middle, 60)));
        }

        [Test]
        public void AVerySlowPhoneGoesStraightToTheCoarsestAtThirty()
        {
            var pace = new PhonePace();
            Assert.That(pace.Measured(3f), Is.True);
            Assert.That((pace.Step, pace.Target), Is.EqualTo((PhonePace.Steps.Length - 1, 30)));
            Assert.That(pace.Measured(5f), Is.False);
        }

        [Test]
        public void SmoothKeepsAimingAtSixtyAndSaveBatteryAtThirty()
        {
            var smooth = new PhonePace(FrameRate.Smooth);
            Run(smooth, 40f, 20);
            Assert.That((smooth.Step, smooth.Target), Is.EqualTo((PhonePace.Steps.Length - 1, 60)));

            var battery = new PhonePace(FrameRate.SaveBattery);
            Assert.That((battery.Step, battery.Target), Is.EqualTo((0, 30)));
            battery.Measured(22f);
            Assert.That(battery.Step, Is.EqualTo(0), "one slow stretch is not five seconds");
            battery.Measured(22f);
            Assert.That((battery.Step, battery.Target), Is.EqualTo((1, 30)));
        }
    }
}
