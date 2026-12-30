using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>What stands at the places of a map, what lies there, and how one walks between it.</summary>
    public sealed class PlacesTests
    {
        private static readonly (PlaceType type, int looks, float radius)[] Kinds =
        {
            (PlaceType.Ruin, 6, 12f), (PlaceType.RadioTower, 1, 12f), (PlaceType.Lighthouse, 1, 12f), (PlaceType.Camp, 3, 9f), (PlaceType.BearDen, 2, 10f),
            (PlaceType.FoxDen, 2, 6f), (PlaceType.Pier, 1, 9f), (PlaceType.Clearing, 4, 16f), (PlaceType.Quarry, 2, 11f), (PlaceType.BerryPatch, 2, 10f), (PlaceType.MushroomWood, 2, 14f)
        };

        private static float Room(PlaceType type, int look, float radius) => type != PlaceType.Ruin ? radius : look == 0 || look == 4 ? 14f : look == 5 ? 8f : 12f;

        private static IEnumerable<Scene> Scenes(int seeds)
        {
            for (int seed = 1; seed <= seeds; seed++)
            {
                int index = 0;
                foreach ((PlaceType type, int looks, float radius) in Kinds)
                    for (int look = 0; look < looks; look++)
                        yield return new Scene(seed * 7919, new MapPlace { Type = type, Look = look, Radius = Room(type, look, radius), Yaw = seed * 40f }, index++);
            }
        }

        private static List<MapPlace> Map(int ruins, int camps, bool others)
        {
            var spots = new List<MapPlace> { new MapPlace { Type = PlaceType.Cabin, Radius = 14f }, new MapPlace { Type = PlaceType.Start, X = 9f }, new MapPlace { Type = PlaceType.Lake, Z = -46f, Radius = 34f } };
            for (int i = 0; i < ruins; i++) spots.Add(new MapPlace { Type = PlaceType.Ruin, Look = i, X = 200f + i * 90f, Z = 60f, Radius = 12f });
            for (int i = 0; i < camps; i++) spots.Add(new MapPlace { Type = PlaceType.Camp, Look = i, X = -190f - i * 90f, Z = 10f, Radius = 9f });
            if (others)
                foreach (PlaceType type in new[] { PlaceType.RadioTower, PlaceType.Quarry, PlaceType.Clearing, PlaceType.Clearing, PlaceType.BearDen, PlaceType.FoxDen, PlaceType.BerryPatch, PlaceType.MushroomWood })
                    spots.Add(new MapPlace { Type = type, X = spots.Count * 60f - 400f, Z = 300f, Radius = 10f });
            return spots;
        }

        private static WorldSolid Solid(in SceneSolid one) =>
            new WorldSolid { At = new Vector3(one.X, 0f, one.Z), Yaw = one.Yaw, Round = one.Round, HalfX = one.HalfX, HalfZ = one.HalfZ, High = one.High };

        [Test]
        public void ASceneIsSmallAlwaysTheSameAndNeverLikeAnother()
        {
            string Line(Scene s) => string.Join(" ", s.Pieces.Select(p => $"{p.Model} {p.X:0.00} {p.Z:0.00} {p.Yaw:0}"));
            var seen = new HashSet<string>();
            foreach (Scene scene in Scenes(12))
            {
                string name = $"{scene.Place.Type} {scene.Place.Look}";
                Assert.That(scene.Pieces.Count, Is.InRange(Scene.Least, Scene.Most), name);
                Assert.AreEqual(Scene.Nook, scene.Nooks.Count, name);
                Assert.IsNotEmpty(scene.Seats, name + " has no seat");
                Assert.IsTrue(seen.Add(Line(scene)), name + " twice the same");
            }
            var place = new MapPlace { Type = PlaceType.Camp, Radius = 9f };
            Assert.AreEqual(Line(new Scene(5, place, 3)), Line(new Scene(5, place, 3)));
            Assert.AreNotEqual(Line(new Scene(5, place, 3)), Line(new Scene(5, place, 4)));
        }

        [Test]
        public void TheWayInIsFreeAndFindsLieInTheOpen()
        {
            foreach (Scene scene in Scenes(12))
            {
                string name = $"{scene.Place.Type} {scene.Place.Look}";
                var solids = new PlaceSolids();
                foreach (SceneSolid one in scene.Solids) solids.Near.Add(Solid(one));
                // From the front to a few steps before the main thing. The fire of a camp and a well are the main thing.
                for (float z = scene.Place.Radius; z > 7f; z -= .25f)
                    Assert.IsFalse(solids.Blocked(new Vector3(0f, 0f, z), .3f, false), $"{name}: the way in at {z}");
                foreach (SceneNook nook in scene.Nooks)
                    if (nook.Y < .1f)
                        Assert.IsFalse(solids.Blocked(new Vector3(nook.X, 0f, nook.Z), .05f, false), $"{name}: a find inside something at {nook.X}, {nook.Z}");
            }
        }

        [Test]
        public void EveryCampHasATentAndItsColdFireInTheMiddle()
        {
            foreach (Scene camp in Scenes(20).Where(s => s.Place.Type == PlaceType.Camp))
            {
                Assert.AreEqual(1, camp.Seats.Count(s => s.Bed), "look " + camp.Place.Look);
                Assert.IsTrue(camp.Pieces.Exists(p => p.Model == "CampOld" || p.Model == "Campfire" && p.X == 0f && p.Z == 0f));
            }
        }

        [Test]
        public void AllPlansAndPartsAreAlwaysThereAndTheFirstPlanIsNearHome()
        {
            foreach (List<MapPlace> spots in new[] { Map(3, 2, true), Map(6, 5, true), Map(3, 2, false), Map(1, 1, true), Map(4, 0, false) })
                for (int seed = 1; seed < 30; seed++)
                {
                    List<Treasure> all = Treasures.Spread(seed, spots);
                    Assert.AreEqual(Blueprints.All.Count, all.Count(t => t.Item == "blueprint"));
                    Assert.AreEqual(AdventureState.TowerParts, all.Count(t => t.Item == "radio_part"));
                    Assert.GreaterOrEqual(all.Count, Goals.AllFinds, "the sketchbook cannot be filled");
                    Assert.AreEqual(all.Count, all.Select(t => t.Id).Distinct().Count());
                    Assert.AreEqual(all.Count, all.Select(t => (t.Place, t.Nook)).Distinct().Count(), "two in one nook");
                    Assert.IsTrue(all.TrueForAll(t => Scene.Has(spots[t.Place].Type) && t.Nook < Scene.Nook));

                    float Far(int i) => spots[i].X * spots[i].X + spots[i].Z * spots[i].Z;
                    Treasure first = all.Find(t => t.Id == "blueprint_1");
                    float nearest = Enumerable.Range(0, spots.Count).Where(i => spots[i].Type == PlaceType.Ruin || spots[i].Type == PlaceType.Camp).Min(Far);
                    Assert.AreEqual(nearest, Far(first.Place));
                }
            Assert.IsEmpty(Treasures.Spread(1, new List<MapPlace> { new MapPlace { Type = PlaceType.Cabin } }));
        }

        [Test]
        public void NamesAreTheirOwnAndStay()
        {
            List<MapPlace> spots = Map(6, 5, true);
            string[] names = Enumerable.Range(0, spots.Count).Where(i => Scene.Has(spots[i].Type)).Select(i => PlaceTitles.Name(77, spots, i)).ToArray();
            Assert.IsTrue(names.All(n => !string.IsNullOrEmpty(n)));
            Assert.AreEqual(names.Length, names.Distinct().Count());
            Assert.AreEqual(names[2], PlaceTitles.Name(77, spots, 5));
        }

        [Test]
        public void OneWalksRoundARockAndOntoACrate()
        {
            var solids = new PlaceSolids();
            solids.Near.Add(new WorldSolid { Round = 1f, High = 3f });
            solids.Near.Add(new WorldSolid { At = new Vector3(5f, 0f, 0f), Yaw = 45f, HalfX = .32f, HalfZ = .28f, High = .6f });
            Assert.IsTrue(solids.Blocked(new Vector3(1.2f, 0f, 0f), .3f, false));
            Assert.IsFalse(solids.Blocked(new Vector3(1.4f, 0f, 0f), .3f, false));
            Assert.IsTrue(solids.Blocked(new Vector3(5f, 0f, 0f), .3f, false));
            Assert.IsFalse(solids.Blocked(new Vector3(5f, .6f, 0f), .3f, false));
            Assert.AreEqual(.6f, solids.Support(5f, 0f, .5f), 1e-4f);
            Assert.IsTrue(float.IsNegativeInfinity(solids.Support(0f, 0f, 3f)), "a boulder is no floor");
        }

        [Test]
        public void ARuinIsOpenToTheSkyAndTheRoomOnTheTowerIsNot()
        {
            Plan plan = Plan.Read(@"{""floors"":[{""name"":""flags"",""x0"":-3,""x1"":3,""z0"":-3,""z1"":3,""y"":0.05},{""name"":""room_west"",""x0"":-2,""x1"":2,""z0"":-2,""z1"":2,""y"":31}],
                ""walls"":[{""name"":""back"",""x0"":-3,""x1"":3,""y0"":0,""y1"":3,""z0"":-3.4,""z1"":-3}]}");
            var ruin = new PlaceBuilding(plan, new Vector3(100f, 2f, 50f), 90f);
            Assert.IsFalse(ruin.Indoors(new Vector3(100f, 2.05f, 50f)));
            Assert.IsTrue(ruin.Indoors(new Vector3(100f, 33f, 50f)));
            Assert.AreEqual(33f, ruin.Support(100f, 50f, 33f), 1e-3f);
            // Turned by 90 degrees its back wall is at -x.
            Assert.IsTrue(ruin.Blocked(new Vector3(96.8f, 2f, 50f), .3f, false));
            Assert.IsFalse(ruin.Blocked(new Vector3(100f, 2f, 46.8f), .3f, false));
            Assert.IsTrue(float.IsNegativeInfinity(ruin.Support(130f, 50f, 33f)));
        }

        [Test]
        public void AMapWithALighthouseGetsOneInItsLand()
        {
            IEnumerable<float> Make(int seed, int players, WorldData into)
            {
                into.Spots.Add(new MapPlace { Type = PlaceType.Lighthouse, X = 40f, Z = -60f, Yaw = 30f, Radius = 12f });
                yield return 1f;
            }
            var world = new WorldData(3);
            AdventureMaker.Maker twice = Places.Lighthouses(Places.Lighthouses(Make));
            foreach (float _ in twice(3, 1, world)) { }
            Assert.AreEqual(1, world.Things.Count(t => t.Kind == ThingKind.Lighthouse));
        }
    }
}
