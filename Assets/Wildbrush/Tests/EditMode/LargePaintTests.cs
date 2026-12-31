using System.IO;
using NUnit.Framework;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>A painter's large world: made in place of a small one, painted out at its edge, undone and saved.</summary>
    public sealed class LargePaintTests
    {
        private const float Out = 600f; // far past the edge of a small world

        private static void Raise(Painting brush)
        {
            brush.Begin(Tool.Forest, 10f, Out, Out * .5f);
            brush.End();
        }

        [Test]
        public void UndoGoesBackToTheSmallWorldAndRedoToTheLargeOne()
        {
            var world = new WorldData(3);
            var brush = new Painting(world);
            brush.Replace(new WorldData(4, WorldData.BigSize));
            Raise(brush);
            var painted = world.Clone();

            brush.Undo();
            brush.Undo();
            Assert.AreEqual(WorldData.SmallSize, world.Size);
            Assert.IsTrue(world.SameAs(new WorldData(3)));

            brush.Redo();
            brush.Redo();
            Assert.AreEqual(WorldData.BigSize, world.Size);
            Assert.IsTrue(world.SameAs(painted));
        }

        [Test]
        public void PaintFarOutIsSavedAndLoaded()
        {
            var world = new WorldData(4, WorldData.BigSize);
            Raise(new Painting(world));
            Assert.IsFalse(world.SameAs(new WorldData(4, WorldData.BigSize)), "nothing was painted");

            string path = Path.GetTempFileName();
            try
            {
                WorldStore.Save(world, path);
                Assert.IsTrue(WorldStore.Load(path).SameAs(world));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Test]
        public void TheMapSeesTheWholeOfAWorldThatGrew()
        {
            var memory = new MapMemory();
            memory.Changed(new WorldData(4));
            Area area = memory.Changed(new WorldData(4, WorldData.BigSize));
            Assert.AreEqual(WorldData.BigSize, area.MaxX - area.MinX);
        }
    }
}
