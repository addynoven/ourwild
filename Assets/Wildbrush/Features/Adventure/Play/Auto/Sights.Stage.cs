using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Wildbrush.Scenery;
using Wildbrush.Adventure.Play.Wild;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // The second half of the tour. What a scene needs of a part is staged by a few lines in that part's own class.
    public sealed partial class Sights
    {
        private int part;
        private float shootAfter;
        private Action every;

        private void LateUpdate() => every?.Invoke();

        private IEnumerator Second()
        {
            int valley = Seed(LandKind.Valley), coast = Seed(LandKind.Coast), islands = Seed(LandKind.Islands), river = Seed(LandKind.River);
            IEnumerator One(string name, int seed, float hour, Action view, Season season = Season.Autumn) =>
                Scene(name, seed, season, hour, view, false, "tour");

            yield return One("4x4-broken-hood-open", valley, 11f, () => Car(5.5f, 35f));
            yield return One("4x4-friends-and-logs", valley, 11f, () =>
            {
                CarPart car = Mended(6);
                Car(6f, 140f);
                every = car.Friends(play);
                shootAfter = 2f;
            });
            yield return One("4x4-driving-hands-on-the-wheel", valley, 11f, () =>
            {
                Mended(0).Board();
                shootAfter = 2f;
            });
            foreach ((string when, float hour) in new[] { ("midday", 12f), ("morning", 7.5f) })
            foreach (float far in new[] { 30f, 60f })
                yield return One($"bear-{far:0}m-{when}", valley, hour, () => Bear(far), Season.Summer);
            yield return One("bear-snag", valley, 11f, () => Den(false), Season.Summer);
            yield return One("bear-paw-prints", valley, 11f, () => Den(true), Season.Summer);
            yield return One("ice-hole-and-rod", valley, 11f, Hole, Season.Winter);
            yield return One("eating-soup", valley, 12f, () => Eat("mushroom_soup"));
            yield return One("eating-fish", valley, 12f, () => Eat("grilled_fish"));
            yield return One("together-carried-boat", valley, 11f, Boat);
            yield return One("together-tied-rope", coast, 11f, Rope);
            yield return One("together-log-bridge", river, 11f, LogBridge);
            yield return One("together-by-the-fire", valley, 20f, Fire);

            yield return One("mountains-waterfall", Seed(LandKind.Mountains), 11f, Waterfall);
            yield return One("river-mill", river, 11f, () => Ruin(6));
            yield return One("river-bridge", river, 11f, () => Thing(t => t.Kind == ThingKind.Pier, 18f, 7f));
            yield return One("coast-wreck", coast, 11f, () => Thing(t => t.Kind == ThingKind.Driftwood && t.Size > 2.5f, 14f, 5f));
            yield return One("coast-sea-stacks", coast, 17f, () => Thing(t => t.Kind == ThingKind.SeaStack, 35f, 9f));
            yield return One("islands-bird-rock", islands, 11f, () => Thing(t => t.Kind == ThingKind.SeaStack && t.Size > 2.1f, 40f, 10f));
            yield return One("valley-giant-tree", valley, 11f, () => Thing(t => t.Kind == ThingKind.Tree && t.Size > 2.4f, 30f, 6f));

            // One big country for the last three.
            yield return Scene("4km-second-cabin", valley, Season.Summer, 11f, () => SecondCabin(false), true);
            yield return Scene("4km-old-track", valley, Season.Summer, 11f, () => SecondCabin(true), true);
            yield return Scene("4km-paper-map", valley, Season.Summer, 11f, () =>
            {
                if (Keyboard.current == null) throw new InvalidOperationException("no keyboard to open the map with");
                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(Key.M));
                InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
                shootAfter = 3f;
            }, true);
            // Last of all: it ends the adventure.
            yield return God(valley);
        }

        private void Waterfall()
        {
            if (!(play.Get<Falls>()?.Stands(out Vector3 lip, out Vector3 pool) ?? false)) throw new InvalidOperationException("no waterfall");
            Vector3 out_ = new Vector3(pool.x - lip.x, 0f, pool.z - lip.z).normalized;
            Look(Ground(pool.x + out_.x * 22f, pool.z + out_.z * 22f, 6f), Vector3.Lerp(pool, lip, .5f));
        }

        /// <summary>God mode on a large made land, as the map's "New world" makes one, seen from above.</summary>
        private IEnumerator God(int number)
        {
            const string name = "god-mode-large-made-land";
            every = null;
            if (!Try(name, () =>
            {
                var world = new WorldData(number, WorldData.BigSize);
                foreach (float _ in BigMaker.Steps(number, world)) { }
                world.Spots.Clear();
                world.Hour = 11f;
                play = null;
                studio.ShowForPictures(world, Path.Combine(folder, "god.wild"));
            })) yield break;
            yield return Stands();
            yield return Take(name);
        }

        /// <summary>On foot at this spot, looking at <paramref name="at"/>.</summary>
        private void Stand(float x, float z, Vector3 at)
        {
            var feet = new Vector3(x, Mathf.Max(World.Height(x, z), WorldData.WaterLevel), z);
            Vector3 way = at - feet - Vector3.up * 1.65f;
            float pitch = -Mathf.Atan2(way.y, new Vector2(way.x, way.z).magnitude) * Mathf.Rad2Deg;
            play.Walker.Put(feet, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, pitch, false);
        }

        private void Car(float far, float side)
        {
            CarPart car = play.Get<CarPart>();
            if (car == null || !car.Stands(out Vector3 at, out float yaw)) throw new InvalidOperationException("no car");
            float a = (yaw + side) * Mathf.Deg2Rad;
            Look(Ground(at.x + Mathf.Sin(a) * far, at.z + Mathf.Cos(a) * far, 2.4f), at + Vector3.up * .9f);
        }

        private CarPart Mended(int logs)
        {
            CarPart car = play.Get<CarPart>() ?? throw new InvalidOperationException("no car");
            car.StageMend(logs);
            return car;
        }

        private void Bear(float far)
        {
            MapPlace home = Home();
            Vector3 feet = Ground(home.X, home.Z, 0f);
            float best = -1f, yaw = 0f;
            // The most open way from a little before the door.
            float a = home.Yaw * Mathf.Deg2Rad;
            feet = Ground(home.X + Mathf.Sin(a) * 14f, home.Z + Mathf.Cos(a) * 14f, 0f);
            for (int i = 0; i < 24; i++)
            {
                play.Walker.Put(feet, i * 15f, 0f, false);
                float open = play.Walker.Ahead(far);
                if (open <= best) continue;
                best = open;
                yaw = i * 15f;
            }
            float b = yaw * Mathf.Deg2Rad, x = feet.x + Mathf.Sin(b) * far, z = feet.z + Mathf.Cos(b) * far;
            (play.Get<AnimalsPart>() ?? throw new InvalidOperationException("no animals")).Bear(x, z, yaw + 90f);
            Stand(feet.x, feet.z, Ground(x, z, 1f));
            shootAfter = .7f;
        }

        private void Den(bool prints)
        {
            if (!(play.Get<AnimalsPart>()?.DenAt(prints, out Vector2 at) ?? false)) throw new InvalidOperationException("no den");
            Stand(at.x + 3.5f, at.y + 3.5f, Ground(at.x, at.y, prints ? 0f : 1.2f));
        }

        private void Hole()
        {
            if (!Spots.First(World, PlaceType.Lake, out MapPlace lake)) throw new InvalidOperationException("no lake");
            (play.Get<Fishing>() ?? throw new InvalidOperationException("no fishing")).Cut(lake.X, lake.Z);
            play.Me.Bag.Add("rod");
            play.Get<IHands>()?.Hold("rod");
            Stand(lake.X - 2.2f, lake.Z, new Vector3(lake.X, WorldData.WaterLevel, lake.Z));
            shootAfter = 2f;
        }

        private void Eat(string meal)
        {
            Cabin();
            MapPlace home = Home();
            Stand(home.X + 12f, home.Z + 12f, Ground(home.X, home.Z, 2f));
            play.Me.Bag.Add(meal);
            if (!(play.Get<IHands>()?.Do("eat", play.Walker.Eye, with: meal) ?? false)) throw new InvalidOperationException("hands are busy");
            // The hit of the deed: the spoon at its highest.
            shootAfter = 1.2f;
        }

        private void Boat()
        {
            int i = World.Things.FindIndex(t => t.Kind == ThingKind.Boat);
            if (i < 0) throw new InvalidOperationException("no boat");
            Thing boat = World.Things[i];
            Stand(boat.X + 1.8f, boat.Z, Ground(boat.X, boat.Z, 1.2f));
            (play.Get<DeedsPart>() ?? throw new InvalidOperationException("no deeds")).Lift(i);
            shootAfter = 2f;
        }

        /// <summary>The first spot by the cabin, ring by ring, that fits.</summary>
        private Vector3 Search(Func<float, float, bool> fits, string what)
        {
            MapPlace home = Home();
            for (float far = 8f; far < 500f; far += 3f)
            for (int i = 0; i < 48; i++)
            {
                float a = i * Mathf.PI / 24f, x = home.X + Mathf.Sin(a) * far, z = home.Z + Mathf.Cos(a) * far;
                if (fits(x, z)) return new Vector3(x, World.Height(x, z), z);
            }
            throw new InvalidOperationException("no " + what);
        }

        private void Rope()
        {
            Vector3 top = Search((x, z) => World.Height(x, z) - World.Height(x + 4f, z) > 2.8f && World.Height(x + 4f, z) > WorldData.WaterLevel, "steep place");
            Tie("deed.rope.", top.x, top.z, top.x + 4.6f, top.z);
            play.State.Numbers["deed.rope.on"] = 1;
            Look(new Vector3(top.x + 8f, top.y + 1.5f, top.z + 7f), top + new Vector3(2f, -1f, 0f));
        }

        private void LogBridge()
        {
            float water = WorldData.WaterLevel;
            Vector3 a = Search((x, z) => World.Height(x, z) > water + .2f && World.Height(x + 4f, z) < water && World.Height(x + 8f, z) > water + .2f, "narrow water");
            Tie("deed.log.", a.x, a.z, a.x + 8f, a.z);
            play.State.Numbers["deed.log.halves"] = 2;
            Look(new Vector3(a.x + 4f, a.y + 3.5f, a.z + 9f), a + new Vector3(4f, 0f, 0f));
        }

        private void Tie(string key, float x, float z, float bx, float bz)
        {
            play.State.Numbers[key + (key == "deed.log." ? "ax" : "x")] = x;
            play.State.Numbers[key + (key == "deed.log." ? "az" : "z")] = z;
            play.State.Numbers[key + "bx"] = bx;
            play.State.Numbers[key + "bz"] = bz;
        }

        private void Fire()
        {
            if (!Spots.First(World, PlaceType.Camp, out MapPlace camp)) throw new InvalidOperationException("no camp");
            Vector3 feet = Ground(camp.X + 2.2f, camp.Z, 0f);
            play.Walker.SitAt(feet + Vector3.up * .95f, 270f, 14f, false);
        }

        private void Ruin(int look)
        {
            foreach (MapPlace place in Spots.Of(World, PlaceType.Ruin))
            {
                if (place.Look != look) continue;
                float a = place.Yaw * Mathf.Deg2Rad;
                Look(Ground(place.X + Mathf.Sin(a) * 18f, place.Z + Mathf.Cos(a) * 18f, 5f), Ground(place.X, place.Z, 2f));
                return;
            }
            throw new InvalidOperationException("no ruin of look " + look);
        }

        private void Thing(Predicate<Thing> which, float far, float up)
        {
            int i = World.Things.FindIndex(which);
            if (i < 0) throw new InvalidOperationException("no such thing on this map");
            Thing thing = World.Things[i];
            MapPlace home = Home();
            var towards = new Vector2(home.X - thing.X, home.Z - thing.Z).normalized;
            Look(Ground(thing.X + towards.x * far, thing.Z + towards.y * far, up), Ground(thing.X, thing.Z, up * .4f));
        }

        private void SecondCabin(bool track)
        {
            // The far cabin is a house of the world, not a second place on its list: that list's Cabin is home.
            if (!Spots.First(World, PlaceType.Cabin, out MapPlace home)) throw new InvalidOperationException("no cabin");
            Cabin other = default;
            float furthest = 100f;
            foreach (Cabin cabin in World.Cabins)
            {
                float off = new Vector2(cabin.X - home.X, cabin.Z - home.Z).magnitude;
                if (off <= furthest) continue;
                furthest = off;
                other = cabin;
            }
            if (furthest <= 100f) throw new InvalidOperationException("no second cabin");
            var way = new Vector2(home.X - other.X, home.Z - other.Z).normalized;
            if (!track)
                Look(Ground(other.X + way.x * 24f, other.Z + way.y * 24f, 6f), Ground(other.X, other.Z, 2f));
            else
                Look(Ground(home.X - way.x * 30f, home.Z - way.y * 30f, 14f), Ground(home.X - way.x * 90f, home.Z - way.y * 90f, 0f));
        }
    }

    public sealed partial class CarPart
    {
        internal bool Stands(out Vector3 at, out float yaw)
        {
            at = view == null ? default : view.Root.position;
            yaw = car.Yaw;
            return view != null;
        }

        /// <summary>For the pictures: mended, with these logs on the back.</summary>
        internal void StageMend(int logs)
        {
            Play.State.Numbers[Mended] = CarRepair.Steps;
            Play.State.Numbers[Loaded] = logs;
            view?.Load(logs);
            view?.Hinges(false, 0f);
        }

        internal void Board() => GetIn();

        /// <summary>A friend's body in each seat; run what comes back every frame.</summary>
        internal Action Friends(AdventurePlay play)
        {
            var sat = new FriendsPerson[4];
            for (int i = 0; i < 4; i++) sat[i] = FriendsPerson.Make(i, i, false, play.Root, play.Kit);
            return () =>
            {
                Transform root = view.Root;
                for (int i = 0; i < 4; i++)
                {
                    if (sat[i] == null) continue;
                    Vector3 seat = view.Seats[i], eye = play.Camera.transform.position;
                    var feet = new Vector3(seat.x, CarView.FloorTop + .16f, seat.z + .52f);
                    var sitter = new Sitter
                    {
                        Cushion = root.TransformPoint(seat), Turn = root.rotation, Drives = i == 0,
                        FootL = root.TransformPoint(feet + Vector3.left * .11f), FootR = root.TransformPoint(feet + Vector3.right * .11f),
                        HandL = root.TransformPoint(CarView.OnRim(-70f) + new Vector3(0f, -.01f, -.07f)),
                        HandR = root.TransformPoint(CarView.OnRim(70f) + new Vector3(0f, -.01f, -.07f)),
                    };
                    sat[i].Show(true);
                    sat[i].Place(sitter.Cushion, root.eulerAngles.y, 0f, TogetherFlags.Sitting, "", "", eye, Time.deltaTime, (x, z) => root.position.y);
                    sat[i].Seat(sitter, eye);
                }
            };
        }
    }

    public sealed partial class Fishing
    {
        internal void Cut(float x, float z) => holes.Add(new IceHole { X = x, Z = z, Until = 1e12 });
    }

    public sealed partial class DeedsPart
    {
        internal void Lift(int boat) => Hold(SharedDeed.Boat, boat);
    }
}

namespace Wildbrush.Adventure.Play.Wild
{
    internal sealed partial class AnimalsPart
    {
        internal void Bear(float x, float z, float yaw) => wilds.Show(Species.Bear, x, z, yaw);

        internal bool DenAt(bool prints, out Vector2 at)
        {
            at = default;
            if (wilds.AllDens.Count == 0) return false;
            Den den = wilds.AllDens[0];
            at = prints && den.Round.Count > 1 ? den.Round[1] : den.Home;
            return true;
        }
    }

    internal sealed partial class Wilds
    {
        internal void Show(Species species, float x, float z, float yaw)
        {
            Beast beast = Add(species, x, z);
            beast.Yaw = beast.Heading = yaw;
            beast.Turn(Mood.Idle, 60f);
        }
    }
}
