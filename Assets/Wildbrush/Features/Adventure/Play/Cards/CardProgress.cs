using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Wildbrush.Adventure.Play
{
    /// <summary>How far one game is with a world's cards: what was given, built and picked up. Rules only.</summary>
    public sealed class CardProgress
    {
        private const int Version = 1;
        private const float SameSpot = 1.2f;

        private readonly Dictionary<int, int> built = new Dictionary<int, int>();
        private readonly Dictionary<(int card, string item), int> given = new Dictionary<(int, string), int>();
        private readonly Dictionary<int, int> taken = new Dictionary<int, int>();

        public bool Any => built.Count + given.Count + taken.Count > 0;
        /// <summary>How many steps of this card stand.</summary>
        public int Built(MakerCard card) => Math.Min(built.TryGetValue(card.Id, out int n) ? n : 0, card.Steps.Count);
        public bool Done(MakerCard card) => Built(card) >= card.Steps.Count;
        /// <summary>The step now wanted, or null when all stands.</summary>
        public CardStep Next(MakerCard card) => Done(card) ? null : card.Steps[Built(card)];
        public int Given(MakerCard card, string item) => given.TryGetValue((card.Id, item), out int n) ? n : 0;

        /// <summary>The card the next step waits for, or null.</summary>
        public MakerCard WaitsFor(CardBook book, MakerCard card)
        {
            CardStep step = Next(card);
            MakerCard other = step == null || step.After == 0 ? null : book.Card(step.After);
            return other == null || Done(other) ? null : other;
        }

        // A thing this game does not know is not asked for: nobody could ever bring it.
        private static IEnumerable<Need> Asked(CardStep step) => step.Needs.Where(n => Items.Known(n.Item));

        /// <summary>"3 of 5" for the next step: things brought and cards finished, out of all it asks.</summary>
        public (int had, int all) Count(CardBook book, MakerCard card)
        {
            CardStep step = Next(card);
            if (step == null) return (0, 0);
            int had = 0, all = 0;
            foreach (Need need in Asked(step))
            {
                had += Math.Min(need.Count, Given(card, need.Item));
                all += need.Count;
            }
            if (step.After != 0 && book.Card(step.After) != null)
            {
                all++;
                if (WaitsFor(book, card) == null) had++;
            }
            return (had, all);
        }

        /// <summary>Hand over all of the bag that the next step still wants; says how many things.</summary>
        public int Give(MakerCard card, Bag bag)
        {
            CardStep step = Next(card);
            if (step == null) return 0;
            int moved = 0;
            foreach (Need need in Asked(step))
            {
                int took = bag.Take(need.Item, need.Count - Given(card, need.Item));
                if (took <= 0) continue;
                given[(card.Id, need.Item)] = Given(card, need.Item) + took;
                moved += took;
            }
            return moved;
        }

        /// <summary>Build the next step when nothing is missing.</summary>
        public bool TryBuild(CardBook book, MakerCard card)
        {
            if (Done(card)) return false;
            (int had, int all) = Count(book, card);
            if (had < all) return false;
            built[card.Id] = Built(card) + 1;
            foreach ((int, string) key in given.Keys.Where(k => k.card == card.Id).ToList()) given.Remove(key);
            return true;
        }

        /// <summary>The built steps to be seen: a later one in the same spot changes the earlier one.</summary>
        public IEnumerable<CardStep> Standing(MakerCard card)
        {
            int n = Built(card);
            for (int i = 0; i < n; i++)
            {
                CardStep step = card.Steps[i];
                bool replaced = false;
                for (int later = i + 1; later < n; later++)
                {
                    float x = card.Steps[later].X - step.X, z = card.Steps[later].Z - step.Z;
                    replaced |= x * x + z * z < SameSpot * SameSpot;
                }
                if (!replaced) yield return step;
            }
        }

        public bool Lies(CardFind find, int day) => !taken.TryGetValue(find.Id, out int when) || find.Days > 0 && day - when >= find.Days;
        public void Take(CardFind find, int day) => taken[find.Id] = day;

        public void Write(BinaryWriter to)
        {
            to.Write((byte)Version);
            to.Write(built.Count);
            foreach (KeyValuePair<int, int> one in built)
            {
                to.Write(one.Key);
                to.Write(one.Value);
            }
            to.Write(given.Count);
            foreach (KeyValuePair<(int card, string item), int> one in given)
            {
                to.Write(one.Key.card);
                to.Write(one.Key.item);
                to.Write(one.Value);
            }
            to.Write(taken.Count);
            foreach (KeyValuePair<int, int> one in taken)
            {
                to.Write(one.Key);
                to.Write(one.Value);
            }
        }

        public void Read(BinaryReader from)
        {
            built.Clear();
            given.Clear();
            taken.Clear();
            if (from.ReadByte() != Version) return;
            for (int i = Bounded(from); i > 0; i--)
            {
                int card = from.ReadInt32();
                built[card] = Math.Max(0, from.ReadInt32());
            }
            for (int i = Bounded(from); i > 0; i--)
            {
                int card = from.ReadInt32();
                string item = from.ReadString();
                given[(card, item)] = Math.Max(0, from.ReadInt32());
            }
            for (int i = Bounded(from); i > 0; i--)
            {
                int find = from.ReadInt32();
                taken[find] = from.ReadInt32();
            }
        }

        private static int Bounded(BinaryReader from)
        {
            int n = from.ReadInt32();
            if (n < 0 || n > 1000) throw new InvalidDataException("Bad card progress");
            return n;
        }
    }
}
