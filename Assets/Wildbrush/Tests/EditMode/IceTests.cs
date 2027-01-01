using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>A round lake in the meadow: water all year, ice to walk on in winter.</summary>
    public sealed class IceTests
    {
        private static WorldData Lake(Season season)
        {
            var world = new WorldData(5) { Season = season };
            byte[] water = world.Maps[(int)Layer.Water];
            for (int z = 0; z < world.Size; z++)
            for (int x = 0; x < world.Size; x++)
            {
                float dx = x + .5f - world.Half, dz = z + .5f - world.Half;
                if (dx * dx + dz * dz < 20f * 20f) water[world.Cell(x, z)] = 255;
            }
            return world;
        }

        private static Explorer Walker(WorldData world, Vector3 at)
        {
            var walker = new Explorer(world, new Vector3(40f, 0f, 40f), 0f) { Earthbound = true, Solids = p => p };
            walker.Put(at, 0f, 0f, false);
            return walker;
        }

        private static void Walk(Explorer walker, float seconds)
        {
            var controls = new Controls { Stick = new Vector2(0f, 1f) };
            for (float t = 0f; t < seconds; t += 1f / 30f) walker.Step(controls, 1f / 30f);
        }

        [Test]
        public void InWinterOneWalksOverTheLake()
        {
            WorldData world = Lake(Season.Winter);
            Explorer walker = Walker(world, new Vector3(0f, world.Height(0f, -26f), -26f));
            Walk(walker, 12f);
            Assert.That(walker.Position.z, Is.GreaterThan(-5f));
            Assert.AreEqual(Explorer.IceTop, walker.Position.y, .001f);
            Assert.IsTrue(walker.OnIce);
        }

        [Test]
        public void InSummerTheSameLakeIsStillTooDeep()
        {
            WorldData world = Lake(Season.Summer);
            Explorer walker = Walker(world, new Vector3(0f, world.Height(0f, -26f), -26f));
            Walk(walker, 12f);
            Assert.IsFalse(walker.OnIce);
            Assert.IsFalse(Explorer.IceAt(world, 0f, 0f));
            Assert.That(walker.Position.y, Is.LessThan(WorldData.WaterLevel + .05f));
        }

        [Test]
        public void TheSeaStaysOpen()
        {
            var world = new WorldData(5) { Season = Season.Winter };
            byte[] sea = world.Maps[(int)Layer.Sea];
            for (int z = 0; z < world.Size / 2; z++)
            for (int x = 0; x < world.Size; x++) sea[world.Cell(x, z)] = 255;
            world.Coast.Dirty();
            Assert.That(world.Height(0f, -40f), Is.LessThan(WorldData.WaterLevel));
            Assert.IsFalse(Explorer.IceAt(world, 0f, -40f));
        }

        [Test]
        public void ABoatInTheIceIsNotRowed()
        {
            WorldData world = Lake(Season.Winter);
            world.Things.Add(new Thing { Kind = ThingKind.Boat, X = 0f, Z = 0f });
            Explorer walker = Walker(world, new Vector3(1.5f, Explorer.IceTop, 0f));
            Assert.AreEqual(0, walker.BoatNear());
            Assert.AreEqual(1, walker.FrozenBoatNear());
            Assert.IsFalse(walker.Board(1));
            world.Season = Season.Summer;
            Assert.AreEqual(1, walker.BoatNear());
            Assert.AreEqual(0, walker.FrozenBoatNear());
            Assert.IsTrue(walker.Board(1));
            world.Season = Season.Winter;
            walker.Step(default, 1f / 30f);
            Assert.AreEqual(0, walker.Rowing);
        }

        [Test]
        public void AHoleStaysUntilTheNextMorning()
        {
            var holes = new IceHoles();
            Assert.IsTrue(holes.Add(new IceHole { X = 3f, Z = 4f, Until = IceHoles.NextMorning(2, 6) }));
            Assert.IsFalse(holes.Add(new IceHole { X = 3.2f, Z = 4f, Until = 90 }), "the same hole twice");
            holes.Freeze(2 * 24 + 29);
            Assert.IsTrue(holes.Near(3f, 4.5f, 1f, out _));
            holes.Freeze(3 * 24 + 6);
            Assert.AreEqual(0, holes.All.Count);
        }

        [Test]
        public void HolesGoIntoTheSaveAndComeBack()
        {
            var holes = new IceHoles();
            holes.Add(new IceHole { X = 3f, Z = 4f, Until = 78 });
            var bytes = new MemoryStream();
            holes.Write(new BinaryWriter(bytes));
            var back = new IceHoles();
            back.Read(new BinaryReader(new MemoryStream(bytes.ToArray())));
            CollectionAssert.AreEqual(holes.All, back.All);
        }
    }
}
