using System;
using System.Linq;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class ShoreTests
    {
        /// <summary>Flat ground raised this many metres, as far as the lake can matter.</summary>
        private static WorldData Plateau(float metres)
        {
            var world = new WorldData(5);
            for (int z = 0; z < WorldData.Size; z++)
            for (int x = 0; x < WorldData.Size; x++)
                world.Land[WorldData.Cell(x, z)] = (short)((int)Math.Round((metres - world.Base(x + .5f - WorldData.Half, z + .5f - WorldData.Half)) * 4f) * 4);
            return world;
        }

        private static void Lake(Painting brush, Tool tool, float radius)
        {
            brush.Begin(tool, radius, -12f, 0f);
            brush.Extend(12f, 0f);
            brush.End();
        }

        [TestCase(3f)]
        [TestCase(8f)]
        [TestCase(20f)]
        public void ALakeOnHighGroundLiesInAGentleValley(float high)
        {
            WorldData world = Plateau(high), before = world.Clone();
            var brush = new Painting(world);
            Lake(brush, Tool.Water, 13f);
            Assert.That(world.Height(0f, 0f), Is.LessThan(WorldData.WaterLevel - .5f), "water in the middle");

            // Walk in from far off along eight ways, half a metre at a time.
            for (int way = 0; way < 8; way++)
            {
                float dx = (float)Math.Cos(way * Math.PI / 4), dz = (float)Math.Sin(way * Math.PI / 4);
                float last = world.Height(dx * 110f, dz * 110f);
                Assert.That(last, Is.GreaterThan(high - .6f), "the land far off stays");
                bool reached = false;
                for (float r = 109.5f; r >= 0f && !reached; r -= .5f)
                {
                    float h = world.Height(dx * r, dz * r);
                    reached = h < WorldData.WaterLevel;
                    // Under water the bank may fall a little faster.
                    if (!reached) Assert.That(Math.Abs(h - last) / .5f, Is.LessThan(1f), $"way {way} at {r} m");
                    last = h;
                }
                Assert.That(reached, Is.True, "way " + way);
            }

            // No wall anywhere on the shore.
            float steepest = 0f;
            for (float z = -100f; z <= 100f; z += 1f)
            for (float x = -100f; x <= 100f; x += 1f)
            {
                float h = world.Height(x, z);
                if (h < WorldData.WaterLevel) continue;
                float gx = (world.Height(x + 1f, z) - world.Height(x - 1f, z)) * .5f, gz = (world.Height(x, z + 1f) - world.Height(x, z - 1f)) * .5f;
                if (world.Height(x + 1f, z) < WorldData.WaterLevel || world.Height(x - 1f, z) < WorldData.WaterLevel
                    || world.Height(x, z + 1f) < WorldData.WaterLevel || world.Height(x, z - 1f) < WorldData.WaterLevel) continue;
                steepest = Math.Max(steepest, (float)Math.Sqrt(gx * gx + gz * gz));
            }
            Assert.That(steepest, Is.LessThan(.95f));

            brush.Undo();
            Assert.That(world.SameAs(before), Is.True, "one undo takes back water and valley");
        }

        [Test]
        public void TheMapsLakeAndRiverDoTheSameAndACabinStaysOnTheGround()
        {
            foreach (MapTool tool in new[] { MapTool.Lake, MapTool.River })
            {
                WorldData world = Plateau(10f);
                world.Cabins.Add(new Cabin { X = 0f, Z = 24f });
                WorldData before = world.Clone();
                var brush = new Painting(world);
                var stroke = new MapStroke(brush);
                stroke.Begin(tool, -20f, 0f);
                stroke.Extend(20f, 0f);
                stroke.End();
                Assert.That(world.Height(0f, 24f), Is.LessThan(7f), tool + ": the ground under the cabin came down");
                Assert.That(Math.Abs(world.Height(-3f, 24f) - world.Height(3f, 24f)), Is.LessThan(.8f), "level under the cabin");
                Assert.That(Math.Abs(world.Height(0f, 21f) - world.Height(0f, 27f)), Is.LessThan(.8f), "level under the cabin");
                Assert.That(MapDesk.Stranded(world), Is.Empty);
                brush.Undo();
                Assert.That(world.SameAs(before), Is.True);
            }
        }

        [Test]
        public void OnTheNaturalMeadowNothingIsDug()
        {
            var world = new WorldData(5);
            Lake(new Painting(world), Tool.Water, 13f);
            Assert.That(world.Land.All(v => v == 0), Is.True);
        }

        [Test]
        public void AMadeWorldIsFoundByChanceUntilSomebodyDrawsInIt()
        {
            var world = new WorldData(5) { MadeFrom = "moon-ginger-4697-fell-apple" };
            string Line() => Subtitle(world);
            Assert.That(Line(), Does.StartWith("found by chance"));
            var brush = new Painting(world);
            Lake(brush, Tool.Water, 9f);
            Assert.That(Line(), Does.StartWith("painted by hand"));
            Assert.That(world.Code, Is.EqualTo("moon-ginger-4697-fell-apple"));
            WorldData read = world.Clone();
            Assert.That(read.Untouched, Is.False);
            brush.Undo();
            Assert.That(world.MadeFrom, Is.EqualTo("moon-ginger-4697-fell-apple"));
            Assert.That(Line(), Does.StartWith("found by chance"));
            Assert.That(Subtitle(new WorldData(5)), Does.StartWith("painted by hand"));
        }

        private static string Subtitle(WorldData world)
        {
            var painter = new MapPainter(world, new MapOptions { Width = 320 });
            painter.Paint();
            return painter.Labels.Single(l => l.Kind == LabelKind.Subtitle).Text;
        }

        [Test]
        public void TheSeasNameLiesOnOpenWaterAndASmallLakesBesideIt()
        {
            var world = new WorldData(9);
            var brush = new Painting(world);
            // An island: sea all round a middle that stays land.
            for (int turn = 0; turn < 72; turn++)
            for (float r = 75f; r < 175f; r += 22f)
            {
                float a = turn * (float)Math.PI / 36f;
                brush.Begin(Tool.Sea, 30f, (float)Math.Cos(a) * r, (float)Math.Sin(a) * r);
                brush.End();
            }
            brush.Begin(Tool.Water, 11f, 0f, 0f);
            brush.End();
            var painter = new MapPainter(world, new MapOptions { Width = 1024 });
            painter.Paint();
            var field = new MapField(world);
            field.Read();

            int seen = 0;
            foreach (MapLabel label in painter.Labels.Where(l => l.Name >= 0 && l.Kind == LabelKind.Water))
            {
                PlaceKind kind = painter.Names[label.Name].Kind;
                int wet = 0, all = 0;
                double turn = label.Angle * Math.PI / 180;
                for (int i = 0; i <= 20; i++)
                {
                    float along = (i / 20f - .5f) * label.Width;
                    painter.ToWorld(label.X + (float)Math.Cos(turn) * along, label.Y + (float)Math.Sin(turn) * along, out float x, out float z);
                    all++;
                    if (MapField.At(field.Wet, x, z) > 0f) wet++;
                }
                if (kind == PlaceKind.Sea || kind == PlaceKind.Bay) Assert.That(wet, Is.EqualTo(all), label.Text);
                else
                {
                    // In the lake or close beside it, never half across its shore.
                    Assert.That(wet == 0 || wet == all, Is.True, label.Text);
                    painter.ToPixel(0f, 0f, out float px, out float py);
                    Assert.That(Math.Abs(label.Y - py), Is.LessThan(90f), label.Text + " is near its lake");
                }
                seen++;
            }
            Assert.That(seen, Is.GreaterThanOrEqualTo(2));
        }
    }
}
