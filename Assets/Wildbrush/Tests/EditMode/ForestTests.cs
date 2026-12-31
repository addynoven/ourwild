using System;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class ForestTests
    {
        private static WorldData Mapped()
        {
            var world = new WorldData(5);
            world.Spots.Add(new MapPlace { Type = PlaceType.Cabin, X = 0, Z = 0, Radius = 10 });
            world.Spots.Add(new MapPlace { Type = PlaceType.Start, X = 90, Z = 20, Radius = 2 });
            world.Spots.Add(new MapPlace { Type = PlaceType.Lake, X = -80, Z = -40, Radius = 30 });
            return world;
        }

        /// <summary>A cave's rock lies far from its own foot: its box has to turn with it, or it is not drawn.</summary>
        [Test]
        public void ACopysBoxTurnsWithIt()
        {
            var own = new Bounds(new Vector3(3.6f, -4f, -17f), new Vector3(14f, 4.4f, 9.5f));
            var at = new Vector3(-16f, 19f, 447f);
            foreach (float yaw in new[] { 0f, 37f, 90f, 163f, 200f, 271f, 340f })
            {
                Bounds box = Instances.Around(own, at, yaw, 1.3f);
                float sin = Mathf.Sin(yaw * Mathf.Deg2Rad), cos = Mathf.Cos(yaw * Mathf.Deg2Rad);
                for (int i = 0; i < 8; i++)
                {
                    var p = new Vector3((i & 1) == 0 ? own.min.x : own.max.x, (i & 2) == 0 ? own.min.y : own.max.y, (i & 4) == 0 ? own.min.z : own.max.z) * 1.3f;
                    var stands = at + new Vector3(p.x * cos + p.z * sin, p.y, p.z * cos - p.x * sin);
                    Vector3 off = stands - box.center, room = box.extents;
                    Assert.That(Mathf.Abs(off.x) <= room.x && Mathf.Abs(off.y) <= room.y && Mathf.Abs(off.z) <= room.z, $"turned by {yaw}, corner {i} is outside its box");
                }
            }
        }

        [Test]
        public void GrownTreesStandFourteenToTwentySixMetres()
        {
            int grown = 0;
            for (long id = 1; id < 4000; id++)
            {
                float asked = 4f + id % 21, edge = id % 5 / 4f;
                ForestTree look = ForestRules.Tree((int)(id % 12), asked, edge, id);
                float tall = ForestRules.Tall(look, asked, edge, id);
                if (!ForestRules.Grown(look))
                {
                    Assert.Less(tall, 20f, look.ToString());
                    continue;
                }
                grown++;
                Assert.GreaterOrEqual(tall, ForestRules.TallMin, look.ToString());
                Assert.LessOrEqual(tall, ForestRules.TallMax, look.ToString());
            }
            Assert.Greater(grown, 2500);
        }

        [Test]
        public void SpotsNextToEachOtherNeverGetTheSameOldPine()
        {
            for (int gz = -40; gz < 40; gz++)
            for (int gx = -40; gx < 40; gx++)
            {
                int here = ForestRules.Variant(ForestRules.SpotId(1, gx, gz));
                Assert.That(here, Is.InRange(0, 2));
                Assert.AreNotEqual(here, ForestRules.Variant(ForestRules.SpotId(1, gx + 1, gz)));
                Assert.AreNotEqual(here, ForestRules.Variant(ForestRules.SpotId(1, gx, gz + 1)));
            }
        }

        [Test]
        public void OldPinesDeepInsideBirchAndLarchAtTheEdges()
        {
            int light = 0, young = 0, lost = 0;
            for (long id = 1; id < 3000; id++)
            {
                ForestTree deep = ForestRules.Tree(3, 18f, 0f, id);
                Assert.That(deep, Is.Not.EqualTo(ForestTree.Birch).And.Not.EqualTo(ForestTree.Larch));
                if (deep == ForestTree.PineBroken || deep == ForestTree.PineFallen) lost++;
                ForestTree rim = ForestRules.Tree(3, 18f, 1f, id);
                if (rim == ForestTree.Birch || rim == ForestTree.Larch) light++;
                ForestTree small = ForestRules.Tree(3, 6f, 0f, id);
                if (small == ForestTree.PineYoungA || small == ForestTree.PineYoungB) young++;
                // What a birch brush painted stays a light tree wherever it stands.
                Assert.That(ForestRules.Tree(Planting.PineLooks, 18f, 0f, id), Is.EqualTo(ForestTree.Birch).Or.EqualTo(ForestTree.Larch));
            }
            Assert.That(light, Is.InRange(1000, 1800));
            Assert.Greater(young, 2700);
            Assert.That(lost, Is.InRange(60, 200), "a broken or fallen one here and there");
        }

        [Test]
        public void TheWayLeadsFromTheStartToTheCabinAndOnToTheLake()
        {
            ForestPath path = ForestPath.Of(Mapped());
            Assert.Greater(path.Pieces, 30);
            path.Piece(0, out float x, out float z);
            Assert.AreEqual(90f, x, 1e-3f);
            Assert.AreEqual(20f, z, 1e-3f);
            Assert.AreEqual(0f, path.Distance(0f, 0f), 1e-3f, "it passes the cabin");
            // The shore of the lake, on the side of the cabin.
            float far = (float)Math.Sqrt(80 * 80 + 40 * 40), to = (far - 27f) / far;
            Assert.AreEqual(0f, path.Distance(-80f * to, -40f * to), 1e-2f);
            Assert.AreEqual(float.MaxValue, path.Distance(60f, -120f));
            // It sways, but never wanders off, and has no sharp corner.
            for (int i = 0; i + 1 < path.Pieces; i++)
            {
                path.Piece(i, out float ax, out float az);
                path.Piece(i + 1, out float bx, out float bz);
                Assert.Less(Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)), 9.0);
            }
        }

        [Test]
        public void NothingGrowsOnTheWayOrAtTheCabinAndAllOfItInTheWild()
        {
            WorldData world = Mapped();
            ForestPath path = ForestPath.Of(world);
            Assert.AreEqual(0f, ForestRules.Open(world, path, 1f, 1f));
            Assert.AreEqual(1f, ForestRules.Open(world, path, 20f, -120f));
            path.Piece(8, out float x, out float z);
            Assert.AreEqual(0f, ForestRules.Open(world, path, x, z), 1e-4f);
            // Beside the way it thickens step by step, with no hard edge.
            float last = 0f;
            for (float d = 0f; d < 7f; d += .25f)
            {
                float keep = ForestRules.Open(world, null, 60f, 60f) * ForestRules.Open(world, path, x, z + d);
                Assert.That(keep, Is.InRange(0f, 1f));
                Assert.Less(Math.Abs(keep - last), .35f);
                last = keep;
            }
            // In the lake's own circle the reeds and the shore grass stay.
            Assert.AreEqual(1f, ForestRules.Open(world, null, -80f, -40f));
        }

        [Test]
        public void TheFinestLevelOfATreeStandsOnlyNear()
        {
            for (float tall = ForestRules.TallMin; tall <= ForestRules.TallMax; tall += 3f)
            for (float d = 0f; d < ForestRules.TreeFar; d += 1f)
            {
                int old = Instances.Level(d * 1.4f, tall, 4), now = Instances.Level(d * 1.4f, tall, 4, d, ForestRules.TreeFine);
                if (d < ForestRules.TreeFine) Assert.AreEqual(old, now, "near by nothing changes");
                else Assert.AreEqual(Math.Max(1, old), now, "beyond, the finest gives way to the next and no other level moves");
            }
            // A model with one level only keeps it, and so does everything that names no such distance.
            Assert.AreEqual(0, Instances.Level(200f, 20f, 1, 200f, ForestRules.TreeFine));
            Assert.AreEqual(Instances.Level(30f, 20f, 4), Instances.Level(30f, 20f, 4, 30f, 0f));
        }

        [Test]
        public void WhatTheAirHidesIsNotDrawnAndNothingSooner()
        {
            // The air's own rule (Air.hlsl, HazeSlow), for several hours, with and without rain.
            foreach ((float start, float density, float rain) in new[] { (60f, .012f, 0f), (95f, .008f, 0f), (40f, .02f, .6f), (4f, .41f, 0f), (1f, 1.04f, 0f) })
            {
                float reach = ForestRules.FogReach(start, density, rain);
                float Fog(float d) => 1f - (float)Math.Exp(-Math.Pow(Math.Max(d - start, 0f) * density * (1f + rain), 1.15));
                Assert.AreEqual(1f - ForestRules.FogLeft, Fog(reach), .002f);
                Assert.Less(Fog(reach - 1f), 1f - ForestRules.FogLeft, "nothing is left out that still shows");
                Assert.Greater(reach, start);
            }
            // Deep in a cave the woods end within a few steps of the eye; in the open the near woods all stand.
            Assert.Less(ForestRules.FogReach(4f, .41f), 15f);
            Assert.Greater(ForestRules.FogReach(60f, .012f), ForestRules.MidFar);
            // Thicker air, a shorter way; no fog, no end.
            Assert.Less(ForestRules.FogReach(60f, .012f, 1f), ForestRules.FogReach(60f, .012f));
            Assert.AreEqual(float.MaxValue, ForestRules.FogReach(60f, 0f));
            // The air of the picture before is used with some to spare, never with less.
            Assert.AreEqual(115f, ForestRules.Spared(100f, AirSeen.Spare), .01f);
            Assert.AreEqual(100f, ForestRules.Spared(100f, .5f));
            Assert.AreEqual(float.MaxValue, ForestRules.Spared(float.MaxValue, AirSeen.Spare));
        }

        [Test]
        public void CopiesGrowInOverTheLastPartOfTheirReach()
        {
            Assert.AreEqual(1f, ForestRules.Shown(10f, ForestRules.FloorFar, ForestRules.FloorFade));
            Assert.AreEqual(0f, ForestRules.Shown(ForestRules.FloorFar, ForestRules.FloorFar, ForestRules.FloorFade));
            float last = 1f;
            for (float d = 0f; d <= ForestRules.TreeFar; d += 2f)
            {
                float shown = ForestRules.Shown(d, ForestRules.TreeFar, ForestRules.TreeFade);
                Assert.LessOrEqual(shown, last);
                Assert.Less(last - shown, .1f, "nothing pops");
                last = shown;
            }
            // Trees stand in full to 350 m at least.
            Assert.AreEqual(1f, ForestRules.Shown(350f, ForestRules.TreeFar, ForestRules.TreeFade));
        }

        [Test]
        public void TheFarWoodsThinOutTreeByTreeAndAQuarterStandsToTheFog()
        {
            int far = 0, all = 3000;
            for (long id = 1; id <= all; id++)
            {
                float reach = ForestRules.TreeReach(ForestTree.PineTallB, id);
                Assert.That(reach, Is.InRange(130f, ForestRules.TreeFar));
                if (reach == ForestRules.TreeFar) far++;
                // A young or broken one is near-by scenery only.
                Assert.That(ForestRules.TreeReach(ForestTree.PineYoungA, id), Is.InRange(110f, 230f));
            }
            Assert.That(far / (float)all, Is.InRange(.22f, .34f));
        }

        [Test]
        public void ASpotIsWhereItIsForEver()
        {
            for (int g = -30; g < 30; g++)
            {
                long id = ForestRules.SpotId(41, g, 3 * g);
                ForestRules.SpotAt(77, id, g, 3 * g, 2.4f, out float x, out float z);
                ForestRules.SpotAt(77, id, g, 3 * g, 2.4f, out float again, out float _);
                Assert.AreEqual(x, again);
                Assert.That(x, Is.InRange(g * 2.4f, (g + 1) * 2.4f));
                Assert.That(z, Is.InRange(3 * g * 2.4f, (3 * g + 1) * 2.4f));
            }
            Assert.AreEqual("GrassShort", ForestRules.Grass(.9f, .8f, 12));
            StringAssert.StartsWith("GrassTall", ForestRules.Grass(.9f, 0f, 12));
        }

        [Test]
        public void TallGrassIsKneeHighAndStandsThickAtEdgesAndWater()
        {
            for (long id = 1; id < 2000; id++) Assert.That(ForestRules.TuftTall(id), Is.InRange(.25f, ForestRules.KneeHigh));
            float open = ForestRules.Tufts(0f, false), edge = ForestRules.Tufts(.2f, false);
            Assert.That(open, Is.InRange(.05f, .25f), "few in the open middle");
            Assert.Greater(edge, 3f * open, "thick under the first trees");
            Assert.GreaterOrEqual(ForestRules.Tufts(0f, true), .7f, "thick at the water");
            Assert.AreEqual(0f, ForestRules.Tufts(.9f, false), "none deep under old trees");
            float last = open;
            for (float wood = 0f; wood <= 1f; wood += .02f)
            {
                float now = ForestRules.Tufts(wood, false);
                Assert.Less(Math.Abs(now - last), .2f, "no hard line where the woods begin");
                last = now;
            }
        }

        [Test]
        public void TheCarpetIsWholeInTheOpenThinUnderOldTreesAndGoneOnTheWay()
        {
            Assert.AreEqual(1f, ForestRules.Carpet(0f, float.MaxValue));
            Assert.AreEqual(1f, ForestRules.Carpet(.3f, 3f));
            Assert.AreEqual(.2f, ForestRules.Carpet(.9f, float.MaxValue), 1e-4f);
            Assert.AreEqual(0f, ForestRules.Carpet(0f, 0f));
            Assert.AreEqual(0f, ForestRules.Carpet(0f, ForestRules.WayBare));
            Assert.That(ForestRules.Carpet(0f, 1.5f), Is.InRange(.2f, .8f));
        }

        [Test]
        public void NothingGrowsUpThroughTheCabinsBoards()
        {
            var world = new WorldData(5);
            // Turned a quarter: its front, the deck and the pier look to +x.
            world.Spots.Add(new MapPlace { Type = PlaceType.Cabin, X = 10, Z = 20, Yaw = 90, Radius = 10 });
            Assert.IsTrue(ForestRules.Roofed(world, 10f, 20f), "the house");
            Assert.IsTrue(ForestRules.Roofed(world, 15f, 20f), "the deck");
            Assert.IsTrue(ForestRules.Roofed(world, 22f, 20f), "the pier");
            Assert.IsTrue(ForestRules.Roofed(world, 5f, 26f), "a room behind");
            Assert.IsFalse(ForestRules.Roofed(world, 10f, 13f), "beside the house");
            Assert.IsFalse(ForestRules.Roofed(world, 1f, 20f), "behind the rooms");
            Assert.IsFalse(ForestRules.Roofed(world, 22f, 26f), "beside the pier");
            var houses = new System.Collections.Generic.List<HouseFloor>();
            ForestRules.Houses(world, houses);
            Assert.AreEqual(1, houses.Count);
            for (float x = -10f; x < 30f; x += 1.5f)
            for (float z = 0f; z < 40f; z += 1.5f)
                Assert.AreEqual(ForestRules.Roofed(world, x, z), ForestRules.Roofed(houses, x, z));
        }

        [Test]
        public void NothingGrowsThroughARuinsStoneFloor()
        {
            var world = new WorldData(5);
            world.Spots.Add(new MapPlace { Type = PlaceType.Ruin, Look = 0, X = -40, Z = 0, Yaw = 90, Radius = 9 });
            world.Spots.Add(new MapPlace { Type = PlaceType.Ruin, Look = 1, X = 40, Z = 0, Yaw = 0, Radius = 9 });
            world.Spots.Add(new MapPlace { Type = PlaceType.Ruin, Look = 5, X = 0, Z = 60, Yaw = 0, Radius = 6 });
            // The chapel is longer than wide, here turned a quarter.
            Assert.IsTrue(ForestRules.Roofed(world, -35f, 0f), "in the chapel");
            Assert.IsFalse(ForestRules.Roofed(world, -40f, 5f), "beside the chapel");
            Assert.IsTrue(ForestRules.Roofed(world, 40f, 2.5f), "in the old house");
            Assert.IsFalse(ForestRules.Roofed(world, 40f, -2.8f), "behind the old house");
            Assert.IsFalse(ForestRules.Roofed(world, 0f, 60f), "a well stands in the grass");
            // The hole before a cave runs back into the hill, here towards -x.
            world.Spots.Add(new MapPlace { Type = PlaceType.Cave, X = 0, Z = -60, Yaw = 90, Radius = 9 });
            Assert.IsTrue(ForestRules.Roofed(world, -4f, -60f), "in the mouth");
            Assert.IsFalse(ForestRules.Roofed(world, 3f, -60f), "before the cave");
            Assert.IsFalse(ForestRules.Roofed(world, -4f, -56f), "beside the mouth");
            var houses = new System.Collections.Generic.List<HouseFloor>();
            ForestRules.Houses(world, houses);
            Assert.AreEqual(3, houses.Count);
        }

        [Test]
        public void TheNearLawnIsLowAndClosedAndABushNeverStandsAlone()
        {
            for (long id = 1; id < 3000; id++)
            {
                float scale = ForestRules.LawnScale(id);
                Assert.That(.24f * scale, Is.InRange(.16f, .32f), "low");
                Assert.Greater(.5f * scale, .34f, "wide enough to reach its neighbour");
                Assert.That(ForestRules.BushGroup(id), Is.InRange(3, 4));
            }
            Assert.AreEqual(1f, ForestRules.Lawn(0f, float.MaxValue, false), "closed in the open");
            Assert.AreEqual(.5f, ForestRules.Lawn(0f, float.MaxValue, true), "half on a steep or wet bank");
            Assert.AreEqual(0f, ForestRules.Lawn(0f, 0f, false), "none on the way");
            Assert.AreEqual(.2f, ForestRules.Lawn(.9f, float.MaxValue, false), 1e-4f, "sparse deep in the wood");
            Assert.IsTrue(ForestRules.IsGrass("GrassTallB"));
            Assert.IsFalse(ForestRules.IsGrass("FernA"));
            Assert.IsFalse(ForestRules.IsGrass(null));
        }

        [Test]
        public void TheCarpetIsClosedRoundTheWalkerAndHasNoEdge()
        {
            foreach (float grassFar in new[] { 62f, 48f, 36f, 24f })
            {
                ForestRules.CarpetEdge(grassFar, out float whole, out float gone, out float spread);
                Assert.Greater(whole - spread, 0f, "closed round the feet");
                Assert.Greater(gone - whole, 4f, "it thins out, it does not stop");
                // A lawn of 16 m is switched on by its middle: its nearest card is 11.4 m nearer and must be gone by then.
                Assert.LessOrEqual(gone + 11.4f, grassFar, "a lawn that comes or goes shows nothing");
            }
            ForestRules.CarpetEdge(62f, out float full, out float _, out float apart);
            Assert.GreaterOrEqual(full - apart, 18f, "whole in the first 18 to 25 m");
        }
    }
}
