using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The way of <c>-auto</c>: start to save and load.</summary>
    internal sealed partial class AutoPlayer
    {
        // ---- the cabin, also when its part is not there ----

        private static MapPlace CabinPlace
        {
            get
            {
                Spots.First(World, PlaceType.Cabin, out MapPlace place);
                return place;
            }
        }

        private static float HomeYaw => Play.Get<ICabin>()?.Yaw ?? CabinPlace.Yaw;

        /// <summary>A point of the cabin's plans in the world (docs/adventure-parts.md, section 1).</summary>
        private static Vector3 Home(float x, float y, float z)
        {
            var local = new Vector3(x, y, z);
            ICabin cabin = Play.Get<ICabin>();
            if (cabin != null) return cabin.Out(local);
            MapPlace place = CabinPlace;
            return new PlanBuilding(new Vector3(place.X, World.Height(place.X, place.Z), place.Z), place.Yaw).Out(local);
        }

        /// <summary>Round the cabin, nine metres from the door: where a fire would be.</summary>
        private static List<Vector3> FireSpots()
        {
            var spots = new List<Vector3>();
            // Two spots a side cover the arc a fire could be on.
            foreach (float turn in new[] { 62f, 80f, -62f, -80f })
            {
                Vector3 at = Home(Mathf.Sin(turn * Mathf.Deg2Rad) * 7.8f, 0f, 3f + Mathf.Cos(turn * Mathf.Deg2Rad) * 7.8f);
                spots.Add(Ground(at.x, at.z));
            }
            spots.Add(Home(-1.9f, .6f, 1.3f));
            return spots;
        }

        private IEnumerator PlayThrough()
        {
            yield return Step("start", 15f, StartOut());
            yield return Step("cabin", 110f, EnterCabin());
            yield return Step("tools and pages", 30f, ToolsAndPages());
            yield return Step("sticks and berries", 70f, Gather());
            yield return Step("light the fire", 60f, Light());
            yield return Step("fish", 90f, Fish());
            yield return Step("cook", 120f, Cook());
            yield return Step("build kitchen", 25f, BuildKitchen());
            yield return Step("rooms", 45f, Rooms());
            yield return Step("sleep", 40f, SleepOneNight());
            yield return Step("cave", 120f, Cave());
            yield return Step("animal", 45f, Animal());
            yield return Step("ruin", 60f, Ruin());
            yield return Step("save and load", 30f, SaveAndLoad());
        }

        private IEnumerator StartOut()
        {
            yield return Wait(2f);
            if (Walker == null) yield return new Trial.Failed("nobody is on foot");
            var missing = new List<string>();
            if (Play.Get<IHands>() == null) missing.Add("hands");
            if (Play.Get<ICabin>() == null) missing.Add("cabin");
            if (Play.Get<ICaves>() == null) missing.Add("caves");
            if (Play.Get<IPlants>() == null) missing.Add("plants");
            if (Play.Get<IAnimals>() == null) missing.Add("animals");
            if (missing.Count > 0) yield return new Trial.Failed("not there: " + string.Join(", ", missing));
        }

        private IEnumerator EnterCabin()
        {
            carried = null;
            // Up the steps on the right of the house, along the deck walk to the door.
            Vector3 door = Home(4.6f, .56f, 1.97f);
            yield return GoTo(door, .5f, 80f, "the cabin door");
            yield return Use(Home(3.9f, 1.6f, 1.97f), "open the door", "close the door");
            bool offered = used;
            yield return Wait(1.2f);
            // It was open already: E has shut it, so once more.
            if (used && pressed.Contains("close"))
            {
                yield return Tap(Key.E);
                yield return Wait(1.2f);
            }
            yield return GoTo(Home(2.6f, .6f, 1.97f), .5f, 12f, "the hall inside the door");
            yield return GoTo(Home(.2f, .6f, 1.2f), .8f, 10f, "the middle of the room");
            yield return Wait(.5f);
            if (carried != null) yield return new Trial.Failed("set down at " + carried);
            if (!offered) yield return new Trial.Failed("the door was not offered");
            if (!(Play.Get<ICabin>()?.Inside ?? false)) yield return new Trial.Failed("the cabin does not say one is inside");
        }

        private IEnumerator ToolsAndPages()
        {
            var held = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                yield return Tap(Key.Digit1 + i);
                yield return Wait(.8f);
                held.Add(Play.Get<IHands>()?.Held ?? "-");
            }
            Report.Note("tools on 1 to 5: " + string.Join(", ", held));
            var wrong = new List<string>();
            foreach ((Key key, string name) in new[] { (Key.I, "bag"), (Key.U, "build"), (Key.L, "book") })
            {
                yield return Tap(key);
                yield return Wait(.6f);
                if (!studio.PageOpen)
                {
                    wrong.Add(name + " did not open");
                    continue;
                }
                yield return Picture("page-" + name);
                yield return Tap(Key.Escape);
                if (studio.PageOpen) wrong.Add(name + " did not close");
            }
            if (wrong.Count > 0) yield return new Trial.Failed(string.Join(", ", wrong));
        }

        private IEnumerator Gather()
        {
            yield return Collect("stick", 6, "stick");
            yield return Collect("berry_red", 3, "berr");
            if (Play.State.Have(Play.Me, "berry_red") < 1) yield return Collect("berry_blue", 3, "berr");
            var lacking = new List<string>();
            if (Play.State.Have(Play.Me, "stick") < 6) lacking.Add($"sticks {Play.State.Have(Play.Me, "stick")} of 6");
            if (Play.State.Have(Play.Me, "berry_red") + Play.State.Have(Play.Me, "berry_blue") < 1) lacking.Add("no berries");
            if (lacking.Count > 0) yield return new Trial.Failed(string.Join(", ", lacking));
        }

        private IEnumerator Collect(string item, int wanted, string word)
        {
            IPlants plants = Play.Get<IPlants>();
            if (plants == null) yield break;
            for (int tries = 0, missed = 0; tries < 8 && missed < 2 && Play.State.Have(Play.Me, item) < wanted; tries++)
            {
                if (!plants.Nearest(item, Walker.Position, 250f, out Vector3 at))
                {
                    Report.Note($"no {item} within 250 m");
                    yield break;
                }
                int before = Play.State.Have(Play.Me, item);
                yield return Attempt(WalkTo(at, 1.4f), 18f);
                studio.Drive = default(Controls);
                searching = false;
                yield return Use(at + Vector3.up * .15f, word);
                yield return Wait(1.2f);
                if (Play.State.Have(Play.Me, item) == before) missed++;
            }
        }

        private IEnumerator Light()
        {
            Supply("the fire", false, new Need("wood", 3), new Need("stick", 3));
            int before = Heard("lit");
            yield return Seek(FireSpots(), "light");
            if (used) fire = Walker.Position;
            if (!used) yield return new Trial.Failed("no fire to light was offered round the cabin or at the stove");
            for (float until = Now + 6f; Now < until && Heard("lit") == before;) yield return null;
            if (Heard("lit") == before) yield return new Trial.Failed("pressed, but 'lit' was not told");
        }

        /// <summary>Where the fire was offered.</summary>
        private Vector3? fire;

        private void Supply(string what, bool shared, params Need[] needs)
        {
            List<string> given = AutoRules.Supply(Play.State, needs, shared);
            if (given.Count > 0) Report.Note($"given into the store for {what}: {string.Join(", ", given)}");
        }

        private IEnumerator Fish()
        {
            if (Play.Me.Bag.Count("rod") == 0)
            {
                Play.Me.Bag.Add("rod");
                Report.Note("given into the bag for fishing: a rod");
            }
            Play.Get<IHands>()?.Hold("rod");
            if (Play.Get<IHands>() == null) Play.Me.Held = "rod";
            if (!Spots.Nearest(World, PlaceType.Lake, CabinPlace.X, CabinPlace.Z, out MapPlace lake, out _)) yield return new Trial.Failed("no lake");
            var middle = new Vector2(lake.X, lake.Z);
            Vector2 towards = (new Vector2(CabinPlace.X, CabinPlace.Z) - middle).normalized, shore = middle;
            for (float r = 0f; r < lake.Radius * 2f; r += .25f)
            {
                shore = middle + towards * r;
                if (World.Height(shore.x, shore.y) > Water + .02f) break;
            }
            shore += towards * .5f;
            carried = null;
            yield return GoTo(Ground(shore.x, shore.y), 1f, 40f, "the shore");
            var water = new Vector3(lake.X, Water, lake.Z);
            yield return FaceAt(water);
            yield return Wait(1f);
            int before = Heard("caught");
            while (Heard("caught") == before)
            {
                if (Says(new[] { "lift" })) yield return Tap(Key.E);
                // Reel in pulls, so that the line does not break.
                else if (Says(new[] { "reel" }))
                {
                    yield return Tap(Key.E, .9f);
                    yield return Wait(.25f);
                }
                else if (Says(new[] { "cast" }))
                {
                    yield return FaceAt(water);
                    yield return Tap(Key.E, .9f);
                    yield return Wait(2.5f);
                }
                else yield return Wait(.15f);
            }
            yield return Wait(1.5f);
            yield return Tap(Key.E);
            yield return Wait(1f);
            if (carried != null) yield return new Trial.Failed("caught, but set down at " + carried);
        }

        private IEnumerator Cook()
        {
            Play.Get<IHands>()?.Hold(null);
            if (Play.State.Have(Play.Me, "fish_perch") + Play.State.Have(Play.Me, "fish_minnow") + Play.State.Have(Play.Me, "fish_trout") == 0)
                Supply("cooking", false, new Need("fish_perch", 1));
            List<Vector3> spots = FireSpots();
            if (fire.HasValue)
            {
                // From the shore it is further than one walk of a search.
                spots.Insert(0, fire.Value);
                yield return GoTo(fire.Value, 1f, 30f, "the fire");
            }
            yield return Seek(spots, "cook");
            bool offered = used;
            yield return Wait(.5f);
            if (studio.PageOpen)
            {
                yield return Picture("page-cook");
                yield return Tap(Key.Escape);
            }
            Recipe recipe = null;
            foreach (Recipe one in Book.Recipes)
                if (one.At == Station.Campfire && Play.State.CanMake(Play.Me, one, Station.Campfire) && (recipe == null || one.Seconds < recipe.Seconds))
                    recipe = one;
            if (recipe == null)
            {
                recipe = Book.Recipe("grilled_fish");
                Supply("cooking", false, recipe.Needs);
            }
            int before = Heard("cooked");
            Play.Tell("make", recipe.Id);
            for (float until = Now + recipe.Seconds + 15f; Now < until && Heard("cooked") == before;) yield return null;
            if (Heard("cooked") == before) yield return new Trial.Failed($"asked for {recipe.Id}, 'cooked' was not told");
            if (!offered) yield return new Trial.Failed("cooked, but no place offered 'cook'");
        }

        private IEnumerator BuildKitchen()
        {
            UpgradeCard card = Book.Card("kitchen_1");
            if (card.Behind != null && !Play.State.Learned(card.Behind))
            {
                Play.State.Known.Add(card.Behind);
                Report.Note("given for the kitchen: the plan " + card.Behind);
            }
            List<string> given = AutoRules.Supply(Play.State, card.Needs, true);
            if (given.Count > 0) Report.Note("given into the store for kitchen_1: " + string.Join(", ", given));
            yield return Tap(Key.U);
            yield return Wait(.6f);
            if (studio.PageOpen)
            {
                yield return Picture("page-build-kitchen");
                yield return Tap(Key.Escape);
            }
            if (!Play.State.Built.Contains(card.Id))
            {
                if (!Play.State.Build(Play.Me, card)) yield return new Trial.Failed("the card could not be built");
                Play.Tell("built", card.Id);
            }
            yield return Wait(4f);
            if ((Play.Get<ICabin>()?.Step("kitchen") ?? 0) < 1) yield return new Trial.Failed("built, but the cabin has no kitchen");
        }

        /// <summary>Where to stand in each room, in the plans' metres.</summary>
        private static readonly (string room, Vector3 at)[] Middles =
        {
            ("main", new Vector3(.2f, .6f, 1.2f)), ("kitchen", new Vector3(-1.5f, .6f, -4.4f)), ("workshop", new Vector3(2.6f, .6f, -4.8f)),
            ("greenhouse", new Vector3(-6f, .6f, -5f)), ("reading", new Vector3(-5.4f, .6f, -.4f)), ("bedroom", new Vector3(0f, 2.9f, -4.4f)),
            ("pier", new Vector3(.1f, .56f, 10f))
        };

        private IEnumerator Rooms()
        {
            var failed = new List<string>();
            foreach ((string room, Vector3 at) in Middles)
            {
                if (room != "main" && (Play.Get<ICabin>()?.Step(room) ?? 0) < 1) continue;
                carried = null;
                yield return GoTo(Home(at.x, at.y, at.z), 1f, 18f, "the room " + room);
                if (carried != null) failed.Add(room);
                yield return FaceAt(Home(at.x, at.y + 1.2f, at.z - 2f));
                yield return Wait(.5f);
                yield return Picture("room-" + room);
            }
            if (failed.Count > 0) yield return new Trial.Failed("not reached on foot: " + string.Join(", ", failed));
        }

        private IEnumerator SleepOneNight()
        {
            Vector3 stand = Home(-1.1f, 2.9f, -1.7f), bed = Home(-2.1f, 3.4f, -1.7f);
            IReadOnlyList<StationAt> stations = Play.Get<ICabin>()?.Stations;
            if (stations != null)
                foreach (StationAt one in stations)
                {
                    if (one.Kind != "sleep") continue;
                    float a = one.Yaw * Mathf.Deg2Rad;
                    stand = one.At;
                    bed = one.At + new Vector3(Mathf.Sin(a) * .9f, .6f, Mathf.Cos(a) * .9f);
                    break;
                }
            carried = null;
            yield return GoTo(stand, .7f, 22f, "the bed");
            int day = Play.State.Day;
            yield return Use(bed, "lie down", "sleep");
            bool lay = used;
            if (lay)
            {
                yield return Wait(1.5f);
                if (!studio.Asleep) yield return Tap(Key.E);
                yield return Wait(.5f);
            }
            if (!studio.Asleep) studio.GoToSleep();
            while (studio.Asleep) yield return null;
            yield return Wait(1f);
            // Up again.
            studio.Drive = new Controls { Stick = Vector2.down };
            yield return Wait(.4f);
            studio.Drive = default(Controls);
            if (Play.State.Day == day) yield return new Trial.Failed("the day did not change");
            if (!lay) yield return new Trial.Failed("no bed was offered; put to sleep by hand");
            if (carried != null) yield return new Trial.Failed("set down at " + carried);
        }

        private static readonly string[] CaveNames = { "CaveSmall", "CaveWater", "CaveDeep" };

        /// <summary>The cave's own frame and plan: its threshold is the origin, +z leads out.</summary>
        private static PlanBuilding CaveFrame(in MapPlace place, out Plan plan)
        {
            plan = Plan.Load("Plan" + CaveNames[Mathf.Clamp(place.Look, 0, 2)]);
            return new PlanBuilding(new Vector3(place.X, World.Height(place.X, place.Z), place.Z), place.Yaw);
        }

        private IEnumerator Cave()
        {
            if (!Spots.Nearest(World, PlaceType.Cave, Walker.Position.x, Walker.Position.z, out MapPlace cave, out float far))
                yield return new Trial.Failed("the map has no cave");
            PlanBuilding frame = CaveFrame(cave, out Plan plan);
            Vector3 front = frame.Out(new Vector3(0f, 0f, 4f));
            front = Ground(front.x, front.z);
            carried = null;
            Report.Note($"the nearest cave is {far:F0} m away");
            yield return Nearer(front, "the cave mouth");
            yield return GoTo(front, 2f, 60f, "the cave mouth");
            Vector3 deep = frame.Out(new Vector3(0f, -3f, -14f));
            float back = float.PositiveInfinity;
            if (plan != null)
                foreach (PlanPlace spot in plan.Spots)
                    if (spot.At.z < back)
                    {
                        back = spot.At.z;
                        deep = frame.Out(spot.At);
                    }
            yield return Attempt(WalkTo(deep, 1.6f), 35f);
            bool reached = lastOk, inside = Play.Get<ICaves>()?.Inside ?? false;
            studio.Drive = default(Controls);
            searching = false;
            yield return Picture("cave-end");
            yield return Attempt(WalkTo(front, 2.5f), 30f);
            bool back_out = lastOk && !(Play.Get<ICaves>()?.Inside ?? false);
            if (!lastOk) Walker.Put(front, Walker.Yaw, 0f, false);
            var wrong = new List<string>();
            if (carried != null) wrong.Add("set down at " + carried);
            if (!reached) wrong.Add("the end was not reached on foot");
            if (!inside) wrong.Add("never 'inside' the cave");
            if (!back_out) wrong.Add("no way out, set down outside");
            if (wrong.Count > 0) yield return new Trial.Failed(string.Join(", ", wrong));
        }

        private IEnumerator Animal()
        {
            foreach (PlaceType type in new[] { PlaceType.FoxDen, PlaceType.Clearing, PlaceType.Lake, PlaceType.BearDen })
            {
                if (Heard("met") > 0) break;
                if (!Spots.Nearest(World, type, Walker.Position.x, Walker.Position.z, out MapPlace place, out _)) continue;
                // Short of the middle: not into the den.
                Vector2 to = new Vector2(Walker.Position.x - place.X, Walker.Position.z - place.Z).normalized;
                float keep = type == PlaceType.Lake ? place.Radius + 3f : type == PlaceType.BearDen ? 14f : 6f;
                yield return Attempt(WalkTo(Ground(place.X + to.x * keep, place.Z + to.y * keep), 4f), 14f);
                studio.Drive = default(Controls);
                searching = false;
                for (int turn = 0; turn < 360 && Heard("met") == 0; turn += 60)
                {
                    yield return Face(turn, 2f);
                    yield return Wait(.4f);
                }
            }
            if (Heard("met") == 0) yield return new Trial.Failed("no animal was met");
        }

        private IEnumerator Ruin()
        {
            if (!Spots.Nearest(World, PlaceType.Ruin, Walker.Position.x, Walker.Position.z, out MapPlace ruin, out float far))
                yield return new Trial.Failed("the map has no ruin");
            Report.Note($"the nearest ruin is {far:F0} m away");
            carried = null;
            yield return Nearer(Ground(ruin.X, ruin.Z), "the ruin");
            yield return GoTo(Ground(ruin.X, ruin.Z), Mathf.Max(3f, ruin.Radius * .6f), 50f, "the ruin");
            yield return FaceAt(Ground(ruin.X, ruin.Z) + Vector3.up);
            yield return Wait(3f);
            if (carried != null) yield return new Trial.Failed("set down at " + carried);
            if (Heard("found", nameof(PlaceType.Ruin)) == 0) yield return new Trial.Failed("there, but 'found' Ruin was not told");
        }

        private IEnumerator SaveAndLoad()
        {
            File.Delete(AutoRun.SavePath);
            studio.PageHidden();
            if (!File.Exists(AutoRun.SavePath)) yield return new Trial.Failed("no file was saved");
            AdventureState was = AdventureState.Read(Play.State.Write());
            Vector3 stood = Walker.Position;
            float hour = World.Hour;
            // The same way -continue takes.
            AdventurePlay.Continue(studio, Play.Kit, AutoRun.SavePath);
            List<string> wrong = AutoRules.Differences(was, Play.State);
            if (Mathf.Abs(World.Hour - hour) > .1f) wrong.Add($"hour {hour:F1} before, {World.Hour:F1} after");
            if (Vector3.Distance(stood, Walker.Position) > 1.5f) wrong.Add($"stood {Vector3.Distance(stood, Walker.Position):F1} m elsewhere");
            yield return Wait(3f);
            if (wrong.Count > 0) yield return new Trial.Failed(string.Join("; ", wrong));
        }
    }
}
