using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.Scenery;

namespace Wildbrush.Tests
{
    public class ProofSpotTests
    {
        [Test]
        public void MeshNamesKeepTheLevelAndTheMaterials()
        {
            Assert.AreEqual(2, ModelNames.Lod("Pine_LOD2|Solid,Leaf"));
            Assert.AreEqual(0, ModelNames.Lod("Rod"));
            var said = ModelNames.Materials("Pine_LOD0|Solid,Leaf.001=TreesLeaves", 3);
            CollectionAssert.AreEqual(new[] { "Solid", "Leaf", "Solid" }, said.Select(m => m.material).ToArray());
            Assert.AreEqual("TreesLeaves", said[1].picture);
            Assert.AreEqual("Walk", ModelNames.Action("Armature|Walk"));
            Assert.IsTrue(ModelNames.Loops("Armature|Graze"));
            Assert.IsFalse(ModelNames.Loops("PickUp"));
        }

        [Test]
        public void FurtherThingsTakeCoarserLevels()
        {
            Assert.AreEqual(0, Instances.Level(5f, 2f, 3));
            int last = 0;
            for (float d = 0; d < 300; d += 5)
            {
                int level = Instances.Level(d, 2f, 3);
                Assert.GreaterOrEqual(level, last);
                last = level;
            }
            Assert.AreEqual(2, last);
            Assert.AreEqual(0, Instances.Level(300f, 2f, 1));
        }

        [Test]
        public void TheSpotIsTheSameEveryTime()
        {
            SpotPlan one = SpotPlan.Make(), two = SpotPlan.Make();
            Assert.AreEqual(one.Things.Count, two.Things.Count);
            for (int i = 0; i < one.Things.Count; i += 97) Assert.AreEqual(one.Things[i].At, two.Things[i].At);
        }

        [Test]
        public void LakeInTheSouthLandByTheCabinForestBehind()
        {
            Assert.Less(SpotPlan.Height(-10f, -25f), SpotPlan.Water);
            Assert.Greater(SpotPlan.Height(SpotPlan.Cabin.x, SpotPlan.Cabin.y), SpotPlan.Water);
            SpotPlan plan = SpotPlan.Make();
            int Trees(float from, float to) => plan.Things.Count(t => t.Kind == SpotKind.Pine && Mathf.Abs(t.At.x) < 17f && t.At.z >= from && t.At.z < to);
            Assert.Greater(Trees(30f, 50f), 2 * Trees(-6f, 14f));
            foreach (SpotThing t in plan.Things.Where(t => t.Kind == SpotKind.Pine))
                Assert.Greater(Vector2.Distance(new Vector2(t.At.x, t.At.z), SpotPlan.Clearing), SpotPlan.ClearingRadius - .01f);
        }

        [Test]
        public void TheCabinIsEnteredByItsDoorAndNotThroughItsWalls()
        {
            CabinShape cabin = CabinShape.Read(null);
            const float girth = .3f;
            // In at the door in the side wall, from the walk on the deck.
            for (float x = 4.7f; x >= 3f; x -= .05f)
                Assert.IsFalse(cabin.Blocked(x, 1.97f, .58f, girth), $"the doorway at x {x}");
            Assert.IsTrue(cabin.Blocked(3.9f, 0f, .6f, girth), "the wall");
            Assert.AreEqual(.6f, cabin.Support(0f, 0f, .2f), 1e-4f);
            Assert.AreEqual(.56f, cabin.Support(0f, 5f, .5f), 1e-4f);
            Assert.IsTrue(float.IsNegativeInfinity(cabin.Support(20f, 0f, 0f)));
        }

        [Test]
        public void TheCabinPlanIsRead()
        {
            CabinShape read = CabinShape.Read("{\"floors\":[{\"x0\":0,\"x1\":1,\"z0\":0,\"z1\":1,\"y\":2}]}");
            Assert.AreEqual(2f, read.Support(.5f, .5f, 1.8f), 1e-4f);
            Assert.AreEqual(0, read.walls.Length);
        }

        [Test]
        public void TheBodyFollowsTheStride()
        {
            Assert.AreEqual(1f, Gait.Of(0f, 0f).Idle, 1e-4f);
            Assert.AreEqual(1f, Gait.Of(Wildbrush.Explore.Motion.WalkSpeed, 0f).Walk, 1e-4f);
            Assert.AreEqual(1f, Gait.Of(Wildbrush.Explore.Motion.RunSpeed, 0f).Run, 1e-4f);
            Assert.AreEqual(1f, Gait.Of(1f, 1f).Crouch, 1e-4f);
            Gait half = Gait.Of(1.4f, .3f);
            Assert.AreEqual(1f, half.Idle + half.Walk + half.Run + half.Crouch, 1e-4f);
        }
    }
}
