using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Core;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>On foot over the yard to the cabin's door, past its walls, the trees and the rock.</summary>
    public sealed class DoorWayTests
    {
        private const string Models = "Assets/Wildbrush/Features/Scenery/Models/Resources/Models/";
        private const float Grid = .15f, Girth = .3f, DoorX = 4.6f, DoorZ = 1.97f;

        [TestCase(77)]
        [TestCase(3)]
        [TestCase(4021)]
        public void TheDoorIsReachedFromTheYard(int seed)
        {
            Plan main = Plan.Read(File.ReadAllText(Models + "CabinPlan.json"));
            WorldData world = AdventureMaker.Whole(seed);
            Assert.IsTrue(Spots.First(world, PlaceType.Cabin, out MapPlace cabin));
            var house = new CabinHouse(new Vector3(cabin.X, world.Height(cabin.X, cabin.Z), cabin.Z), cabin.Yaw);
            house.Grow(new HashSet<string>(), room => room == CabinRooms.Main ? main : null);
            ForestPath way = ForestPath.Of(world);
            var walls = new CliffWalls(world);
            var trees = new List<Plant>();
            Scatter.Trees(world, cabin.X - 20f, cabin.Z - 20f, 40f, trees);

            // What the walker is stopped by: Explorer's own rules, without the engine.
            bool Stops(Vector3 p)
            {
                if (house.Blocked(p, Girth, false)) return true;
                foreach (Plant tree in trees)
                {
                    if (p.y > tree.Y + tree.Height || way != null && way.Distance(tree.X, tree.Z) < ForestRules.PathBare) continue;
                    float keep = Girth + .1f + tree.Height * .012f, tx = p.x - tree.X, tz = p.z - tree.Z;
                    if (tx * tx + tz * tz < keep * keep) return true;
                }
                float x = p.x, z = p.z;
                walls.Push(ref x, ref z, p.y, Girth);
                if (Math.Abs(x - p.x) + Math.Abs(z - p.z) > 1e-4f) return true;
                return world.Height(p.x, p.z) < WorldData.WaterLevel - .9f && house.Support(p.x, p.z, p.y) < WorldData.WaterLevel;
            }

            // In the plan's own metres, from the yard beside the house, with the height of the feet over its floor.
            var seen = new HashSet<(int, int, int)>();
            var next = new Queue<(int x, int z, float y)>();
            Vector3 first = house.Out(new Vector3(8f, 0f, 0f));
            int fromX = (int)Math.Round(8f / Grid);
            next.Enqueue((fromX, 0, world.Height(first.x, first.z) - house.At.y));
            seen.Add((fromX, 0, 0));
            while (next.Count > 0)
            {
                (int x, int z, float y) = next.Dequeue();
                if (Math.Abs(x * Grid - DoorX) < Grid && Math.Abs(z * Grid - DoorZ) < Grid && y > .4f && y < .8f) return;
                foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                {
                    int nx = x + dx, nz = z + dz;
                    if (Math.Abs(nx * Grid) > 9f || Math.Abs(nz * Grid) > 8f) continue;
                    Vector3 to = house.Out(new Vector3(nx * Grid, y, nz * Grid));
                    float ground = Math.Max(world.Height(to.x, to.z), house.Support(to.x, to.z, to.y)) - house.At.y;
                    var key = (nx, nz, (int)Math.Round(ground / .5f));
                    if (seen.Contains(key)) continue;
                    to.y = Math.Max(y, ground) + house.At.y;
                    if (Stops(to)) continue;
                    seen.Add(key);
                    next.Enqueue((nx, nz, ground));
                }
            }
            Assert.Fail($"map {seed}: no way from the yard to the door");
        }
    }
}
