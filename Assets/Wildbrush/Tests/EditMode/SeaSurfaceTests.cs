using System;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The height of the sea's surface, as C# gives it to whatever floats.</summary>
    public sealed class SeaSurfaceTests
    {
        private static WorldData Coasted()
        {
            var world = new WorldData(7);
            var brush = new Painting(world);
            foreach (float x in new[] { 45f, 90f, 135f })
            {
                brush.Begin(Tool.Sea, 30f, x, -90f);
                brush.Extend(x, 90f);
                brush.End();
            }
            return world;
        }

        private static float WaterEdge(WorldData world)
        {
            float x = 40f;
            while (world.Coast.At(x, 0f) > 0f) x -= .25f;
            return x;
        }

        [Test]
        public void WithoutASeaTheSurfaceIsFlat()
        {
            var world = new WorldData(7);
            for (float t = 0f; t < 20f; t += 1.3f)
                Assert.That(SeaSurface.Height(world.Coast, 12f, 5f, t), Is.EqualTo(0f));
        }

        [Test]
        public void OutAtSeaItSwellsGentlyAndOnLandItDoesNot()
        {
            WorldData world = Coasted();
            float low = 0f, high = 0f, edge = WaterEdge(world);
            for (float t = 0f; t < 60f; t += .1f)
            {
                float h = SeaSurface.Height(world.Coast, 80f, 0f, t);
                low = Math.Min(low, h);
                high = Math.Max(high, h);
                Assert.That(SeaSurface.Height(world.Coast, edge - 5f, 0f, t), Is.EqualTo(0f), "on land");
            }
            Assert.That(high, Is.InRange(.05f, .25f));
            Assert.That(low, Is.InRange(-.25f, -.05f));
        }

        [Test]
        public void BreakersRiseNearTheBeachAndEachIsDifferent()
        {
            WorldData world = Coasted();
            float spot = WaterEdge(world) + 3f;
            var tops = new float[12];
            for (int wave = 0; wave < tops.Length; wave++)
            for (float t = 0f; t < 5.4f; t += .05f)
                tops[wave] = Math.Max(tops[wave], SeaSurface.Height(world.Coast, spot, 0f, wave * 5.4f + t));
            float least = float.MaxValue, most = 0f;
            foreach (float top in tops)
            {
                least = Math.Min(least, top);
                most = Math.Max(most, top);
            }
            Assert.That(most, Is.InRange(.08f, .5f));
            Assert.That(most - least, Is.GreaterThan(.03f));
        }

        [Test]
        public void TheSameWorldAndTimeGiveTheSameSurfaceWithoutJumps()
        {
            WorldData one = Coasted(), two = Coasted();
            float spot = WaterEdge(one) + 2f, last = SeaSurface.Height(one.Coast, spot, 3f, 0f);
            for (float t = 1f / 60f; t < 30f; t += 1f / 60f)
            {
                float h = SeaSurface.Height(one.Coast, spot, 3f, t);
                Assert.That(h, Is.EqualTo(SeaSurface.Height(two.Coast, spot, 3f, t)));
                Assert.That(Math.Abs(h - last), Is.LessThan(.06f), "at " + t);
                last = h;
            }
        }
    }
}
