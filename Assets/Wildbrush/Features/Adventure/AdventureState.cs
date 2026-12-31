using System;
using System.Collections.Generic;
using System.IO;

namespace Wildbrush.Adventure
{
    /// <summary>One of one to four players.</summary>
    public sealed class Player
    {
        public string Name = "";
        public readonly Bag Bag = new Bag(12);
        /// <summary>What is in the hand: an item id, or null for empty hands.</summary>
        public string Held;
    }

    /// <summary>One thing in the sketchbook: first found on this day, and how often since.</summary>
    public sealed class Entry
    {
        public string Id;
        public int Day, Count;
    }

    /// <summary>
    /// Everything one adventure knows besides the land itself. Rules only, no Unity types. Saved in the world
    /// file as the block "adventure"; a part with more to keep has a block of its own.
    /// </summary>
    public sealed class AdventureState
    {
        public const string Block = "adventure";
        /// <summary>In <see cref="Numbers"/>: the mornings that passed with nobody in a shared valley. They were not slept.</summary>
        public const string DaysAway = "away.days";
        /// <summary>In <see cref="Numbers"/>: 1 where the cabin has no water ahead, so no pier is offered. Set by Goals.Begin.</summary>
        public const string NoPier = "no.pier";
        private const int Version = 1, MostPlayers = 4;
        public const int TowerParts = 3, FirstSeeds = 4;

        /// <summary>The map's code, as it was typed or drawn. An update may make another land of it.</summary>
        public string Code = "";
        public int Day = 1;
        /// <summary>Seconds played.</summary>
        public double Played;
        public readonly List<Player> Players = new List<Player> { new Player() };
        /// <summary>The chest in the cabin, shared by all.</summary>
        public readonly Bag Store = new Bag(60);
        /// <summary>Cards that are built.</summary>
        public readonly HashSet<string> Built = new HashSet<string>(StringComparer.Ordinal);
        /// <summary>Blueprints, places and other things learned.</summary>
        public readonly HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal);
        public readonly List<Entry> Found = new List<Entry>();
        /// <summary>Any other number worth keeping: "fox" for the friendship, "fish.biggest"...</summary>
        public readonly Dictionary<string, double> Numbers = new Dictionary<string, double>(StringComparer.Ordinal);

        public Player Me => Players[0];
        public double Number(string name) => Numbers.TryGetValue(name, out double n) ? n : 0;
        public Entry Find(string id) => Found.Find(e => e.Id == id);

        /// <summary>Into the sketchbook. True the first time.</summary>
        public bool Note(string id, int count = 1)
        {
            Entry entry = Find(id);
            if (entry == null) Found.Add(entry = new Entry { Id = id, Day = Day });
            entry.Count += count;
            return entry.Count == count;
        }

        /// <summary>How the costs grow with the players: less than the number of hands.</summary>
        public static double Share(int players) => players <= 1 ? 1 : players == 2 ? 1.5 : players == 3 ? 1.9 : 2.2;

        /// <summary>What this many of something costs for the players there are. Finds and tools are few: they never cost more.</summary>
        public int Cost(in Need need) => Cost(need, Players.Count);

        public static int Cost(in Need need, int players)
        {
            ItemKind kind = Items.Of(need.Item).Kind;
            return kind == ItemKind.Find || kind == ItemKind.Tool ? need.Count : (int)Math.Ceiling(need.Count * Share(players) - 1e-6);
        }

        /// <summary>In this player's bag and the store together.</summary>
        public int Have(Player player, string item) => player.Bag.Count(item) + Store.Count(item);

        public bool CanPay(Player player, IEnumerable<Need> needs, bool shared)
        {
            foreach (Need need in needs)
                if (Have(player, need.Item) < (shared ? Cost(need) : need.Count))
                    return false;
            return true;
        }

        /// <summary>From the bag first, then the store. Nothing is taken when something is missing.</summary>
        public bool Pay(Player player, IEnumerable<Need> needs, bool shared)
        {
            if (!CanPay(player, needs, shared)) return false;
            foreach (Need need in needs)
            {
                int count = shared ? Cost(need) : need.Count;
                count -= player.Bag.Take(need.Item, count);
                Store.Take(need.Item, count);
            }
            return true;
        }

        public bool Learned(string behind) => behind == null || Known.Contains(behind) || Built.Contains(behind);

        /// <summary>May this card be built now, things aside?</summary>
        public bool Open(UpgradeCard card)
        {
            if (Built.Contains(card.Id) || !Learned(card.Behind)) return false;
            if (Pierless(card)) return false;
            foreach (string before in card.After)
                if (!Built.Contains(before))
                    return false;
            return true;
        }

        /// <summary>A step of the pier where there is no water for it.</summary>
        public bool Pierless(UpgradeCard card) => Number(NoPier) > 0 && card.Id.StartsWith("pier_", StringComparison.Ordinal);

        /// <summary>Pay for the card and build it.</summary>
        public bool Build(Player player, UpgradeCard card)
        {
            if (!Open(card) || !Pay(player, card.Needs, true)) return false;
            Built.Add(card.Id);
            foreach (string opened in card.Opens) Known.Add(opened);
            Perks.Settle(this);
            // A card that opens a seed brings the first handful.
            foreach (string opened in card.Opens)
                if (Items.Of(opened).Kind == ItemKind.Seed)
                {
                    // Never lost to a full store: without them no garden begins.
                    if (Store.Room(opened) < FirstSeeds) Store.Places++;
                    Store.Add(opened, FirstSeeds);
                }
            return true;
        }

        /// <summary>A new adventure for so many players: each begins with an axe, a lantern and a mug.</summary>
        public static AdventureState Begin(string code, int players = 1)
        {
            var state = new AdventureState { Code = code };
            while (state.Players.Count < Math.Max(1, Math.Min(MostPlayers, players))) state.Players.Add(new Player());
            foreach (Player player in state.Players)
                foreach (string tool in new[] { "axe", "lantern", "mug" })
                    player.Bag.Add(tool);
            return state;
        }

        /// <summary>May this be made here and now, things included? What only teaches is made once.</summary>
        public bool CanMake(Player player, Recipe recipe, Station here) =>
            Book.Works(recipe, here) && Learned(recipe.Behind) && !(recipe.Gives == null && Known.Contains(recipe.Learns)) && CanPay(player, recipe.Needs, false);

        /// <summary>Say this when a recipe is done, besides giving what it gives. True when something was learned.</summary>
        public bool Made(Recipe recipe)
        {
            if (recipe.Learns == null || !Known.Add(recipe.Learns)) return false;
            Perks.Settle(this);
            return true;
        }

        /// <summary>Hours since the beginning. The day turns at six (<see cref="Dawn"/>): what comes after midnight is still its night.</summary>
        public double Clock(float hour) => Day * 24.0 + hour + (hour < Dawn.Hour ? 24 : 0);

        /// <summary>
        /// Eat a meal out of the bag or the store, at this hour of the day. One cooks, all at the table have the
        /// good of it. Null when there is none, or it is no meal.
        /// </summary>
        public Kindness Eat(Player player, string meal, float hour)
        {
            Kindness kindness = Meals.Of(meal);
            if (kindness == null || player.Bag.Take(meal) == 0 && Store.Take(meal) == 0) return null;
            string name = "kind." + kindness.Id;
            // The weaker meal never takes away from the better one.
            float much = Math.Max(kindness.Much, Kind(kindness.Id, hour));
            double hours = kindness.Hours * (Known.Contains("long_table") ? 1.5 : 1);
            Numbers[name + ".till"] = Clock(hour) + hours;
            Numbers[name + ".hours"] = hours;
            Numbers[name] = much;
            return kindness;
        }

        /// <summary>How much of this kindness there is at this hour: 0, or a share like .1. See <see cref="Kindness.Id"/>.</summary>
        public float Kind(string id, float hour)
        {
            double left = Number("kind." + id + ".till") - Clock(hour);
            // Staying up past midnight does not count a day on.
            if (left > Number("kind." + id + ".hours")) left -= 24;
            return left > 0 ? (float)Number("kind." + id) : 0f;
        }

        /// <summary>Put the found parts into the radio tower. Then <see cref="Known"/> has "tower".</summary>
        public bool MendTower(Player player)
        {
            if (Known.Contains("tower") || !Pay(player, new[] { new Need("radio_part", TowerParts) }, false)) return false;
            return Known.Add("tower");
        }

        public byte[] Write()
        {
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes))
            {
                to.Write(Version);
                to.Write(Code ?? "");
                to.Write(Day);
                to.Write(Played);
                to.Write(Players.Count);
                foreach (Player player in Players)
                {
                    to.Write(player.Name ?? "");
                    to.Write(player.Held ?? "");
                    player.Bag.Write(to);
                }
                Store.Write(to);
                WriteAll(to, Built);
                WriteAll(to, Known);
                to.Write(Found.Count);
                foreach (Entry entry in Found)
                {
                    to.Write(entry.Id);
                    to.Write(entry.Day);
                    to.Write(entry.Count);
                }
                to.Write(Numbers.Count);
                foreach (KeyValuePair<string, double> pair in Numbers)
                {
                    to.Write(pair.Key);
                    to.Write(pair.Value);
                }
            }
            return bytes.ToArray();
        }

        /// <summary>Throws <see cref="InvalidDataException"/> or <see cref="EndOfStreamException"/> for a broken block.</summary>
        public static AdventureState Read(byte[] block)
        {
            var state = new AdventureState();
            using (var from = new BinaryReader(new MemoryStream(block)))
            {
                if (from.ReadInt32() != Version) throw new InvalidDataException("An adventure of another version");
                state.Code = from.ReadString();
                state.Day = Math.Max(1, from.ReadInt32());
                state.Played = from.ReadDouble();
                int players = from.ReadInt32();
                if (players < 1 || players > MostPlayers) throw new InvalidDataException("Bad player count");
                state.Players.Clear();
                for (int i = 0; i < players; i++)
                {
                    var player = new Player { Name = from.ReadString(), Held = from.ReadString() };
                    if (player.Held.Length == 0) player.Held = null;
                    player.Bag.Read(from);
                    state.Players.Add(player);
                }
                state.Store.Read(from);
                ReadAll(from, state.Built);
                ReadAll(from, state.Known);
                for (int i = Many(from); i > 0; i--) state.Found.Add(new Entry { Id = from.ReadString(), Day = from.ReadInt32(), Count = from.ReadInt32() });
                for (int i = Many(from); i > 0; i--) state.Numbers[from.ReadString()] = from.ReadDouble();
            }
            return state;
        }

        private static int Many(BinaryReader from)
        {
            int count = from.ReadInt32();
            if (count < 0 || count > 10000) throw new InvalidDataException("Bad count");
            return count;
        }

        private static void WriteAll(BinaryWriter to, HashSet<string> all)
        {
            to.Write(all.Count);
            foreach (string one in all) to.Write(one);
        }

        private static void ReadAll(BinaryReader from, HashSet<string> all)
        {
            for (int i = Many(from); i > 0; i--) all.Add(from.ReadString());
        }
    }
}
