using System;
using System.Collections.Generic;
using System.IO;

namespace Wildbrush.Adventure
{
    /// <summary>So many of one thing.</summary>
    public readonly struct Need
    {
        public readonly string Item;
        public readonly int Count;

        public Need(string item, int count)
        {
            Item = item;
            Count = count;
        }
    }

    /// <summary>Things by kind in a number of places. A player's bag, and the shared store of the cabin.</summary>
    public sealed class Bag
    {
        private readonly List<string> order = new List<string>();
        private readonly Dictionary<string, int> counts = new Dictionary<string, int>(StringComparer.Ordinal);

        public Bag(int places) => Places = places;

        /// <summary>How many places it has: a kind takes one for every full stack begun.</summary>
        public int Places { get; set; }
        /// <summary>The ids in the order they came in.</summary>
        public IReadOnlyList<string> Order => order;
        /// <summary>Item and by how much, after it has changed.</summary>
        public event Action<string, int> Changed;

        public int Count(string item) => item != null && counts.TryGetValue(item, out int n) ? n : 0;

        private static int PlacesFor(string item, int count) => (count + Math.Max(1, Items.Of(item).Stack) - 1) / Math.Max(1, Items.Of(item).Stack);

        public int Used
        {
            get
            {
                int used = 0;
                foreach (KeyValuePair<string, int> pair in counts) used += PlacesFor(pair.Key, pair.Value);
                return used;
            }
        }

        /// <summary>How many more of this fit.</summary>
        public int Room(string item)
        {
            int stack = Math.Max(1, Items.Of(item).Stack), had = Count(item), own = PlacesFor(item, had);
            return Math.Max(0, (own + Math.Max(0, Places - Used)) * stack - had);
        }

        /// <summary>Put in as many as fit; says how many went in.</summary>
        public int Add(string item, int count = 1)
        {
            count = Math.Min(count, Room(item));
            if (item == null || count <= 0) return 0;
            if (!counts.ContainsKey(item)) order.Add(item);
            counts[item] = Count(item) + count;
            Changed?.Invoke(item, count);
            return count;
        }

        /// <summary>Take out up to this many; says how many came out.</summary>
        public int Take(string item, int count = 1)
        {
            count = Math.Min(count, Count(item));
            if (count <= 0) return 0;
            counts[item] -= count;
            if (counts[item] == 0)
            {
                counts.Remove(item);
                order.Remove(item);
            }
            Changed?.Invoke(item, -count);
            return count;
        }

        internal void Write(BinaryWriter to)
        {
            to.Write(Places);
            to.Write(order.Count);
            foreach (string item in order)
            {
                to.Write(item);
                to.Write(counts[item]);
            }
        }

        internal void Read(BinaryReader from)
        {
            order.Clear();
            counts.Clear();
            Places = Math.Max(1, Math.Min(500, from.ReadInt32()));
            int kinds = from.ReadInt32();
            if (kinds < 0 || kinds > 1000) throw new InvalidDataException("Bad bag");
            for (int i = 0; i < kinds; i++)
            {
                string item = from.ReadString();
                int count = from.ReadInt32();
                if (count <= 0 || counts.ContainsKey(item)) continue;
                order.Add(item);
                counts[item] = Math.Min(count, 100000);
            }
        }
    }
}
