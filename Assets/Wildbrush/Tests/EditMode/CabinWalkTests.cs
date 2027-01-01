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
    /// <summary>
    /// The adventure's cabin with its real plans, walked by the real walker with real controls, at several frame
    /// rates: up the stairs, all over the upper floor, down again, jumps, saves, sleep and new rooms.
    /// </summary>
    public sealed class CabinWalkTests
    {
        private const string Models = "Assets/Wildbrush/Features/Scenery/Models/Resources/Models/";
        private static readonly float[] Rates = { 30f, 60f, 144f };
        private static readonly string[][] Stages =
        {
            new string[0],
            new[] { "bedroom_1" },
            new[] { "bedroom_2", "kitchen_1", "reading_1" },
            new[] { "bedroom_3", "kitchen_3", "workshop_3", "greenhouse_3", "reading_3", "pier_3" },
        };

        private readonly Dictionary<string, Plan> plans = new Dictionary<string, Plan>();
        private WorldData world;
        private CabinHouse house;
        private HashSet<string> built;

        private Plan Load(string room)
        {
            if (!plans.TryGetValue(room, out Plan plan))
                plans[room] = plan = Plan.Read(File.ReadAllText(Models + CabinRooms.PlanFile(room) + ".json"));
            return plan;
        }

        [SetUp]
        public void Stand()
        {
            world = new WorldData(5);
            var at = new Vector3(6f, 0f, -5f);
            at.y = world.Height(at.x, at.z);
            house = new CabinHouse(at, 30f);
            built = new HashSet<string>();
            Grow();
        }

        private void Grow(params string[] cards)
        {
            foreach (string card in cards) built.Add(card);
            house.Grow(built, Load);
        }

        private Vector3 At(float x, float y, float z) => house.Out(new Vector3(x, y, z));

        private Explorer Walker(float x, float y, float z, float yaw = 0f)
        {
            var walker = new Explorer(world, new Vector3(40f, 0f, 40f), 0f) { Earthbound = true, Solids = p => p };
            walker.Add(house);
            walker.Put(At(x, y, z), house.Yaw + yaw, 0f, false);
            return walker;
        }

        /// <summary>Turns to the spot with the mouse and holds W (and Shift) until there. Watches feet and eye.</summary>
        private void Go(Explorer walker, float x, float z, float dt, bool run, List<Vector3> trail = null)
        {
            Vector3 goal = At(x, 0f, z);
            float eye = walker.Eye.y;
            for (float spent = 0f; spent < 8f; spent += dt)
            {
                Vector3 to = goal - walker.Position;
                float far = new Vector2(to.x, to.z).magnitude;
                if (far < (run ? .14f : .08f)) return;
                float turn = Mathf.DeltaAngle(walker.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                // Near the spot no running past it.
                walker.Step(new Controls { Stick = new Vector2(0f, 1f), Look = new Vector2(turn / .12f, 0f), Shift = run && far > .5f }, dt);
                trail?.Add(house.In(walker.Position));
                Assert.IsTrue(walker.Grounded, $"left the floor at {Where(walker)} on the way to {x} {z}");
                Assert.Less(Math.Abs(walker.Eye.y - eye), 6f * dt + .012f, $"the eye jumps at {Where(walker)}, {1f / dt:F0} steps a second");
                eye = walker.Eye.y;
            }
            Assert.Fail($"never came to {x} {z}, stuck at {Where(walker)}, {1f / dt:F0} steps a second{(run ? ", running" : "")}");
        }

        private string Where(Explorer walker)
        {
            Vector3 p = house.In(walker.Position);
            return $"({p.x:F2} {p.y:F2} {p.z:F2})";
        }

        private void Stands(Explorer walker, float dt, float seconds = .5f)
        {
            for (float t = 0f; t < seconds; t += dt) walker.Step(default, dt);
        }

        private float Height(Explorer walker) => house.In(walker.Position).y;

        [Test]
        public void UpTheStairsAllOverTheLoftAndDownAgain()
        {
            foreach (string[] stage in Stages)
            {
                built.Clear();
                Grow(stage);
                foreach (float rate in Rates)
                    foreach (bool run in new[] { false, true })
                    {
                        float dt = 1f / rate;
                        Explorer walker = Walker(3.5f, .6f, .45f, 270f);
                        var up = new List<Vector3>();
                        Go(walker, .8f, .45f, dt, run, up);
                        Assert.AreEqual(2.9f, Height(walker), .01f, "not up the stairs: " + Where(walker));
                        for (int i = 1; i < up.Count; i++) Assert.GreaterOrEqual(up[i].y, up[i - 1].y - .001f, "down on the way up");
                        // All over, along the rail and the back wall.
                        foreach ((float x, float z) in new[] { (.8f, -.45f), (-1.2f, -.4f), (-1.2f, -2.45f), (0f, -2.45f), (0f, -1.4f), (1.2f, -1.4f), (1.2f, -.4f), (.8f, -.45f) })
                        {
                            Go(walker, x, z, dt, run);
                            Assert.AreEqual(2.9f, Height(walker), .01f, "not on the loft: " + Where(walker));
                        }
                        Go(walker, .8f, .45f, dt, run);
                        Go(walker, 3.55f, .45f, dt, false);
                        Stands(walker, dt);
                        Assert.AreEqual(.6f, Height(walker), .01f, "not down again: " + Where(walker));
                        Assert.AreEqual(walker.Position.y + Explorer.EyeHeight, walker.Eye.y, .02f, "the eye stayed behind");
                    }
            }
        }

        /// <summary>Stands for a log outside the wall that lies askew: it covers the ground, nothing more.</summary>
        private sealed class Askew : Building
        {
            public override float Yaw => 75f;
            public override bool Indoors(Vector3 feet) => false;
            public override bool Covers(Vector3 at) => true;
        }

        [Test]
        public void AlongTheEavesOneSlidesWithTheHeadUnderTheRafters()
        {
            foreach (float rate in Rates)
                foreach (float side in new[] { 1f, -1f })
                    foreach (bool askew in new[] { false, true })
                    {
                        // Upstairs, walking into the low wall at a slant.
                        Explorer walker = Walker(side * .9f, 2.9f, -.5f, side * 90f + side * 45f);
                        if (askew) walker.Add(new Askew());
                        for (float t = 0f; t < 1f; t += 1f / rate) walker.Step(new Controls { Stick = new Vector2(0f, 1f) }, 1f / rate);
                        Vector3 p = house.In(walker.Position), eye = house.In(walker.Eye);
                        Assert.Less(p.z, -1.4f, "stopped instead of sliding: " + Where(walker));
                        Assert.Greater(Math.Abs(p.x), 1.15f, "never came to the wall: " + Where(walker));
                        Assert.LessOrEqual(eye.y, 4.95f - .3f * Math.Abs(p.x) - .19f, "the head is in the roof: " + Where(walker));
                    }
        }

        [Test]
        public void IntoTheBedroomAndBack()
        {
            foreach (string[] stage in Stages)
            {
                if (stage.Length == 0) continue;
                built.Clear();
                Grow(stage);
                foreach (float rate in Rates)
                {
                    Explorer walker = Walker(0f, 2.9f, -1.4f, 180f);
                    foreach (float z in new[] { -2.5f, -3.6f, -4.1f, -2.5f, -1.4f })
                    {
                        Go(walker, 0f, z, 1f / rate, false);
                        Assert.AreEqual(2.9f, Height(walker), .01f, stage[0] + ": " + Where(walker));
                    }
                }
            }
        }

        [Test]
        public void ARoomBuiltWhileOneStandsUpstairsLeavesOneUpstairs()
        {
            Explorer walker = Walker(0f, 2.9f, -2.4f, 180f);
            Stands(walker, 1f / 60f);
            Grow("bedroom_1");
            Stands(walker, 1f / 60f);
            Assert.AreEqual(2.9f, Height(walker), .01f);
            Go(walker, 0f, -4f, 1f / 60f, false);
            Assert.AreEqual(2.9f, Height(walker), .01f);
        }

        [Test]
        public void AJumpUpstairsLandsUpstairsAndDownstairsStaysUnderTheLoft()
        {
            foreach (float rate in Rates)
                foreach ((float x, float y, float z) in new[] { (0f, 2.9f, -1.4f), (-1.1f, 2.9f, -.4f), (1f, 2.9f, -.6f), (1.2f, .6f, -1.4f) })
                    for (int way = 0; way < 8; way++)
                    {
                        float dt = 1f / rate;
                        Assert.IsFalse(house.Blocked(At(x, y, z), .3f, false), $"no place to start at {x} {y} {z}");
                        Explorer walker = Walker(x, y, z, way * 45f);
                        Stands(walker, dt, .2f);
                        float highest = 0f;
                        for (float t = 0f; t < 1.5f; t += dt)
                        {
                            walker.Step(new Controls { Stick = new Vector2(0f, t < 1f ? 1f : 0f), Space = t < .1f, SpacePressed = t == 0f }, dt);
                            highest = Math.Max(highest, Height(walker));
                        }
                        string what = $"jump from {x} {y} {z}, way {way * 45}, {rate:F0}: now {Where(walker)}";
                        Assert.IsTrue(walker.Grounded, what);
                        Assert.IsFalse(house.Blocked(walker.Position, .22f, false), "stuck after a " + what);
                        if (y > 1f) Assert.AreEqual(2.9f, Height(walker), .01f, what);
                        else
                        {
                            Assert.Less(highest, 2.9f - Explorer.EyeHeight + .5f, "through the loft: " + what);
                            Assert.AreEqual(.6f, Height(walker), .01f, what);
                        }
                    }
        }

        [Test]
        public void AGameSavedUpstairsComesBackUpstairs()
        {
            foreach ((float x, float y, float z) in new[] { (0f, 2.9f, -1.4f), (.8f, 2.9f, .4f), (2.08f, 1.98f, .45f), (0f, 2.9f, -4f) })
            {
                built.Clear();
                Grow("bedroom_1");
                Explorer before = Walker(x, y, z);
                Stands(before, 1f / 60f);
                Departure left = before.Leaving;
                // As the game does it: the walker first, the cabin after.
                var walker = new Explorer(world, left) { Earthbound = true };
                walker.Add(house);
                walker.Back(left);
                walker.Solids = p => p;
                Stands(walker, 1f / 60f);
                Assert.AreEqual(y, Height(walker), .01f, Where(walker));
                Assert.That((walker.Position - before.Position).magnitude, Is.LessThan(.05f), Where(walker));
            }
        }

        [Test]
        public void OutOfABedUpstairsOneStandsUpstairs()
        {
            Explorer walker = Walker(-1.2f, 2.9f, -1.7f, 270f);
            walker.SitAt(At(-2.1f, 3.68f, -1.3f), house.Yaw, 12f, bed: true);
            Stands(walker, 1f / 60f, 2f);
            Assert.IsTrue(walker.Abed);
            for (int i = 0; i < 20; i++) walker.Step(new Controls { Stick = new Vector2(0f, -1f) }, 1f / 60f);
            Assert.IsFalse(walker.Seated);
            Assert.AreEqual(2.9f, Height(walker), .01f, Where(walker));
        }

        [Test]
        public void OutToTheEndOfThePierAndBack()
        {
            Grow("pier_1", "pier_2", "pier_3");
            foreach (float rate in Rates)
            {
                Explorer walker = Walker(0f, .56f, 5f);
                // The lake's bed under it.
                walker.Land = (x, z) => house.At.y - 1f;
                foreach (float z in new[] { 8f, 13f, 5f })
                {
                    Go(walker, 0f, z, 1f / rate, true);
                    Assert.AreEqual(.56f, Height(walker), .01f, Where(walker));
                }
            }
        }

        [Test]
        public void OverTheBridgeUpAndDownWithoutAJolt()
        {
            var bridge = new PlanBuilding(house.At, house.Yaw);
            bridge.Set("bridge", Plan.Read(File.ReadAllText(Models + "PlanBridgeSmall.json")));
            foreach (float rate in Rates)
                foreach (bool run in new[] { false, true })
                {
                    var walker = new Explorer(world, new Vector3(40f, 0f, 40f), 0f) { Earthbound = true, Solids = p => p, Land = (x, z) => house.At.y };
                    walker.Add(bridge);
                    walker.Put(At(0f, 0f, -5f), house.Yaw, 0f, false);
                    Go(walker, 0f, 0f, 1f / rate, run);
                    Assert.AreEqual(1.297f, Height(walker), .01f, Where(walker));
                    Go(walker, 0f, 5f, 1f / rate, run);
                    Assert.AreEqual(0f, Height(walker), .01f, Where(walker));
                }
        }

        /// <summary>The painter's small cabin is another one; the adventure's land has none to stand in the way.</summary>
        [Test]
        public void TheAdventuresLandHasNoCabinOfThePainter()
        {
            foreach (int seed in new[] { 3, 77 }) Assert.IsEmpty(AdventureMaker.Whole(seed).Cabins);
        }

        [Test]
        public void NothingOfThePaintersPowersInAStoryAndAllOfItOutside()
        {
            var stays = new[] { Power.Walk, Power.Jump, Power.Use, Power.ReadMap, Power.NamePlaces, Power.Photo, Power.Sound, Power.Sketchbook };
            foreach (Power power in (Power[])Enum.GetValues(typeof(Power)))
            {
                Assert.AreEqual(Array.IndexOf(stays, power) >= 0, Powers.Allowed(power, true), "in a story: " + power);
                Assert.IsTrue(Powers.Allowed(power, false), "the painter's own: " + power);
            }
            string story = Powers.WalkingHelp(true, null, "M map  ·  ", "N", "  ·  P photo");
            foreach (string word in new[] { "flies", "high", "Tab", "T time", "season", "keeps" })
                StringAssert.DoesNotContain(word, story);
            foreach (string word in new[] { "jump", "M map", "mute", "P photo" }) StringAssert.Contains(word, story);
            string own = Powers.WalkingHelp(false, null, "M map  ·  ", "N", "");
            foreach (string word in new[] { "flies", "high", "Tab paints", "T time", "O season" }) StringAssert.Contains(word, own);

            // The walker itself: F, a second Space, Shift+Space and a flight kept from before.
            foreach (float rate in Rates)
            {
                float dt = 1f / rate;
                Explorer walker = Walker(0f, 2.9f, -1.4f);
                walker.Put(At(0f, 2.9f, -1.4f), house.Yaw, 0f, true);
                Stands(walker, dt, 1f);
                Assert.IsFalse(walker.Flying);
                Assert.AreEqual(2.9f, Height(walker), .01f, Where(walker));
                for (float t = 0f; t < 2f; t += dt)
                {
                    bool press = t % .4f < dt;
                    walker.Step(new Controls { Fly = press, Space = t % .4f < .2f, SpacePressed = press, Shift = true }, dt);
                    Assert.IsFalse(walker.Flying);
                    Assert.Less(Height(walker), 2.9f + .9f, "a high jump");
                }
            }
        }

        /// <summary>
        /// Every stage, from places all over the house, walking, running and jumping every way: nobody is ever
        /// inside something, under a floor, high in the air or lifted up without a stair.
        /// </summary>
        [Test]
        public void FromEverywhereEveryWayNobodyFallsThroughOrGetsStuck()
        {
            var wrong = new List<string>();
            foreach (string[] stage in Stages)
            {
                built.Clear();
                Grow(stage);
                var from = new List<Vector3>();
                foreach (float y in new[] { .6f, .56f, 2.9f, 1.75f })
                    for (float x = -7.5f; x <= 7.5f; x += 1.1f)
                        for (float z = -6.5f; z <= 13f; z += 1.1f)
                        {
                            Vector3 p = At(x, y, z);
                            if (Math.Abs(house.Support(p.x, p.z, p.y) - p.y) < .01f && !house.Blocked(p, .3f, false)) from.Add(new Vector3(x, y, z));
                        }
                Assert.Greater(from.Count, 40);
                for (int i = 0; i < from.Count && wrong.Count < 12; i++)
                    for (int way = 0; way < 8; way += 1)
                    {
                        float dt = 1f / Rates[(i + way) % 3];
                        bool run = (i + way) % 2 == 0, jump = (i + way) % 4 < 2;
                        Explorer walker = Walker(from[i].x, from[i].y, from[i].z, way * 45f);
                        float base_ = walker.Position.y, last = base_;
                        for (float t = 0f; t < 1.6f; t += dt)
                        {
                            walker.Step(new Controls { Stick = new Vector2(0f, 1f), Shift = run, Space = jump && t % .8f < .1f, SpacePressed = jump && t % .8f < dt }, dt);
                            Vector3 p = walker.Position;
                            float floor = Math.Max(world.Height(p.x, p.z), house.Support(p.x, p.z, p.y));
                            string what = null;
                            if (p.y < floor - .02f) what = "under the floor";
                            else if (walker.Grounded && p.y > floor + .02f && p.y > last + .001f) what = "in the air";
                            else if (walker.Grounded && house.Blocked(p, .21f, false)) what = "inside something";
                            // A jump from a tread, a step up and no more.
                            else if (p.y - last > .45f) what = "lifted";
                            last = p.y;
                            if (what == null) continue;
                            wrong.Add($"{(stage.Length > 0 ? stage[0] : "bare")}: {what} at {Where(walker)}, from {from[i].x:F1} {from[i].y:F2} {from[i].z:F1} way {way * 45} {1f / dt:F0}{(jump ? " jumping" : "")}{(run ? " running" : "")}");
                            break;
                        }
                    }
            }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }
    }
}
