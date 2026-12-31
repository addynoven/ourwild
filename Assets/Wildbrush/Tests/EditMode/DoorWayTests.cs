using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Core;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>From all sides of the yard and from the deck by the lake to the cabin's door, past walls, trees and rock.</summary>
    public sealed class DoorWayTests
    {
        private const string Models = "Assets/Wildbrush/Features/Scenery/Models/Resources/Models/";
        private const float Grid = .1f, Girth = .3f;

        [Test]
        public void TheDoorIsReachedFromAllSides()
        {
            Plan main = Plan.Read(File.ReadAllText(Models + "CabinPlan.json"));
            var wrong = new StringBuilder();
            foreach (int seed in new[] { 77, 3, 4021, 90125, 11 })
            {
                WorldData world = AdventureMaker.Whole(seed);
                Assert.IsTrue(Spots.First(world, PlaceType.Cabin, out MapPlace cabin));
                var house = new CabinHouse(new Vector3(cabin.X, world.Height(cabin.X, cabin.Z), cabin.Z), cabin.Yaw);
                house.Grow(new HashSet<string>(), room => room == CabinRooms.Main ? main : null);
                ForestPath way = ForestPath.Of(world);
                var walls = new CliffWalls(world);
                var trees = new List<Plant>();
                Scatter.Trees(world, cabin.X - 20f, cabin.Z - 20f, 40f, trees);
                string Stops(Vector3 p)
                {
                    if (house.Blocked(p, Girth, false)) return "#";
                    foreach (Plant tree in trees)
                    {
                        if (p.y > tree.Y + tree.Height || way != null && way.Distance(tree.X, tree.Z) < ForestRules.PathBare) continue;
                        float keep = Girth + .1f + tree.Height * .012f;
                        if ((p.x - tree.X) * (p.x - tree.X) + (p.z - tree.Z) * (p.z - tree.Z) < keep * keep) return "T";
                    }
                    float x = p.x, z = p.z;
                    walls.Push(ref x, ref z, p.y, Girth);
                    if (Math.Abs(x - p.x) + Math.Abs(z - p.z) > 1e-4f) return "C";
                    return world.Height(p.x, p.z) < WorldData.WaterLevel - .9f && house.Support(p.x, p.z, p.y) < WorldData.WaterLevel ? "w" : null;
                }
                // Everything in the plan's own metres, so that a map of the yard can be printed.
                var seen = new Dictionary<(int, int, int), int>();
                var next = new Queue<(int x, int z, float y)>();
                Vector3 first = house.Out(new Vector3(8f, 0f, 0f));
                next.Enqueue((80, 0, world.Height(first.x, first.z) - house.At.y));
                seen[(80, 0, 0)] = 0;
                var stopped = new Dictionary<(int, int), string>();
                bool found = false;
                while (next.Count > 0)
                {
                    (int x, int z, float y) = next.Dequeue();
                    if (Math.Abs(x * Grid - 4.6f) < .06f && Math.Abs(z * Grid - 1.97f) < .06f && y > .4f && y < .8f) found = true;
                    foreach ((int dx, int dz) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        if (Math.Abs(x + dx) > 90 || Math.Abs(z + dz) > 80) continue;
                        Vector3 to = house.Out(new Vector3((x + dx) * Grid, y, (z + dz) * Grid));
                        float ground = Math.Max(world.Height(to.x, to.z), house.Support(to.x, to.z, to.y)) - house.At.y;
                        var key = (x + dx, z + dz, (int)Math.Round(ground / .5f));
                        if (seen.ContainsKey(key)) continue;
                        to.y = Math.Max(y, ground) + house.At.y;
                        string stop = Stops(to);
                        if (stop != null) { stopped[(x + dx, z + dz)] = stop; continue; }
                        seen[key] = 1;
                        next.Enqueue((x + dx, z + dz, ground));
                    }
                }
                wrong.AppendLine($"map {seed}: door {(found ? "found" : "NOT found")}; land by the door {world.Height(house.Out(new Vector3(4.6f, 0f, 1.97f)).x, house.Out(new Vector3(4.6f, 0f, 1.97f)).z) - house.At.y:0.00}, by the steps {world.Height(house.Out(new Vector3(4.7f, 0f, -.5f)).x, house.Out(new Vector3(4.7f, 0f, -.5f)).z) - house.At.y:0.00}, water {WorldData.WaterLevel - house.At.y:0.00}");
                for (int z = 90; z >= -60; z -= 3)
                {
                    for (int x = -80; x <= 100; x += 2)
                    {
                        string c = " ";
                        for (int l = -6; l <= 12; l++)
                            if (seen.ContainsKey((x, z, l))) c = l == 1 ? "o" : l > 1 ? "^" : ".";
                        if (c == " " && stopped.TryGetValue((x, z), out string s)) c = s;
                        wrong.Append(c);
                    }
                    wrong.AppendLine($" {z * Grid:0.0}");
                }
            }
            File.WriteAllText("/storage/tmp-wildbrush/mail/door.txt", wrong.ToString());
            Assert.IsFalse(wrong.ToString().Contains("NOT"), wrong.ToString());
        }
    }
}
