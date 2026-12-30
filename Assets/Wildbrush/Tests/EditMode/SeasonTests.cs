using System;
using System.IO;
using NUnit.Framework;
using Wildbrush.Scenery.Paint;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The blend from one season to the next, and the tracks left in snow and wet sand.</summary>
    public sealed class SeasonTests
    {
        private static void Run(SeasonGlide glide, Season to, float seconds)
        {
            for (float t = 0f; t < seconds - 1e-4f; t += .1f) glide.Tick(to, .1f);
        }

        /// <summary>The painted cards as raw RGBA, for tools/look/seasons.html (tools/look/seasons.py).</summary>
        [Test, Explicit]
        public void DumpSeasonPictures()
        {
            const string folder = "/storage/tmp-wildbrush/wm-seasons/look";
            Directory.CreateDirectory(folder);
            void Dump(string name, Canvas canvas, int w, int h)
            {
                var texels = canvas.Mips(w, h, .42f)[0];
                var bytes = new byte[w * h * 4];
                for (int i = 0; i < texels.Length; i++)
                {
                    bytes[i * 4] = texels[i].r;
                    bytes[i * 4 + 1] = texels[i].g;
                    bytes[i * 4 + 2] = texels[i].b;
                    bytes[i * 4 + 3] = texels[i].a;
                }
                File.WriteAllBytes($"{folder}/{name}-{w}x{h}.rgba", bytes);
            }
            Dump("pine", Painters.Pine(11, .12f, 205), 512, 1024);
            Dump("birch", Painters.Birch(31), 512, 1024);
            Dump("clump", Painters.Clump(3), 512, 384);
            Dump("bush", Painters.Bush(9, new UnityEngine.Vector3(16, 44, 62), new UnityEngine.Vector3(92, 146, 96)), 512, 384);
            Dump("flowers", Painters.Flowers(6), 512, 384);
            Dump("bare", Painters.BareBirch(31), 256, 512);
            Dump("ridge0", Painters.Ridge(3), 1024, 256);
            Dump("ridge1", Painters.Ridge(8), 1024, 256);
            Dump("ridge2", Painters.Ridge(14), 1024, 256);
            foreach (Season season in (Season[])Enum.GetValues(typeof(Season)))
                Dump("icon" + (int)season, Painters.SeasonIcon(season), 128, 128);
        }

        [Test]
        public void UndoTakesTheSeasonBackAndRedoBringsItAgain()
        {
            var world = new WorldData(7);
            var painting = new Painting(world);
            painting.Change(Season.Autumn);
            painting.Change(Season.Winter);
            Assert.That(painting.Undo().Empty, Is.True);
            Assert.That(world.Season, Is.EqualTo(Season.Autumn));
            painting.Undo();
            Assert.That(world.Season, Is.EqualTo(Season.Summer));
            painting.Redo();
            Assert.That(world.Season, Is.EqualTo(Season.Autumn));
        }

        [Test]
        public void ASeasonComesOnInEightSecondsAndGoesStraightThere()
        {
            var glide = new SeasonGlide();
            glide.Set(Season.Summer);
            Run(glide, Season.Winter, SeasonGlide.Seconds / 2f);
            Assert.That(glide.Winter, Is.EqualTo(.5f).Within(.02f));
            // Not by way of autumn.
            Assert.That(glide.Autumn, Is.Zero);
            Run(glide, Season.Winter, SeasonGlide.Seconds / 2f + .2f);
            Assert.That(glide.Winter, Is.EqualTo(1f));
        }

        [Test]
        public void AChangeOfMindOnTheWayStaysSmoothAndEndsInSummer()
        {
            var glide = new SeasonGlide();
            Run(glide, Season.Autumn, 4f);
            float before = glide.Autumn;
            glide.Tick(Season.Spring, .02f);
            Assert.That(Math.Abs(glide.Autumn - before), Is.LessThan(.01f));
            Assert.That(glide.Autumn + glide.Spring + glide.Winter, Is.LessThanOrEqualTo(1.0001f));
            Run(glide, Season.Summer, SeasonGlide.Seconds + .2f);
            Assert.That(glide.Autumn, Is.Zero);
            Assert.That(glide.Winter, Is.Zero);
            Assert.That(glide.Spring, Is.Zero);
        }

        [Test]
        public void StepsLeaveLeftAndRightPrintsAlongTheWay()
        {
            var trail = new Trail();
            var walker = new object();
            for (int i = 0; i <= 40; i++) trail.Step(walker, 0f, i * .1f, PrintOn.Snow, i);
            Assert.That(trail.Count, Is.GreaterThanOrEqualTo(4));
            for (int i = 1; i < trail.Count; i++)
            {
                Assert.That(Math.Abs(trail[i].X), Is.EqualTo(Trail.Apart).Within(1e-4f));
                Assert.That(trail[i].X, Is.EqualTo(-trail[i - 1].X).Within(1e-4f));
                Assert.That(trail[i].Z, Is.GreaterThan(trail[i - 1].Z));
                Assert.That(trail[i].Yaw, Is.EqualTo(0f).Within(1e-4f));
            }
        }

        [Test]
        public void StandingOrBeingPutDownElsewhereLeavesNothingAndTheTrailStaysShort()
        {
            var trail = new Trail();
            var walker = new object();
            trail.Step(walker, 0f, 0f, PrintOn.Snow, 0f);
            trail.Step(walker, .1f, 0f, PrintOn.Snow, 1f);
            trail.Step(walker, 50f, 0f, PrintOn.Snow, 2f);
            Assert.That(trail.Count, Is.Zero);
            for (int i = 1; i < Trail.Most * 2; i++) trail.Step(walker, 50f + i, 0f, PrintOn.Snow, i);
            Assert.That(trail.Count, Is.EqualTo(Trail.Most));
            trail.Clear();
            Assert.That(trail.Count, Is.Zero);
        }

        [Test]
        public void PrintsNeedSnowOrWetSandUnderFoot()
        {
            var world = new WorldData(7);
            float y = world.Height(0f, 0f);
            Assert.That(Trail.Under(world, 0f, y, 0f), Is.EqualTo(PrintOn.Nothing));
            world.Season = Season.Winter;
            Assert.That(Trail.Under(world, 0f, y, 0f), Is.EqualTo(y > WorldData.WaterLevel + .2f ? PrintOn.Snow : PrintOn.Nothing));
            // On a deck or in the air.
            Assert.That(Trail.Under(world, 0f, y + 1f, 0f), Is.EqualTo(PrintOn.Nothing));
        }
    }
}
