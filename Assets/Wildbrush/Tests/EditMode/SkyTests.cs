using System.Collections.Generic;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class SkyTests
    {
        [TestCase(870f, 400f, 1f)]
        [TestCase(1305f, 600f, 1.5f)]
        [TestCase(720f, 360f, 1f)]
        [TestCase(1280f, 720f, 1f)]
        public void ThePanelFitsAndItsButtonsDoNotMeet(float wide, float high, float unit)
        {
            var sky = new SkyPanel(wide, high, unit, 14f * unit, 74f * unit, true, false);
            var all = new List<PageRect>(sky.Times) { sky.Switch };
            all.AddRange(sky.Seasons);
            for (int i = 0; i < all.Count; i++)
            {
                PageRect a = all[i];
                Assert.That(a.W >= 44f * unit * .9f && a.H >= 44f * unit * .9f, "button " + i + " small");
                Assert.That(a.X >= 0f && a.Y >= 0f && a.X + a.W <= wide && a.Y + a.H <= high, "button " + i + " cut");
                for (int j = i + 1; j < all.Count; j++)
                {
                    PageRect b = all[j];
                    Assert.That(a.X + a.W <= b.X || b.X + b.W <= a.X || a.Y + a.H <= b.Y || b.Y + b.H <= a.Y, "buttons " + i + " and " + j);
                }
            }
        }

        [Test]
        public void ASharedWorldHasNoSeasonRow()
        {
            var own = new SkyPanel(870f, 400f, 1f, 14f, 74f, true, false);
            var shared = new SkyPanel(870f, 400f, 1f, 14f, 74f, false, false);
            Assert.That(shared.Seasons, Is.Null);
            Assert.That(shared.Panel.H, Is.LessThan(own.Panel.H));
        }

        [TestCase(6f, 0)]
        [TestCase(12f, 1)]
        [TestCase(17f, 2)]
        [TestCase(23f, 3)]
        [TestCase(2f, 3)]
        public void TheHourBelongsToTheNearestPart(float hour, int part) => Assert.That(SkyPanel.Part(hour), Is.EqualTo(part));

        [Test]
        public void APressGoesStraightToThatTime()
        {
            var world = new WorldData(3) { Hour = 17f, Stopped = true };
            var clock = new DayClock();
            clock.GoTo(world, 6f);
            Assert.That(clock.Aim(world), Is.EqualTo(6f).Within(.01f));
            for (int i = 0; i < 100; i++) clock.Tick(world, .1f);
            Assert.That(world.Hour, Is.EqualTo(6f).Within(.01f));
        }
    }
}
