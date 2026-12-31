using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play.Wild;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    public sealed class AnimalsTests
    {
        private const float Step = .05f;

        /// <summary>A lake in the east, woods in the west, a clearing between them, a cabin in the south, a bear in the north.</summary>
        private static WorldData Land()
        {
            var world = new WorldData(5);
            var brush = new Painting(world);
            void Stroke(Tool tool, float radius, float x0, float z0, float x1, float z1)
            {
                brush.Begin(tool, radius, x0, z0);
                for (int i = 1; i <= 20; i++) brush.Extend(x0 + (x1 - x0) * i / 20f, z0 + (z1 - z0) * i / 20f);
                brush.End();
            }
            Stroke(Tool.Water, 16, 80, -60, 80, 60);
            Stroke(Tool.Forest, 14, -60, -60, -60, 60);
            Stroke(Tool.Forest, 14, -40, 60, 30, 60);
            void Spot(PlaceType type, float x, float z, float radius) => world.Spots.Add(new MapPlace { Type = type, X = x, Z = z, Radius = radius });
            Spot(PlaceType.Cabin, 0, -120, 12);
            Spot(PlaceType.Clearing, -10, 0, 14);
            Spot(PlaceType.Lake, 80, 0, 20);
            Spot(PlaceType.BearDen, -10, 110, 6);
            Spot(PlaceType.Ruin, -110, 20, 8);
            return world;
        }

        private static Wilds Make(out Dictionary<string, double> numbers, float hour, params Species[] only)
        {
            numbers = new Dictionary<string, double>();
            var wilds = new Wilds(Land(), new Friendship(numbers), 3) { Hour = hour };
            foreach (Species species in System.Enum.GetValues(typeof(Species)))
                if (only.Length > 0 && !only.Contains(species))
                    wilds.Without.Add(species);
            return wilds;
        }

        private static Walker At(Wilds wilds, float x, float z, float yaw = 0f, float speed = 0f, bool low = false) =>
            new Walker { At = new Vector3(x, wilds.Footing.Height(x, z), z), Yaw = yaw, Speed = speed, Low = low };

        private static void Run(Wilds wilds, float seconds, System.Func<float, Walker> walker, System.Action each = null)
        {
            for (float t = 0; t < seconds; t += Step)
            {
                wilds.Tick(Step, walker(t));
                each?.Invoke();
            }
        }

        [Test]
        public void ClipsArePlayedNearTheSpeedTheyWereMadeFor()
        {
            foreach ((Species species, float[] speeds) in new[]
            {
                (Species.Deer, new[] { .85f, .95f, 2.6f, 6.5f }), (Species.Fox, new[] { .55f, .7f, 1.5f, 2.8f, 5.2f }),
                (Species.Rabbit, new[] { .22f, 1.6f, 2.2f, 3.9f }), (Species.Bear, new[] { .9f, 1.3f, 4.3f, 6f })
            })
                foreach (float speed in speeds)
                {
                    int gait = 0;
                    float rate = 0f;
                    for (int i = 0; i < 4; i++) gait = Nature.Of(species).Gait(speed, gait, out rate);
                    Assert.That(gait, Is.GreaterThan(0));
                    Assert.That(rate, Is.InRange(.55f, 1.85f), $"{species} at {speed}");
                }
        }

        [Test]
        public void ThereAreFewOnlyNearAndNoneWalksThroughThings()
        {
            Wilds wilds = Make(out _, 7f);
            int most = 0, deer = 0;
            Run(wilds, 240f, t => At(wilds, -30f + t * .25f, -40f + Mathf.Sin(t * .05f) * 30f, 60f, 1.5f), () =>
            {
                most = Mathf.Max(most, wilds.Beasts.Count);
                deer = Mathf.Max(deer, wilds.Beasts.Count(b => b.Species == Species.Deer));
                foreach (Beast b in wilds.Beasts)
                {
                    Assert.That(b.Far, Is.LessThanOrEqualTo(Wilds.Reach));
                    if (b.Mood == Mood.Fly || b.Species == Species.Owl) continue;
                    if (b.Species == Species.Duck) Assert.That(wilds.Footing.Wet(b.At.x, b.At.z), "a duck on land");
                    else Assert.That(wilds.Footing.Open(b.At.x, b.At.z, .02f, b.Species == Species.Fox), $"{b.Species} in something at {b.At}, {b.Mood}");
                }
            });
            Assert.That(most, Is.InRange(5, Wilds.Most));
            Assert.That(deer, Is.InRange(3, 5));
        }

        [Test]
        public void AHerdRunsTogetherButACrouchingWalkerComesNear()
        {
            Wilds wilds = Make(out _, 8f, Species.Deer);
            Run(wilds, 20f, t => At(wilds, -10f, -75f));
            Beast[] herd = wilds.Beasts.Where(b => b.Band.Home == new Vector2(-10f, 0f)).ToArray();
            Assert.That(herd.Length, Is.InRange(3, 5));
            // Creeping up to twenty metres, they go on eating.
            Vector2 near = new Vector2(herd.Average(b => b.At.x), herd.Average(b => b.At.z) - 24f);
            Run(wilds, 15f, t => At(wilds, near.x, near.y, 0f, 0f, true), () => Assert.That(herd.All(b => b.Mood != Mood.Flee)));
            // Running at them: all go, and end up far away.
            Run(wilds, 12f, t => At(wilds, near.x, near.y + Mathf.Min(t, 3f) * 5f, 0f, t < 3f ? 5.5f : 0f));
            Assert.That(herd.All(b => b.Far > 30f), string.Join(" ", herd.Select(b => b.Far)));
        }

        /// <summary>
        /// Twenty hours of play on twenty maps: a first hour, within 150 m of the cabin, looking where one goes and
        /// round now and then. A sighting is a bear within 90 m before one's eyes.
        /// </summary>
        [Test]
        public void ABearIsSeenInAnHourOfPlay()
        {
            const float dt = .1f;
            int sightings = 0, hours = 0;
            float closest = 999f, firstNear = 999f, firstFar = 0f, firstSum = 0f;
            for (int seed = 1; seed <= 20; seed++)
            {
                WorldData world = Wildbrush.Adventure.AdventureMaker.Whole(seed * 911);
                var wilds = new Wilds(world, new Friendship(new Dictionary<string, double>()), seed);
                var dice = new System.Random(seed);
                Spots.First(world, PlaceType.Cabin, out MapPlace cabin);
                var home = new Vector2(cabin.X, cabin.Z);
                Vector2 at = home, goal = home;
                float unseen = 999f, pause = 0f, yaw = 0f;
                int own = 0;
                for (float t = 0f; t < 3600f; t += dt)
                {
                    // A day of 40 minutes: 28 light from 6 to 20 o'clock, then 12 dark.
                    float day = (t + 120f) % 2400f;
                    wilds.Hour = day < 1680f ? 6f + day / 120f : (20f + (day - 1680f) / 72f) % 24f;
                    if ((pause -= dt) <= 0f && (goal - at).magnitude < 2f)
                    {
                        pause = 4f + (float)dice.NextDouble() * 12f;
                        float angle = (float)dice.NextDouble() * 6.283f, far = 20f + (float)dice.NextDouble() * 130f;
                        goal = home + new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * far;
                    }
                    float speed = 0f;
                    if (pause <= 0f || (goal - at).magnitude >= 2f && pause < 4f)
                    {
                        Vector2 way = (goal - at).normalized;
                        yaw = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;
                        speed = 2.2f;
                        at += way * speed * dt;
                    }
                    else yaw += 12f * dt;
                    wilds.Tick(dt, new Walker { At = new Vector3(at.x, world.Height(at.x, at.y), at.y), Yaw = yaw, Speed = speed });
                    wilds.News.Clear();
                    unseen += dt;
                    foreach (Beast b in wilds.Beasts)
                    {
                        if (b.Species != Species.Bear || b.Mood == Mood.Sleep || b.Far > 90f) continue;
                        if (Mathf.Abs(Mathf.DeltaAngle(yaw, Mathf.Atan2(b.At.x - at.x, b.At.z - at.y) * Mathf.Rad2Deg)) > 45f) continue;
                        if (own == 0)
                        {
                            firstNear = Mathf.Min(firstNear, b.Far);
                            firstFar = Mathf.Max(firstFar, b.Far);
                            firstSum += b.Far;
                        }
                        if (unseen > 60f) { sightings++; own++; }
                        unseen = 0f;
                        closest = Mathf.Min(closest, b.Far);
                    }
                }
                if (own > 0) hours++;
            }
            TestContext.WriteLine($"bear sightings in 20 hours: {sightings}, hours with one: {hours}, closest: {closest:0} m, first: {firstNear:0} to {firstFar:0}");
            System.IO.File.WriteAllText("/storage/programs/games/bear-sightings-" + (typeof(Den).GetField("Spot") == null ? "before" : "after") + ".txt", $"sightings {sightings}, hours {hours}, closest {closest:0}, first {firstNear:0}..{firstFar:0} mean {firstSum / Mathf.Max(1, hours):0}\n");
            Assert.That(hours, Is.GreaterThanOrEqualTo(17));
        }

        [Test]
        public void AFrameWithoutTimeLeavesTheBearItsSenses()
        {
            Wilds wilds = Make(out _, 12f, Species.Bear);
            Run(wilds, 6f, t => At(wilds, -10f, 60f));
            Beast bear = wilds.Beasts.Single();
            // Two frames at the same moment, the walker where they were: nothing came nearer in no time.
            for (int i = 0; i < 3; i++) wilds.Tick(0f, At(wilds, bear.At.x, bear.At.z - 15f));
            Run(wilds, 1f, t => At(wilds, bear.At.x, bear.At.z - 15f));
            foreach (Den den in wilds.AllDens) Assert.IsFalse(float.IsNaN(den.Closing), "how fast the walker comes is no number any more");
        }

        [Test]
        public void TheBearMindsSlowStepsBackAndComesWhenOneRuns()
        {
            float Meet(System.Func<Wilds, float, Vector2, Walker> walker, bool food, out List<string> news)
            {
                Wilds wilds = Make(out _, 12f, Species.Bear);
                Run(wilds, 6f, t => At(wilds, -10f, 60f));
                Beast bear = wilds.Beasts.Single();
                Vector2 from = new Vector2(bear.At.x, bear.At.z - 15f);
                if (food) wilds.Foods.Add(new Food { Item = "fish_perch", At = new Vector3(bear.At.x, bear.At.y, bear.At.z - 7f) });
                var heard = new List<string>();
                float least = 99f;
                Run(wilds, 30f, t => walker(wilds, t, from), () =>
                {
                    heard.AddRange(wilds.News.Select(n => n.what));
                    wilds.News.Clear();
                    least = Mathf.Min(least, bear.Far);
                });
                news = heard;
                return least;
            }
            Meet((w, t, from) => At(w, from.x, from.y - t * 1.5f, 0f, 1.5f), false, out List<string> slow);
            Assert.That(slow, Does.Contain("growl"));
            Assert.That(slow, Does.Not.Contain("came"));
            // Running about before it brings it.
            float least = Meet((w, t, from) => At(w, from.x + Mathf.Sin(t * 2f) * 2.7f, from.y, 0f, 5.5f), false, out List<string> ran);
            Assert.That(ran, Does.Contain("came").And.Contain("reached"));
            Assert.That(least, Is.LessThan(2.5f));
            Meet((w, t, from) => At(w, from.x + Mathf.Sin(t * 2f) * 2.7f, from.y, 0f, 5.5f), true, out List<string> fed);
            Assert.That(fed, Does.Contain("ate"));
            Assert.That(fed, Does.Not.Contain("reached"));
        }

        [Test]
        public void TheFoxTakesDaysToBecomeAFriend()
        {
            var numbers = new Dictionary<string, double>();
            var fox = new Friendship(numbers);
            fox.Saw();
            int follows = 0, friend = 0;
            for (int day = 1; day <= 20; day++)
            {
                fox.Day(day);
                double before = fox.Trust;
                for (int i = 0; i < 9; i++) fox.Fed();
                fox.Quiet();
                if (fox.AtHome) fox.Led();
                Assert.That(fox.Trust - before, Is.LessThan(.25));
                if (follows == 0 && fox.WillFollow) follows = day;
                if (friend == 0 && fox.Close) friend = day;
            }
            Assert.That(follows, Is.InRange(3, 5));
            Assert.That(friend, Is.InRange(5, 10));
            // Trust once won stays, and gifts come on some mornings, once each.
            for (int day = 21; day < 60; day++)
            {
                fox.Day(day);
                fox.Scared();
                fox.Scared();
                Assert.That(fox.Close);
            }
            int gifts = Enumerable.Range(60, 9).Count(day => fox.Gift(day) != null && fox.Gift(day) == null);
            Assert.That(gifts, Is.EqualTo(3));
            Assert.That(fox.Keeps(true), Is.LessThan(2f));
        }

        [Test]
        public void TheFoxIsFirstAPairOfEyesAndThenComesForFood()
        {
            Wilds wilds = Make(out Dictionary<string, double> numbers, 19f, Species.Fox);
            // One looks round slowly; the eyes are there in the first minutes of dusk.
            Run(wilds, 90f, t => At(wilds, -30f, 0f, wilds.Fox != null ? Mathf.Atan2(wilds.Fox.At.x + 30f, wilds.Fox.At.z) * Mathf.Rad2Deg : -90f));
            Assert.That(wilds.Friends.Known);
            float before = (float)wilds.Friends.Trust;
            var food = new Food { Item = "berry_red", At = new Vector3(-26f, wilds.Footing.Height(-26f, 0f), 0f) };
            wilds.Foods.Add(food);
            // Sitting right beside it, a stranger fox does not dare; from twelve metres off, crouching, it does.
            Run(wilds, 200f, t => At(wilds, -15f, 2f, -90f, 0f, true));
            Assert.That(food.Left, Is.EqualTo(0f));
            Assert.That(food.Eaten);
            Assert.That(wilds.Friends.Trust, Is.GreaterThan(before + .09f));
        }

        [Test]
        public void TheFoxLeadsToAPlaceNotSeenYet()
        {
            Wilds wilds = Make(out Dictionary<string, double> numbers, 12f, Species.Fox);
            numbers["fox"] = .85;
            var me = new Vector2(-20f, -20f);
            bool led = false;
            Run(wilds, 420f, t =>
            {
                float speed = 0f;
                if (wilds.Leads.HasValue && wilds.Fox != null)
                {
                    led = true;
                    Vector2 to = new Vector2(wilds.Fox.At.x, wilds.Fox.At.z) - me;
                    if (to.magnitude > 3f)
                    {
                        speed = 2.8f;
                        me += to.normalized * (speed * Step);
                    }
                }
                return At(wilds, me.x, me.y, 0f, speed);
            });
            Assert.That(led);
            Assert.That(wilds.Arrived.Type, Is.EqualTo(PlaceType.Ruin));
            Assert.That(wilds.Friends.LedToday);
        }

        [Test]
        public void BirdsFlyWhenOneRunsAndTheOwlIsHeardAtNight()
        {
            Wilds day = Make(out _, 12f, Species.Duck, Species.Songbird);
            Run(day, 60f, t => At(day, 50f, 0f, -90f));
            Assert.That(day.Beasts.Any(b => b.Species == Species.Songbird));
            Beast duck = day.Beasts.First(b => b.Species == Species.Duck);
            Assert.That(duck.Mood, Is.Not.EqualTo(Mood.Fly));
            Run(day, 3f, t => At(day, duck.Far > 14f ? duck.At.x - 12f : 50f, duck.At.z, 90f, 5.5f));
            Assert.That(duck.Mood, Is.EqualTo(Mood.Fly));
            Run(day, 40f, t => At(day, 50f, 0f, 90f));
            Assert.That(duck.Mood, Is.Not.EqualTo(Mood.Fly));
            Assert.That(day.Footing.Wet(duck.At.x, duck.At.z) || duck.Gone);

            Wilds night = Make(out _, 23f, Species.Owl);
            int hoots = 0;
            Run(night, 90f, t => At(night, -45f, 0f), () =>
            {
                hoots += night.News.Count(n => n.what == "hoot");
                night.News.Clear();
            });
            Assert.That(hoots, Is.GreaterThan(2));
        }
    }
}
