using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play.PaperPages
{
    /// <summary>So many of one thing in one cell of a page.</summary>
    internal readonly struct Pile
    {
        public readonly string Item;
        public readonly int Count;

        public Pile(string item, int count)
        {
            Item = item;
            Count = count;
        }
    }

    /// <summary>The rules of the bag and the store: how things lie, how they move, what they are for. No Unity.</summary>
    internal static class Carrying
    {
        private static readonly Dictionary<string, int> place = new Dictionary<string, int>(StringComparer.Ordinal);

        // Tools lie first, then what one eats, then what one builds with.
        private static int Shelf(ItemKind kind)
        {
            switch (kind)
            {
                case ItemKind.Tool: return 0;
                case ItemKind.Meal: return 1;
                case ItemKind.Material: return 2;
                case ItemKind.Food: return 3;
                case ItemKind.Plant: return 4;
                case ItemKind.Mushroom: return 5;
                case ItemKind.Fish: return 6;
                case ItemKind.Seed: return 7;
                default: return 8;
            }
        }

        private static int Place(string item)
        {
            if (place.Count == 0)
                for (int i = 0; i < Items.All.Count; i++) place[Items.All[i].Id] = i;
            return place.TryGetValue(item, out int at) ? at : int.MaxValue;
        }

        private static int Compare(string a, string b)
        {
            int by = Shelf(Items.Of(a).Kind).CompareTo(Shelf(Items.Of(b).Kind));
            if (by == 0) by = Place(a).CompareTo(Place(b));
            return by != 0 ? by : string.CompareOrdinal(a, b);
        }

        /// <summary>One pile for each kind, always in the same order whatever came in first.</summary>
        public static void Kinds(Bag bag, List<Pile> into)
        {
            into.Clear();
            foreach (string item in bag.Order) into.Add(new Pile(item, bag.Count(item)));
            into.Sort((a, b) => Compare(a.Item, b.Item));
        }

        /// <summary>One pile for each place that is taken: a kind has one for every stack begun, the full ones first.</summary>
        public static void Places(Bag bag, List<Pile> into)
        {
            Kinds(bag, into);
            for (int i = 0; i < into.Count; i++)
            {
                int stack = Math.Max(1, Items.Of(into[i].Item).Stack);
                if (into[i].Count <= stack) continue;
                string item = into[i].Item;
                into.Insert(i + 1, new Pile(item, into[i].Count - stack));
                into[i] = new Pile(item, stack);
            }
        }

        /// <summary>From one into the other, as many as fit. What does not fit stays where it was.</summary>
        public static int Move(Bag from, Bag to, string item, int count)
        {
            count = Math.Min(count, Math.Min(from.Count(item), to.Room(item)));
            if (count <= 0) return 0;
            return to.Add(item, from.Take(item, count));
        }

        /// <summary>Does this stay in the bag for a day outside? Tools and meals; seeds once there are beds for them.</summary>
        public static bool ForToday(AdventureState state, string item)
        {
            switch (Items.Of(item).Kind)
            {
                case ItemKind.Tool:
                case ItemKind.Meal: return true;
                case ItemKind.Seed: return state.Built.Contains("greenhouse_1");
                default: return item == state.Me.Held;
            }
        }

        /// <summary>Everything not for today into the store. Says what went, in piles.</summary>
        public static List<Pile> PutAway(AdventureState state, Player player)
        {
            var kinds = new List<Pile>();
            var went = new List<Pile>();
            Kinds(player.Bag, kinds);
            foreach (Pile pile in kinds)
            {
                if (ForToday(state, pile.Item)) continue;
                int moved = Move(player.Bag, state.Store, pile.Item, pile.Count);
                if (moved > 0) went.Add(new Pile(pile.Item, moved));
            }
            return went;
        }

        /// <summary>
        /// What a thing is good for, in small words: what can be made of it by now, then the rooms that wait
        /// for it. Nothing that is still a secret.
        /// </summary>
        public static List<string> Uses(AdventureState state, string item, int most = 5)
        {
            List<string> uses = new List<string>(), rooms = new List<string>();
            foreach (Recipe recipe in Book.Recipes)
                if (state.Learned(recipe.Behind) && !Workshop.Spent(state, recipe) && Asks(recipe.Needs, item))
                    Put(uses, recipe.Name);
            foreach (UpgradeCard card in Book.Cards)
                if (state.Open(card) && Asks(card.Needs, item))
                    Put(rooms, House.NameOf(card));
            // A long list keeps two of its rooms: they are what one saves for.
            bool more = uses.Count + rooms.Count > most;
            if (more)
            {
                int keep = Math.Min(2, rooms.Count);
                if (uses.Count > most - keep) uses.RemoveRange(most - keep, uses.Count - most + keep);
                if (rooms.Count > most - uses.Count) rooms.RemoveRange(most - uses.Count, rooms.Count - most + uses.Count);
            }
            uses.AddRange(rooms);
            if (more) uses.Add("more");
            return uses;
        }

        /// <summary>What a meal does for a while, in words; null for what is no meal.</summary>
        public static string Kindly(string item)
        {
            Kindness kindness = Meals.Of(item);
            if (kindness == null) return null;
            string what;
            switch (kindness.Id)
            {
                case "walk": what = "lighter feet"; break;
                case "hands": what = "quicker hands when making things"; break;
                case "bite": what = "fish that bite sooner"; break;
                case "night": what = "a lantern that reaches further"; break;
                case "eyes": what = "a sharp eye for berries and mushrooms"; break;
                case "strong": what = "stronger arms"; break;
                case "quiet": what = "animals that are less shy"; break;
                default: what = "a warm belly"; break;
            }
            return $"{Math.Round(kindness.Hours)} hours of {what}";
        }

        private static bool Asks(Need[] needs, string item)
        {
            foreach (Need need in needs)
                if (need.Item == item)
                    return true;
            return false;
        }

        private static void Put(List<string> into, string name)
        {
            name = (name ?? "").ToLowerInvariant();
            if (name.Length > 0 && !into.Contains(name)) into.Add(name);
        }
    }
}
