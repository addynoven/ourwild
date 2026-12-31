using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure
{
    /// <summary>Where something is made. Hands works anywhere, the others stand in the world or the cabin.</summary>
    public enum Station { Hands, Campfire, Stove, Workbench, Greenhouse, Desk }

    /// <summary>These things make that thing, at this place, in this time.</summary>
    public sealed class Recipe
    {
        public string Id;
        public string Name;
        public Station At;
        public Need[] Needs = Array.Empty<Need>();
        /// <summary>The item, or null when this only teaches something (<see cref="Learns"/>).</summary>
        public string Gives;
        public int Count = 1;
        /// <summary>Learned for good when it is made the first time, or null. Say <see cref="AdventureState.Made"/> when it is done.</summary>
        public string Learns;
        /// <summary>Seconds of real time while one waits or does something else; 0 is at once.</summary>
        public float Seconds;
        /// <summary>Known from the start when null; else learned with this id (a blueprint, a card, a find).</summary>
        public string Behind;
    }

    /// <summary>
    /// The one kind of card our cabin, and later every maker's own game, grows with: needs these things and
    /// these cards, then something appears or changes.
    /// </summary>
    public sealed class UpgradeCard
    {
        public string Id;
        public string Name;
        /// <summary>One line on what it gives.</summary>
        public string Words = "";
        public Need[] Needs = Array.Empty<Need>();
        /// <summary>Cards that must be built before.</summary>
        public string[] After = Array.Empty<string>();
        /// <summary>A find that must be known before, or null.</summary>
        public string Behind;
        /// <summary>What appears: a room of the cabin ("kitchen") or a model, and which step of it.</summary>
        public string Shows;
        public int Step = 1;
        /// <summary>What becomes possible: ids of recipes, places or helpers. Every card opens something new.</summary>
        public string[] Opens = Array.Empty<string>();
    }

    /// <summary>All recipes and cards, by id. Filled from Recipes.List.cs and Cards.List.cs.</summary>
    public static partial class Book
    {
        private static readonly List<Recipe> recipes = new List<Recipe>();
        private static readonly List<UpgradeCard> cards = new List<UpgradeCard>();

        static Book()
        {
            FillRecipes();
            FillCards();
        }

        public static IReadOnlyList<Recipe> Recipes => recipes;
        public static IReadOnlyList<UpgradeCard> Cards => cards;
        public static Recipe Recipe(string id) => recipes.Find(r => r.Id == id);
        public static UpgradeCard Card(string id) => cards.Find(c => c.Id == id);

        /// <summary>What an id in a card's Opens means, in words for the player.</summary>
        public static string Opened(string id) =>
            Perks.Words.TryGetValue(id, out string words) ? words : Recipe(id)?.Name ?? Items.Of(id).Name;

        static partial void FillRecipes();
        static partial void FillCards();
    }
}
