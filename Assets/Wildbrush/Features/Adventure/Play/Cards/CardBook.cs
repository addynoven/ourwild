using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>One step of a maker's card: needs these, then this appears there.</summary>
    public sealed class CardStep
    {
        public readonly List<Need> Needs = new List<Need>();
        /// <summary>Another card that must be finished first: its number, 0 none.</summary>
        public int After;
        /// <summary>A key of <see cref="CardThings"/>.</summary>
        public string Thing = "";
        public float X, Z, Yaw;
    }

    /// <summary>A card post somebody put in their world.</summary>
    public sealed class MakerCard
    {
        public int Id;
        public string Name = "";
        public float X, Z;
        public readonly List<CardStep> Steps = new List<CardStep>();
    }

    /// <summary>Things a maker let lie about.</summary>
    public sealed class CardFind
    {
        public int Id;
        public string Item = "";
        public int Count = 1;
        /// <summary>Comes back after so many days; 0 never.</summary>
        public int Days;
        public float X, Z;
    }

    /// <summary>All cards and finds of one world, kept as its block "cards". Rules only.</summary>
    public sealed class CardBook
    {
        public const string Block = "cards";
        private const int Version = 1;
        public const int MostCards = 40, MostSteps = 3, MostNeeds = 4, MostCount = 99, MostFinds = 120, MostDays = 30, LongestName = 24;

        public readonly List<MakerCard> Cards = new List<MakerCard>();
        public readonly List<CardFind> Finds = new List<CardFind>();
        /// <summary>Written by a newer game: shown as empty and never written over.</summary>
        public bool Foreign { get; private set; }

        public MakerCard Card(int id) => Cards.Find(c => c.Id == id);

        /// <summary>A new post with one empty step, or null when the world is full of them.</summary>
        public MakerCard Add(string name, float x, float z)
        {
            if (Cards.Count >= MostCards) return null;
            var card = new MakerCard { Id = 1 + Cards.Select(c => c.Id).DefaultIfEmpty().Max(), Name = Short(name), X = x, Z = z };
            card.Steps.Add(new CardStep { Thing = CardThings.All[0].Key, X = x, Z = z + 2.5f });
            Cards.Add(card);
            return card;
        }

        public CardFind Drop(string item, int count, int days, float x, float z)
        {
            if (Finds.Count >= MostFinds) return null;
            var find = new CardFind
            {
                Id = 1 + Finds.Select(f => f.Id).DefaultIfEmpty().Max(), Item = item,
                Count = Within(count, 1, MostCount), Days = Within(days, 0, MostDays), X = x, Z = z
            };
            Finds.Add(find);
            return find;
        }

        public void Remove(MakerCard card)
        {
            Cards.Remove(card);
            // Nobody waits for a card that is gone, also not when its number is given out again.
            foreach (CardStep step in Cards.SelectMany(c => c.Steps))
                if (step.After == card.Id)
                    step.After = 0;
        }

        /// <summary>May this card wait for that one? Not for itself, nor for one that waits for it.</summary>
        public bool MayAfter(MakerCard card, int other) => other != card.Id && Card(other) != null && !Waits(other, card.Id, new HashSet<int>());

        private bool Waits(int from, int on, HashSet<int> seen)
        {
            MakerCard card = Card(from);
            if (card == null || !seen.Add(from)) return false;
            return card.Steps.Any(s => s.After == on || s.After != 0 && Waits(s.After, on, seen));
        }

        /// <summary>Set or take a need of a step; 0 takes it away. False when the step has no room for one more.</summary>
        public static bool Want(CardStep step, string item, int count)
        {
            int at = step.Needs.FindIndex(n => n.Item == item);
            count = Within(count, 0, MostCount);
            if (count == 0)
            {
                if (at >= 0) step.Needs.RemoveAt(at);
                return true;
            }
            if (at >= 0) step.Needs[at] = new Need(item, count);
            else if (step.Needs.Count < MostNeeds) step.Needs.Add(new Need(item, count));
            else return false;
            return true;
        }

        public static string Short(string name)
        {
            name = (name ?? "").Trim();
            return name.Length <= LongestName ? name : name.Substring(0, char.IsHighSurrogate(name[LongestName - 1]) ? LongestName - 1 : LongestName);
        }

        private static int Within(int n, int low, int high) => Math.Max(low, Math.Min(high, n));
        private static bool Sane(float x) => Math.Abs(x) <= WorldData.HugeSize;

        public byte[] Write()
        {
            var bytes = new MemoryStream();
            using (var to = new BinaryWriter(bytes))
            {
                to.Write((byte)Version);
                to.Write(Cards.Count);
                foreach (MakerCard card in Cards)
                {
                    to.Write(card.Id);
                    to.Write(card.Name);
                    to.Write(card.X);
                    to.Write(card.Z);
                    to.Write((byte)card.Steps.Count);
                    foreach (CardStep step in card.Steps)
                    {
                        to.Write((byte)step.Needs.Count);
                        foreach (Need need in step.Needs)
                        {
                            to.Write(need.Item);
                            to.Write(need.Count);
                        }
                        to.Write(step.After);
                        to.Write(step.Thing);
                        to.Write(step.X);
                        to.Write(step.Z);
                        to.Write(step.Yaw);
                    }
                }
                to.Write(Finds.Count);
                foreach (CardFind find in Finds)
                {
                    to.Write(find.Id);
                    to.Write(find.Item);
                    to.Write(find.Count);
                    to.Write(find.Days);
                    to.Write(find.X);
                    to.Write(find.Z);
                }
            }
            return bytes.ToArray();
        }

        /// <summary>Never throws: of a broken block the whole cards before the break are kept.</summary>
        public static CardBook Read(byte[] block)
        {
            var book = new CardBook();
            if (block == null || block.Length == 0) return book;
            try
            {
                using var from = new BinaryReader(new MemoryStream(block));
                if (from.ReadByte() != Version)
                {
                    book.Foreign = true;
                    return book;
                }
                int cards = from.ReadInt32();
                if (cards < 0 || cards > MostCards) return book;
                for (int i = 0; i < cards; i++)
                {
                    var card = new MakerCard { Id = from.ReadInt32(), Name = Short(from.ReadString()), X = from.ReadSingle(), Z = from.ReadSingle() };
                    int steps = from.ReadByte();
                    if (steps > MostSteps) return book;
                    for (int s = 0; s < steps; s++)
                    {
                        var step = new CardStep();
                        int needs = from.ReadByte();
                        if (needs > MostNeeds) return book;
                        for (int n = 0; n < needs; n++)
                        {
                            string item = from.ReadString();
                            Want(step, item, from.ReadInt32());
                        }
                        step.After = from.ReadInt32();
                        step.Thing = from.ReadString();
                        step.X = from.ReadSingle();
                        step.Z = from.ReadSingle();
                        step.Yaw = from.ReadSingle();
                        if (Sane(step.X) && Sane(step.Z) && Sane(step.Yaw * .1f)) card.Steps.Add(step);
                    }
                    if (card.Id > 0 && book.Card(card.Id) == null && Sane(card.X) && Sane(card.Z) && card.Steps.Count > 0) book.Cards.Add(card);
                }
                int finds = from.ReadInt32();
                if (finds < 0 || finds > MostFinds) return book;
                for (int i = 0; i < finds; i++)
                {
                    var find = new CardFind
                    {
                        Id = from.ReadInt32(), Item = from.ReadString(), Count = Within(from.ReadInt32(), 1, MostCount),
                        Days = Within(from.ReadInt32(), 0, MostDays), X = from.ReadSingle(), Z = from.ReadSingle()
                    };
                    if (Sane(find.X) && Sane(find.Z) && book.Finds.All(f => f.Id != find.Id)) book.Finds.Add(find);
                }
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is FormatException) { }
            return book;
        }

        public static CardBook Of(WorldData world) => Read(world.Blocks.TryGetValue(Block, out byte[] block) ? block : null);

        public void Put(WorldData world)
        {
            if (Foreign) return;
            if (Cards.Count == 0 && Finds.Count == 0) world.Blocks.Remove(Block);
            else world.Blocks[Block] = Write();
        }
    }
}
