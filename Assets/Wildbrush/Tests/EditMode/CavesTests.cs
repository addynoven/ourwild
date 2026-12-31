using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;

namespace Wildbrush.Tests
{
    public class CavesTests
    {
        private const float Girth = .23f, Sub = .07f, Pace = .2f, Deep = -4.8f;

        /// <summary>A gentle hill, as the map leaves it round a cave.</summary>
        private static float Hill(float x, float z) => 12f + .04f * (x - 100f) + .03f * (z + 50f);

        /// <summary>A made-up cave: a ramp of three metres' width going down to a hall, rock all round.</summary>
        private static CavePlan MadeUp()
        {
            var plan = new CavePlan { X0 = -6f, Z0 = -21f, Step = .5f, Nx = 25, Nz = 45, HoleX0 = -2f, HoleX1 = 2f, HoleZ0 = -8f, HoleZ1 = .75f };
            plan.Floor = new float[plan.Nx * plan.Nz];
            plan.Ceiling = new float[plan.Nx * plan.Nz];
            for (int iz = 0; iz < plan.Nz; iz++)
            for (int ix = 0; ix < plan.Nx; ix++)
            {
                float x = plan.X0 + ix * plan.Step, z = plan.Z0 + iz * plan.Step, floor = float.NaN;
                if (Math.Abs(x) <= 1.5f && z >= -14f && z <= .5f) floor = Math.Max(Deep, .6f * Math.Min(z, 0f));
                else if (Math.Abs(x) <= 5f && z >= -20f && z < -14f) floor = Deep;
                plan.Floor[iz * plan.Nx + ix] = floor;
                plan.Ceiling[iz * plan.Nx + ix] = z <= -2f ? floor + 2.4f : float.NaN;
            }
            return plan;
        }

        private static CaveBuilding Cave(float yaw) => new CaveBuilding(MadeUp(), new Vector3(100f, Hill(100f, -50f), -50f), yaw, Hill);

        /// <summary>Walks as the Explorer does: a little at a time, one direction at a time, then down onto the ground.</summary>
        private sealed class FakeWalker
        {
            private readonly List<Building> all = new List<Building>();
            private readonly CaveBuilding cave;
            private readonly float sin, cos;
            public Vector3 At;

            public FakeWalker(CaveBuilding cave, Vector3 local)
            {
                this.cave = cave;
                all.Add(cave);
                sin = (float)Math.Sin(cave.Yaw * Math.PI / 180.0);
                cos = (float)Math.Cos(cave.Yaw * Math.PI / 180.0);
                At = cave.Out(local);
                At.y = Hill(At.x, At.z);
            }

            public float Ground(float x, float z, float height) => Building.Land(all, x, z, height, Hill(x, z));

            private bool Try(float bx, float bz, bool stuck)
            {
                if (bx * bx + bz * bz < 1e-10f) return true;
                var next = new Vector3(At.x + bx, At.y, At.z + bz);
                next.y = Math.Max(At.y, Ground(next.x, next.z, At.y));
                if (!stuck && cave.Blocked(next, Girth, false)) return false;
                At = next;
                return true;
            }

            /// <summary>One frame towards this point of the cave's own plan.</summary>
            public void Towards(float lx, float lz)
            {
                Vector3 to = cave.Out(new Vector3(lx, 0f, lz));
                float dx = to.x - At.x, dz = to.z - At.z, far = (float)Math.Sqrt(dx * dx + dz * dz);
                if (far < .05f) return;
                float by = Math.Min(Pace, far);
                dx *= by / far;
                dz *= by / far;
                int steps = (int)Math.Ceiling(by / Sub);
                for (int i = 0; i < steps; i++)
                {
                    float px = dx / steps, pz = dz / steps;
                    float along = px * cos - pz * sin, across = px * sin + pz * cos;
                    bool stuck = cave.Blocked(At, Girth, false);
                    Try(cos * along, -sin * along, stuck);
                    Try(sin * across, cos * across, stuck);
                }
                float ground = Ground(At.x, At.z, At.y);
                At.y = At.y - ground < .45f ? ground : Math.Max(ground, At.y - .25f);
            }
        }

        [Test]
        public void TheFloorLiesBetweenItsHeightsAndNullIsRock()
        {
            CavePlan cave = CavePlan.Of(Plan.Read("{\"hole\":{\"x0\":-1,\"x1\":1,\"z0\":-2,\"z1\":0.5}," +
                "\"grid\":{\"x0\":-1,\"z0\":-1,\"step\":0.5,\"nx\":3,\"nz\":3,\"floor\":[0,-1,null,0,-1,-2,0,-1,-2],\"ceiling\":[2,2,null,2,2,2,2,2,2]}," +
                "\"water\":{\"y\":-1.5,\"x0\":-1,\"x1\":1,\"z0\":-1,\"z1\":0}," +
                "\"glows\":[{\"x\":0,\"y\":1,\"z\":-1,\"r\":0.2,\"g\":0.9,\"b\":0.7,\"radius\":4}]," +
                "\"spots\":[{\"kind\":\"crystal\",\"x\":0.5,\"y\":-1,\"z\":0,\"yaw\":90}]}"));
            Assert.AreEqual(-.5f, cave.FloorAt(-.75f, -.25f), 1e-4f);
            Assert.AreEqual(-1.5f, cave.FloorAt(-.25f, -.1f), 1e-4f);
            Assert.IsTrue(float.IsNaN(cave.FloorAt(-.25f, -.75f)), "one corner of rock makes the square rock");
            Assert.AreEqual(-1f, cave.FloorNear(-.2f, -.95f), 1e-4f);
            Assert.IsTrue(float.IsNaN(cave.FloorAt(3f, 0f)));
            Assert.IsTrue(cave.HasWater);
            Assert.AreEqual(4f, cave.Glows[0].Radius);
            Assert.AreEqual("crystal", cave.Spots[0].Kind);
            Assert.IsTrue(cave.InHole(0f, -1.9f));
            Assert.IsFalse(cave.InHole(0f, .6f));
        }

        [Test]
        public void GoingInAndOutAHundredTimesNeverDropsThroughTheGround()
        {
            int rounds = 0;
            foreach (float yaw in new[] { 0f, 55f, 180f })
            {
                CaveBuilding cave = Cave(yaw);
                bool wasDeep = false, cameBack = false;
                foreach (float from in new[] { -2.5f, 0f, 1.2f })
                foreach (float tx in new[] { -4f, 0f, 1f, 4.5f })
                foreach (float tz in new[] { -3f, -11f, -17f })
                {
                    var walker = new FakeWalker(cave, new Vector3(from, 0f, 4f));
                    bool deep = false;
                    for (int frame = 0; frame < 320; frame++)
                    {
                        float before = walker.At.y;
                        // In by the threshold and on to a point inside; then the same way back out.
                        if (frame < 160) walker.Towards(frame < 30 ? 0f : tx, frame < 30 ? -1f : tz);
                        else walker.Towards(frame < 290 ? 0f : from, frame < 290 ? 1.5f : 4f);
                        Vector3 at = walker.At, local = cave.In(at);
                        string where = $"yaw {yaw} from {from} to {tx} {tz} frame {frame} at {local}";
                        Assert.IsFalse(float.IsNaN(at.y), where);
                        Assert.GreaterOrEqual(at.y, walker.Ground(at.x, at.z, at.y) - 1e-3f, where);
                        Assert.LessOrEqual(Math.Abs(at.y - before), .65f, "a drop or a jump: " + where);
                        Assert.IsFalse(cave.Blocked(at, Girth, false), "in rock: " + where);
                        if (cave.Holds(at)) Assert.AreEqual(cave.At.y + cave.Plan.FloorNear(local.x, local.z), at.y, 1e-3f, where);
                        else Assert.AreEqual(Hill(at.x, at.z), at.y, 1e-3f, where);
                        deep |= at.y < cave.At.y + Deep + .01f;
                        if (deep && !cave.Holds(at) && local.z > 1f) cameBack = true;
                    }
                    wasDeep |= deep;
                    rounds++;
                }
                Assert.IsTrue(wasDeep, $"yaw {yaw}: nobody came down to the hall");
                Assert.IsTrue(cameBack, $"yaw {yaw}: nobody came back out");
            }
            Assert.GreaterOrEqual(rounds, 100);
        }

        [Test]
        public void OneComesInByTheThresholdOnly()
        {
            foreach (float yaw in new[] { 0f, 130f })
            {
                CaveBuilding cave = Cave(yaw);
                // Over the hill from behind, and from the side: the rim of the hole stops one, on the land.
                var behind = new FakeWalker(cave, new Vector3(0f, 0f, -15f));
                var beside = new FakeWalker(cave, new Vector3(6f, 0f, -4f));
                for (int frame = 0; frame < 200; frame++)
                {
                    behind.Towards(0f, 4f);
                    beside.Towards(-6f, -4f);
                    Assert.AreEqual(Hill(behind.At.x, behind.At.z), behind.At.y, 1e-3f);
                    Assert.AreEqual(Hill(beside.At.x, beside.At.z), beside.At.y, 1e-3f);
                }
                Assert.Less(cave.In(behind.At).z, -8f);
                Assert.Greater(cave.In(beside.At).x, 2f);
                // Rock stops one inside: the hall is ten metres wide and no more.
                var inside = new FakeWalker(cave, new Vector3(0f, 0f, 3f));
                for (int frame = 0; frame < 200; frame++) inside.Towards(0f, -17f);
                for (int frame = 0; frame < 200; frame++) inside.Towards(9f, -17f);
                Vector3 local = cave.In(inside.At);
                Assert.Less(local.x, 5f);
                Assert.Greater(local.x, 4f, "one walks up to the rock");
                Assert.AreEqual(cave.At.y + Deep, inside.At.y, 1e-3f);
                Assert.IsTrue(cave.Indoors(inside.At));
                Assert.AreEqual(cave.At.y + Deep + 2.4f, cave.CeilingAt(inside.At), 1e-3f);
            }
        }

        [Test]
        public void StillWaterIsWadedToTheKneeAndNoFurther()
        {
            foreach (float over in new[] { .3f, .9f })
            {
                CaveBuilding cave = Cave(75f);
                // A lake over the far half of the hall, this deep over its floor.
                cave.Plan.HasWater = true;
                cave.Plan.WaterY = Deep + over;
                cave.Plan.WaterX0 = -5f;
                cave.Plan.WaterX1 = 5f;
                cave.Plan.WaterZ0 = -20f;
                cave.Plan.WaterZ1 = -17.5f;
                var walker = new FakeWalker(cave, new Vector3(0f, 0f, 3f));
                for (int frame = 0; frame < 300; frame++) walker.Towards(0f, -19.5f);
                float z = cave.In(walker.At).z;
                if (over < CaveBuilding.Wade) Assert.Less(z, -19.4f, "shallow water is walked through");
                else Assert.AreEqual(-17.5f, z, .1f, "deep water stops one at its edge");
                Assert.AreEqual(cave.At.y + Deep, walker.At.y, 1e-3f);
            }
        }

        [Test]
        public void TheHoleInTheLandTurnsWithTheCave()
        {
            foreach (float yaw in new[] { 0f, 90f, 217f })
            {
                CaveBuilding cave = Cave(yaw);
                CaveHole hole = CaveHole.Of(cave);
                foreach ((float x, float z, bool cut) in new[] { (0f, -4f, true), (1.9f, .7f, true), (-1.9f, -7.9f, true), (2.1f, -4f, false), (0f, .8f, false), (0f, -8.1f, false) })
                {
                    Vector3 at = cave.Out(new Vector3(x, 0f, z));
                    Assert.AreEqual(cut, hole.Cut(at.x, at.z), $"yaw {yaw} at {x} {z}");
                    // Where the ground is not drawn it does not carry either.
                    Assert.AreEqual(cut, cave.Hollow(at.x, at.z, Hill(at.x, at.z), out _), $"yaw {yaw} at {x} {z}");
                }
            }
        }

        [Test]
        public void DaylightGoesOverEightMetresAndTheLanternSeesNine()
        {
            CaveBuilding cave = Cave(40f);
            float Depth(float z) => cave.Depth(cave.Out(new Vector3(0f, cave.Plan.FloorNear(0f, z), z)));
            Assert.AreEqual(0f, Depth(.2f), 1e-4f);
            Assert.AreEqual(.5f, Depth(-4f), 1e-3f);
            Assert.AreEqual(1f, Depth(-8f), 1e-3f);
            Assert.AreEqual(1f, Depth(-17f), 1e-3f);
            Assert.AreEqual(0f, cave.Depth(cave.Out(new Vector3(0f, 0f, -17f)) + Vector3.up * 3f), "on the hill above it is day");
            Assert.AreEqual(0f, CaveLight.Shade(0f));
            Assert.AreEqual(1f, CaveLight.Shade(1f));
        }

        [Test]
        public void ACaveIsNeverBlackAndTheLanternLightsNineMetres()
        {
            // Bare eyes: day at the threshold, then a dimness that stays, a little less at the far end.
            Assert.AreEqual(1f, CaveLight.Bright(0f, 3f, 0f), 1e-4f);
            float last = 1f;
            foreach (float into in new[] { 2f, 5f, 10f, 20f, 40f })
            {
                float bright = CaveLight.Bright(into, 3f, 0f);
                Assert.Less(bright, last, $"darker further in, at {into} m");
                Assert.Greater(bright, .07f, $"never black, at {into} m");
                last = bright;
            }
            Assert.That(CaveLight.Bright(20f, 3f, 0f), Is.InRange(.16f, .26f));
            Assert.Greater(CaveLight.Bright(80f, 15f, 0f), .05f, "the far wall of a hall is still a shape");
            // The lantern: the rock round the walker in its light, less with every metre, nothing at once.
            Assert.Greater(CaveLight.Bright(20f, 2f, 1f), .6f);
            Assert.Greater(CaveLight.Bright(20f, 5f, 1f), 3f * CaveLight.Bright(20f, 5f, 0f));
            Assert.Greater(CaveLight.Bright(20f, CaveLight.LanternReach, 1f), 1.4f * CaveLight.Bright(20f, CaveLight.LanternReach, 0f), "still seen at nine metres");
            Assert.AreEqual(0f, CaveLight.Lantern(CaveLight.LanternThrow), 1e-5f);
            for (float away = 0f; away < CaveLight.LanternThrow; away += .5f)
            {
                float step = CaveLight.Lantern(away) - CaveLight.Lantern(away + .5f);
                Assert.Greater(step, 0f, $"at {away} m");
                Assert.Less(step, .09f, $"no hard edge at {away} m");
            }
            Assert.LessOrEqual(CaveLight.Lantern(0f), 1.33f, "nothing burns out");
        }

        /// <summary>By day a lamp is small in the sun; under a hill the hour outside is nothing to it.</summary>
        [Test]
        public void ALampInACaveKnowsNoDay()
        {
            Assert.AreEqual(.3f, Lamps.Hour(.3f, 0f), 1e-5f, "outside it goes by the sky");
            Assert.AreEqual(Lamps.Hour(0f, 1f), Lamps.Hour(1f, 1f), 1e-5f, "in a cave noon and midnight are the same");
            Assert.That(Lamps.Hour(0f, 1f), Is.InRange(.4f, .7f), "an evening's light: more than by day, not a night lamp in the eyes");
        }

        [Test]
        public void StalagmitesStandAtTheWallsAndNeverInTheWay()
        {
            CavePlan plan = MadeUp();
            plan.Spots.Add(new PlanPlace { Kind = "crystal", At = new Vector3(0f, plan.FloorNear(0f, -12f), -12f) });
            int stood = 0;
            for (int seed = 0; seed < 20; seed++)
            {
                List<CaveDress> dress = plan.Dress(seed);
                Assert.LessOrEqual(dress.Count, CavePlan.MostDress);
                stood += dress.Count;
                List<CaveDress> again = plan.Dress(seed);
                Assert.AreEqual(dress.Count, again.Count);
                for (int i = 0; i < dress.Count; i++)
                {
                    CaveDress one = dress[i];
                    Assert.AreEqual(one.At, again[i].At, "the same for the same seed");
                    Assert.IsFalse(float.IsNaN(plan.FloorNear(one.At.x, one.At.z, .1f)), $"seed {seed}: on the floor");
                    Assert.LessOrEqual(one.At.z, -CavePlan.DressAfter, "the threshold stays free");
                    Assert.Greater(new Vector2(one.At.x, one.At.z + 12f).magnitude, CavePlan.DressApart - 1e-3f, "not on a place of the plan");
                    for (int j = 0; j < i; j++)
                        Assert.Greater(new Vector2(one.At.x - dress[j].At.x, one.At.z - dress[j].At.z).magnitude, CavePlan.DressApart - 1e-3f);
                    if (one.Model != "CaveStalactite")
                    {
                        Assert.AreEqual(plan.FloorNear(one.At.x, one.At.z, .1f), one.At.y, 1e-4f, "its foot on the floor");
                        // Rock within half a metre on one side, floor a metre and a half away on another.
                        bool wall = false, open = false;
                        for (int a = 0; a < 8; a++)
                        {
                            float dx = Mathf.Round(Mathf.Cos(a * Mathf.PI / 4f)), dz = Mathf.Round(Mathf.Sin(a * Mathf.PI / 4f));
                            wall |= float.IsNaN(plan.FloorAt(one.At.x + dx * .55f, one.At.z + dz * .55f));
                            open |= !float.IsNaN(plan.FloorAt(one.At.x + dx * 1.5f, one.At.z + dz * 1.5f));
                        }
                        Assert.IsTrue(wall && open, $"seed {seed}: {one.Model} at {one.At} stands in the way");
                    }
                    else Assert.GreaterOrEqual(plan.CeilingNear(one.At.x, one.At.z, .1f) - plan.FloorNear(one.At.x, one.At.z, .1f), CavePlan.HangsOver - 1e-3f);
                }
            }
            Assert.Greater(stood, 20 * 4, "a cave is not bare");
        }

        [Test]
        public void TheLightKnowsWhereTheRockIs()
        {
            CavePlan plan = Cave(40f).Plan;
            plan.Box(out float middle, out float half, out float ends, out float top);
            Assert.Greater(top, plan.Highest);
            for (int i = 0; i < plan.Nx * plan.Nz; i++)
            {
                if (float.IsNaN(plan.Floor[i])) continue;
                float x = plan.X0 + i % plan.Nx * plan.Step, z = plan.Z0 + i / plan.Nx * plan.Step;
                Assert.Less(Mathf.Abs(x - middle), half - 1f, $"floor at {x} {z}");
                Assert.Less(-z, ends - 1f, $"floor at {x} {z}");
            }
        }

        [Test]
        public void AMinedCrystalIsBackAfterFourDays()
        {
            var veins = new CaveVeins();
            int crystal = CaveVeins.Key(2, 5), iron = CaveVeins.Key(0, 1);
            Assert.IsTrue(veins.There(crystal, 3));
            veins.Mine(crystal, 3);
            veins.Mine(iron, 1);
            veins.Take(2);
            Assert.IsFalse(veins.There(crystal, 6));
            Assert.IsTrue(veins.There(crystal, 7));
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes)) veins.Write(to, 6);
            var back = new CaveVeins();
            back.Read(new BinaryReader(new MemoryStream(bytes.ToArray())));
            Assert.IsFalse(back.There(crystal, 6));
            Assert.IsTrue(back.There(crystal, 7));
            Assert.IsTrue(back.There(iron, 6));
            Assert.IsTrue(back.Taken(2));
            Assert.IsFalse(back.Taken(1));
        }
    }
}
