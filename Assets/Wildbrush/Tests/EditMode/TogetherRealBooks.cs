using System;
using System.Collections.Generic;
using System.Linq;

namespace Wildbrush.Tests
{
    /// <summary>
    /// Everything ever made and paid. What is there at the end must be what was made, less one payment for every
    /// built card: whose payment stayed is the host's choice, so any one of those who tried will do.
    /// </summary>
    internal sealed class TogetherRealBooks
    {
        /// <summary>Anybody takes this one: two who take the last at the same moment both have one, by the contract.</summary>
        public const string Contested = "crystal";

        private readonly Dictionary<string, int> made = new Dictionary<string, int>(StringComparer.Ordinal);
        public readonly Dictionary<string, List<Dictionary<string, int>>> Payments =
            new Dictionary<string, List<Dictionary<string, int>>>(StringComparer.Ordinal);

        public void Made(string item, int count) => made[item] = Of(made, item) + count;

        public void Paid(string card, Dictionary<string, int> cost)
        {
            if (!Payments.TryGetValue(card, out List<Dictionary<string, int>> all)) Payments[card] = all = new List<Dictionary<string, int>>();
            all.Add(cost);
        }

        private static int Of(Dictionary<string, int> from, string item) => from.TryGetValue(item, out int n) ? n : 0;

        /// <summary>Null when the books are right, else what is lost or doubled.</summary>
        public string Check(Dictionary<string, int> there)
        {
            string[] items = made.Keys.Union(there.Keys).OrderBy(i => i, StringComparer.Ordinal).ToArray();
            var sums = new List<Dictionary<string, int>> { new Dictionary<string, int>() };
            foreach (List<Dictionary<string, int>> tries in Payments.Values)
                sums = sums.SelectMany(sum => tries.Select(cost =>
                    sum.Keys.Union(cost.Keys).ToDictionary(i => i, i => Of(sum, i) + Of(cost, i)))).ToList();
            string nearest = null;
            int off = int.MaxValue;
            foreach (Dictionary<string, int> paid in sums)
            {
                var wrong = new List<string>();
                int much = 0;
                foreach (string item in items)
                {
                    int more = Of(there, item) - (Of(made, item) - Of(paid, item));
                    if (more == 0 || item == Contested && more > 0) continue;
                    wrong.Add(item + (more > 0 ? " doubled " : " lost ") + Math.Abs(more));
                    much += Math.Abs(more);
                }
                if (much == 0) return null;
                if (much < off)
                {
                    off = much;
                    nearest = string.Join(", ", wrong);
                }
            }
            return nearest;
        }

        public int Doubled(Dictionary<string, int> there) => Math.Max(0, Of(there, Contested) - Of(made, Contested));
    }
}
