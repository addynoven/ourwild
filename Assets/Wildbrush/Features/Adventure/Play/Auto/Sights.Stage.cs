using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Core;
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
                // Down at the wheel: looking level, the hands are under the edge of the picture.
                float wait = .5f;
                every = () =>
                {
                    if (wait < 0f || (wait -= Time.deltaTime) >= 0f) return;
                    play.Walker.Put(play.Walker.Position, play.Walker.Yaw, 27f, false);
                };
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
            yield return One("river-bridge", river, 11f, Bridge);
            yield return One("coast-wreck", coast, 11f, Wreck);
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
            studio.Quiet = true;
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

        /// <summary>A bear on dry land, seen over dry land with as little in the way as the country has.</summary>
        private void Bear(float far)
        {
            MapPlace home = Home();
            var trees = new List<Plant>();
            Scatter.Trees(World, home.X - 270f, home.Z - 270f, 540f, trees);
            Vector3 from = default, to = default;
            int fewest = int.MaxValue;
            for (int ring = 2; ring <= 24 && fewest > 0; ring++)
            for (int i = 0; i < 16 && fewest > 0; i++)
            {
                float a = i * Mathf.PI / 8f, x = home.X + Mathf.Sin(a) * ring * 8f, z = home.Z + Mathf.Cos(a) * ring * 8f;
                if (World.Height(x, z) < WorldData.WaterLevel + .3f) continue;
                Vector3 feet = Ground(x, z, 0f);
                List<Plant> near = trees.FindAll(t => new Vector2(t.X - x, t.Z - z).magnitude < far + 10f);
                for (int k = 0; k < 24 && fewest > 0; k++)
                {
                    float b = k * Mathf.PI / 12f;
                    Vector3 there = Ground(x + Mathf.Sin(b) * far, z + Mathf.Cos(b) * far, 0f);
                    if (!Dry(feet, there)) continue;
                    int hidden = Hidden(feet + Vector3.up * 1.65f, there + Vector3.up, near, 0f, fewest);
                    if (hidden >= fewest) continue;
                    (fewest, from, to) = (hidden, feet, there);
                }
            }
            if (fewest == int.MaxValue) throw new InvalidOperationException($"no dry way of {far:0} m for a bear");
            if (fewest > 0) log.Add($"bear {far:0} m: {fewest} things may be before it");
            Vector3 way = to - from;
            AnimalsPart animals = play.Get<AnimalsPart>() ?? throw new InvalidOperationException("no animals");
            Stand(from.x, from.z, to + Vector3.up);
            // The bear comes when the land there stands, and is taken before it has gone far.
            float wait = 5f;
            every = () =>
            {
                if (wait < 0f || (wait -= Time.deltaTime) >= 0f) return;
                animals.Bear(to.x, to.z, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg + 90f);
            };
            shootAfter = 5.6f;
        }

        private bool Dry(Vector3 from, Vector3 to)
        {
            for (int i = 0; i <= 40; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / 40f);
                if (World.Height(p.x, p.z) < WorldData.WaterLevel + .2f) return false;
            }
            return true;
        }

        private void Den(bool prints)
        {
            AnimalsPart animals = play.Get<AnimalsPart>() ?? throw new InvalidOperationException("no animals");
            if (!animals.DenAt(out Vector2 home, out Vector2 from, out Vector2 on)) throw new InvalidOperationException("no den");
            if (!prints)
            {
                Stand(home.x + 3.5f, home.y + 3.5f, Ground(home.x, home.y, 1.2f));
                return;
            }
            // Along the trail that comes home from the far end of its round.
            Vector2 look = from + on * 3f;
            Stand(from.x - on.x * .5f, from.y - on.y * .5f, Ground(look.x, look.y, 0f));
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

        /// <summary>The camp's fire alight, and two friends sitting by it.</summary>
        private void Fire()
        {
            if (!Spots.First(World, PlaceType.Camp, out MapPlace camp)) throw new InvalidOperationException("no camp");
            if (!(play.Get<Craft>()?.Blaze(camp.X, camp.Z) ?? false)) throw new InvalidOperationException("no fire at the camp");
            Vector3 fire = Ground(camp.X, camp.Z, 0f);
            float a = camp.Yaw * Mathf.Deg2Rad;
            Look(Ground(camp.X + Mathf.Sin(a) * 6f, camp.Z + Mathf.Cos(a) * 6f, 2f), fire + Vector3.up * .6f);
            Vector3 side = Quaternion.Euler(0f, play.Walker.Yaw, 0f) * Vector3.right;
            var sat = new FriendsPerson[2];
            for (int i = 0; i < 2; i++) sat[i] = FriendsPerson.Make(i, i, false, play.Root, play.Kit);
            every = () =>
            {
                for (int i = 0; i < 2; i++)
                {
                    if (sat[i] == null) continue;
                    Vector3 spot = fire + side * (i == 0 ? -1.5f : 1.5f), eye = play.Camera.transform.position;
                    spot.y = World.Height(spot.x, spot.z);
                    Quaternion turn = Quaternion.LookRotation(new Vector3(fire.x - spot.x, 0f, fire.z - spot.z));
                    Vector3 At(float x, float y, float z) => spot + turn * new Vector3(x, y, z);
                    var sitter = new Sitter
                    {
                        Cushion = At(0f, .25f, 0f), Turn = turn,
                        FootL = At(-.14f, .08f, .65f), FootR = At(.14f, .08f, .65f),
                        HandL = At(-.14f, .48f, .42f), HandR = At(.14f, .48f, .42f),
                    };
                    sat[i].Show(true);
                    sat[i].Place(sitter.Cushion, turn.eulerAngles.y, 0f, TogetherFlags.Sitting, "", "", eye, Time.deltaTime, (x, z) => World.Height(x, z));
                    sat[i].Seat(sitter, eye);
                }
            };
            shootAfter = 5f;
        }

        /// <summary>The wreck's timbers lie in a row on the beach: seen from the side of the row.</summary>
        private void Wreck()
        {
            var parts = World.Things.FindAll(t => t.Kind == ThingKind.Driftwood && t.Size > 2.05f);
            int middle = parts.FindIndex(t => t.Size > 3.2f);
            if (middle < 0) throw new InvalidOperationException("no wreck on this map");
            Thing keel = parts[middle];
            var centre = new Vector2(keel.X, keel.Z);
            Vector2 row = Vector2.right;
            float longest = 0f;
            foreach (Thing t in parts)
            {
                Vector2 off = new Vector2(t.X, t.Z) - centre;
                if (off.magnitude > 9f || off.magnitude <= longest) continue;
                longest = off.magnitude;
                row = off.normalized;
            }
            var side = new Vector2(-row.y, row.x);
            if (World.Height(centre.x + side.x * 10f, centre.y + side.y * 10f) < World.Height(centre.x - side.x * 10f, centre.y - side.y * 10f)) side = -side;
            Look(Ground(centre.x + side.x * 11f, centre.y + side.y * 11f, 3.5f), Ground(centre.x, centre.y, .6f));
        }

        /// <summary>The wooden bridge is decks of piers end to end; the cabin's own pier is left out.</summary>
        private void Bridge()
        {
            MapPlace home = Home();
            var decks = World.Things.FindAll(t => t.Kind == ThingKind.Pier && new Vector2(t.X - home.X, t.Z - home.Z).magnitude > 55f);
            if (decks.Count == 0) throw new InvalidOperationException("no bridge");
            Vector2 centre = Vector2.zero;
            int count = 0;
            foreach (Thing t in decks)
            {
                if (new Vector2(t.X - decks[0].X, t.Z - decks[0].Z).magnitude > 90f) continue;
                centre += new Vector2(t.X, t.Z);
                count++;
            }
            centre /= count;
            float yaw = decks[0].Yaw * Mathf.Deg2Rad, far = Mathf.Clamp(count * decks[0].Length * .6f, 11f, 24f);
            var side = new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));
            var deck = new Vector3(centre.x, Things.DeckHeight, centre.y);
            Look(Ground(centre.x + side.x * far, centre.y + side.y * far, 3.5f), deck);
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

    public sealed partial class Craft
    {
        /// <summary>For the pictures: the fire at this place well alight.</summary>
        internal bool Blaze(float x, float z)
        {
            foreach (Campfire one in fires)
            {
                if (new Vector2(one.At.x - x, one.At.z - z).sqrMagnitude > 4f) continue;
                one.Fire.Fuel = 8f;
                one.Shown = one.Light = 1f;
                return true;
            }
            return false;
        }
    }

    public sealed partial class AdventurePlay
    {
        /// <summary>For the pictures: only this part's words are drawn; null, everyone's.</summary>
        internal Part Speaks;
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

        /// <summary>The first den, and where one of its trails of prints begins and which way it runs.</summary>
        internal bool DenAt(out Vector2 home, out Vector2 trail, out Vector2 on)
        {
            home = trail = on = default;
            if (wilds.AllDens.Count == 0) return false;
            Den den = wilds.AllDens[0];
            home = den.Home;
            // As MakeTraces lays them.
            if (den.Round.Count < 2)
            {
                on = wilds.Footing.HasHome ? (wilds.Footing.Home - home).normalized : Vector2.up;
                trail = home + on * 4f;
            }
            else
            {
                on = (home - den.Round[1]).normalized;
                trail = den.Round[1] + on * 2f;
            }
            return true;
        }
    }

    internal sealed partial class Wilds
    {
        internal void Show(Species species, float x, float z, float yaw)
        {
            // A bear without a den is gone at once.
            Den den = species == Species.Bear && dens.Count > 0 ? dens[0] : null;
            if (den?.Out != null) Drop(den.Out);
            Beast beast = Add(species, x, z);
            if (den != null) (den.Out, den.Visits) = (beast, true);
            beast.Yaw = beast.Heading = yaw;
            beast.Turn(Mood.Idle, 60f);
        }
    }
}
