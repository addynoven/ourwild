#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The scenes with friends for <c>-adfilm</c>, in an adventure made from the seed. Places are chosen so that
    /// nothing stands in front of the camera; another seed gives another take.
    /// </summary>
    public sealed class AdFriends
    {
        /// <summary>Seconds a scene stands before it is recorded, so that nobody jumps into place.</summary>
        private const float Settled = 2.5f;

        private readonly AdDirector director;
        private readonly StudioScreen studio;
        private readonly Kit kit;
        private readonly string folder;
        private readonly int seed;
        private AdventurePlay play;
        private AdCast cast;
        private System.Random dice;
        private readonly List<Plant> plants = new List<Plant>();
        private readonly List<Vector2> trunks = new List<Vector2>();

        private AdFriends(AdDirector director, StudioScreen studio, Kit kit, string folder, int seed)
        {
            this.director = director;
            this.studio = studio;
            this.kit = kit;
            this.folder = folder;
            this.seed = seed;
        }

        public static AdFriends Add(AdDirector director, StudioScreen studio, Kit kit, string folder, int seed)
        {
            var friends = new AdFriends(director, studio, kit, folder, seed);
            director.Add(AdRules.WalkHome, () => friends.With(friends.WalkHome));
            director.Add(AdRules.Campfire, () => friends.With(friends.Campfire));
            director.Add(AdRules.BoatCarry, () => friends.With(friends.BoatCarry));
            director.Add(AdRules.BoatRow, () => friends.With(friends.BoatRow));
            director.Add(AdRules.Drive, () => friends.With(friends.Drive));
            director.Add(AdRules.Chop, () => friends.With(friends.Chop));
            director.Add(AdRules.Lanterns, () => friends.With(friends.Lanterns));
            return friends;
        }

        /// <summary>The season the scenes are played in.</summary>
        public Season Season = Season.Summer;

        /// <summary>The feet of the friends who are in the scene now.</summary>
        public void Stood(List<Vector3> feet)
        {
            feet.Clear();
            if (cast == null) return;
            for (int slot = 1; slot <= AdCast.Friends; slot++)
                if (cast.Stands[slot].y > -400f) feet.Add(cast.Stands[slot]);
        }

        private WorldData World => play.World;
        private float Water => WorldData.WaterLevel;
        private float Height(float x, float z) => World.Height(x, z);
        private Vector3 Ground(float x, float z) => new Vector3(x, World.Height(x, z), z);
        private Vector3 Ground(Vector3 at) => Ground(at.x, at.z);
        private static Vector3 Way(float yaw) => Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        private static float Facing(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
        private float Roll(float from, float to) => from + (to - from) * (float)dice.NextDouble();

        // ---- the adventure, once ----

        private IEnumerator With(Func<IEnumerator> scene)
        {
            if (play == null)
            {
                WorldData world = AdventureMaker.Whole(seed);
                world.Season = Season;
                world.Hour = 7f;
                world.Stopped = true;
                studio.Quiet = true;
                // No keyboard is listened to: the walker is only moved by the scenes.
                studio.Drive = default(Controls);
                play = AdventurePlay.New(studio, kit, world, AdventureMaker.Code(seed), 1, System.IO.Path.Combine(folder, "adventure.wild"));
                for (float until = Time.time + 60f; (studio.Walker == null || studio.Moving || studio.Settling) && Time.time < until;) yield return null;
                if (studio.Walker == null) yield return AdDirector.Failed("the adventure did not begin");
                cast = new AdCast(play, folder, AdventureMaker.Code(seed));
            }
            // No body of one's own, nothing in the hand, everybody else out of the way.
            WalkerBody body = play.Root.GetComponentInChildren<WalkerBody>(true);
            if (body != null) body.gameObject.SetActive(false);
            play.Get<IHands>()?.Hold(null);
            dice = new System.Random(unchecked(seed * 131 + scene.Method.Name.Length * 977 + scene.Method.Name[0]));
            for (int slot = 1; slot <= AdCast.Friends; slot++)
            {
                cast.Does(slot, SharedDeed.None);
                cast.Away(slot);
            }
            WeatherPart.Forced = null;
            yield return scene();
        }

        private void Hour(float hour)
        {
            World.Hour = hour;
            World.Stopped = true;
        }

        /// <summary>The camera, and the walker carried along, so that land, light and sound are of that place.</summary>
        private void Camera(Vector3 eye, Vector3 at, float lens = 45f)
        {
            Vector3 to = at - eye;
            studio.Walker.Put(eye - Vector3.up * Explorer.EyeHeight, Facing(eye, at),
                -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, true);
            studio.Drive = default(Controls);
            director.Aim(eye, at, lens);
        }

        /// <summary>
        /// Stand still at the start until the land is built, play the scene's first moment, then roll it.
        /// <paramref name="frame"/> gets the seconds, below 0 before recording.
        /// </summary>
        private IEnumerator Play(string name, float seconds, Action<float> frame)
        {
            seconds = AdRules.Seconds(seconds);
            float t = -Settled;
            frame(t);
            studio.View.Finish(director.Eye.Value, play.Camera, true);
            studio.View.Light(studio.Walker.Position);
            for (float until = Time.realtimeSinceStartup + 30f; studio.View.Waiting > 0 && Time.realtimeSinceStartup < until;)
            {
                frame(t);
                cast.Step(Time.deltaTime);
                yield return null;
            }
            for (; t < 0f; t += Time.deltaTime)
            {
                frame(t);
                cast.Step(Time.deltaTime);
                yield return null;
            }
            director.Roll(name);
            for (t = 0f; director.Clip < seconds; t += Time.deltaTime)
            {
                // Under a page the parts stand still, and the friends with them.
                if (studio.PageOpen) yield return AdDirector.Failed("a page opened over the scene");
                frame(t);
                cast.Step(Time.deltaTime);
                yield return null;
            }
        }

        // ---- where nothing is in the way ----

        private void Trunks(Vector3 about, float reach)
        {
            plants.Clear();
            trunks.Clear();
            Scatter.Trees(World, about.x - reach, about.z - reach, reach * 2f, plants);
            foreach (Plant tree in plants)
                if (!World.Felled.Contains(tree.Id))
                    trunks.Add(new Vector2(tree.X, tree.Z));
        }

        private readonly List<Bounds> blocks = new List<Bounds>();

        /// <summary>What stands about besides trees and houses: tents, tables, piles. The car itself is not meant.</summary>
        private void Blocks(Vector3 about, float reach, Vector3 notHere)
        {
            blocks.Clear();
            foreach (Renderer one in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                Bounds box = one.bounds;
                float wide = Mathf.Max(box.size.x, box.size.z);
                if (!one.enabled || box.size.y < .6f || wide < .8f || wide > 14f || box.SqrDistance(about) > reach * reach) continue;
                if (one is ParticleSystemRenderer || box.SqrDistance(notHere + Vector3.up) < 1f) continue;
                blocks.Add(box);
            }
        }

        private bool Past(Vector3 eye, Vector3 seen)
        {
            Vector3 to = seen + Vector3.up - eye;
            var ray = new Ray(eye, to);
            foreach (Bounds box in blocks)
                if (box.SqrDistance(eye) < 2.25f || box.IntersectRay(ray, out float far) && far < to.magnitude) return false;
            return true;
        }

        private bool Dry(Vector3 at) => Height(at.x, at.z) > Water + .15f;

        private bool Built(Vector3 at, float near)
        {
            foreach (Cabin cabin in World.Cabins)
                if (new Vector2(cabin.X - at.x, cabin.Z - at.z).magnitude < near) return true;
            return false;
        }

        /// <summary>Feet may be here: dry, no trunk, not too steep.</summary>
        private bool Footing(Vector3 at)
        {
            if (!Dry(at) || Mathf.Abs(Height(at.x + 1f, at.z) - Height(at.x - 1f, at.z)) > 1.2f
                || Mathf.Abs(Height(at.x, at.z + 1f) - Height(at.x, at.z - 1f)) > 1.2f) return false;
            foreach (Vector2 trunk in trunks)
                if (Vector2.Distance(trunk, new Vector2(at.x, at.z)) < 1f) return false;
            return true;
        }

        /// <summary>The camera stands free of ground, trees and houses and sees each of these.</summary>
        private bool Clear(Vector3 eye, params Vector3[] seen)
        {
            if (eye.y < Mathf.Max(Height(eye.x, eye.z), Water) + .8f || Built(eye, 6f)) return false;
            foreach (Vector2 trunk in trunks)
                if (Vector2.Distance(trunk, new Vector2(eye.x, eye.z)) < 2.2f) return false;
            foreach (Vector3 one in seen)
            {
                if (!AdRules.Sees(eye, one, trunks, .9f)) return false;
                for (int i = 1; i < 10; i++)
                {
                    Vector3 on = Vector3.Lerp(eye, one + Vector3.up, i / 10f);
                    if (Height(on.x, on.z) > on.y) return false;
                }
            }
            return true;
        }

        private (Vector3 at, float yaw) Home()
        {
            ICabin cabin = play.Get<ICabin>();
            if (cabin != null) return (cabin.At, cabin.Yaw);
            if (!Spots.First(World, PlaceType.Cabin, out MapPlace place)) throw new InvalidOperationException("no cabin on this map");
            return (Ground(place.X, place.Z), place.Yaw);
        }

        // ---- 1: out of the mist, home ----

        private IEnumerator WalkHome()
        {
            WeatherPart.Forced = "mist";
            Hour(6.4f);
            (Vector3 home, _) = Home();
            const float speed = 1.35f, long_ = 5.5f;
            Trunks(home, 40f);
            float start = Roll(0f, 360f);
            for (int i = 0; i < 72; i++)
            {
                Vector3 out_ = Way(start + i * 10f), right = Vector3.Cross(Vector3.up, out_);
                float side = i % 2 == 0 ? 1f : -1f;
                Vector3 from = Ground(home + out_ * 22f), end = Ground(home + out_ * 10f);
                bool open = true;
                for (int k = 0; k <= 8 && open; k++)
                foreach (float lane in new[] { -1.3f, 0f, 1.3f })
                    open &= Footing(Ground(Vector3.Lerp(from, end, k / 8f) + right * lane));
                Vector3 middle = Vector3.Lerp(from, end, .5f);
                // A little behind them and to the side: their faces half seen, the lit cabin beyond.
                Vector3 eye = Ground(middle + right * (side * 7f) + out_ * 3f) + Vector3.up * 1.7f;
                Vector3 look = Ground(middle - out_ * 2.5f) + Vector3.up * 1.1f;
                if (!open || !Clear(eye, from, middle, end, Ground(home + out_ * 3f))) continue;
                bool waved = false;
                float yaw = Facing(from, end);
                yield return Play(AdRules.WalkHome, long_, t =>
                {
                    float gone = speed * (t + Settled);
                    for (int slot = 1; slot <= 3; slot++)
                    {
                        Vector3 at = Ground(from - out_ * (gone - (slot == 2 ? 1f : 0f)) + right * ((slot - 2) * 1.3f));
                        cast.Pose(slot, at, yaw);
                    }
                    if (!waved && t > 2.2f)
                    {
                        waved = true;
                        cast.Does(side > 0f ? 3 : 1, SharedDeed.Wave);
                    }
                    Camera(Vector3.Lerp(eye, eye - out_ * 2f, AdRules.Ease(t / long_)), look);
                });
                yield break;
            }
            yield return AdDirector.Failed("no open way to the cabin");
        }

        // ---- 2: round the fire ----

        private IEnumerator Campfire()
        {
            Hour(19.5f);
            Craft craft = play.Get<Craft>();
            (Vector3 home, _) = Home();
            if (craft == null || !(craft.Stoke(home) is Vector3 fire)) { yield return AdDirector.Failed("no campfire"); yield break; }
            Trunks(fire, 14f);
            float[] round = { 0f, 100f, 200f };
            float start = Roll(0f, 360f);
            for (int i = 0; i < 36; i++)
            {
                // The camera looks through the widest gap between those who sit.
                float turn = start + i * 10f, gap = turn + 280f;
                Vector3 eye = Ground(fire + Way(gap) * 5.2f) + Vector3.up * 1.8f;
                var seats = new Vector3[3];
                bool free = true;
                for (int k = 0; k < 3; k++)
                {
                    seats[k] = Ground(fire + Way(turn + round[k]) * 1.7f);
                    free &= Footing(seats[k]);
                }
                if (!free || !AdRules.Spaced(seats) || !Clear(eye, seats[0], seats[1], seats[2], fire)) continue;
                Model stool = Models.Get("CabinStool");
                if (stool == null) { yield return AdDirector.Failed("no stool to sit on"); yield break; }
                foreach (Vector3 seat in seats) play.Props.Add(stool, seat, Facing(seat, fire), 1f, 60f);
                bool told = false;
                yield return Play(AdRules.Campfire, 5.5f, t =>
                {
                    for (int slot = 1; slot <= 3; slot++)
                    {
                        Vector3 seat = seats[slot - 1];
                        float facing = Facing(seat, fire);
                        bool drinks = slot == 1 && t > .8f && t < 3.8f, stokes = slot == 3 && t > 1.8f && t < 3.6f;
                        if (stokes)
                        {
                            // Up from the stool, a step to the fire, and back down on it.
                            cast.Pose(slot, Ground(Vector3.Lerp(seat, fire, .38f)), facing, TogetherFlags.None, "", "stoke");
                            if (!told && t > 2.6f)
                            {
                                told = true;
                                craft.Stoke(fire);
                                cast.Told(slot, "stoked", fire);
                            }
                        }
                        else cast.Pose(slot, seat, facing, TogetherFlags.Sitting, slot == 1 ? "mug" : "", drinks ? "drink" : "");
                    }
                    Camera(Ground(fire + Way(gap + 14f * AdRules.Ease(t / 5.5f)) * 5.2f) + Vector3.up * 1.8f, fire + Vector3.up * .7f);
                });
                yield break;
            }
            yield return AdDirector.Failed("no open ground round the fire");
        }

        // ---- 3: the boat ----

        /// <summary>A boat on the water, the shore nearest to it, and the way from the boat to that shore.</summary>
        private bool Boat(out int boat, out Vector3 shore, out Vector3 inland)
        {
            boat = -1;
            shore = inland = default;
            for (int i = 0; i < World.Things.Count && boat < 0; i++)
            {
                Thing t = World.Things[i];
                if (t.Kind != ThingKind.Boat) continue;
                Trunks(new Vector3(t.X, 0f, t.Z), 30f);
                float start = Roll(0f, 360f);
                for (int k = 0; k < 36 && boat < 0; k++)
                {
                    Vector3 way = Way(start + k * 10f);
                    for (float far = 1f; far <= 12f; far += .5f)
                    {
                        var at = new Vector3(t.X + way.x * far, 0f, t.Z + way.z * far);
                        if (!Dry(at)) continue;
                        if (!Footing(Ground(at)) || !Footing(Ground(at + way * 4f)) || !Footing(Ground(at + way * 7f))) break;
                        boat = i;
                        shore = Ground(at);
                        inland = way;
                        break;
                    }
                }
            }
            return boat >= 0;
        }

        private IEnumerator BoatCarry()
        {
            Hour(18.6f);
            if (!Boat(out int boat, out Vector3 shore, out Vector3 inland)) { yield return AdDirector.Failed("no boat with a way to carry it"); yield break; }
            Thing was = World.Things[boat];
            Vector3 right = Vector3.Cross(Vector3.up, inland), from = shore + inland * 7f, eye = default;
            Trunks(shore, 25f);
            bool found = false;
            foreach (float side in new[] { 7f, -7f, 10f, -10f })
            {
                eye = Ground(shore + inland * 2.5f + right * side) + Vector3.up * 1.8f;
                eye.y = Mathf.Max(eye.y, Water + 1.8f);
                found = Clear(eye, Ground(from), Ground(shore + inland * 3f), shore);
                if (found) break;
            }
            if (!found) { yield return AdDirector.Failed("no free view of the carrying"); yield break; }
            const float length = 5f, speed = .95f, half = 1.9f;
            float yaw = Facing(from, shore);
            // Laid where they lift it.
            Thing start = was;
            start.X = from.x;
            start.Z = from.z;
            start.Yaw = yaw;
            World.Things[boat] = start;
            yield return Play(AdRules.BoatCarry, length, t =>
            {
                Vector3 middle = from - inland * (speed * Mathf.Max(0f, t + .8f));
                for (int slot = 1; slot <= 2; slot++)
                {
                    cast.Does(slot, SharedDeed.Boat, boat);
                    cast.Pose(slot, Ground(middle - inland * (slot == 1 ? half : -half)), yaw);
                }
                Camera(eye, Ground(middle) + Vector3.up * .8f);
            });
            World.Things[boat] = was;
        }

        private IEnumerator BoatRow()
        {
            Hour(19.1f);
            int boat = -1;
            for (int i = 0; i < World.Things.Count && boat < 0; i++)
                if (World.Things[i].Kind == ThingKind.Boat) boat = i;
            if (boat < 0) { yield return AdDirector.Failed("no boat"); yield break; }
            Thing was = World.Things[boat];
            bool Open(Vector3 p) => Height(p.x, p.z) < Water - .5f;
            var middle = new Vector3(was.X, Water, was.Z);
            float start = Roll(0f, 360f);
            for (float far = 0f; far <= 40f; far += 4f)
            for (int i = 0; i < 24; i++)
            {
                // The sun sets in the west: they row across its light.
                float yaw = start + i * 15f;
                Vector3 ahead = Way(yaw), from = middle + Way(yaw + 90f) * far;
                bool room = true;
                for (float d = -6f; d <= 10f && room; d += 2f) room = Open(from + ahead * d);
                Vector3 eye = from + ahead * 4f + Vector3.Cross(Vector3.up, ahead) * 8f + Vector3.up * 1.6f;
                if (!room || !Open(eye)) continue;
                Trunks(from, 20f);
                if (!Clear(eye, from, from + ahead * 7f)) continue;
                // The boat of the land lies elsewhere meanwhile: the one seen is the rower's own.
                Thing hidden = was;
                hidden.X = was.X + 600f;
                World.Things[boat] = hidden;
                yield return Play(AdRules.BoatRow, 5f, t =>
                {
                    Vector3 at = from + ahead * (1.2f * (t + Settled) - 3f);
                    at.y = Water + .07f;
                    cast.Pose(1, at, yaw, TogetherFlags.Boat);
                    cast.Pose(2, at + ahead * .55f - Vector3.up * .2f, yaw + 180f, TogetherFlags.Sitting);
                    Camera(eye, at + Vector3.up * .6f, 40f);
                });
                World.Things[boat] = was;
                yield break;
            }
            yield return AdDirector.Failed("no open water to row on");
        }

        // ---- 4: the old 4x4 ----

        private IEnumerator Drive()
        {
            Hour(16.5f);
            play.State.Numbers["car.mended"] = CarRepair.Steps;
            for (float until = Time.time + 30f; !play.State.Numbers.ContainsKey("car.x") && Time.time < until;) yield return null;
            if (!play.State.Numbers.ContainsKey("car.x")) { yield return AdDirector.Failed("no car on this map"); yield break; }
            var land = new CarLand(play);
            var began = new CarState
            {
                X = (float)play.State.Number("car.x"), Z = (float)play.State.Number("car.z"), Yaw = (float)play.State.Number("car.yaw")
            };
            const float length = 5.5f, step = 1f / 30f;
            int before = Mathf.RoundToInt(Settled / step), frames = before + Mathf.RoundToInt(length / step) + 30;
            var way = new List<CarState>();
            var eye = Vector3.zero;
            bool found = false;
            Trunks(new Vector3(began.X, 0f, began.Z), 70f);
            Blocks(Ground(began.X, began.Z), 40f, Ground(began.X, began.Z));
            bool Free(CarState car)
            {
                Vector3 at = Ground(car.X, car.Z) + Vector3.up;
                foreach (Bounds box in blocks)
                    if (box.SqrDistance(at) < 2.5f) return false;
                return true;
            }
            // Each way of the wheel for the first seconds, then straight, until one goes far and can be watched.
            foreach (float steer in new[] { 0f, .5f, -.5f, 1f, -1f })
            foreach (float turn in new[] { 0f, 180f })
            {
                if (found) break;
                way.Clear();
                CarState car = began;
                car.Yaw += turn;
                for (int i = 0; i < frames; i++)
                {
                    way.Add(car);
                    // Standing until just before the camera rolls, then off.
                    if (i >= before - 30) car = CarRules.Step(land, car, 1f, i < before + 20 ? steer : 0f, step);
                }
                bool open = true;
                for (int i = before; i < way.Count && open; i += 6) open = Free(way[i]);
                if (!open) continue;
                CarState passes = way[before + 75], ends = way[before + Mathf.RoundToInt(length / step)];
                if (new Vector2(ends.X - began.X, ends.Z - began.Z).magnitude < 14f) continue;
                Vector3 mid = Ground(passes.X, passes.Z), ahead = Way(passes.Yaw), right = Vector3.Cross(Vector3.up, ahead);
                foreach (float side in new[] { 5f, -5f, 7f, -7f })
                {
                    eye = Ground(mid + right * side) + Vector3.up * 1.5f;
                    found = Clear(eye, Ground(way[before].X, way[before].Z), mid, Ground(ends.X, ends.Z))
                        && Past(eye, Ground(way[before].X, way[before].Z)) && Past(eye, mid) && Past(eye, Ground(ends.X, ends.Z));
                    if (found) break;
                }
            }
            if (!found) { yield return AdDirector.Failed("no free drive past the camera"); yield break; }
            yield return Play(AdRules.Drive, length, t =>
            {
                CarState car = way[Mathf.Clamp(Mathf.RoundToInt((t + Settled) / step), 0, way.Count - 1)];
                Vector3 at = Ground(car.X, car.Z);
                for (int slot = 1; slot <= 3; slot++)
                {
                    cast.Pose(slot, at, car.Yaw);
                    cast.Car(new SharedCar { Slot = slot, Seat = (byte)(slot - 1), X = car.X, Z = car.Z, Yaw = car.Yaw, Speed = car.Speed, Steer = car.Steer });
                }
                Camera(eye, at + Vector3.up * 1.1f, 50f);
            });
            for (int slot = 1; slot <= 3; slot++)
                cast.Car(new SharedCar { Slot = slot, Seat = SharedCar.NoSeat, X = began.X, Z = began.Z, Yaw = began.Yaw });
        }

        // ---- 5: a tree comes down ----

        private IEnumerator Chop()
        {
            Hour(10f);
            if (!(play.Get<IPlants>() is Gathering gathering)) { yield return AdDirector.Failed("no gathering"); yield break; }
            (Vector3 home, _) = Home();
            float start = Roll(0f, 360f);
            for (int i = 0; i < 40; i++)
            {
                Vector3 near = Ground(home + Way(start + i * 47f) * (25f + i * 2f));
                if (!Dry(near)) continue;
                // The trees near the walker are the ones that are there to be felled.
                Camera(near + Vector3.up * 2f, near + new Vector3(0f, 1f, 4f));
                for (float until = Time.time + 1f; Time.time < until;) yield return null;
                Lying tree = gathering.Filmed?.StandingLiving(near);
                if (tree == null || !tree.Dead || tree.Felled) continue;
                Vector3 foot = tree.At;
                Trunks(foot, 20f);
                trunks.RemoveAll(p => Vector2.Distance(p, new Vector2(foot.x, foot.z)) < .5f);
                for (int k = 0; k < 12; k++)
                {
                    Vector3 to = Way(k * 30f), right = Vector3.Cross(Vector3.up, to);
                    // The chopper between tree and camera's left; the tree falls away to the right.
                    Vector3 chopper = Ground(foot - right * 1.25f), one = Ground(foot + to * 2.6f - right * 1.8f), two = Ground(foot + to * 2.8f - right * .4f);
                    Vector3 eye = Ground(foot + to * 8.5f) + Vector3.up * 2f;
                    if (!Footing(Ground(foot - right * 1.6f)) || !Footing(one) || !Footing(two) || !AdRules.Spaced(new[] { chopper, one, two }) || !Clear(eye, chopper, one, two, foot + right * 3f)) continue;
                    float fall = Facing(foot, foot + right);
                    int hits = 0;
                    yield return Play(AdRules.Chop, 5.5f, t =>
                    {
                        cast.Pose(1, chopper, Facing(chopper, foot), TogetherFlags.None, "axe", t < 2.7f ? "chop" : "");
                        // After the crack the others go back, still facing the tree.
                        Vector3 back = to * (1.4f * AdRules.Ease((t - 2.8f) / 1.5f));
                        cast.Pose(2, Ground(one + back), Facing(one, foot));
                        cast.Pose(3, Ground(two + back), Facing(two, foot));
                        // Three blows; the last takes it down.
                        if (hits < DeadTree.Standing && t > .6f + hits * .9f)
                        {
                            hits++;
                            gathering.ChoppedFor(tree, chopper, fall);
                        }
                        Camera(eye, foot + Vector3.up * 2f, 55f);
                    });
                    yield break;
                }
            }
            yield return AdDirector.Failed("no living tree with room round it");
        }

        // ---- 6: lanterns up to the light ----

        private IEnumerator Lanterns()
        {
            Hour(22.2f);
            Thing tower = default;
            bool found = false;
            foreach (Thing thing in World.Things)
                if (thing.Kind == ThingKind.Lighthouse) { tower = thing; found = true; break; }
            if (!found) { yield return AdDirector.Failed("no lighthouse on this map"); yield break; }
            LighthouseLife.Of(World, tower).Set = true;
            var centre = Ground(tower.X, tower.Z);
            Trunks(centre, 45f);
            float start = Roll(0f, 360f);
            // First where the way really goes uphill, then any free way.
            foreach (float climb in new[] { 2f, .6f, -.5f })
            for (int i = 0; i < 36; i++)
            {
                Vector3 out_ = Way(start + i * 10f), right = Vector3.Cross(Vector3.up, out_);
                Vector3 from = Ground(centre + out_ * 24f), end = Ground(centre + out_ * 12f);
                if (end.y - from.y < climb) continue;
                bool open = true;
                for (int k = 0; k <= 10 && open; k++) open = Footing(Ground(Vector3.Lerp(from, end, k / 10f)));
                if (!open) continue;
                foreach (float side in new[] { 10f, -10f, 14f, -14f })
                {
                    Vector3 eye = Ground(from + out_ * 4f + right * side) + Vector3.up * 1.7f;
                    if (!Clear(eye, from, Vector3.Lerp(from, end, .5f), end)) continue;
                    float yaw = Facing(from, end);
                    yield return Play(AdRules.Lanterns, 6f, t =>
                    {
                        float gone = .9f * Mathf.Max(0f, t + Settled);
                        for (int slot = 1; slot <= 3; slot++)
                        {
                            Vector3 at = Ground(from - out_ * (gone + (slot - 1) * 1.7f - 1.5f));
                            cast.Pose(slot, at, yaw, TogetherFlags.Lantern, Tools.Lantern);
                        }
                        Vector3 look = Vector3.Lerp(Vector3.Lerp(from, end, .6f), centre, .45f) + Vector3.up * (3f + 2f * AdRules.Ease(t / 6f));
                        Camera(eye, look, 55f);
                    });
                    yield break;
                }
            }
            yield return AdDirector.Failed("no free way up to the lighthouse");
        }
    }
}
#endif
