using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure
{
    public static partial class Book
    {
        /// <summary>
        /// What must be built before one can work at this kind of place; null: it is there from the start.
        /// The stove also does what a campfire does, and what hands can do goes everywhere (<see cref="Works"/>).
        /// </summary>
        public static string Brings(Station station)
        {
            switch (station)
            {
                case Station.Stove: return "kitchen_1";
                case Station.Workbench: return "workshop_1";
                case Station.Greenhouse: return "greenhouse_1";
                case Station.Desk: return "reading_1";
                default: return null;
            }
        }

        /// <summary>May this be made while standing here?</summary>
        public static bool Works(Recipe recipe, Station here) =>
            recipe.At == here || recipe.At == Station.Hands || recipe.At == Station.Campfire && here == Station.Stove;

        private static Need N(string item, int count = 1) => new Need(item, count);

        private static Need[] Things(params Need[] needs) => needs;

        /// <summary>One that is known from the start.</summary>
        private static Recipe Make(string id, string name, Station at, float seconds, string gives, int count, params Need[] needs)
        {
            var recipe = new Recipe { Id = id, Name = name, At = at, Seconds = seconds, Gives = gives, Count = count, Needs = needs };
            recipes.Add(recipe);
            return recipe;
        }

        /// <summary>One that a card opens: the card has the recipe's id in its Opens.</summary>
        private static Recipe Later(string id, string name, Station at, float seconds, string gives, int count, params Need[] needs)
        {
            Recipe recipe = Make(id, name, at, seconds, gives, count, needs);
            recipe.Behind = id;
            return recipe;
        }

        /// <summary>One that gives no thing but is learned once, for good. <paramref name="behind"/>: what opens it.</summary>
        private static void Learn(string id, string name, Station at, float seconds, string learns, string behind, params Need[] needs)
        {
            Recipe recipe = Make(id, name, at, seconds, null, 0, needs);
            recipe.Learns = learns;
            recipe.Behind = behind;
        }

        static partial void FillRecipes()
        {
            // By hand, anywhere.
            Make("rope", "Rope", Station.Hands, 4, "rope", 1, N("reed", 2));
            Make("rod", "Fishing rod", Station.Hands, 6, "rod", 1, N("stick", 3), N("rope"));
            Make("basket", "Basket", Station.Hands, 10, "basket", 1, N("reed", 10), N("stick", 4)).Learns = "bag_basket";
            Later("salad", "Garden salad", Station.Hands, 8, "salad", 1, N("carrot"), N("tomato"), N("herb_mint"));
            // A garden never runs out: what grew gives its own seeds.
            Later("seed_carrot", "Carrot seeds", Station.Hands, 4, "seed_carrot", 3, N("carrot"));
            Later("seed_potato", "Seed potatoes", Station.Hands, 4, "seed_potato", 3, N("potato"));
            Later("seed_tomato", "Tomato seeds", Station.Hands, 4, "seed_tomato", 3, N("tomato"));
            Later("seed_herb", "Herb seeds", Station.Hands, 4, "seed_herb", 3, N("herb_mint"), N("herb_yarrow"));

            // Over the fire. Every fish can be grilled; a big one feeds more.
            Make("grilled_fish", "Grilled perch", Station.Campfire, 25, "grilled_fish", 1, N("fish_perch"));
            Make("grilled_minnow", "Minnows on a stick", Station.Campfire, 15, "grilled_fish", 1, N("fish_minnow", 3), N("stick"));
            Make("grilled_trout", "Grilled trout", Station.Campfire, 30, "grilled_fish", 1, N("fish_trout"));
            Make("grilled_pike", "Grilled pike", Station.Campfire, 45, "grilled_fish", 3, N("fish_pike"));
            Make("grilled_char", "Grilled char with yarrow", Station.Campfire, 40, "grilled_fish", 2, N("fish_char"), N("herb_yarrow"));
            Make("grilled_eel", "Smoked eel", Station.Campfire, 60, "grilled_fish", 2, N("fish_eel"), N("wood"));
            Make("baked_potato", "Baked potato", Station.Campfire, 40, "baked_potato", 1, N("potato"));
            Make("herb_tea", "Herb tea", Station.Campfire, 20, "herb_tea", 1, N("herb_mint", 2), N("herb_yarrow"));
            Make("mushroom_soup", "Mushroom soup", Station.Campfire, 45, "mushroom_soup", 1, N("mush_bolete"), N("mush_chanterelle", 2));

            // On the stove.
            Later("berry_jam", "Berry jam", Station.Stove, 60, "berry_jam", 2, N("berry_red", 8), N("berry_blue", 4));
            Later("fish_stew", "Fish stew", Station.Stove, 80, "fish_stew", 2, N("fish_perch"), N("fish_trout"), N("mush_morel"));
            Later("berry_pie", "Berry pie", Station.Stove, 90, "berry_pie", 2, N("berry_blue", 8), N("potato", 2));

            // At the workbench.
            Later("plank", "Planks", Station.Workbench, 5, "plank", 2, N("wood"));
            Later("nail", "Nails", Station.Workbench, 8, "nail", 6, N("iron"));
            Later("cloth", "Cloth", Station.Workbench, 12, "cloth", 1, N("reed", 3), N("moss", 2));
            Later("glass", "Glass", Station.Workbench, 15, "glass", 3, N("stone", 3), N("resin"));
            Later("lamp_oil", "Lamp oil", Station.Workbench, 20, "lamp_oil", 1, N("resin", 2));
            Later("plank_fine", "Planks, sawn thin", Station.Workbench, 6, "plank", 3, N("wood"));
            Later("nail_fine", "Nails from the forge", Station.Workbench, 10, "nail", 10, N("iron"));
            Later("glass_fine", "Glass from the forge", Station.Workbench, 18, "glass", 5, N("stone", 3), N("resin"));
            Later("pick", "Pick", Station.Workbench, 15, "pick", 1, N("stone", 4), N("stick", 2), N("rope"));
            Learn("axe_fine", "A sharper axe", Station.Workbench, 30, "axe_fine", "axe_fine", N("iron", 2), N("stone", 4), N("cloth"));
            Learn("rod_fine", "A longer rod", Station.Workbench, 30, "rod_fine", "rod_fine", N("rope", 3), N("feather", 2), N("iron"));
            Learn("pick_fine", "A harder pick", Station.Workbench, 40, "pick_fine", "pick_fine", N("iron", 3), N("crystal"), N("wood", 2));

            // At the desk. A plan that hides too well can be drawn, so no map ever keeps one from a room.
            Later("map", "Map", Station.Desk, 30, "map", 1, N("cloth"), N("mush_ink", 2), N("feather"));
            Later("compass", "Compass", Station.Desk, 30, "compass", 1, N("iron"), N("glass"), N("crystal"));
            foreach (Blueprint plan in Blueprints.All)
                if (plan.Drawn)
                    Learn("draw_" + plan.Id.Substring(5), "Draw: " + plan.Name, Station.Desk, 60, plan.Id, "draw_plans", N("mush_ink", 3), N("feather"), N("cloth"));
        }
    }

    /// <summary>
    /// Something small and good that lasts a while after a meal. Nobody ever has to eat. A part asks
    /// <see cref="AdventureState.Kind"/> and gets 0, or how much of it there is now.
    /// </summary>
    public sealed class Kindness
    {
        /// <summary>walk: faster on foot; eyes: berries and mushrooms glint a little; bite: fish bite sooner; hands:
        /// things are made faster; strong: fewer strokes with axe and pick; night: the lantern reaches further;
        /// quiet: animals are less shy.</summary>
        public string Id;
        /// <summary>What is said when one has eaten.</summary>
        public string Words;
        /// <summary>Hours of the game's day.</summary>
        public float Hours;
        /// <summary>A share: .1 is a tenth faster, further, sooner.</summary>
        public float Much;
    }

    /// <summary>What each meal is good for.</summary>
    public static class Meals
    {
        private static readonly Dictionary<string, Kindness> all = new Dictionary<string, Kindness>(StringComparer.Ordinal)
        {
            ["grilled_fish"] = new Kindness { Id = "walk", Hours = 10, Much = .08f, Words = "Light feet for a while." },
            ["baked_potato"] = new Kindness { Id = "hands", Hours = 12, Much = .25f, Words = "Warm hands work faster." },
            ["herb_tea"] = new Kindness { Id = "bite", Hours = 12, Much = .25f, Words = "Calm enough for the fish." },
            ["mushroom_soup"] = new Kindness { Id = "night", Hours = 14, Much = .3f, Words = "The dark seems thinner." },
            ["berry_jam"] = new Kindness { Id = "eyes", Hours = 14, Much = .3f, Words = "Now I see berries everywhere." },
            ["fish_stew"] = new Kindness { Id = "strong", Hours = 16, Much = .25f, Words = "Strong arms until evening." },
            ["salad"] = new Kindness { Id = "quiet", Hours = 16, Much = .3f, Words = "The forest minds me less." },
            ["berry_pie"] = new Kindness { Id = "walk", Hours = 20, Much = .12f, Words = "I could walk around the whole lake." }
        };

        public static IReadOnlyDictionary<string, Kindness> All => all;
        /// <summary>Null for what is no meal.</summary>
        public static Kindness Of(string item) => item != null && all.TryGetValue(item, out Kindness kindness) ? kindness : null;
    }
}
