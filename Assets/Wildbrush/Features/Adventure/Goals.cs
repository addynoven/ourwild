using System;
using System.Collections.Generic;
using Wildbrush.World;

namespace Wildbrush.Adventure
{
    /// <summary>One quiet line in the sketchbook. Never a must, never with a clock.</summary>
    public sealed class Goal
    {
        public string Id;
        public string Words;
        public Func<AdventureState, bool> Done;
        /// <summary>Goals that come before it. One done early counts all the same.</summary>
        public string[] After = Array.Empty<string>();
    }

    /// <summary>
    /// The arc of the game. Call <see cref="Heard"/> with everything that is told, then <see cref="Reach"/> for
    /// what is newly done; <see cref="Now"/> is the line to show. What is done is kept in Known as "goal_" + id.
    /// </summary>
    public static class Goals
    {
        public const int AllFinds = 24;
        private const float Near = 60f;
        private static readonly List<Goal> all = new List<Goal>();

        public static IReadOnlyList<Goal> All => all;
        public static Goal Of(string id) => all.Find(g => g.Id == id);
        public static bool IsDone(AdventureState state, Goal goal) => state.Known.Contains("goal_" + goal.Id);

        private static void Add(string id, string words, string after, Func<AdventureState, bool> done) =>
            all.Add(new Goal { Id = id, Words = words, Done = done, After = after == null ? Array.Empty<string>() : after.Split(' ') });

        static Goals()
        {
            // The first evening and the morning after: about half an hour.
            Add("fire", "Light the fire", null, s => s.Number("fire") > 0 || Any(s, ItemKind.Meal));
            Add("berries", "Pick a handful of berries", "fire", s => Count(s, "berry_red") + Count(s, "berry_blue") >= 6);
            Add("fish", "Catch a fish", "berries", s => Any(s, ItemKind.Fish));
            Add("cook", "Cook something over the fire", "fish", s => Any(s, ItemKind.Meal));
            Add("sleep", "Sleep until morning", "cook", // Mornings that passed with nobody in a shared valley were not slept.
                s => s.Day - s.Number(AdventureState.DaysAway) > 1);
            Add("plan", "Somebody camped here before. Look around", "sleep", s => s.Known.Contains(Blueprints.All[0].Id));
            Add("kitchen", "Build the small kitchen", "plan", s => s.Built.Contains("kitchen_1"));

            // Getting to know the place.
            Add("workshop", "Find the plan of the shed and build it", "kitchen", s => s.Built.Contains("workshop_1"));
            Add("cave", "It breathes cold between the rocks. Find a cave", "workshop", s => Been(s, PlaceType.Cave) > 0);
            Add("iron", "Bring home some iron", "cave", s => Count(s, "iron") > 0);
            Add("reading", "Make a corner to read", "workshop", s => s.Built.Contains("reading_1"));
            Add("pier", "Lay a few boards out on the water", "workshop", s => s.Built.Contains("pier_1"));
            Add("greenhouse", "Put up glass against the wind", "workshop", s => s.Built.Contains("greenhouse_1"));
            Add("harvest", "Harvest what you have sown", "greenhouse", s => s.Number("did.harvested") > 0);
            Add("bedroom", "Make a room under the roof", "workshop", s => s.Built.Contains("bedroom_1"));
            Add("map", "Draw a map of the valley", "reading", s => Count(s, "map") > 0);

            // The long middle.
            Add("fox", "The fox keeps coming back. Be patient", "kitchen", s => s.Number("fox") >= .999);
            Add("rooms", "Make every room a good one", "reading pier greenhouse bedroom", s => Steps(s, 2) == Rooms(s));
            Add("caves", "Go into every cave", "iron", s => s.Number("map.Cave") > 0 && Been(s, PlaceType.Cave) >= s.Number("map.Cave"));
            Add("parts", "Find three parts for the old radio", "map", s => Count(s, "radio_part") >= AdventureState.TowerParts || s.Known.Contains("tower"));
            Add("tower", "Climb up to the old radio and mend it", "parts", s => s.Known.Contains("tower"));

            // And then there is time.
            Add("finished", "Finish the cabin, room by room", "rooms", s => Steps(s, 3) == Rooms(s));
            Add("finds", "Fill the sketchbook: twenty-four finds", "map", s => s.Number("finds") >= AllFinds);
            Add("all", "Stay a while", "fox caves tower finished finds", s => false);
        }

        /// <summary>So many rooms this house can have: without water before it, no pier.</summary>
        private static int Rooms(AdventureState state) => state.Number(AdventureState.NoPier) > 0 ? 5 : 6;

        private static int Steps(AdventureState state, int step)
        {
            int count = 0;
            foreach (UpgradeCard card in Book.Cards)
                if (card.Step == step && state.Built.Contains(card.Id))
                    count++;
            return count;
        }

        private static int Count(AdventureState state, string item) => Math.Max(state.Find(item)?.Count ?? 0, state.Have(state.Me, item));

        private static bool Any(AdventureState state, ItemKind kind)
        {
            foreach (Entry entry in state.Found)
                if (Items.Of(entry.Id).Kind == kind)
                    return true;
            return false;
        }

        /// <summary>How many different places of this kind one has been to.</summary>
        public static int Been(AdventureState state, PlaceType type) => (int)state.Number("been." + type);

        /// <summary>Once at the start, new or continued: how many places of each kind this map has.</summary>
        public static void Begin(AdventureState state, WorldData world)
        {
            foreach (PlaceType type in Enum.GetValues(typeof(PlaceType)))
            {
                int count = 0;
                foreach (MapPlace _ in Spots.Of(world, type)) count++;
                state.Numbers["map." + type] = count;
            }
            // A save from before may have its pier already, whatever the ground says: it keeps it and its sixth room.
            bool pier = false;
            foreach (string built in state.Built) pier |= built.StartsWith("pier_", StringComparison.Ordinal);
            state.Numbers[AdventureState.NoPier] = pier || WaterAhead(world) ? 0 : 1;
        }

        /// <summary>
        /// Something was told (the words of docs/adventure-code.md, section 2), at this point of the world. The same
        /// place or find told twice counts once.
        /// </summary>
        public static void Heard(AdventureState state, WorldData world, string what, string which, float x, float z)
        {
            switch (what)
            {
                case "caught":
                case "cooked":
                case "crafted":
                case "planted":
                case "harvested":
                case "fed":
                    state.Numbers["did." + what] = state.Number("did." + what) + 1;
                    break;
                case "entered" when which == "cave":
                    Reached(state, world, PlaceType.Cave, x, z);
                    break;
                case "found" when Enum.TryParse(which, out PlaceType type) && Enum.IsDefined(typeof(PlaceType), type):
                    Reached(state, world, type, x, z);
                    break;
                case "found" when !string.IsNullOrEmpty(which) && state.Known.Add("find_" + which):
                    state.Numbers["finds"] = state.Number("finds") + 1;
                    break;
            }
        }

        private static void Reached(AdventureState state, WorldData world, PlaceType type, float x, float z)
        {
            int nearest = -1;
            double best = double.PositiveInfinity;
            for (int i = 0; i < world.Spots.Count; i++)
            {
                MapPlace place = world.Spots[i];
                double far = Math.Sqrt((place.X - x) * (place.X - x) + (place.Z - z) * (place.Z - z));
                if (place.Type != type || far >= best || far > place.Radius + Near) continue;
                best = far;
                nearest = i;
            }
            if (nearest >= 0 && state.Known.Add("been_" + nearest)) state.Numbers["been." + type] = Been(state, type) + 1;
        }

        /// <summary>
        /// Does the pier have water to reach into? It goes out 13 m from the middle of the cabin, and one casts
        /// into the deeper water beyond it. A map without a cabin is taken to have it.
        /// </summary>
        public static bool WaterAhead(WorldData world)
        {
            if (!Spots.First(world, PlaceType.Cabin, out MapPlace cabin)) return true;
            double turn = cabin.Yaw * Math.PI / 180;
            float Ground(float far) => world.Height(cabin.X + (float)Math.Sin(turn) * far, cabin.Z + (float)Math.Cos(turn) * far);
            return Ground(13f) < WorldData.WaterLevel && Ground(20f) < WorldData.WaterLevel - .4f;
        }

        private static bool Ready(AdventureState state, Goal goal)
        {
            bool noPier = state.Number(AdventureState.NoPier) > 0;
            if (noPier && goal.Id == "pier") return false;
            foreach (string before in goal.After)
                if (!(noPier && before == "pier") && !state.Known.Contains("goal_" + before))
                    return false;
            return true;
        }

        /// <summary>The goals newly done since the last call, in order. Once done stays done.</summary>
        public static List<Goal> Reach(AdventureState state)
        {
            var reached = new List<Goal>();
            foreach (Goal goal in all)
                if (!IsDone(state, goal) && goal.Done(state))
                {
                    state.Known.Add("goal_" + goal.Id);
                    reached.Add(goal);
                }
            return reached;
        }

        /// <summary>The quiet line now. Never null.</summary>
        public static Goal Now(AdventureState state)
        {
            foreach (Goal goal in all)
                if (!IsDone(state, goal) && Ready(state, goal))
                    return goal;
            return all[all.Count - 1];
        }

        /// <summary>All that could be done now, for the page of the sketchbook.</summary>
        public static IEnumerable<Goal> Open(AdventureState state)
        {
            foreach (Goal goal in all)
                if (!IsDone(state, goal) && Ready(state, goal))
                    yield return goal;
        }
    }
}
