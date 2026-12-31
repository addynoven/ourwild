using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class CliffLookTests
    {
        /// <summary>A headland seven and a half metres high with a wavy edge; its front looks to -z.</summary>
        private static WorldData Headland(int seed = 7)
        {
            var world = new WorldData(seed);
            for (int z = 0; z < 24; z++)
            for (int x = -22; x < 22; x++)
                if (z > 3f * Math.Sin(x * .23) + 2f * Math.Sin(x * .57))
                    world.Land[Classic.Cell(x + (int)Classic.Half, z + (int)Classic.Half)] = (short)(7.5f * 16 + 1);
            return world;
        }

        private static List<Crag> Buttresses(WorldData world)
        {
            var crags = new List<Crag>();
            Cliffs.Dress(world, -48, -48, 96, crags);
            return crags.FindAll(c => c.Kind == CragKind.Buttress);
        }

        [Test]
        public void EveryCliffBreaksAtTheSameHeights()
        {
            foreach (var (foot, high) in new[] { (0.3f, 7f), (1.1f, 5f), (0.6f, 9f) })
                foreach (float unit in RockShapes.Beds(foot, high))
                {
                    float level = foot + unit / RockShapes.ButtressHigh * high, nearest = 100f;
                    for (int k = -1; k < 12; k++) nearest = Mathf.Min(nearest, Mathf.Abs(RockShapes.BandAt(k) - level));
                    Assert.That(nearest, Is.LessThan(.12f), $"a bed at {level} m");
                }
        }

        [Test]
        public void AWallHasBroadFacesAndNarrowOnesAndNoPosts()
        {
            var widths = new List<float>();
            for (int seed = 1; seed <= 4; seed++)
                foreach (Crag c in Buttresses(Headland(seed)))
                    widths.Add(c.Wide);
            Assert.That(widths.Count, Is.GreaterThan(20));
            Assert.That(widths.FindAll(w => w >= 9f).Count, Is.GreaterThan(3), "broad");
            Assert.That(widths.FindAll(w => w <= 4.5f).Count, Is.GreaterThan(3), "narrow");
            Assert.That(widths.FindAll(w => w <= 2.8f), Is.Empty);
        }

        [Test]
        public void AButtressHasAFlatTopAndAWiderFoot()
        {
            for (int v = 0; v < 8; v++)
            {
                RockMesh mesh = RockShapes.Bedded(v, new[] { .4f, .8f }, 0f, false);
                float foot = 0f, head = 0f, left = 0f, middle = 0f, right = 0f;
                foreach (Vector3 p in mesh.Points)
                {
                    if (p.y >= -.05f && p.y < .15f) foot = Mathf.Max(foot, Mathf.Abs(p.x));
                    if (p.y > 1.1f) head = Mathf.Max(head, Mathf.Abs(p.x));
                    if (p.x < -.25f) left = Mathf.Max(left, p.y);
                    else if (p.x > .25f) right = Mathf.Max(right, p.y);
                    else middle = Mathf.Max(middle, p.y);
                }
                Assert.That(foot, Is.GreaterThan(head + .02f), $"variant {v}");
                Assert.That(Mathf.Min(left, Mathf.Min(middle, right)), Is.GreaterThan(1.18f), $"the top of variant {v}");
            }
        }

        /// <summary>How far before its axis the drawn front stands at this spot across and up.</summary>
        private static float Drawn(RockGather rock, float x, float y)
        {
            float most = float.MinValue;
            for (int i = 0; i < rock.Triangles.Count; i += 3)
            {
                Vector3 a = rock.Points[rock.Triangles[i]], b = rock.Points[rock.Triangles[i + 1]], c = rock.Points[rock.Triangles[i + 2]];
                float area = (b.x - a.x) * (c.y - a.y) - (c.x - a.x) * (b.y - a.y);
                if (Mathf.Abs(area) < 1e-6f) continue;
                float u = ((x - a.x) * (c.y - a.y) - (c.x - a.x) * (y - a.y)) / area, v = ((b.x - a.x) * (y - a.y) - (x - a.x) * (b.y - a.y)) / area;
                if (u < 0f || v < 0f || u + v > 1f) continue;
                most = Mathf.Max(most, a.z + u * (b.z - a.z) + v * (c.z - a.z));
            }
            return most;
        }

        [Test]
        public void WhatLooksSolidIsSolid()
        {
            for (int v = 0; v < 8; v++)
            {
                var crag = new Crag { Kind = CragKind.Buttress, Variant = v, Y = WorldData.WaterLevel + .5f, Wide = 8f, High = 7f };
                var rock = new RockGather();
                CragMeshes.Add(rock, crag, false);
                foreach (float u in new[] { -.38f, -.31f, -.03f, .3f, .4f })
                foreach (float t in new[] { .1f, .3f, .55f, .75f })
                {
                    float x = u * crag.Wide, y = crag.Y + t * crag.High, drawn = Drawn(rock, x, y);
                    if (drawn == float.MinValue) continue; // in a crack
                    float px = x, pz = 0f;
                    Cliffs.Push(crag, ref px, ref pz, y, 0f);
                    Assert.That(pz, Is.EqualTo(drawn).Within(.7f), $"variant {v} at {u} {t}");
                }
            }
        }

        [Test]
        public void AStandpointWithRockAtTheEyeOrJustBeforeItIsRefused()
        {
            Hard wall = (x, y, z) => z > 5f;
            Assert.That(Standpoint.Clear(0f, 2f, 0f, 0f, wall), Is.True);
            Assert.That(Standpoint.Clear(0f, 2f, 2.5f, 0f, wall), Is.False, "within three metres");
            Assert.That(Standpoint.Clear(0f, 2f, 6f, 180f, wall), Is.False, "the eye itself");
            Assert.That(Standpoint.Clear(0f, 2f, 4.5f, 180f, wall), Is.True, "looking away");
        }

        [Test]
        public void CliffsAndTheLandAreHardAndOpenGroundIsNot()
        {
            WorldData world = Headland();
            var walls = new CliffWalls(world);
            Assert.That(Standpoint.InLand(world, walls, 0f, world.Height(0f, -30f) + 1.65f, -30f, .25f), Is.False);
            Assert.That(Standpoint.InLand(world, walls, 0f, world.Height(0f, -30f) + 1.65f, 15f, .25f), Is.True, "inside the hill");
            int hard = 0;
            foreach (Crag c in Buttresses(world))
                if (Standpoint.InLand(world, walls, c.X, c.Y + 1.65f, c.Z, .25f))
                    hard++;
            Assert.That(hard, Is.GreaterThan(0), "inside a buttress");
        }

        [Test]
        public void WhatStandsAtAPlaceIsHard()
        {
            var world = new WorldData(7);
            world.Spots.Add(new MapPlace { Type = PlaceType.Quarry, X = 0f, Z = 0f, Radius = 14f, Look = 1 });
            List<Scene> scenes = Standpoint.Scenes(world);
            SceneSolid block = scenes[0].Solids[0];
            Scene.Out(scenes[0].Place, block.X, block.Z, out float x, out float z);
            float eye = world.Height(x, z) + 1.65f;
            Assert.That(Standpoint.InScene(world, scenes, x, eye, z, .25f), Is.True);
            Assert.That(Standpoint.InScene(world, scenes, x, eye + 20f, z, .25f), Is.False);
            Assert.That(Standpoint.InScene(world, scenes, 60f, eye, 60f, .25f), Is.False);
        }
    }
}
