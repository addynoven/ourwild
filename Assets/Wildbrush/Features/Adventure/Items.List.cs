namespace Wildbrush.Adventure
{
    public static partial class Items
    {
        // Ids are saved: add new ones, never rename one. Models are the file names in Resources/Models.
        private static void Fill()
        {
            Add("wood", "Wood", ItemKind.Material, "LogLying");
            Add("stick", "Stick", ItemKind.Material, "BranchesFallen");
            Add("stone", "Stone", ItemKind.Material, "ItemStone");
            Add("clay", "Clay", ItemKind.Material, "ItemClay");
            Add("resin", "Resin", ItemKind.Material, "ItemResin");
            Add("reed", "Reed", ItemKind.Material, "Reeds");
            Add("bark", "Birch bark", ItemKind.Material, "ItemBark");
            Add("iron", "Iron ore", ItemKind.Material, "ItemIron");
            Add("crystal", "Crystal", ItemKind.Material, "ItemCrystal");
            Add("feather", "Feather", ItemKind.Material, "ItemFeather");
            Add("sand", "Sand", ItemKind.Material);
            Add("berry_red", "Lingonberries", ItemKind.Food, "BushBerry");
            Add("berry_blue", "Blueberries", ItemKind.Food, "BushBlueberry");
            Add("honey", "Honey", ItemKind.Food, "ItemHoney");
            Add("mushroom_brown", "Penny bun", ItemKind.Mushroom, "MushroomBrown");
            Add("mushroom_red", "Fly agaric", ItemKind.Mushroom, "MushroomRed");
            Add("mushroom_gold", "Chanterelle", ItemKind.Mushroom, "MushroomGold");
            Add("mushroom_white", "Parasol", ItemKind.Mushroom, "MushroomWhite");
            Add("mushroom_blue", "Blue milk cap", ItemKind.Mushroom, "MushroomBlue");
            Add("mushroom_glow", "Glowcap", ItemKind.Mushroom, "MushroomGlow");
            Add("herb_mint", "Mint", ItemKind.Plant, "HerbMint");
            Add("herb_thyme", "Thyme", ItemKind.Plant, "HerbThyme");
            Add("herb_nettle", "Nettle", ItemKind.Plant, "HerbNettle");
            Add("flower_blue", "Bellflower", ItemKind.Plant, "FlowerSmall");
            Add("flower_tall", "Fireweed", ItemKind.Plant, "FlowerTall");
            Add("flower_white", "Moon daisy", ItemKind.Plant, "FlowerWhite");
            Add("perch", "Perch", ItemKind.Fish, "FishPerch");
            Add("pike", "Pike", ItemKind.Fish, "FishPike");
            Add("trout", "Trout", ItemKind.Fish, "FishTrout");
            Add("char", "Cave char", ItemKind.Fish, "FishChar");
            Add("seed_carrot", "Carrot seeds", ItemKind.Seed, "ItemSeeds");
            Add("seed_potato", "Seed potatoes", ItemKind.Seed, "ItemSeeds");
            Add("seed_tomato", "Tomato seeds", ItemKind.Seed, "ItemSeeds");
            Add("seed_tea", "Tea seeds", ItemKind.Seed, "ItemSeeds");
            Add("seed_pumpkin", "Pumpkin seeds", ItemKind.Seed, "ItemSeeds");
            Add("carrot", "Carrot", ItemKind.Food, "CropCarrot");
            Add("potato", "Potato", ItemKind.Food, "CropPotato");
            Add("tomato", "Tomato", ItemKind.Food, "CropTomato");
            Add("tea_leaf", "Tea leaves", ItemKind.Food, "CropTea");
            Add("pumpkin", "Pumpkin", ItemKind.Food, "CropPumpkin");
            Add("plank", "Plank", ItemKind.Material, "ItemPlank");
            Add("rope", "Rope", ItemKind.Material, "ItemRope");
            Add("nails", "Nails", ItemKind.Material, "ItemNails");
            Add("glass", "Glass", ItemKind.Material, "ItemGlass");
            Add("cloth", "Woven cloth", ItemKind.Material, "ItemCloth");
            Add("brick", "Brick", ItemKind.Material, "ItemBrick");
            Add("grilled_fish", "Grilled fish", ItemKind.Meal, "MealFish");
            Add("fish_soup", "Fish soup", ItemKind.Meal, "MealBowl");
            Add("mushroom_stew", "Mushroom stew", ItemKind.Meal, "MealBowl");
            Add("berry_jam", "Berry jam", ItemKind.Meal, "MealJar");
            Add("herb_tea", "Herb tea", ItemKind.Meal, "Mug");
            Add("roast_vegetables", "Roast vegetables", ItemKind.Meal, "MealPlate");
            Add("pumpkin_pie", "Pumpkin pie", ItemKind.Meal, "MealPie");
            Add("honey_cake", "Honey cake", ItemKind.Meal, "MealPie");
            Add("rod", "Fishing rod", ItemKind.Tool, "FishingRod", stack: 1);
            Add("rod_fine", "Fine fishing rod", ItemKind.Tool, "FishingRod", stack: 1);
            Add("axe", "Axe", ItemKind.Tool, "Axe", stack: 1);
            Add("axe_steel", "Steel axe", ItemKind.Tool, "Axe", stack: 1);
            Add("lantern", "Lantern", ItemKind.Tool, "Lantern", stack: 1);
            Add("pick", "Pickaxe", ItemKind.Tool, "Pickaxe", stack: 1);
            Add("basket", "Basket", ItemKind.Tool, "Basket", stack: 1);
            Add("backpack", "Backpack", ItemKind.Tool, "Backpack", stack: 1);
            Add("sketchbook", "Sketchbook", ItemKind.Tool, "Sketchbook", stack: 1);
            Add("compass", "Compass", ItemKind.Tool, "Compass", stack: 1);
            Add("watering_can", "Watering can", ItemKind.Tool, "WateringCan", stack: 1);
            Add("mug", "Mug", ItemKind.Tool, "Mug", stack: 1);
            Add("blueprint", "Blueprint", ItemKind.Find, "ItemBlueprint", stack: 1);
            Add("letter", "Old letter", ItemKind.Find, "ItemLetter", stack: 1);
            Add("coin", "Old coin", ItemKind.Find, "ItemCoin", stack: 1);
            Add("radio_part", "Radio part", ItemKind.Find, "ItemRadioPart", stack: 1);
            Add("antler", "Shed antler", ItemKind.Find, "ItemAntler", stack: 1);
            Add("fossil", "Fossil", ItemKind.Find, "ItemFossil", stack: 1);
        }
    }
}
