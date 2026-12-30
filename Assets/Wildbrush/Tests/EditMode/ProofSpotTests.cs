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
            var cabin = new CabinShape();
            const float girth = .23f;
            for (float z = -cabin.halfDepth - 1f; z <= 0f; z += .05f)
                Assert.IsFalse(cabin.Blocked(cabin.doorX, z, girth), $"the doorway at z {z}");
            Assert.IsTrue(cabin.Blocked(cabin.halfWidth - cabin.wall / 2f, 0f, girth));
            Assert.IsTrue(cabin.Blocked(cabin.doorX + cabin.doorWidth, -cabin.halfDepth, girth));
            Assert.AreEqual(cabin.floor, cabin.Support(0f, -cabin.halfDepth - 1f));
            Assert.AreEqual(5f, CabinShape.Read("{\"halfWidth\": 5}").halfWidth);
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
