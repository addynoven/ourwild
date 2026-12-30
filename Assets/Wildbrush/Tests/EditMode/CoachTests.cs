using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class CoachTests
    {
        private static Coach Arrived(Coach coach = null)
        {
            coach ??= new Coach();
            coach.Arrive();
            return coach;
        }

        [Test]
        public void HintsStayFourSecondsAndNeverComeBackByThemselves()
        {
            Coach coach = Arrived();
            Assert.That(coach.Hint(Lesson.Move) && coach.Hint(Lesson.Look) && coach.Hint(Lesson.Jump) && coach.Buttons);
            coach.Tick(Coach.Stays + .1f);
            Assert.That(coach.Hint(Lesson.Move) || coach.Buttons, Is.False);
            // Standing still brings nothing back.
            coach.Tick(600f);
            Assert.That(coach.Hint(Lesson.Move) || coach.Buttons, Is.False);
        }

        [Test]
        public void ALearnedHintGoesAtOnceAndForGood()
        {
            Coach coach = Arrived();
            coach.Did(Lesson.Move);
            Assert.That(coach.Hint(Lesson.Move), Is.False);
            Assert.That(coach.Hint(Lesson.Look));
            var later = new Coach(coach.Keep());
            later.Arrive();
            Assert.That(later.Hint(Lesson.Move), Is.False);
            Assert.That(later.Hint(Lesson.Jump));
        }

        [Test]
        public void AnUnusedHintComesThreeArrivalsAtMost()
        {
            var coach = new Coach();
            for (int i = 0; i < Coach.Arrivals; i++)
            {
                coach = Arrived(new Coach(coach.Keep()));
                Assert.That(coach.Hint(Lesson.Jump), "arrival " + i);
            }
            coach = Arrived(new Coach(coach.Keep()));
            Assert.That(coach.Hint(Lesson.Jump) || coach.Buttons, Is.False);
        }

        [Test]
        public void ATapBringsTheButtonsBackWithoutWords()
        {
            Coach coach = Arrived();
            coach.Tick(10f);
            coach.Tap();
            Assert.That(coach.Buttons);
            Assert.That(coach.Hint(Lesson.Move) || coach.Hint(Lesson.Jump), Is.False);
            coach.Tick(Coach.Recall + .1f);
            Assert.That(coach.Buttons, Is.False);
        }

        [Test]
        public void AlwaysKeepsTheButtonsAndIsKept()
        {
            var coach = new Coach { Always = true };
            coach.Tick(100f);
            Assert.That(coach.Buttons);
            Assert.That(new Coach(coach.Keep()).Always);
            Assert.That(new Coach("nonsense").Always, Is.False);
        }

        [Test]
        public void AThingIsNamedTwiceAndThenOnlyDotted()
        {
            var coach = new Coach();
            for (int time = 0; time < 4; time++)
            {
                coach = new Coach(coach.Keep());
                Assert.That(coach.Near("door"), Is.EqualTo(time < Coach.Words), "time " + time);
                Assert.That(coach.Near("door"), Is.EqualTo(time < Coach.Words), "still there");
            }
            Assert.That(coach.Near("boat"), "another kind has its own two");
        }

        [Test]
        public void LookingAwayForAMomentIsNotANewTime()
        {
            var coach = new Coach();
            for (int i = 0; i < 6; i++)
            {
                Assert.That(coach.Near("lamp"), "glance " + i);
                coach.Near(null);
                coach.Tick(1f);
            }
            coach.Tick(Coach.SameThing);
            Assert.That(coach.Near("lamp"), "the second time");
            coach.Near(null);
            coach.Tick(Coach.SameThing + 1f);
            Assert.That(coach.Near("lamp"), Is.False);
        }

        [TestCase("E  open the door", "door")]
        [TestCase("E  put the great light out", "light")]
        [TestCase("E  light the great lamp", "light")]
        [TestCase("E  lamp on", "lamp")]
        [TestCase("E  row", "boat")]
        [TestCase("W S row  ·  A D turn  ·  E get out", "oars")]
        [TestCase("E  sleep until morning", "bed")]
        public void LinesAreSortedByTheirThing(string line, string kind) => Assert.That(Coach.Kind(line), Is.EqualTo(kind));

        [Test]
        public void ADragIsNotATap()
        {
            Assert.That(Coach.IsTap(.12f, 3f));
            Assert.That(Coach.IsTap(.12f, 30f), Is.False);
            Assert.That(Coach.IsTap(.8f, 0f), Is.False);
        }
    }
}
