namespace Wildbrush.Adventure
{
    public static partial class Items
    {
        // The table is docs/adventure-parts.md, section 4. Ids are saved: add new ones, never rename one.
        private static void Fill()
        {
            Add("wood", "Wood", ItemKind.Material, words: "A dry log. The cabin eats them, and so does the fire.");
            Add("stick", "Stick", ItemKind.Material, words: "Lies under every old tree.");
            Add("stone", "Stone", ItemKind.Material, words: "Fits the hand. Walls begin with one.");
            Add("resin", "Resin", ItemKind.Material, words: "Amber drops from hurt pines. Sticks, burns, smells of summer.");
            Add("reed", "Reed", ItemKind.Material, words: "Cut at the water. Turns into rope.");
            Add("moss", "Moss", ItemKind.Material, words: "Soft and green all year. Keeps the wind out of walls.");
            Add("feather", "Feather", ItemKind.Material, words: "Somebody flew off in a hurry.");
            Add("clay", "Clay", ItemKind.Material, words: "Grey banks by the lakes. Warm hands help.");
            Add("iron", "Iron ore", ItemKind.Material, words: "Rusty veins, deep in the caves.");
            Add("crystal", "Crystal", ItemKind.Material, words: "It holds a little light, even in the dark.");
            Add("berry_red", "Lingonberries", ItemKind.Food, words: "Sour now, perfect in jam.");
            Add("berry_blue", "Blueberries", ItemKind.Food, words: "One for the basket, one for me.");
            Add("herb_mint", "Mint", ItemKind.Plant, words: "Cool under the nose. Tea.");
            Add("herb_yarrow", "Yarrow", ItemKind.Plant, words: "Flat white crowns at the forest's edge.");
            Add("flower_blue", "Bluebell", ItemKind.Plant, words: "Rings if you believe it does.");
            Add("flower_white", "Oxeye daisy", ItemKind.Plant, words: "Opens with the sun.");
            Add("mush_bolete", "Penny bun", ItemKind.Mushroom, words: "The one everybody hopes to find.");
            Add("mush_fly", "Fly agaric", ItemKind.Mushroom, words: "Beautiful and not to eat. Gives a red dye.");
            Add("mush_chanterelle", "Chanterelle", ItemKind.Mushroom, words: "Gold under wet leaves.");
            Add("mush_morel", "Morel", ItemKind.Mushroom, words: "A small sponge, a big meal.");
            Add("mush_ink", "Ink cap", ItemKind.Mushroom, words: "Pick it young. Old ones turn to ink.");
            Add("mush_glow", "Glowcap", ItemKind.Mushroom, words: "Lives where no light comes and makes its own.");
            Add("fish_minnow", "Minnow", ItemKind.Fish, "FishMinnow", stack: 10, words: "Tiny, quick, always in company.");
            Add("fish_perch", "Perch", ItemKind.Fish, "FishPerch", stack: 10, words: "Striped like the reeds it hides in.");
            Add("fish_trout", "Trout", ItemKind.Fish, "FishTrout", stack: 10, words: "Likes cold water and early mornings.");
            Add("fish_pike", "Pike", ItemKind.Fish, "FishPike", stack: 10, words: "Waits without moving. Then it does.");
            Add("fish_char", "Arctic char", ItemKind.Fish, "FishChar", stack: 10, words: "Deep, cold, red-bellied. A rare guest.");
            Add("fish_eel", "Eel", ItemKind.Fish, "FishEel", stack: 10, words: "Comes at night and leaves as it likes.");
            Add("seed_carrot", "Carrot seeds", ItemKind.Seed, words: "Smaller than a freckle. Give them a bed.");
            Add("seed_potato", "Seed potato", ItemKind.Seed, words: "It has eyes already. Now it needs earth.");
            Add("seed_tomato", "Tomato seeds", ItemKind.Seed, words: "They dream of July.");
            Add("seed_herb", "Herb seeds", ItemKind.Seed, words: "Shake the paper: it sounds like rain.");
            Add("carrot", "Carrot", ItemKind.Food, words: "Pulled up with a small pop.");
            Add("potato", "Potato", ItemKind.Food, words: "Good with everything. Best from the embers.");
            Add("tomato", "Tomato", ItemKind.Food, words: "Still warm from the glass.");
            Add("grilled_fish", "Grilled fish", ItemKind.Meal, words: "Crisp outside. Eat with fingers.");
            Add("berry_jam", "Berry jam", ItemKind.Meal, words: "Summer in a glass.");
            Add("mushroom_soup", "Mushroom soup", ItemKind.Meal, words: "The forest, but warm.");
            Add("fish_stew", "Fish stew", ItemKind.Meal, words: "Fills the cabin before it fills you.");
            Add("herb_tea", "Herb tea", ItemKind.Meal, words: "Two hands, one mug, no hurry.");
            Add("baked_potato", "Baked potato", ItemKind.Meal, words: "Black outside, gold inside.");
            Add("berry_pie", "Berry pie", ItemKind.Meal, words: "The window sill is for cooling.");
            Add("salad", "Garden salad", ItemKind.Meal, words: "Everything in it was green this morning.");
            Add("plank", "Plank", ItemKind.Material, words: "Straight, more or less.");
            Add("rope", "Rope", ItemKind.Material, words: "Reeds, twisted twice.");
            Add("nail", "Nails", ItemKind.Material, words: "Iron, small and pointed.");
            Add("glass", "Glass", ItemKind.Material, words: "Sand that remembers the fire.");
            Add("lamp_oil", "Lamp oil", ItemKind.Material, words: "Resin, slowly warmed.");
            Add("cloth", "Cloth", ItemKind.Material, words: "Rough, warm, useful.");
            Add("axe", "Axe", ItemKind.Tool, "Axe", stack: 1, words: "Dead wood only. The living trees stay.");
            Add("rod", "Fishing rod", ItemKind.Tool, "FishingRod", stack: 1, words: "Patience with a string on it.");
            Add("lantern", "Lantern", ItemKind.Tool, "Lantern", stack: 1, words: "Takes the night a few steps back.");
            Add("basket", "Basket", ItemKind.Tool, "Basket", stack: 1, words: "Room for five more kinds of things.");
            Add("mug", "Mug", ItemKind.Tool, "Mug", stack: 1, words: "Everything tastes better out of it.");
            Add("pick", "Pick", ItemKind.Tool, "Pick", stack: 1, words: "For ore and crystal.");
            Add("map", "Map", ItemKind.Tool, "MapSheet", stack: 1, words: "It draws itself where I walk.");
            Add("compass", "Compass", ItemKind.Tool, "Compass", stack: 1, words: "Knows the way home.");
            Add("blueprint", "Blueprint", ItemKind.Find, "Blueprint", stack: 10, words: "Somebody planned to build this.");
            Add("letter", "Letter", ItemKind.Find, stack: 10, words: "The ink ran, but it can be read.");
            Add("photo", "Photograph", ItemKind.Find, stack: 5, words: "People at a lake. This lake?");
            Add("old_key", "Old key", ItemKind.Find, stack: 5, words: "Cold, heavy, and it fits something.");
            Add("radio_part", "Radio part", ItemKind.Find, stack: 5, words: "The tower on the hill is missing it.");
            Add("carving", "Carving", ItemKind.Find, stack: 5, words: "A small wooden animal. Somebody had time.");
        }
    }
}
