using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure
{
    public enum ItemKind { Material, Food, Plant, Mushroom, Fish, Seed, Meal, Tool, Find }

    /// <summary>What one kind of thing is. The same id is used in bags, recipes, cards, saves and pictures.</summary>
    public sealed class ItemInfo
    {
        /// <summary>Small letters and underscores. Saved: never change one.</summary>
        public string Id;
        public string Name;
        public ItemKind Kind;
        /// <summary>The model that lies in the world or in the hand (docs/adventure-models.md); null for none.</summary>
        public string Model;
        /// <summary>How many of it fit in one place of the bag.</summary>
        public int Stack = 20;
        /// <summary>One line for the sketchbook.</summary>
        public string Words = "";
        /// <summary>Its picture in Resources/Ui: "item-" and the id.</summary>
        public string Icon => "item-" + Id;
    }

    /// <summary>All things there are, by id. Filled from Items.List.cs.</summary>
    public static partial class Items
    {
        private static readonly Dictionary<string, ItemInfo> all = new Dictionary<string, ItemInfo>(StringComparer.Ordinal);
        private static readonly List<ItemInfo> inOrder = new List<ItemInfo>();

        static Items() => Fill();

        private static void Add(string id, string name, ItemKind kind, string model = null, int stack = 20, string words = "")
        {
            var item = new ItemInfo { Id = id, Name = name, Kind = kind, Model = model, Stack = stack, Words = words };
            all.Add(id, item);
            inOrder.Add(item);
        }

        public static IReadOnlyList<ItemInfo> All => inOrder;
        public static bool Known(string id) => id != null && all.ContainsKey(id);
        /// <summary>Never null: an unknown id gives a plain thing of that name, so that an old save still opens.</summary>
        public static ItemInfo Of(string id) => id != null && all.TryGetValue(id, out ItemInfo item) ? item : new ItemInfo { Id = id ?? "", Name = id ?? "", Kind = ItemKind.Find };
    }
}
