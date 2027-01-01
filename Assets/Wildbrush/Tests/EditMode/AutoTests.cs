using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public class AutoTests
    {
        [Test]
        public void AReportNamesThePartAndFailsOnlyOnErrors()
        {
            var report = new AutoReport("auto", 77);
            Assert.That(report.ExitCode, Is.EqualTo(0));
            report.Fault("adventure part fishing left out: it failed in Tick: System.NullReferenceException", "");
            report.Fault("NullReferenceException: nothing there", "Wildbrush.Adventure.Play.CabinHome.Tick () (at Assets/Wildbrush/Features/Adventure/Play/Cabin/CabinHome.cs:12)");
            Assert.That(report.ExitCode, Is.EqualTo(1));
            Assert.That(report.Errors, Is.EqualTo(2));
            Assert.That(report.Off, Is.EquivalentTo(new[] { "fishing" }));
            Assert.That(AutoReport.PartOf("oh", "Wildbrush.Adventure.Play.CabinHome.Tick (System.Single step)"), Is.EqualTo("CabinHome"));
            string text = report.Text(true);
            Assert.That(text, Does.Contain("[fishing]").And.Contain("[Cabin]").And.Contain("exit code: 1"));
        }

        [Test]
        public void FrameTimesGiveAverageNinetyFifthAndWorst()
        {
            var all = new List<float>();
            for (int i = 100; i >= 1; i--) all.Add(i);
            (float average, float high, float worst) = AutoReport.Times(all);
            Assert.That(average, Is.EqualTo(50.5f));
            Assert.That(high, Is.EqualTo(95f));
            Assert.That(worst, Is.EqualTo(100f));
        }

        [Test]
        public void AStepEndsWhenItFailsThrowsOrTakesTooLong()
        {
            IEnumerator Forever()
            {
                while (true) yield return null;
            }
            IEnumerator Fails()
            {
                yield return null;
                yield return new Trial.Failed("no door");
            }
            IEnumerator Throws()
            {
                yield return null;
                throw new System.InvalidOperationException("broken");
            }
            IEnumerator Around(IEnumerator inner)
            {
                yield return inner;
            }
            var late = new Trial(Forever(), 5f);
            Assert.That(late.Next(0f), Is.True);
            Assert.That(late.Next(6f), Is.False);
            Assert.That(late.Ok, Is.False);
            foreach (IEnumerator body in new[] { Around(Fails()), Around(Throws()) })
            {
                var trial = new Trial(body, 5f);
                Assert.That(trial.Next(0f), Is.True);
                Assert.That(trial.Next(1f), Is.False);
                Assert.That(trial.Ok, Is.False);
                Assert.That(trial.Why, Does.Contain("no door").Or.Contain("broken"));
            }
        }

        private static bool Walls(Vector3 from, Vector3 to, out Vector3 landed)
        {
            landed = to;
            // A wall along x = 2 with a way through between z 3 and 4; and a closed box far off.
            bool crosses = (from.x - 2f) * (to.x - 2f) <= 0f && from.x != to.x;
            if (crosses && (to.z < 3f || to.z > 4f)) return false;
            return !(to.x > 8f);
        }

        [Test]
        public void TheWayGoesThroughTheGapAndAsNearAsItCanElsewhere()
        {
            var path = new Pathfinder(Vector3.zero, new Vector3(5f, 0f, 0f), .5f, Walls);
            while (!path.Work(50)) { }
            Assert.That(path.Found, Is.True);
            Assert.That(path.Way().Exists(p => Mathf.Abs(p.x - 2f) < .5f && p.z >= 3f && p.z <= 4f), Is.True);

            var shut = new Pathfinder(Vector3.zero, new Vector3(12f, 0f, 0f), .5f, Walls, 1500);
            while (!shut.Work(50)) { }
            Assert.That(shut.Found, Is.False);
            List<Vector3> way = shut.Way();
            Assert.That(way[way.Count - 1].x, Is.GreaterThan(6f).And.LessThanOrEqualTo(8f));
        }

        [Test]
        public void ALoadedAdventureIsComparedThingByThing()
        {
            AdventureState was = AdventureState.Begin("77");
            was.Store.Add("wood", 4);
            was.Built.Add("kitchen_1");
            AdventureState now = AdventureState.Read(was.Write());
            Assert.That(AutoRules.Differences(was, now), Is.Empty);
            now.Store.Take("wood", 1);
            now.Built.Clear();
            Assert.That(AutoRules.Differences(was, now), Has.Count.EqualTo(2));
        }

        [Test]
        public void TheStoreGetsOnlyWhatIsStillLacking()
        {
            AdventureState state = AdventureState.Begin("77");
            state.Store.Add("wood", 3);
            List<string> given = AutoRules.Supply(state, new[] { new Need("wood", 5), new Need("axe", 1) }, false);
            Assert.That(given, Is.EqualTo(new[] { "2 wood" }));
            Assert.That(state.Have(state.Me, "wood"), Is.EqualTo(5));
        }

        [Test]
        public void TurningTakesTheShortWayAndARouteIsFollowedByItsLength()
        {
            Assert.That(AutoRules.Turn(350f, 0f, 10f, 0f, 90f).x, Is.EqualTo(20f / .12f).Within(.01f));
            Assert.That(AutoRules.Turn(0f, 0f, 0f, 10f, 90f).y, Is.EqualTo(-100f).Within(.01f));
            var way = new List<Vector2> { Vector2.zero, new Vector2(10f, 0f), new Vector2(10f, 10f) };
            Vector2 at = AutoRules.Along(way, 15f, out float yaw);
            Assert.That(at, Is.EqualTo(new Vector2(10f, 5f)));
            Assert.That(yaw, Is.EqualTo(0f));
        }

        [TestCase("PlanCaveSmall")]
        [TestCase("PlanCaveWater")]
        [TestCase("PlanCaveDeep")]
        public void ThePictureOfACaveIsTakenWhereOneSeesMostOfIt(string plan)
        {
            CavePlan cave = CavePlan.Of(Plan.Read(File.ReadAllText($"Assets/Wildbrush/Features/Scenery/Models/Resources/Models/{plan}.json")));
            Assert.IsTrue(AutoRules.Outlook(cave, 11f, 99f, out Vector3 feet, out Vector3 end), "a place to stand");
            float far = new Vector2(end.x - feet.x, end.z - feet.z).magnitude;
            TestContext.WriteLine($"{plan}: from {feet} to {end}, {far:F1} m");
            Assert.That(far, Is.GreaterThan(5f), "not at a wall");
            Assert.That(cave.FloorAt(feet.x, feet.z), Is.EqualTo(feet.y).Within(.01f), "on its floor");
            Assert.That(cave.CeilingAt(feet.x, feet.z), Is.GreaterThan(feet.y + 1.9f), "upright");
            Assert.That(end.y, Is.InRange(feet.y - 4f, feet.y + 4f));
        }

        /// <summary>Map 77 has an islet before the cabin: it was taken for the shore, and nobody came home from it.</summary>
        [TestCase(77)]
        [TestCase(11)]
        public void TheShoreIsOneThatOneWalksToAndBack(int seed)
        {
            WorldData world = AdventureMaker.Whole(seed);
            Assert.IsTrue(Spots.First(world, PlaceType.Cabin, out MapPlace cabin));
            float Toil(float x, float z)
            {
                float low = world.Height(x, z);
                if (low < WorldData.WaterLevel - .35f || world.CliffAt(x, z) > .25f) return float.PositiveInfinity;
                float across = world.Height(x + 1.5f, z) - world.Height(x - 1.5f, z), along = world.Height(x, z + 1.5f) - world.Height(x, z - 1.5f);
                float steep = Mathf.Sqrt(across * across + along * along) / 3f;
                return steep > 1.1f ? float.PositiveInfinity : 1f + steep * 1.5f;
            }
            var home = new Vector2(cabin.X, cabin.Z);
            Assert.IsTrue(AutoRules.Shore(home, WorldData.WaterLevel, world.Height, Toil, out Vector2 bank, out Vector2 over), "a shore");
            List<Vector2> way = AutoRules.Route(home, bank, Toil), back = AutoRules.Route(bank, home, Toil);
            TestContext.WriteLine($"map {seed}: {(bank - home).magnitude:F0} m from the cabin, {AutoRules.Length(way):F0} m on foot, water {world.Height(over.x, over.y) - WorldData.WaterLevel:F1} m");
            Assert.That((way[way.Count - 1] - bank).magnitude, Is.LessThan(3.1f), "there");
            Assert.That((back[back.Count - 1] - home).magnitude, Is.LessThan(3.1f), "and back");
            Assert.That(AutoRules.Length(way), Is.LessThan(120f), "in the time the self-player has");
            Assert.That(world.Height(bank.x, bank.y), Is.GreaterThan(WorldData.WaterLevel), "dry");
            Assert.That(world.Height(over.x, over.y), Is.LessThan(WorldData.WaterLevel - .6f), "deep enough for a fish");
        }

        [Test]
        public void ARouteGoesRoundALake()
        {
            // A lake 40 m wide between the two, open at one end only.
            float Toil(float x, float z) => Mathf.Abs(x) < 20f && z < 60f ? float.PositiveInfinity : 1f;
            List<Vector2> way = AutoRules.Route(new Vector2(-40f, 0f), new Vector2(40f, 0f), Toil);
            foreach (Vector2 p in way) Assert.IsFalse(Mathf.Abs(p.x) < 20f && p.y < 60f, $"in the water at {p.x:F0} {p.y:F0}");
            Assert.That(AutoRules.Length(way), Is.InRange(120f, 210f));
            Assert.That((way[way.Count - 1] - new Vector2(40f, 0f)).magnitude, Is.LessThan(3.1f));

            // An island: as near as one gets, and an end to it.
            way = AutoRules.Route(new Vector2(-40f, 0f), new Vector2(40f, 0f), (x, z) => x > 20f ? float.PositiveInfinity : 1f, 3f, 3000);
            Assert.That(way[way.Count - 1].x, Is.InRange(14f, 20f));
        }
    }
}
