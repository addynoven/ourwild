using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class GestureTests
    {
        private static PaintGesture Hand(List<string> said) => new PaintGesture
        {
            Pointer = (word, x, y) => said.Add(word),
            Pinch = (x, y, spread, turn) => said.Add("pinch")
        };

        [Test]
        public void TwoFingersOneAfterTheOtherLeaveNoDab()
        {
            var said = new List<string>();
            PaintGesture hand = Hand(said);
            hand.Down(1, 100, 100, 0f);
            hand.Move(1, 103, 101, .03f);
            hand.Down(2, 200, 100, .06f);
            hand.Move(2, 260, 100, .08f);
            hand.Up(1, 103, 101);
            hand.Move(2, 300, 100, .1f);
            hand.Up(2, 300, 100);
            Assert.That(said, Is.EqualTo(new[] { "pinch" }));
        }

        [Test]
        public void ATapIsOneDabAndAHeldFingerPaints()
        {
            var said = new List<string>();
            PaintGesture hand = Hand(said);
            hand.Down(1, 50, 60, 0f);
            hand.Up(1, 50, 60);
            Assert.That(said, Is.EqualTo(new[] { "down", "up" }));
            said.Clear();
            hand.Down(1, 50, 60, 1f);
            hand.Tick(1.1f);
            Assert.That(said, Is.Empty);
            hand.Tick(1.4f);
            Assert.That(said, Is.EqualTo(new[] { "down" }));
        }

        [Test]
        public void TheStickRestsWalksAndRuns()
        {
            var rest = ThumbStick.Of(3, 3, 64);
            Assert.That((rest.x, rest.y), Is.EqualTo((0f, 0f)));
            var walk = ThumbStick.Of(0, -32, 64);
            Assert.That((walk.y, walk.run), Is.EqualTo((.5f, false)));
            var run = ThumbStick.Of(0, -200, 64);
            Assert.That((run.y, run.run, run.knobY), Is.EqualTo((1f, true, -64f)));
        }
    }
}
