using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class MapTests
    {
        private static void Stroke(WorldData world, Tool tool, float radius, params float[] path)
        {
            var brush = new Painting(world);
            brush.Begin(tool, radius, path[0], path[1]);
            for (int i = 2; i < path.Length; i += 2) brush.Extend(path[i], path[i + 1]);
            brush.End();
        }

        private static List<PlaceName> Named(WorldData world, List<PlaceName> names = null)
        {
            names = names ?? new List<PlaceName>();
            var field = new MapField(world);
            field.Read();
            PlaceNames.Refresh(field, names);
            return names;
        }

        private static List<PlaceName> Water(List<PlaceName> names) =>
            names.Where(n => n.Kind == PlaceKind.Lake || n.Kind == PlaceKind.Pond || n.Kind == PlaceKind.River).ToList();

        private static PlaceName Near(List<PlaceName> names, float x, float z) =>
            Water(names).Single(n => (n.X - x) * (n.X - x) + (n.Z - z) * (n.Z - z) < 30f * 30f);

        [Test]
        public void ListsAreLongAndNoNameIsOnTwoOfThem()
        {
            var all = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (PlaceKind kind in Enum.GetValues(typeof(PlaceKind)))
            {
                string[] list = NameLists.Of(kind);
                if (list == null) continue;
                foreach (string name in list) Assert.That(name.Length, Is.LessThanOrEqualTo(WorldData.LongestName - 3), name);
                Assert.That(list.Length, Is.GreaterThanOrEqualTo(40), kind.ToString());
                foreach (string name in list) Assert.That(all.Add(name), Is.True, name);
            }
        }

        [Test]
        public void ASheetNotYetPaintedIsPaperWithNoHoles()
        {
            var painter = new MapPainter(new WorldData(5), new MapOptions { Width = 128 });
            for (int i = 0; i < 3; i++)
            {
                for (int a = 3; a < painter.Pixels.Length; a += 4)
                    if (painter.Pixels[a] != 255)
                        Assert.Fail("a hole at pixel " + a / 4 + " after " + i + " pieces");
                painter.Work(0);
            }
        }

        [Test]
        public void SmallWaterIsAPondAndLargeWaterALake()
        {
            var world = new WorldData(3);
            Stroke(world, Tool.Water, 24f, -60f, 0f, -52f, 0f);
            Stroke(world, Tool.Water, 9f, 50f, 0f);
            List<PlaceName> names = Named(world);
            Assert.That(names.Count(n => n.Kind == PlaceKind.Land), Is.EqualTo(1));
            Assert.That(Near(names, -56f, 0f).Kind, Is.EqualTo(PlaceKind.Lake));
            Assert.That(Near(names, 50f, 0f).Kind, Is.EqualTo(PlaceKind.Pond));
            Assert.That(NameLists.Of(PlaceKind.Lake), Does.Contain(Near(names, -56f, 0f).Text));
            Assert.That(NameLists.Of(PlaceKind.Pond), Does.Contain(Near(names, 50f, 0f).Text));
        }

        [Test]
        public void ALongThinWaterIsARiver()
        {
            var world = new WorldData(3);
            Stroke(world, Tool.Water, 6f, -70f, 0f, -30f, 12f, 10f, -6f, 60f, 4f);
            Assert.That(Water(Named(world)).Select(n => n.Kind), Is.EqualTo(new[] { PlaceKind.River }));
        }

        [Test]
        public void ANameStaysWhilePaintingGoesOnAndGoesWithItsPlace()
        {
            var world = new WorldData(11);
            Stroke(world, Tool.Water, 9f, 0f, 0f);
            List<PlaceName> names = Named(world);
            string first = Water(names).Single().Text;

            // A second water, a wood, and the pond grown into a lake.
            Stroke(world, Tool.Water, 14f, 70f, 40f);
            Stroke(world, Tool.Forest, 20f, -70f, -40f, -40f, -40f);
            Named(world, names);
            Assert.That(Near(names, 0f, 0f).Text, Is.EqualTo(first));
            Stroke(world, Tool.Water, 25f, -6f, 0f, 8f, 4f);
            Named(world, names);
            Assert.That(Near(names, 0f, 0f).Text, Is.EqualTo(first));
            Assert.That(Near(names, 0f, 0f).Kind, Is.EqualTo(PlaceKind.Lake));
            Assert.That(names.Select(n => n.Text).Distinct().Count(), Is.EqualTo(names.Count));
            Assert.That(Named(world, new List<PlaceName>(names)), Is.EqualTo(names), "a second look changes nothing");

            for (int i = 0; i < 6; i++) Stroke(world, Tool.Erase, 30f, -10f, 0f, 14f, 6f);
            Named(world, names);
            Assert.That(names.Select(n => n.Text), Does.Not.Contain(first));
            Assert.That(Water(names).Count, Is.EqualTo(1));
        }

        [Test]
        public void ATypedNameStaysEvenWhenItsPlaceIsGoneAndIsGivenToNoOther()
        {
            var world = new WorldData(11);
            Stroke(world, Tool.Water, 24f, -4f, 0f, 4f, 0f);
            List<PlaceName> names = Named(world);
            int at = names.FindIndex(n => n.Kind == PlaceKind.Lake);
            PlaceName mine = names[at];
            mine.Text = "Bathtub";
            mine.Own = true;
            names[at] = mine;
            Stroke(world, Tool.Water, 20f, 90f, 0f);
            Named(world, names);
            Assert.That(Near(names, 0f, 0f).Text, Is.EqualTo("Bathtub"));
            for (int i = 0; i < 8; i++) Stroke(world, Tool.Erase, 30f, 0f, 0f);
            Named(world, names);
            Assert.That(names.Count(n => n.Text == "Bathtub"), Is.EqualTo(1));
            Assert.That(Water(names).Count, Is.EqualTo(2));
        }

        private static MapOptions Small() => new MapOptions { Width = 384, Half = 128f };

        [TestCase("forest")]
        [TestCase("water")]
        [TestCase("sea")]
        [TestCase("cabin")]
        [TestCase("rock")]
        [TestCase("cliff")]
        public void DrawingAChangeAgainGivesTheSamePictureAsDrawingAll(string what)
        {
            WorldData world = Bay.Make();
            var painter = new MapPainter(world, Small());
            painter.Paint();
            var brush = new Painting(world);
            Tool tool = what == "forest" ? Tool.Forest : what == "water" ? Tool.Water : what == "sea" ? Tool.Sea
                : what == "cabin" ? Tool.Cabin : what == "cliff" ? Tool.Cliff : Tool.BareRock;
            Area area = brush.Begin(tool, 9f, what == "sea" ? -40f : -60f, -50f);
            brush.End();
            Assert.That(area.Empty, Is.False);
            painter.Update(area);
            byte[] updated = (byte[])painter.Pixels.Clone();
            var whole = new MapPainter(world, Small());
            whole.Paint();
            int differ = 0;
            for (int i = 0; i < updated.Length; i++)
                if (updated[i] != whole.Pixels[i])
                    differ++;
            Assert.That(differ, Is.Zero);
        }

        [Test]
        public void DrawingTheMapLeavesTheWorldAsItWas()
        {
            WorldData world = Bay.Make(), before = world.Clone();
            var painter = new MapPainter(world, Small());
            painter.Paint();
            Assert.That(world.SameAs(before), Is.True);
        }

        [Test]
        public void TheBayHasItsSignsAndAPathAndLabelsThatStayOnTheDrawing()
        {
            var painter = new MapPainter(Bay.Make());
            painter.Paint();
            Assert.That(painter.Signs.Select(s => s.Kind).Distinct().Count(), Is.EqualTo(4));
            var field = new MapField(painter.World);
            field.Read();
            List<float[]> paths = MapPaths.Find(field);
            Assert.That(paths.Count, Is.GreaterThanOrEqualTo(1));
            Assert.That(painter.Labels.Any(l => l.Kind == LabelKind.Title), Is.True);
            foreach (MapLabel label in painter.Labels.Where(l => l.Kind == LabelKind.Land || l.Kind == LabelKind.Water))
            {
                Assert.That(label.X, Is.InRange(painter.MapX, painter.MapX + painter.MapSide), label.Text);
                Assert.That(label.Y, Is.InRange(painter.MapY, painter.MapY + painter.MapSide), label.Text);
            }
        }

        private static List<string> Notes(MapPainter painter) => painter.Labels.Where(l => l.Kind == LabelKind.Note).Select(l => l.Text).ToList();

        [Test]
        public void TheLegendListsOnlyWhatIsOnTheMap()
        {
            var world = new WorldData(5);
            var painter = new MapPainter(world, new MapOptions { Width = 384, Half = 128f });
            painter.Paint();
            Assert.That(Notes(painter), Does.Contain("Open ground"));
            foreach (string absent in new[] { "Meadow", "Water", "Sand", "Cabin", "Lighthouse", "Pier", "Boat", "Footpath" })
                Assert.That(Notes(painter), Does.Not.Contain(absent));
            var brush = new Painting(world);
            Area area = brush.Begin(Tool.Water, 14f, 0f, 0f);
            brush.End();
            painter.Update(area);
            Assert.That(Notes(painter), Does.Contain("Water"));

            var bay = new MapPainter(Bay.Make());
            bay.Paint();
            foreach (string there in new[] { "N", "Deep woods", "Water", "Sand", "Cabin", "Lighthouse", "Pier", "Boat", "Footpath" })
                Assert.That(Notes(bay), Does.Contain(there));
        }

        [Test]
        public void TheSeaAndTheFarWoodsAreNamed()
        {
            var painter = new MapPainter(Bay.Make());
            painter.Paint();
            PlaceName sea = painter.Names.Single(n => n.Kind == PlaceKind.Sea);
            Assert.That(painter.Labels.Select(l => l.Text), Does.Contain(sea.Text));
            Assert.That(painter.Names.Count(n => n.Kind == PlaceKind.Wood && n.X * n.X + n.Z * n.Z > 165f * 165f), Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void AnInletIsABayAndAHeadlandACape()
        {
            var world = new WorldData(9);
            // Sea east of x = 20, but for a narrow tongue of land out into it and a round bite out of the land.
            for (int cz = 0; cz < WorldData.Size; cz++)
            for (int cx = 0; cx < WorldData.Size; cx++)
            {
                float x = cx + .5f - WorldData.Half, z = cz + .5f - WorldData.Half;
                bool sea = x > 20f && !(x < 70f && Math.Abs(z - 40f) < 8f) || (x - 16f) * (x - 16f) + (z + 40f) * (z + 40f) < 26f * 26f;
                if (sea) world.Maps[(int)Layer.Sea][WorldData.Cell(cx, cz)] = 255;
            }
            world.Coast.Dirty();
            var painter = new MapPainter(world);
            painter.Paint();
            foreach (PlaceKind kind in new[] { PlaceKind.Bay, PlaceKind.Cape, PlaceKind.Sea })
            {
                Assert.That(painter.Names.Any(n => n.Kind == kind), Is.True, kind.ToString());
                Assert.That(painter.Labels.Select(l => l.Text).Intersect(painter.Names.Where(n => n.Kind == kind).Select(n => n.Text)), Is.Not.Empty, kind.ToString());
            }
        }

        [Test]
        public void AStraightShoreHasNeitherBayNorCape()
        {
            var world = new WorldData(9);
            for (int cz = 0; cz < WorldData.Size; cz++)
            for (int cx = WorldData.Size / 2 + 20; cx < WorldData.Size; cx++)
                world.Maps[(int)Layer.Sea][WorldData.Cell(cx, cz)] = 255;
            world.Coast.Dirty();
            Assert.That(Named(world).Select(n => n.Kind), Has.None.EqualTo(PlaceKind.Bay).And.None.EqualTo(PlaceKind.Cape));
        }

        [Test]
        public void WhereTheWalkerHasNotBeenThereIsOnlyPencil()
        {
            var options = new MapOptions { Width = 384, Half = 128f, Frame = false, Seen = (x, z) => false };
            var painter = new MapPainter(Bay.Make(), options);
            painter.Paint();
            Assert.That(painter.Signs, Is.Empty);
            Assert.That(painter.Labels, Is.Empty);
            // Out at sea there is paper, not blue water.
            painter.ToPixel(90f, -40f, out float x, out float y);
            int i = ((int)y * painter.Width + (int)x) * 4;
            Assert.That((int)painter.Pixels[i], Is.GreaterThan(painter.Pixels[i + 2] + 15));
        }
    }
}
