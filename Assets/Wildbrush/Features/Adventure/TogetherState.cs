using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure
{
    /// <summary>A number that changed: <see cref="Add"/>, then <see cref="Value"/> is added, else it is the new one.</summary>
    public readonly struct NumberChange
    {
        public readonly string Name;
        public readonly bool Add;
        public readonly double Value;

        public NumberChange(string name, bool add, double value)
        {
            Name = name;
            Add = add;
            Value = value;
        }
    }

    /// <summary>What differs between two copies of the shared things (docs/adventure-together.md, section 3).</summary>
    public sealed class TogetherChanges
    {
        /// <summary>The store: item and plus or minus.</summary>
        public readonly List<Need> Store = new List<Need>();
        /// <summary>The store's places now, or 0 when they are as they were.</summary>
        public int Places;
        public readonly List<string> Built = new List<string>(), Known = new List<string>();
        /// <summary>The sketchbook: <see cref="Entry.Count"/> is what is added.</summary>
        public readonly List<Entry> Found = new List<Entry>();
        public readonly List<NumberChange> Numbers = new List<NumberChange>();

        public bool Empty => Store.Count == 0 && Places == 0 && Built.Count == 0 && Known.Count == 0 && Found.Count == 0 && Numbers.Count == 0;
    }

    /// <summary>
    /// The things all players of one adventure share, as a copy of their own: the agreed one is kept beside the
    /// game's <see cref="AdventureState"/> and the two are compared. Rules only, no Unity.
    /// </summary>
    public sealed class TogetherShared
    {
        public readonly Dictionary<string, int> Store = new Dictionary<string, int>(StringComparer.Ordinal);
        public int Places;
        public readonly HashSet<string> Built = new HashSet<string>(StringComparer.Ordinal), Known = new HashSet<string>(StringComparer.Ordinal);
        public readonly Dictionary<string, (int day, int count)> Found = new Dictionary<string, (int, int)>(StringComparer.Ordinal);
        public readonly Dictionary<string, double> Numbers = new Dictionary<string, double>(StringComparer.Ordinal);

        /// <summary>Counted up: two who count at the same time both count.</summary>
        private static bool Counter(string name) =>
            name.StartsWith("did.", StringComparison.Ordinal) || name.StartsWith("journal.met.", StringComparison.Ordinal) || name == "fish.caught" || name == "let_go";

        /// <summary>Each game counts these from the map by itself.</summary>
        private static bool Local(string name) => name.StartsWith("map.", StringComparison.Ordinal);

        public static TogetherShared Of(AdventureState state)
        {
            var copy = new TogetherShared { Places = state.Store.Places };
            foreach (string item in state.Store.Order) copy.Store[item] = state.Store.Count(item);
            copy.Built.UnionWith(state.Built);
            copy.Known.UnionWith(state.Known);
            foreach (Entry entry in state.Found) copy.Found[entry.Id] = (entry.Day, entry.Count);
            foreach (KeyValuePair<string, double> pair in state.Numbers)
                if (!Local(pair.Key))
                    copy.Numbers[pair.Key] = pair.Value;
            return copy;
        }

        public TogetherShared Clone()
        {
            var copy = new TogetherShared { Places = Places };
            foreach (KeyValuePair<string, int> pair in Store) copy.Store[pair.Key] = pair.Value;
            copy.Built.UnionWith(Built);
            copy.Known.UnionWith(Known);
            foreach (KeyValuePair<string, (int, int)> pair in Found) copy.Found[pair.Key] = pair.Value;
            foreach (KeyValuePair<string, double> pair in Numbers) copy.Numbers[pair.Key] = pair.Value;
            return copy;
        }

        /// <summary>What has to be done to <paramref name="before"/> to get this.</summary>
        public TogetherChanges Since(TogetherShared before)
        {
            var changes = new TogetherChanges { Places = Places != before.Places ? Places : 0 };
            foreach (KeyValuePair<string, int> pair in Store)
            {
                before.Store.TryGetValue(pair.Key, out int was);
                if (pair.Value != was) changes.Store.Add(new Need(pair.Key, pair.Value - was));
            }
            foreach (KeyValuePair<string, int> pair in before.Store)
                if (!Store.ContainsKey(pair.Key))
                    changes.Store.Add(new Need(pair.Key, -pair.Value));
            foreach (string one in Built)
                if (!before.Built.Contains(one))
                    changes.Built.Add(one);
            foreach (string one in Known)
                if (!before.Known.Contains(one))
                    changes.Known.Add(one);
            foreach (KeyValuePair<string, (int day, int count)> pair in Found)
            {
                bool had = before.Found.TryGetValue(pair.Key, out (int day, int count) was);
                if (!had || pair.Value.count > was.count)
                    changes.Found.Add(new Entry { Id = pair.Key, Day = pair.Value.day, Count = pair.Value.count - (had ? was.count : 0) });
            }
            foreach (KeyValuePair<string, double> pair in Numbers)
            {
                bool had = before.Numbers.TryGetValue(pair.Key, out double was);
                if (had && was == pair.Value) continue;
                bool add = Counter(pair.Key);
                changes.Numbers.Add(new NumberChange(pair.Key, add, add ? pair.Value - was : pair.Value));
            }
            return changes;
        }

        /// <summary>Changes onto a copy. The store never goes below zero.</summary>
        public void Apply(TogetherChanges changes)
        {
            if (changes.Places > 0) Places = changes.Places;
            foreach (Need need in changes.Store)
            {
                Store.TryGetValue(need.Item, out int was);
                int now = Math.Max(0, was + need.Count);
                if (now == 0) Store.Remove(need.Item);
                else Store[need.Item] = now;
            }
            Built.UnionWith(changes.Built);
            Known.UnionWith(changes.Known);
            foreach (Entry entry in changes.Found)
            {
                bool had = Found.TryGetValue(entry.Id, out (int day, int count) was);
                Found[entry.Id] = (had ? was.day : entry.Day, was.count + entry.Count);
            }
            foreach (NumberChange change in changes.Numbers)
            {
                Numbers.TryGetValue(change.Name, out double was);
                Numbers[change.Name] = change.Add ? was + change.Value : change.Value;
            }
        }

        /// <summary>Make the game's state show this copy. Nothing else of the state is touched.</summary>
        public void PutInto(AdventureState state)
        {
            state.Built.UnionWith(Built);
            state.Built.IntersectWith(Built);
            state.Known.UnionWith(Known);
            state.Known.IntersectWith(Known);
            state.Store.Places = Math.Max(1, Places);
            var gone = new List<string>();
            foreach (string item in state.Store.Order)
                if (!Store.ContainsKey(item))
                    gone.Add(item);
            foreach (string item in gone) state.Store.Take(item, int.MaxValue);
            foreach (KeyValuePair<string, int> pair in Store)
            {
                int more = pair.Value - state.Store.Count(pair.Key);
                if (more < 0) state.Store.Take(pair.Key, -more);
                else if (more > 0) TogetherRules.PutInStore(state.Store, pair.Key, more);
            }
            state.Found.RemoveAll(e => !Found.ContainsKey(e.Id));
            foreach (KeyValuePair<string, (int day, int count)> pair in Found)
            {
                Entry entry = state.Find(pair.Key);
                if (entry == null) state.Found.Add(entry = new Entry { Id = pair.Key });
                entry.Day = pair.Value.day;
                entry.Count = pair.Value.count;
            }
            var numbers = new List<string>();
            foreach (string name in state.Numbers.Keys)
                if (!Local(name) && !Numbers.ContainsKey(name))
                    numbers.Add(name);
            foreach (string name in numbers) state.Numbers.Remove(name);
            foreach (KeyValuePair<string, double> pair in Numbers) state.Numbers[pair.Key] = pair.Value;
            Perks.Settle(state);
        }
    }

    public static class TogetherRules
    {
        /// <summary>All of them, with places made for what does not fit: nothing is ever lost.</summary>
        public static void PutInStore(Bag store, string item, int count)
        {
            count -= store.Add(item, count);
            while (count > 0 && store.Places < 100000)
            {
                store.Places++;
                count -= store.Add(item, count);
            }
        }

        /// <summary>What the host could not take, back to the one who wished: the bag, then the store.</summary>
        public static void GiveBack(AdventureState state, IEnumerable<Need> given)
        {
            foreach (Need need in given)
            {
                int rest = need.Count - state.Me.Bag.Add(need.Item, need.Count);
                if (rest > 0) PutInStore(state.Store, need.Item, rest);
            }
        }

        /// <summary>
        /// The host takes a wish into its own state. Says what is given back to the one who wished: what was paid
        /// for a card that is built already, and what did not fit into the store.
        /// <paramref name="players"/>: how many were playing when it was wished, which is what it cost.
        /// </summary>
        public static List<Need> Take(AdventureState state, TogetherChanges wish, int players)
        {
            var given = new List<Need>();
            var store = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (Need need in wish.Store) store[need.Item] = need.Count;
            var brought = new HashSet<string>(StringComparer.Ordinal);
            foreach (string id in wish.Built)
            {
                UpgradeCard card = Card(id);
                if (card == null) continue;
                if (state.Built.Contains(id))
                {
                    foreach (Need need in card.Needs) Refund(store, given, need.Item, AdventureState.Cost(need, players));
                    // The first seeds came with the first building of it, not twice.
                    foreach (string opened in card.Opens)
                        if (Items.Of(opened).Kind == ItemKind.Seed && store.TryGetValue(opened, out int seeds) && seeds > 0)
                            store[opened] = seeds - Math.Min(seeds, AdventureState.FirstSeeds);
                }
                else
                    foreach (string opened in card.Opens)
                        if (Items.Of(opened).Kind == ItemKind.Seed)
                            brought.Add(opened);
            }
            if (state.Known.Contains("tower") && wish.Known.Contains("tower"))
                Refund(store, given, "radio_part", AdventureState.TowerParts);

            foreach (KeyValuePair<string, int> pair in store)
            {
                if (pair.Value < 0) state.Store.Take(pair.Key, -pair.Value);
                else if (pair.Value > 0)
                {
                    if (brought.Contains(pair.Key)) PutInStore(state.Store, pair.Key, pair.Value);
                    else
                    {
                        int over = pair.Value - state.Store.Add(pair.Key, pair.Value);
                        if (over > 0) given.Add(new Need(pair.Key, over));
                    }
                }
            }
            state.Built.UnionWith(wish.Built);
            bool found = false;
            foreach (string known in wish.Known)
                if (state.Known.Add(known))
                    found |= known.StartsWith("find_", StringComparison.Ordinal) || known.StartsWith("been_", StringComparison.Ordinal);
            foreach (Entry add in wish.Found)
            {
                Entry entry = state.Find(add.Id);
                if (entry == null) state.Found.Add(entry = new Entry { Id = add.Id, Day = state.Day });
                entry.Count += add.Count;
            }
            foreach (NumberChange change in wish.Numbers)
                state.Numbers[change.Name] = change.Add ? state.Number(change.Name) + change.Value : change.Value;
            if (found) CountFinds(state);
            Perks.Settle(state);
            return given;
        }

        /// <summary>The same find of two players counts once, whatever each of them counted.</summary>
        private static void CountFinds(AdventureState state)
        {
            int finds = 0;
            foreach (string known in state.Known)
                if (known.StartsWith("find_", StringComparison.Ordinal))
                    finds++;
            if (finds > 0) state.Numbers["finds"] = finds;
        }

        /// <summary>What was paid: what left the store stays in it, the rest came out of the bag.</summary>
        private static void Refund(Dictionary<string, int> store, List<Need> given, string item, int cost)
        {
            store.TryGetValue(item, out int delta);
            int fromStore = Math.Min(cost, Math.Max(0, -delta));
            if (fromStore > 0) store[item] = delta + fromStore;
            if (cost > fromStore) given.Add(new Need(item, cost - fromStore));
        }

        private static UpgradeCard Card(string id)
        {
            foreach (UpgradeCard card in Book.Cards)
                if (card.Id == id)
                    return card;
            return null;
        }
    }
}
