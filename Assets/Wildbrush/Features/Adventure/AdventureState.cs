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
        private const int Version = 1, MostPlayers = 4;

        /// <summary>The map's code: the same code always makes the same map.</summary>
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

        /// <summary>What this many of something costs for the players there are.</summary>
        public int Cost(in Need need) => (int)Math.Ceiling(need.Count * Share(Players.Count) - 1e-6);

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
            foreach (string before in card.After)
                if (!Built.Contains(before))
                    return false;
            return true;
        }

        /// <summary>Pay for the card and build it.</summary>
        public bool Build(Player player, UpgradeCard card)
        {
            if (!Open(card) || !Pay(player, card.Needs, true)) return false;
            Built.Add(card.Id);
            foreach (string opened in card.Opens) Known.Add(opened);
            return true;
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
