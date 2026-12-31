using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The adventure's cabin: a made-up main room with a kitchen behind it, turned and off the middle.</summary>
    public sealed class CabinHomeTests
    {
        private const string MainPlan = @"{
          ""floors"": [{""name"":""cabin"",""x0"":-3.8,""x1"":3.8,""z0"":-2.8,""z1"":2.8,""y"":0.6}],
          ""walls"": [{""name"":""wall_back_a"",""x0"":-4,""x1"":-1.95,""y0"":0,""y1"":4.95,""z0"":-3.03,""z1"":-2.8},
                      {""name"":""wall_back_b"",""x0"":-1,""x1"":4,""y0"":0,""y1"":4.95,""z0"":-3.03,""z1"":-2.8}],
          ""plugs"": [{""name"":""CabinPlugBack"",""x0"":-1.95,""x1"":-1,""y0"":0.6,""y1"":2.7,""z0"":-3.03,""z1"":-2.8}]}";
        private const string KitchenPlan = @"{
          ""floors"": [{""name"":""kitchen"",""x0"":-4,""x1"":1,""z0"":-7,""z1"":-2.8,""y"":0.6}],
          ""furniture"": [{""name"":""table"",""x0"":-2,""x1"":-1,""y0"":0.6,""y1"":1.5,""z0"":-5.5,""z1"":-4.5,""step"":2}],
          ""plugs"": [{""name"":""plug_right"",""x0"":0.85,""x1"":1,""y0"":0.6,""y1"":2.7,""z0"":-5.5,""z1"":-4.55}]}";
        private const float Ground = 5f;

        private CabinHouse house;
        private HashSet<string> built;
        private readonly Dictionary<string, Plan> plans = new Dictionary<string, Plan>
        {
            { "main", Plan.Read(MainPlan) }, { "kitchen", Plan.Read(KitchenPlan) },
        };

        [SetUp]
        public void Stand()
        {
            house = new CabinHouse(new Vector3(100f, Ground, 200f), 30f);
            built = new HashSet<string>();
            Grow();
        }

        private void Grow(params string[] cards)
        {
            foreach (string card in cards) built.Add(card);
            house.Grow(built, room => plans.TryGetValue(room, out Plan plan) ? plan : null);
        }

        private Vector3 At(float x, float y, float z) => house.Out(new Vector3(x, y, z));

        [Test]
        public void WalkingAtAnOpeningALittleOffLeadsThroughIt()
        {
            // One near the middle, for a walker needs land and a world's edge.
            house = new CabinHouse(new Vector3(6f, 30f, -5f), 30f);
            Grow("kitchen_1");
            var world = new World.WorldData(5);
            for (float off = -.7f; off <= .71f; off += .2f)
            {
                var walker = new Explore.Explorer(world, new Vector3(40, 0, 40), 0);
                walker.Add(house);
                // Before the opening in the back wall (its middle at x -1.475), looking at it.
                walker.Put(At(-1.475f + off, .6f, -1.2f), house.Yaw + 180f, 0f, false);
                for (int i = 0; i < 150; i++) walker.Step(new Explore.Controls { Stick = new Vector2(0f, 1f) }, 1f / 60f);
                Vector3 now = house.In(walker.Position);
                Assert.That(now.z, Is.LessThan(-3.3f), $"started {off:F1} m beside the middle, stands at {now.x:F2} {now.z:F2}");
            }
            // Before the closed wall one stays where one is.
            var other = new Explore.Explorer(world, new Vector3(40, 0, 40), 0);
            other.Add(house);
            other.Put(At(2f, .6f, -1.2f), house.Yaw + 180f, 0f, false);
            for (int i = 0; i < 150; i++) other.Step(new Explore.Controls { Stick = new Vector2(0f, 1f) }, 1f / 60f);
            Assert.That(house.In(other.Position).x, Is.EqualTo(2f).Within(.05f));
        }

        [Test]
        public void CardsSayHowFarARoomHasGrown()
        {
            built.UnionWith(new[] { "kitchen_1", "kitchen_2", "pier_1" });
            Assert.AreEqual(2, CabinRooms.Step(built, "kitchen"));
            Assert.AreEqual(1, CabinRooms.Step(built, "pier"));
            Assert.AreEqual(0, CabinRooms.Step(built, "bedroom"));
            Assert.AreEqual(1, CabinRooms.Step(built, "main"));
            Assert.AreEqual("greenhouse", CabinRooms.Of("greenhouse_3"));
            Assert.IsNull(CabinRooms.Of("lantern_1"));
            Assert.AreEqual("KitchenShell", CabinRooms.Shell("kitchen"));
            Assert.IsNull(CabinRooms.Shell("pier"), "the pier has no shell");
            Assert.AreEqual("Reading3", CabinRooms.Inside("reading", 3));
            Assert.AreEqual("PlanWorkshop", CabinRooms.PlanFile("workshop"));
        }

        [Test]
        public void ABuiltRoomOpensTheWayToItAndNoFurther()
        {
            Vector3 opening = At(-1.475f, .6f, -2.9f), next = At(.9f, .6f, -5f);
            Assert.IsTrue(house.Blocked(opening, .3f, false), "the plug closes the back wall");
            Assert.IsTrue(CabinRooms.Plugged(built, "main", "kitchen"));
            Assert.IsFalse(CabinRooms.Plugged(built, "kitchen", "workshop"), "no kitchen, no kitchen plug");

            Grow("kitchen_1");
            Assert.IsFalse(house.Blocked(opening, .3f, false));
            Assert.AreEqual(Ground + .6f, house.Support(next.x, next.z, next.y), 1e-3f, "the kitchen floor holds");
            Assert.IsTrue(house.Blocked(next, .3f, false), "the workshop is not there yet");
            Assert.IsTrue(CabinRooms.Plugged(built, "kitchen", "workshop"));

            Grow("workshop_1");
            Assert.IsFalse(house.Blocked(next, .3f, false));
        }

        [Test]
        public void TheShutDoorStopsOneAndTheOpenOneDoesNot()
        {
            house.Door = new PlanPiece { Name = "door", X0 = 3.87f, X1 = 3.94f, Y0 = .6f, Y1 = 2.7f, Z0 = 1.5f, Z1 = 2.45f };
            Vector3 doorway = At(3.9f, .6f, 2f);
            Assert.IsFalse(house.Blocked(doorway, .3f, false));
            house.DoorShut = true;
            Assert.IsTrue(house.Blocked(doorway, .3f, false));
            Assert.IsFalse(house.Blocked(At(2f, .6f, 2f), .3f, false), "only in the doorway");
        }

        [Test]
        public void NobodyIsLeftInAWallWhenARoomGrows()
        {
            // On the grass where the kitchen will stand.
            Vector3 outside = At(-1.5f, 0f, -5f);
            Grow("kitchen_1");
            Assert.IsTrue(house.Blocked(outside, .3f, false), "under the new floor");
            Vector3 free = house.Free(outside, .3f, (x, z) => Ground);
            Assert.IsFalse(house.Blocked(free, .3f, false));
            Assert.IsFalse(house.Covers(free), "put back on the grass beside it");
            Assert.Less((free - outside).magnitude, 4f);

            // In the kitchen where the table of its second step comes.
            Vector3 indoors = At(-1.5f, .6f, -5f);
            Assert.IsFalse(house.Blocked(indoors, .3f, false));
            Grow("kitchen_2");
            Assert.IsTrue(house.Blocked(indoors, .3f, false));
            free = house.Free(indoors, .3f, (x, z) => Ground);
            Assert.IsFalse(house.Blocked(free, .3f, false));
            Assert.AreEqual(indoors.y, free.y, 1e-3f, "still on the kitchen floor");
            Assert.Less((free - indoors).magnitude, 1.5f);
        }

        [Test]
        public void WhoLeftOnTheFloorComesBackOntoIt()
        {
            var world = new WorldData(5);
            var home = new CabinHouse(new Vector3(0f, world.Height(0f, 0f), 0f), 30f);
            home.Grow(built, room => plans.TryGetValue(room, out Plan plan) ? plan : null);
            Vector3 stood = home.Out(new Vector3(1f, .6f, .5f));
            var left = new Departure { X = stood.x, Y = stood.y, Z = stood.z, Yaw = 40f, Pitch = -5f };
            var walker = new Explorer(world, left);
            walker.Add(home);
            Assert.AreEqual(stood.y, walker.Floor(stood.x, stood.z, stood.y + .02f), 1e-3f, "what is put down lies on the boards");
            walker.Back(left);
            Assert.AreEqual(stood.y, walker.Position.y, 1e-3f);
            Assert.AreEqual(stood.x, walker.Position.x, 1e-3f);
            Assert.AreEqual(40f, walker.Yaw, 1e-3f);

            // On the open land nothing changes.
            left.X = left.Z = 40f;
            left.Y = world.Height(40f, 40f);
            walker = new Explorer(world, left);
            walker.Add(home);
            Vector3 was = walker.Position;
            walker.Back(left);
            Assert.AreEqual(was, walker.Position);
        }

        [Test]
        public void TheStoveBurnsItsLogsDownSoftly()
        {
            var fire = new StoveFire();
            Assert.IsFalse(fire.Burning);
            Assert.IsTrue(fire.Sunk, "a log on a cold stove lights it");
            Assert.IsTrue(fire.Add());
            Assert.IsFalse(fire.Sunk, "the next is just a log");
            var pot = new StoveFire();
            pot.Kindle();
            Assert.IsTrue(pot.Burning, "something cooks on it: it burns");
            fire.Kindle();
            Assert.That(fire.Wood, Is.EqualTo(StoveFire.Log), "a burning one gets nothing from it");
            var kept = new StoveFire(StoveFire.Log);
            kept.Low();
            Assert.IsTrue(kept.Burning && kept.Sunk, "the embers of the morning");
            Assert.IsTrue(fire.Add() && fire.Add());
            Assert.IsFalse(fire.Add(), "three logs fill it");
            float last = fire.Glow;
            for (float t = 0f; t < StoveFire.Most + 30f; t += .1f)
            {
                fire.Tick(.1f);
                Assert.LessOrEqual(Mathf.Abs(fire.Glow - last), .05f, "the glow never jumps");
                last = fire.Glow;
                if (t > 5f && t < StoveFire.Most - 70f) Assert.AreEqual(1f, fire.Glow, 1e-3f);
            }
            Assert.IsFalse(fire.Burning);
            Assert.AreEqual(0f, fire.Glow, 1e-3f);
            Assert.IsTrue(fire.Takes);
        }

        [Test]
        public void ARoomComesInTheDarkAndItsLampsGoOnOneByOne()
        {
            var growth = new CabinGrowth();
            Assert.IsFalse(growth.Running);
            Assert.AreEqual(1f, growth.Lamp(0), "lamps of rooms that stand are simply on");
            growth.Begin(3);
            int swaps = 0;
            float last = 0f, second = 0f;
            for (int i = 0; i < 400 && growth.Running; i++)
            {
                if (growth.Tick(1f / 60f))
                {
                    swaps++;
                    Assert.AreEqual(1f, growth.Veil, 1e-3f, "the room appears only when nothing is seen");
                    Assert.AreEqual(0f, growth.Lamp(0));
                }
                Assert.LessOrEqual(Mathf.Abs(growth.Veil - last), .08f, "the dark comes and goes softly");
                last = growth.Veil;
                if (growth.Holds) Assert.AreEqual(0f, growth.Lamp(0), "no lamp before the view is clear");
                Assert.GreaterOrEqual(growth.Lamp(0), growth.Lamp(1));
                Assert.GreaterOrEqual(growth.Lamp(1), growth.Lamp(2));
                if (second == 0f && growth.Lamp(0) >= 1f) second = growth.Lamp(2) + 1f;
            }
            Assert.AreEqual(1, swaps);
            Assert.AreEqual(1f, second, "the third lamp is still dark when the first is fully on");
            Assert.AreEqual(1f, growth.Lamp(2), 1e-3f);
            Assert.AreEqual(0f, growth.Veil);
        }

        [Test]
        public void AGoodBedGivesLightFeetAndLaterNaps()
        {
            Assert.AreEqual(7f, CabinBeds.Wake(9f, false), "at first every sleep ends in the morning");
            Assert.AreEqual(12f, CabinBeds.Wake(9f, true));
            Assert.AreEqual(18f, CabinBeds.Wake(14f, true));
            Assert.AreEqual(7f, CabinBeds.Wake(22f, true));

            var state = new Wildbrush.Adventure.AdventureState { Day = 3 };
            CabinBeds.Rested(state, 7f);
            Assert.AreEqual(.06f, state.Kind("walk", 9f), 1e-4f);
            Assert.AreEqual(0f, state.Kind("walk", 13.5f), "it wears off by the afternoon");

            // A better meal still in the legs is not made weaker or shorter.
            state.Numbers["kind.walk"] = .12;
            state.Numbers["kind.walk.till"] = 3 * 24.0 + 20;
            state.Numbers["kind.walk.hours"] = 20;
            CabinBeds.Rested(state, 7f);
            Assert.AreEqual(.12f, state.Kind("walk", 19f), 1e-4f);
        }

        [Test]
        public void BedsForThosePlayingAndNooksForTheRest()
        {
            string[] models = { "CabinBed", "CabinNookReading", "CabinNookPlants", "CabinNookStore" };
            Assert.AreEqual(1, CabinBeds.Count(1));
            Assert.AreEqual(4, CabinBeds.Count(9));
            Assert.AreEqual("sleep", CabinBeds.Kind(0, 1));
            Assert.AreEqual("read", CabinBeds.Kind(1, 1));
            Assert.AreEqual("store", CabinBeds.Kind(3, 1));
            Assert.AreEqual("CabinNookPlants", CabinBeds.Model(2, 2, models));
            Assert.AreEqual("CabinBed", CabinBeds.Model(1, 2, models));
            for (int players = 1; players <= 4; players++)
            {
                int sleep = 0;
                for (int i = 0; i < 4; i++)
                    if (CabinBeds.Kind(i, players) == "sleep") sleep++;
                Assert.AreEqual(players, sleep);
            }
        }
    }
}
