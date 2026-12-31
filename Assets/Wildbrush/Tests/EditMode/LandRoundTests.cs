using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.Land;

namespace Wildbrush.Tests
{
    public sealed class LandRoundTests
    {
        /// <summary>A clock on which every thing done takes this long.</summary>
        private static List<int> Run(Round<int> round, double budget, double each, out int frames)
        {
            var done = new List<int>();
            double now = 0;
            frames = 0;
            bool whole = false;
            while (!whole && frames < 1000)
            {
                whole = round.Step(budget, () => now, i =>
                {
                    done.Add(i);
                    now += each;
                });
                frames++;
            }
            return done;
        }

        [Test]
        public void AllAreDoneOnceAndInOrderOverSeveralFrames()
        {
            var round = new Round<int>();
            round.Begin(new[] { 5, 3, 9, 1, 7 });

            List<int> done = Run(round, 1.0, .5, out int frames);

            Assert.That(done, Is.EqualTo(new[] { 5, 3, 9, 1, 7 }));
            Assert.That(frames, Is.EqualTo(3));
        }

        [Test]
        public void OneThingIsDoneEvenWhenItAloneIsOverTheBudget()
        {
            var round = new Round<int>();
            round.Begin(new[] { 1, 2, 3 });

            List<int> done = Run(round, 1.0, 40.0, out int frames);

            Assert.That(done, Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(frames, Is.EqualTo(3));
        }

        [Test]
        public void TheRoundKeepsWhatWasThereWhenItBegan()
        {
            var live = new List<int> { 1, 2 };
            var round = new Round<int>();
            round.Begin(live);
            live.Add(3);
            live.RemoveAt(0);

            Assert.That(Run(round, 10.0, .1, out _), Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void ANewRoundStartsFromTheFirstAndAnEmptyOneIsWholeAtOnce()
        {
            var round = new Round<int>();
            round.Begin(new[] { 1, 2, 3 });
            round.Step(0.0, () => 0.0, _ => { });
            round.Begin(new[] { 4, 5 });
            Assert.That(Run(round, 10.0, .1, out _), Is.EqualTo(new[] { 4, 5 }));

            round.Begin(new int[0]);
            Assert.That(round.Step(1.0, () => 0.0, _ => Assert.Fail()), Is.True);
        }
    }
}
