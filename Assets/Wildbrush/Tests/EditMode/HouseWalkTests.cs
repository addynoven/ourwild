using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The real rooms, walked from the door: to all that is of use in them, whatever is built.</summary>
    public sealed class HouseWalkTests
    {
        private const string Models = "Assets/Wildbrush/Features/Scenery/Models/Resources/Models/";
        private const float Grid = .1f, Girth = .3f;

        private static Plan Load(string name) => File.Exists(Models + name + ".json") ? Plan.Read(File.ReadAllText(Models + name + ".json")) : null;

        [Test]
        public void EveryStationBedAndFishingSpotIsReachedFromTheDoor()
        {
            var plans = new Dictionary<string, Plan>();
            var wrong = new List<string>();
            var built = new HashSet<string>();
            foreach (string[] more in new[]
            {
                new[] { "kitchen_1" }, new[] { "workshop_1" }, new[] { "reading_1", "pier_1", "greenhouse_1", "bedroom_1" },
                new[] { "kitchen_2", "workshop_2", "reading_2", "pier_2", "greenhouse_2", "bedroom_2" },
                new[] { "kitchen_3", "workshop_3", "reading_3", "pier_3", "greenhouse_3", "bedroom_3" }
            })
            {
                built.UnionWith(more);
                var house = new CabinHouse(Vector3.zero, 0f);
                house.Grow(built, room =>
                {
                    if (!plans.TryGetValue(room, out Plan plan)) plans[room] = plan = Load(CabinRooms.PlanFile(room));
                    return plan;
                });
                // Not down into the grass and round the house: that is much to walk, and nothing is in the way.
                List<Vector3> trodden = Tread(house, 2.9f, 2f, .6f, (x, z) => Math.Abs(x) > 11f || z < -14f || z > 22f ? float.NaN : 0f, .1f);
                bool Near(Vector3 at, float within) => trodden.Exists(p => Math.Abs(p.y - at.y) < .5f && (p.x - at.x) * (p.x - at.x) + (p.z - at.z) * (p.z - at.z) < within * within);
                foreach ((string room, PlanPlace one) in house.Each(p => p.Stations))
                {
                    // A page is offered for what stands before the station (Screens.Look), from 1.9 metres.
                    bool page = one.Kind == "store" || one.Kind == "cook" || one.Kind == "craft" || one.Kind == "read";
                    double turn = one.Yaw * Math.PI / 180.0;
                    Vector3 thing = one.At + (page ? .7f : 0f) * new Vector3((float)Math.Sin(turn), 0f, (float)Math.Cos(turn));
                    if (!Near(thing, page ? 1.7f : .7f)) wrong.Add($"{more[0]}: {room} {one.Name} ({one.Kind}) at {one.At.x} {one.At.y} {one.At.z}");
                }
                // A seat is a little over the floor, and one sits down from a metre away.
                foreach ((string room, PlanPlace one) in house.Each(p => p.Sit))
                    if (!Near(one.At - Vector3.up * .45f, 1.1f)) wrong.Add($"{more[0]}: {room} seat {one.Name} at {one.At.x} {one.At.y} {one.At.z}");
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>From the end of the first pier a cast falls into water deep enough for the fish of the deep (Fishes).</summary>
        [Test]
        public void ThePierReachesDeepWater()
        {
            int atWater = 0;
            foreach (int seed in new[] { 3, 77, 4021, 90125, 11 })
            {
                WorldData world = AdventureMaker.Whole(seed);
                Assert.IsTrue(Spots.First(world, PlaceType.Cabin, out MapPlace cabin));
                // Where no water lies ahead, no pier is offered (Goals.WaterAhead).
                if (!Goals.WaterAhead(world)) continue;
                atWater++;
                var house = new CabinHouse(new Vector3(cabin.X, world.Height(cabin.X, cabin.Z), cabin.Z), cabin.Yaw);
                bool Wet(float x, float z) => world.Height(x, z) < WorldData.WaterLevel - .12f;
                float deepest = 0f;
                for (float far = 2.5f; far <= 14f; far += 1.5f)
                {
                    Vector3 at = house.Out(new Vector3(0f, 0f, 13f + far));
                    if (!Wet(at.x, at.z)) continue;
                    // As Waters.Read has it.
                    WaterShape.Measure(Wet, at.x, at.z, out float shore);
                    deepest = Math.Max(deepest, Math.Max((WorldData.WaterLevel - world.Height(at.x, at.z)) / 3f, (shore - 2f) / 22f));
                }
                Vector3 end = house.Out(new Vector3(0f, .56f, 13f));
                Assert.Less(world.Height(end.x, end.z), WorldData.WaterLevel, "the pier of map " + seed + " ends on land");
                Assert.Greater(end.y, WorldData.WaterLevel, "the pier of map " + seed + " lies under water");
                Assert.Greater(deepest, .55f, "shallow before the pier of map " + seed);
            }
            Assert.Greater(atWater, 0, "no map with its cabin at the water");
        }

        /// <summary>The beds of the main house, four with four players: one stands beside each.</summary>
        [Test]
        public void TheFourBedsOfTheMainHouseAreReachedFromTheDoor()
        {
            Plan main = Load("CabinPlan");
            var house = new CabinHouse(Vector3.zero, 0f);
            house.Grow(new HashSet<string>(), room => main);
            List<Vector3> trodden = Tread(house, 2.9f, 2f, .6f, (x, z) => Math.Abs(x) > 5f || Math.Abs(z) > 7f ? float.NaN : 0f, .1f);
            Assert.GreaterOrEqual(main.Places.Count, 4);
            foreach (PlanPlace bed in main.Places)
                Assert.IsTrue(trodden.Exists(p => Math.Abs(p.y - bed.At.y) < .5f && (p.x - bed.At.x) * (p.x - bed.At.x) + (p.z - bed.At.z) * (p.z - bed.At.z) < 1.5f * 1.5f), bed.Name);
        }

        /// <summary>On the land of real maps: up to the radio in the tower, and to what lies in the ruins that have a plan.</summary>
        [Test]
        public void TheRadioAndTheRuinsAreReachedOnFoot()
        {
            var wrong = new List<string>();
            int towers = 0;
            foreach (int seed in new[] { 3, 77, 4021 })
            {
                WorldData world = AdventureMaker.Whole(seed);
                for (int i = 0; i < world.Spots.Count; i++)
                {
                    MapPlace place = world.Spots[i];
                    if (!Scene.Has(place.Type)) continue;
                    var scene = new Scene(world.Seed, place, i);
                    Plan plan = scene.Plan != null ? Load(scene.Plan) : null;
                    if (plan == null) continue;
                    var at = new Vector3(place.X, world.Height(place.X, place.Z), place.Z);
                    var building = new PlaceBuilding(plan, at, place.Yaw);
                    float Land(float x, float z) => (x - at.x) * (x - at.x) + (z - at.z) * (z - at.z) > 12f * 12f ? float.NaN : world.Height(x, z);
                    List<Vector3> trodden = Tread(building, at.x + 8f, at.z + 8f, Land(at.x + 8f, at.z + 8f), Land, float.NegativeInfinity);
                    void Want(string what, Vector3 to, float within)
                    {
                        if (!trodden.Exists(p => (p.x - to.x) * (p.x - to.x) + (p.z - to.z) * (p.z - to.z) < within * within && Math.Abs(p.y + .9f - to.y) < 1.6f))
                            wrong.Add($"map {seed}, {scene.Plan}: {what} at {to.x - at.x} {to.y - at.y} {to.z - at.z}, {trodden.Count} steps, highest {Highest(trodden) - at.y}");
                    }
                    foreach (PlanPlace spot in plan.Spots)
                        // What is in the cellar is not used.
                        if (spot.Kind == "find" && spot.At.y > -.3f) Want("find", building.Out(spot.At), 2.2f);
                    if (place.Type != PlaceType.RadioTower) continue;
                    towers++;
                    foreach (PlanPiece desk in plan.Furniture)
                        if (desk.Name == "desk") Want("the radio", building.Out(new Vector3((desk.X0 + desk.X1) / 2f, desk.Y1 + .15f, (desk.Z0 + desk.Z1) / 2f)), 2f);
                }
            }
            Assert.Greater(towers, 0);
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        /// <summary>Not in a wall of rock and not in deep water: the finds that lie on the land of real maps.</summary>
        [Test]
        public void EveryFindOnTheLandLiesWhereOneCanStand()
        {
            var wrong = new List<string>();
            foreach (int seed in new[] { 3, 77, 4021, 90125, 11 })
            {
                WorldData world = AdventureMaker.Whole(seed);
                foreach (Treasure one in Treasures.Spread(world.Seed, world.Spots))
                {
                    MapPlace place = world.Spots[one.Place];
                    var scene = new Scene(world.Seed, place, one.Place);
                    SceneNook nook = scene.Nooks[Math.Min(one.Nook, scene.Nooks.Count - 1)];
                    float x = 0f, z = 0f;
                    // Nearer to the middle until it is dry, as Places.NookAt has it.
                    for (float share = 1f; share > .2f; share -= .15f)
                    {
                        Scene.Out(place, nook.X * share, nook.Z * share, out x, out z);
                        if (world.Height(x, z) > WorldData.WaterLevel + .05f) break;
                    }
                    if (world.OnWall(x, z) || world.Height(x, z) < WorldData.WaterLevel) wrong.Add($"map {seed}: {one.Id} at the {place.Type}, {x:0} {world.Height(x, z):0.0} {z:0}");
                }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        private static float Highest(List<Vector3> all)
        {
            float most = float.NegativeInfinity;
            foreach (Vector3 p in all) most = Math.Max(most, p.y);
            return most;
        }

        /// <summary>
        /// All places one comes to on foot from here, floor by floor, as the Explorer walks. <paramref name="land"/>:
        /// the height of the ground, NaN where the walk ends; nothing under <paramref name="lowest"/> is trodden.
        /// </summary>
        private static List<Vector3> Tread(Building building, float x0, float z0, float y0, Func<float, float, float> land, float lowest)
        {
            var seen = new HashSet<(int, int, int)> { (0, 0, (int)Math.Round(y0 / .5f)) };
            var next = new Queue<(int x, int z, float y)>();
            var trodden = new List<Vector3>();
            next.Enqueue((0, 0, y0));
            while (next.Count > 0)
            {
                (int x, int z, float y) = next.Dequeue();
                trodden.Add(new Vector3(x0 + x * Grid, y, z0 + z * Grid));
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    var to = new Vector3(x0 + (x + dx) * Grid, y, z0 + (z + dz) * Grid);
                    float ground = land(to.x, to.z);
                    if (float.IsNaN(ground)) continue;
                    ground = Math.Max(ground, building.Support(to.x, to.z, y));
                    if (ground < lowest) continue;
                    var key = (x + dx, z + dz, (int)Math.Round(ground / .5f));
                    if (seen.Contains(key)) continue;
                    to.y = Math.Max(y, ground);
                    if (building.Blocked(to, Girth, false)) continue;
                    seen.Add(key);
                    next.Enqueue((x + dx, z + dz, ground));
                }
            }
            return trodden;
        }
    }
}
