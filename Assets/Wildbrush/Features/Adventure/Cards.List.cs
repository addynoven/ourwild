using System;
using System.Collections.Generic;
using Wildbrush.World;

namespace Wildbrush.Adventure
{
    public static partial class Book
    {
        private static string[] Ids(params string[] ids) => ids;

        private static void Card(string room, int step, string name, string words, string behind, string[] after, string[] opens, params Need[] needs) =>
            cards.Add(new UpgradeCard
            {
                Id = room + "_" + step, Name = name, Words = words, Shows = room, Step = step,
                Behind = behind, After = after, Opens = opens, Needs = needs
            });

        // What each costs in minutes is checked and printed by RulesTests: change a number here, then run them.
        static partial void FillCards()
        {
            // Step 1: a roof, a fire, something second-hand. 10 to 15 minutes each.
            Card("kitchen", 1, "A small kitchen", "An old stove, a shelf, a place for the pot.", "plan_kitchen", Ids(),
                Ids("fish_stew", "berry_jam", "store_shelf"),
                N("wood", 12), N("stone", 12), N("clay", 4));
            Card("workshop", 1, "A shed with a bench", "Boards, nails and glass begin here.", "plan_workshop", Ids("kitchen_1"),
                Ids("plank", "nail", "cloth", "glass", "lamp_oil", "pick"),
                N("wood", 14), N("stone", 8), N("rope", 2), N("resin", 3));
            Card("reading", 1, "A corner to read", "A chair, a lamp, a desk under the window.", "plan_reading", Ids(),
                Ids("map", "store_books"),
                N("wood", 12), N("moss", 10), N("feather", 4));
            Card("pier", 1, "A few boards on the water", "Deep enough for bigger fish.", "plan_pier", Ids(),
                Ids("bait_minnow"),
                N("wood", 18), N("stone", 10), N("rope", 5));
            Card("greenhouse", 1, "Glass against the wind", "Two beds, and the first green in rows.", "plan_greenhouse", Ids("kitchen_1", "workshop_1"),
                Ids("seed_carrot", "seed_potato"),
                N("plank", 12), N("glass", 6), N("clay", 4));
            Card("bedroom", 1, "A room under the roof", "A real bed. The mornings begin lighter.", "plan_bedroom", Ids("kitchen_1", "workshop_1"),
                Ids("rested", "bag_belt"),
                N("plank", 14), N("cloth", 2), N("feather", 5));

            // Step 2: well made. 20 to 30 minutes each.
            Card("workshop", 2, "A proper workshop", "Every tool has its nail, and an edge again.", null, Ids("workshop_1"),
                Ids("axe_fine", "rod_fine", "plank_fine"),
                N("plank", 22), N("nail", 18), N("stone", 16), N("lamp_oil", 2));
            Card("kitchen", 2, "A kitchen that smells of pie", "A tiled stove, and a pantry behind the door.", null, Ids("kitchen_1", "workshop_1"),
                Ids("berry_pie", "store_pantry"),
                N("clay", 10), N("plank", 16), N("nail", 12), N("herb_mint", 6));
            Card("pier", 2, "A pier with a bench", "Feet over the water, a lamp for late evenings.", null, Ids("pier_1", "workshop_1"),
                Ids("bait_feather"),
                N("plank", 22), N("nail", 12), N("rope", 7), N("lamp_oil", 2));
            Card("reading", 2, "Shelves up to the ceiling", "Books, ink, and room to spread out a map.", null, Ids("reading_1", "workshop_1"),
                Ids("compass", "draw_plans"),
                N("plank", 16), N("cloth", 2), N("mush_ink", 4), N("nail", 6));
            Card("greenhouse", 2, "Four beds and a bench", "Tomatoes like it here. So do I.", null, Ids("greenhouse_1", "workshop_1"),
                Ids("seed_tomato", "seed_herb", "salad"),
                N("glass", 15), N("plank", 14), N("nail", 12), N("moss", 8));
            Card("bedroom", 2, "Quilts and a round window", "Sleep as long as you like, wake when you want.", null, Ids("bedroom_1"),
                Ids("sleep_any"),
                N("cloth", 3), N("feather", 8), N("plank", 14), N("flower_white", 8), N("glass", 3));

            // Step 3: rich and finished, the picture one takes. About 40 minutes each.
            Card("workshop", 3, "The good workshop", "A small forge, and a pack that carries more.", "plan_forge", Ids("workshop_2"),
                Ids("pick_fine", "glass_fine", "nail_fine", "bag_pack"),
                N("nail", 30), N("clay", 10), N("plank", 30), N("cloth", 3), N("stone", 24));
            Card("kitchen", 3, "The long table", "Copper, warm lamps, a chair for everybody.", null, Ids("kitchen_2"),
                Ids("long_table"),
                N("plank", 30), N("nail", 18), N("clay", 8), N("crystal", 3), N("mush_fly", 4));
            Card("pier", 3, "Lights along the water", "The fish come to look. So does the fox.", null, Ids("pier_2"),
                Ids("bait_glow"),
                N("plank", 40), N("lamp_oil", 5), N("mush_glow", 8), N("rope", 10), N("nail", 24));
            Card("greenhouse", 3, "A garden under glass", "Six beds, warm all year, a vine along the ridge.", "plan_glasshouse", Ids("greenhouse_2"),
                Ids("grow_warm"),
                N("glass", 21), N("plank", 20), N("nail", 12), N("crystal", 3), N("herb_yarrow", 6));
            Card("reading", 3, "The library", "A radio on the desk, and maps of everything further out.", null, Ids("reading_2"),
                Ids("radio", "map_wide"),
                N("plank", 38), N("cloth", 3), N("crystal", 4), N("lamp_oil", 2), N("mush_ink", 6));
            Card("bedroom", 3, "A window for the stars", "A telescope, and quilts in blue and red.", "plan_stars", Ids("bedroom_2"),
                Ids("telescope"),
                N("glass", 6), N("crystal", 4), N("cloth", 4), N("plank", 20), N("flower_blue", 10), N("feather", 8));
        }
    }

    /// <summary>
    /// What the cabin gives besides recipes. All are ids in <see cref="AdventureState.Known"/>; a part asks
    /// for a number here, or for the id.
    /// </summary>
    public static class Perks
    {
        public const int Bag = 12, Store = 60;

        /// <summary>Everything a card opens that is neither a recipe nor a thing, in words.</summary>
        public static readonly IReadOnlyDictionary<string, string> Words = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["store_shelf"] = "A shelf: 20 more places in the store",
            ["store_books"] = "A chest under the desk: 20 more places",
            ["store_pantry"] = "A pantry: 40 more places in the store",
            ["bag_basket"] = "A basket: room for four more kinds, and more at each picking",
            ["bag_belt"] = "A belt with pockets: 4 more places",
            ["bag_pack"] = "A real pack: 8 more places",
            ["bait_minnow"] = "Minnows as bait: perch and pike bite sooner",
            ["bait_feather"] = "Feather flies: trout and char come up",
            ["bait_glow"] = "Glowing bait: eels, and big ones at night",
            ["rested"] = "Slept well: lighter feet every morning",
            ["sleep_any"] = "Wake at dawn, at noon or in the evening",
            ["long_table"] = "Meals do good for half as long again",
            ["grow_warm"] = "Everything grows twice as fast",
            ["draw_plans"] = "Draw the plans nobody left behind",
            ["map_wide"] = "The map shows what lies beyond the hills",
            ["radio"] = "Music, and tomorrow's weather",
            ["telescope"] = "See far places from the window, and the stars"
        };

        private const double Richer = 1.5;
        private static readonly string[] scarce = { "iron", "crystal", "reed", "clay", "mush_glow" };

        /// <summary>Which knowledge makes which thing come easier, and by how much.</summary>
        private static readonly (string known, float times, string[] items)[] easier =
        {
            ("axe_fine", 1.5f, new[] { "wood", "resin" }),
            ("bag_basket", 1.5f, new[] { "reed", "moss", "feather", "herb_mint", "herb_yarrow", "flower_blue", "flower_white", "berry_red", "berry_blue",
                "mush_bolete", "mush_fly", "mush_chanterelle", "mush_morel", "mush_ink", "mush_glow" }),
            ("pick_fine", 2f, new[] { "iron", "crystal", "stone" }),
            ("rod_fine", 1.3f, new[] { "fish_minnow", "fish_perch", "fish_trout", "fish_pike", "fish_char", "fish_eel" }),
            ("bait_minnow", 1.5f, new[] { "fish_perch", "fish_pike" }),
            ("bait_feather", 1.5f, new[] { "fish_trout", "fish_char" }),
            ("bait_glow", 2f, new[] { "fish_eel" })
        };

        /// <summary>
        /// How much more of this a deed brings, or how much sooner a fish bites: 1 at first. For whole things
        /// round by chance: floor(Yield + random).
        /// </summary>
        public static float Yield(AdventureState state, string item)
        {
            // A map has only so many veins and reed beds: what runs short comes richer, and by as much richer
            // for more players as their costs grow.
            float times = Array.IndexOf(scarce, item) >= 0 ? (float)(Richer * AdventureState.Share(state.Players.Count)) : 1f;
            foreach ((string known, float more, string[] items) in easier)
                if (state.Known.Contains(known) && Array.IndexOf(items, item) >= 0)
                    times *= more;
            return times;
        }

        public static int BagPlaces(AdventureState state) =>
            Bag + (state.Known.Contains("bag_basket") ? 5 : 0) + (state.Known.Contains("bag_belt") ? 4 : 0) + (state.Known.Contains("bag_pack") ? 8 : 0);

        public static int StorePlaces(AdventureState state) =>
            Store + (state.Known.Contains("store_shelf") ? 20 : 0) + (state.Known.Contains("store_books") ? 20 : 0) + (state.Known.Contains("store_pantry") ? 40 : 0);

        /// <summary>Give bags and store the places they have by now. Build and Made do it by themselves.</summary>
        public static void Settle(AdventureState state)
        {
            foreach (Player player in state.Players) player.Bag.Places = Math.Max(player.Bag.Places, BagPlaces(state));
            state.Store.Places = Math.Max(state.Store.Places, StorePlaces(state));
        }
    }

    /// <summary>A plan somebody left in the forest. Found, its id goes into <see cref="AdventureState.Known"/>.</summary>
    public sealed class Blueprint
    {
        public string Id;
        public string Name;
        /// <summary>What stands on its back.</summary>
        public string Words;
        /// <summary>Where it likes to lie. <see cref="Blueprints.Next"/> gives another when a map has no such place.</summary>
        public PlaceType Lies;
        /// <summary>Can also be drawn at the desk once the shelves are built.</summary>
        public bool Drawn;
    }

    /// <summary>All plans, in the order they are best found.</summary>
    public static class Blueprints
    {
        private static readonly Blueprint[] all =
        {
            Plan("plan_kitchen", "Plan of a kitchen", PlaceType.Camp, false, "For the stove we always wanted."),
            Plan("plan_workshop", "Plan of a shed", PlaceType.Quarry, false, "Bench by the window. The light matters."),
            Plan("plan_reading", "Plan of a reading corner", PlaceType.Ruin, false, "One chair is enough. Two are better."),
            Plan("plan_pier", "Plan of a pier", PlaceType.Pier, false, "Ten steps out, then sit down."),
            Plan("plan_greenhouse", "Plan of a greenhouse", PlaceType.Clearing, false, "South side. Mind the wind."),
            Plan("plan_bedroom", "Plan of a room under the roof", PlaceType.RadioTower, false, "So we hear the rain."),
            Plan("plan_forge", "Plan of a small forge", PlaceType.Cave, true, "Good iron deserves a good fire."),
            Plan("plan_glasshouse", "Plan of a glass garden", PlaceType.Ruin, true, "Imagine it in the snow."),
            Plan("plan_stars", "Plan of a round window", PlaceType.Lighthouse, true, "It has to face north.")
        };

        private static Blueprint Plan(string id, string name, PlaceType lies, bool drawn, string words) =>
            new Blueprint { Id = id, Name = name, Lies = lies, Drawn = drawn, Words = words };

        public static IReadOnlyList<Blueprint> All => all;
        public static Blueprint Of(string id) => Array.Find(all, p => p.Id == id);

        /// <summary>
        /// The plan to be found at a place now, whatever the map looks like: the kitchen first, then of the plans
        /// one cannot do without the one that likes this kind of place, else the next; the drawn ones come last.
        /// Null when all are known. Add its Id to Known.
        /// </summary>
        public static Blueprint Next(AdventureState state, PlaceType at)
        {
            Blueprint next = null;
            foreach (Blueprint plan in all)
            {
                if (state.Known.Contains(plan.Id)) continue;
                if (next != null && next.Drawn != plan.Drawn) break;
                if (plan == all[0] || plan.Lies == at) return plan;
                next ??= plan;
            }
            return next;
        }
    }
}
