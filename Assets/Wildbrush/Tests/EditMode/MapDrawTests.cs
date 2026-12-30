using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class MapDrawTests
    {
        /// <summary>The studio as the map sees it.</summary>
        private sealed class Host : IMapHost
        {
            public readonly WorldData World = new WorldData(5);
            public Painting Brush { get; }
            public bool Visiting { get; set; }
            public int Changes;

            public Host() => Brush = new Painting(World);

            public void Painted(Area area) => Changes++;
            public void Edited() => Changes++;
            public void Undo() => Brush.Undo();
            public void Redo() => Brush.Redo();
        }

        private static void Draw(MapDesk desk, MapTool tool, float x0, float z0, float x1, float z1)
        {
            desk.Tool = tool;
            desk.Press(x0, z0);
            for (int i = 1; i <= 10; i++) desk.Drag(x0 + (x1 - x0) * i / 10f, z0 + (z1 - z0) * i / 10f);
            desk.Release(x1, z1);
        }

        private static int At(WorldData world, Layer layer, float x, float z) =>
            world.Maps[(int)layer][WorldData.Cell((int)Math.Floor(x + WorldData.Half), (int)Math.Floor(z + WorldData.Half))];

        private static int Woods(WorldData world, float x, float z) => world.Painted
            .Where(p => p.Recipe != null && p.Recipe.Woods)
            .Select(p => (int)p.At((int)Math.Floor(x + WorldData.Half), (int)Math.Floor(z + WorldData.Half)))
            .DefaultIfEmpty(0).Max();

        [Test]
        public void EachToolDrawsWhatItSays()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            WorldData world = host.World;

            Draw(desk, MapTool.Woods, -100f, 0f, -60f, 0f);
            Assert.That(Woods(world, -80f, 0f), Is.GreaterThan(128), "woods");
            Draw(desk, MapTool.Lake, -20f, 0f, 0f, 0f);
            Assert.That(At(world, Layer.Water, -10f, 0f), Is.GreaterThan(128), "lake");
            Draw(desk, MapTool.Sea, 100f, 0f, 120f, 0f);
            Assert.That(At(world, Layer.Sea, 110f, 0f), Is.GreaterThan(128), "sea");
            Draw(desk, MapTool.Hill, -60f, 70f, -40f, 70f);
            Assert.That(world.Height(-50f, 70f), Is.GreaterThan(4f), "hill");
            Draw(desk, MapTool.Mountain, 40f, 80f, 60f, 80f);
            Assert.That(world.Height(50f, 80f), Is.GreaterThan(16f), "mountain");
            Assert.That(world.Height(50f, 80f), Is.GreaterThan(world.Height(-50f, 70f)), "a mountain is higher than a hill");
            Draw(desk, MapTool.Sand, -60f, -70f, -40f, -70f);
            Assert.That(GroundPaint.Strength((byte)At(world, Layer.Ground, -50f, -70f)), Is.GreaterThan(0), "sand");
            Draw(desk, MapTool.Rock, 0f, -70f, 20f, -70f);
            Assert.That(GroundPaint.Strength((byte)At(world, Layer.Ground, 10f, -70f)), Is.GreaterThan(0), "rock");
            Draw(desk, MapTool.Meadow, -90f, 0f, -70f, 0f);
            Assert.That(Woods(world, -80f, 0f), Is.LessThan(64), "a meadow opens the woods");
        }

        [Test]
        public void LandDrawnIntoWaterPushesItBack()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            Draw(desk, MapTool.Lake, -20f, 0f, 20f, 0f);
            Draw(desk, MapTool.Hill, 0f, -10f, 0f, 10f);
            Assert.That(At(host.World, Layer.Water, 0f, 0f), Is.LessThan(64));
        }

        [Test]
        public void ARiverFlowsOnToTheNextWater()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            Draw(desk, MapTool.Lake, 60f, 0f, 70f, 0f);
            Draw(desk, MapTool.River, -40f, 0f, 0f, 0f);
            for (float x = -30f; x < 55f; x += 5f)
            {
                bool wet = false;
                for (float z = -10f; z <= 10f; z += 1f) wet |= At(host.World, Layer.Water, x, z) > 100;
                Assert.That(wet, Is.True, "no water at " + x);
            }
        }

        [Test]
        public void UndoGivesBackExactlyTheWorldBefore()
        {
            foreach (MapTool tool in Enum.GetValues(typeof(MapTool)))
            {
                if (tool == MapTool.Hand) continue;
                var host = new Host();
                var desk = new MapDesk(host);
                Draw(desk, MapTool.Woods, -30f, 0f, 30f, 0f);
                Draw(desk, MapTool.Lake, -30f, 30f, 30f, 30f);
                WorldData before = host.World.Clone();

                if (tool == MapTool.Boat) Draw(desk, tool, 0f, 30f, 0f, 30f);
                else if (tool == MapTool.Pier) Draw(desk, tool, 0f, 17f, 0f, 17f);
                else if (MapStroke.Paints(tool)) Draw(desk, tool, -20f, 10f, 20f, 20f);
                else Draw(desk, tool, 0f, -50f, 0f, -50f);
                if (host.World.SameAs(before))
                {
                    // A thing that found no place has to have said why.
                    Assert.That(desk.Said, Is.Not.Null, tool + " changed nothing");
                    continue;
                }
                desk.Undo();
                Assert.That(host.World.SameAs(before), Is.True, tool.ToString());
            }
        }

        [Test]
        public void HandworkStaysUnderPaintAndGoesUnderTheEraser()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            WorldData world = host.World;
            Draw(desk, MapTool.Cabin, 0f, 0f, 0f, 0f);
            Assert.That(world.Cabins.Count, Is.EqualTo(1));
            foreach (MapTool tool in new[] { MapTool.Woods, MapTool.Meadow, MapTool.Hill, MapTool.Sand, MapTool.Rock })
            {
                Draw(desk, tool, -30f, 0f, 30f, 0f);
                Assert.That(world.Cabins.Count, Is.EqualTo(1), tool.ToString());
            }
            Draw(desk, MapTool.Lake, -20f, 0f, 20f, 0f);
            Assert.That(world.Cabins.Count, Is.EqualTo(1), "a lake drawn over a cabin keeps it");
            Assert.That(MapDesk.Stranded(world).Count, Is.EqualTo(1), "and the map marks it");
            Draw(desk, MapTool.Open, -20f, 0f, 20f, 0f);
            Assert.That(world.Cabins.Count, Is.EqualTo(0));
        }

        [Test]
        public void AThingIsMovedInOneStep()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            WorldData world = host.World;
            Draw(desk, MapTool.Cabin, 0f, 0f, 0f, 0f);
            WorldData before = world.Clone();
            Draw(desk, MapTool.Hand, 1f, 1f, 40f, 30f);
            Assert.That(world.Cabins.Single().X, Is.EqualTo(40f));
            Assert.That(world.Cabins.Single().Z, Is.EqualTo(30f));
            desk.Undo();
            Assert.That(world.SameAs(before), Is.True);
        }

        [Test]
        public void ATypedNameStaysThroughPainting()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            WorldData world = host.World;
            Draw(desk, MapTool.Lake, -20f, 0f, 20f, 0f);
            var painter = new MapPainter(world, new MapOptions { Width = 320, Names = world.Names });
            painter.Paint();
            int lake = world.Names.FindIndex(n => n.Kind == PlaceKind.Lake || n.Kind == PlaceKind.Pond || n.Kind == PlaceKind.River);
            int land = world.Names.FindIndex(n => n.Kind == PlaceKind.Land);
            Assert.That(desk.Rename(lake, "  Teacup Water "), Is.True);
            Assert.That(desk.Rename(land, "The Long Afternoon"), Is.True);
            Draw(desk, MapTool.Woods, -60f, 40f, 60f, 40f);
            Draw(desk, MapTool.Lake, 20f, 0f, 30f, 10f);
            painter.DirtyAll();
            painter.NamesDue();
            while (painter.Busy) painter.Work(5);
            Assert.That(world.Names.Select(n => n.Text), Does.Contain("Teacup Water").And.Contain("The Long Afternoon"));
            Assert.That(world.Names.Where(n => n.Own).Count(), Is.EqualTo(2));
        }

        [Test]
        public void OnAPhoneTheNamesAreReadableAndInsideTheFrame()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            WorldData world = host.World;
            Draw(desk, MapTool.Woods, -150f, -120f, -150f, 120f);
            Draw(desk, MapTool.Woods, 150f, -120f, 150f, 120f);
            Draw(desk, MapTool.Lake, -20f, 0f, 20f, 0f);
            var painter = new MapPainter(world, new MapOptions { Width = 1115, Lettering = MapLayout.Lettering, Names = world.Names, Handheld = true });
            painter.Paint();
            float least = 1115 * .02f, edge = painter.MapX + painter.MapSide;
            Assert.That(painter.Labels.Count(l => l.Name >= 0), Is.GreaterThan(1));
            foreach (MapLabel l in painter.Labels)
            {
                Assert.That(l.Size, Is.GreaterThanOrEqualTo(least), l.Text);
                if (l.Kind != LabelKind.Land || l.Angle != 0f) continue;
                Assert.That(l.X - l.Width * .4f, Is.GreaterThan(painter.MapX), l.Text);
                Assert.That(l.X + l.Width * .4f, Is.LessThan(edge), l.Text);
            }
            // The legend's words end before the paper does.
            foreach (MapLabel l in painter.Labels.Where(l => l.Kind == LabelKind.Note && l.Left && l.X > edge))
                Assert.That(l.X + l.Text.Length * l.Size * .52f, Is.LessThanOrEqualTo(1115f), l.Text);
        }

        [Test]
        public void AVisitorChangesNothing()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            WorldData world = host.World;
            Draw(desk, MapTool.Cabin, 0f, 0f, 0f, 0f);
            var painter = new MapPainter(world, new MapOptions { Width = 320, Names = world.Names });
            painter.Paint();
            WorldData before = world.Clone();
            string[] names = world.Names.Select(n => n.Text).ToArray();
            host.Changes = 0;
            host.Visiting = true;

            foreach (MapTool tool in Enum.GetValues(typeof(MapTool)))
                Draw(desk, tool, 0f, 0f, 40f, 30f);
            desk.Undo();
            desk.Redo();
            Assert.That(desk.Rename(0, "Mine Now"), Is.False);
            Assert.That(world.SameAs(before), Is.True);
            Assert.That(world.Names.Select(n => n.Text), Is.EqualTo(names));
            Assert.That(host.Changes, Is.EqualTo(0));
        }

        [Test]
        public void GoingThereStaysInTheWorld()
        {
            var desk = new MapDesk(new Host());
            Departure d = desk.GoThere(190f, 0f, 45f);
            Assert.That(d.X, Is.LessThan(WorldData.WalkRadius));
            Assert.That(d.Yaw, Is.EqualTo(45f));
        }

        [Test]
        public void TheMemoryFindsWhatWasPaintedSince()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            var memory = new MapMemory();
            memory.Changed(host.World);
            Assert.That(memory.Changed(host.World).Empty, Is.True);
            Draw(desk, MapTool.Woods, 40f, 40f, 50f, 40f);
            Area area = memory.Changed(host.World);
            Assert.That(area.Empty, Is.False);
            Assert.That(area.MinX, Is.GreaterThan(-20f));
            Assert.That(area.MaxX, Is.InRange(50f, 100f));
            Assert.That(memory.Changed(host.World).Empty, Is.True);
        }

        [Test]
        public void WorkInPiecesPaintsTheSameSheet()
        {
            var host = new Host();
            var desk = new MapDesk(host);
            Draw(desk, MapTool.Lake, -20f, 0f, 20f, 0f);
            Draw(desk, MapTool.Woods, -60f, 40f, 60f, 40f);
            var whole = new MapPainter(host.World, new MapOptions { Width = 320 });
            whole.Paint();
            var pieces = new MapPainter(host.World, new MapOptions { Width = 320 });
            pieces.DirtyAll();
            pieces.NamesDue();
            int calls = 0;
            while (pieces.Busy && calls++ < 100000) pieces.Work(0);
            Assert.That(calls, Is.GreaterThan(20), "many small pieces");
            Assert.That(pieces.Pixels, Is.EqualTo(whole.Pixels));
        }

        [Test]
        public void SightReachesTwentyFourMetres()
        {
            var world = new WorldData(5);
            world.See(4f, 4f);
            bool Seen(float x, float z) => world.WasSeen((int)((x + WorldData.Half) / WorldData.SeenCell), (int)((z + WorldData.Half) / WorldData.SeenCell));
            Assert.That(Seen(24f, 4f), Is.True);
            Assert.That(Seen(4f, -20f), Is.True);
            Assert.That(Seen(44f, 4f), Is.False);
        }
    }
}
