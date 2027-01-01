using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.World;
using Growth = Wildbrush.Adventure.Play.Growth;

namespace Wildbrush.Tests
{
    public sealed class GatheringTests
    {
        private static readonly int[] Seeds = { 3, 77, 4021 };

        /// <summary>Everything within this far of a point.</summary>
        private static List<(int key, Grown thing)> Around(WorldData world, float x, float z, float far, int rain = 0)
        {
            var growth = new Growth(world);
            var cell = new List<Grown>();
            var found = new List<(int, Grown)>();
            for (int cz = Growth.CellOf(z - far); cz <= Growth.CellOf(z + far); cz++)
            for (int cx = Growth.CellOf(x - far); cx <= Growth.CellOf(x + far); cx++)
            {
                growth.Fill(cx, cz, rain, cell);
                foreach (Grown one in cell)
                {
                    // Standing trees are the forest's, placed by its grid and not by this cell.
                    if (one.Living) continue;
                    Assert.AreEqual((cx, cz), (Growth.CellOf(one.X), Growth.CellOf(one.Z)), one.Item + " left its cell");
                    if ((one.X - x) * (one.X - x) + (one.Z - z) * (one.Z - z) <= far * far) found.Add((Growth.Key(cx, cz, one.Number), one));
                }
            }
            return found;
        }

        private static int Sum(List<(int key, Grown thing)> all, string item, GrownBy by = GrownBy.Hand)
        {
            int sum = 0;
            foreach ((int _, Grown one) in all)
                if (one.Item == item && one.By == by)
                    sum += one.Count * one.Times;
            return sum;
        }

        private static WorldData Map(int seed, out MapPlace cabin)
        {
            WorldData world = AdventureMaker.Whole(seed);
            Assert.IsTrue(Spots.First(world, PlaceType.Cabin, out cabin));
            return world;
        }

        [Test]
        public void AnAnimalTakesOneOfWhatWasPutDownAndTheLastOneLeavesNothing()
        {
            var here = new UnityEngine.Vector3(10f, 2f, 10f);
            var drops = new List<Dropped>
            {
                new Dropped { Item = "berry_red", Count = 2, At = here },
                new Dropped { Item = "fish_perch", Count = 1, At = here },
                new Dropped { Item = "berry_red", Count = 1, At = here + new UnityEngine.Vector3(3f, 0f, 0f) }
            };
            Assert.AreEqual(1, Dropped.TakeOne(drops, "berry_red", here).Count);
            Assert.AreEqual(3, drops.Count, "the rest of the heap lies on");
            Assert.AreEqual(0, Dropped.TakeOne(drops, "berry_red", here).Count);
            Assert.AreEqual(2, drops.Count);
            Assert.IsNull(Dropped.TakeOne(drops, "berry_red", here), "three metres off is another heap");
            Assert.AreEqual(2, drops.Count);
        }

        [Test]
        public void TheSameSeedHasTheSameThings()
        {
            WorldData world = Map(77, out MapPlace cabin);
            var one = Around(world, cabin.X, cabin.Z, 120f);
            Assert.Greater(one.Count, 60);
            CollectionAssert.AreEqual(one, Around(Map(77, out _), cabin.X, cabin.Z, 120f));
            CollectionAssert.AreNotEqual(one, Around(Map(78, out _), cabin.X, cabin.Z, 120f));
            var keys = new HashSet<int>();
            foreach ((int key, Grown thing) in one)
            {
                Assert.IsTrue(keys.Add(key), "two things of one name: " + thing.Item);
                Assert.IsTrue(Items.Known(thing.Item), thing.Item);
            }
        }

        [Test]
        public void TheFirstEveningNeedsNoSearch()
        {
            foreach (int seed in Seeds)
            {
                WorldData world = Map(seed, out MapPlace cabin);
                for (int rain = 0; rain < 9; rain += 4)
                {
                    var home = Around(world, cabin.X, cabin.Z, Growth.HomeReach, rain);
                    Assert.GreaterOrEqual(Sum(home, "stick"), 10, "sticks " + seed);
                    Assert.GreaterOrEqual(Sum(home, "reed"), 6, "reeds for a rod " + seed);
                    // All the first card asks for, one player alone, whatever the card costs.
                    foreach (Need need in Book.Card("kitchen_1").Needs)
                        Assert.GreaterOrEqual(Sum(home, need.Item) + Sum(home, need.Item, GrownBy.Axe), need.Count, need.Item + " for the first card " + seed);
                    Assert.GreaterOrEqual(Sum(home, "berry_red"), 6, "berries " + seed);
                    Assert.IsTrue(home.Exists(h => h.thing.Item.StartsWith("mush_")), "a mushroom " + seed);
                }
            }
        }

        [Test]
        public void NothingGrowsInTheHouseOrInDeepWater()
        {
            WorldData world = Map(77, out MapPlace cabin);
            foreach ((int _, Grown one) in Around(world, cabin.X, cabin.Z, 100f))
            {
                float dx = one.X - cabin.X, dz = one.Z - cabin.Z;
                Assert.Greater(Math.Sqrt(dx * dx + dz * dz), 9.4, one.Item + " in the house");
                Assert.Greater(one.Y, WorldData.WaterLevel - (one.Item == "reed" ? .5f : 0f), one.Item + " under water");
            }
        }

        [Test]
        public void EachKindHasItsOwnPlaces()
        {
            foreach (int seed in new[] { 77, 4021 })
            {
                WorldData world = Map(seed, out _);
                int morels = 0, reeds = 0, mint = 0;
                foreach (MapPlace place in world.Spots)
                {
                    var here = Around(world, place.X, place.Z, Math.Min(place.Radius, 60f) + 4f);
                    int In(params string[] items)
                    {
                        int sum = 0;
                        foreach (string item in items) sum += Sum(here, item);
                        return sum;
                    }
                    string where = $"{place.Type} at {place.X:0} {place.Z:0} of map {seed}";
                    switch (place.Type)
                    {
                        case PlaceType.BerryPatch: Assert.Greater(In("berry_red", "berry_blue"), 8, where); break;
                        case PlaceType.MushroomWood: Assert.Greater(In("mush_bolete", "mush_chanterelle", "mush_fly"), 10, where); break;
                        case PlaceType.Clearing: Assert.Greater(In("flower_white", "herb_yarrow"), 3, where); break;
                        case PlaceType.Quarry: Assert.Greater(In("stone", "clay"), 3, where); break;
                        case PlaceType.Ruin: morels += In("mush_morel"); break;
                        case PlaceType.Lake:
                            reeds += In("reed");
                            mint += In("herb_mint");
                            break;
                    }
                    if (place.Type == PlaceType.MushroomWood) Assert.AreEqual(0, In("mush_morel"), "morels grow at ruins alone: " + where);
                }
                Assert.Greater(morels, 4, "morels at the ruins of map " + seed);
                Assert.Greater(reeds, 0, "reeds at the lakes of map " + seed);
                Assert.Greater(mint, 0, "mint at the lakes of map " + seed);
            }
        }

        [Test]
        public void RainMovesTheMushroomsAndNothingElse()
        {
            WorldData world = Map(77, out _);
            world.Spots.Add(new MapPlace { Type = PlaceType.MushroomWood, X = -120f, Z = 120f, Radius = 16f });
            List<(int, Grown)> Only(int rain, bool mushrooms) =>
                Around(world, -120f, 120f, 40f, rain).FindAll(o => o.thing.Item.StartsWith("mush_") == mushrooms);
            CollectionAssert.AreNotEqual(Only(4, true), Only(9, true));
            CollectionAssert.AreEqual(Only(4, false), Only(9, false));
            Assert.AreEqual(5, Growth.LastRain(77, 8, 5), "a told rain counts");
        }

        [Test]
        public void PickedThingsComeBackOnTheirDay()
        {
            WorldData world = Map(77, out MapPlace cabin);
            var days = new Dictionary<string, int> { { "stick", 1 }, { "stone", 1 }, { "berry_red", 2 }, { "mush_bolete", 3 }, { "mush_chanterelle", 3 }, { "wood", 5 } };
            var seen = new HashSet<string>();
            var picks = new Picks();
            foreach ((int key, Grown one) in Around(world, cabin.X, cabin.Z, Growth.HomeReach))
            {
                if (!days.TryGetValue(one.Item, out int back) || !seen.Add(one.Item)) continue;
                picks.Take(key, 4);
                Assert.AreEqual(1, picks.Used(key, 4 + back - 1), one.Item);
                Assert.AreEqual(0, picks.Used(key, 4 + back), one.Item);
            }
            Assert.AreEqual(days.Count, seen.Count);
            picks.Tidy(6);
            Assert.AreEqual(days.Count - 3, picks.Count, "sticks, stones and berries are back");
        }

        [Test]
        public void PicksAreKeptInTheSave()
        {
            int tree = Growth.Key(-3, 7, 0), other = Growth.Key(-3, 7, 1);
            var picks = new Picks();
            picks.Take(tree, 3);
            picks.Take(tree, 3);
            var bytes = new MemoryStream();
            picks.Write(new BinaryWriter(bytes));
            Assert.Less(bytes.Length, 16);
            bytes.Position = 0;
            var back = new Picks();
            back.Read(new BinaryReader(bytes));
            Assert.AreEqual(2, back.Used(tree, 3));
            Assert.AreEqual(0, back.Used(other, 3));
        }
    }
}
