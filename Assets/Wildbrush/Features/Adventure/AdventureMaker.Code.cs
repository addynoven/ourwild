using System;
using Wildbrush.World;

namespace Wildbrush.Adventure
{
    /// <summary>
    /// The code of an adventure: two words and a number, "river-lantern-4821", easy to say aloud and to send.
    /// It uses the words of <see cref="WorldCode"/>, but its first word is one no painted world begins with, so the
    /// two can never be taken for each other. The numbers below never change: codes are kept and shared.
    /// </summary>
    public static partial class AdventureMaker
    {
        /// <summary>So many maps there are: 32 first words, 256 second words, 10000 numbers.</summary>
        public const int Seeds = WorldCode.Seeds;

        /// <summary>Of each eight words the last may begin an adventure; the others are the kinds of painted worlds.</summary>
        private const int First = 7;
        // Neighbouring seeds get quite different words. The second number undoes the first (their product is 1 more than a multiple of Seeds).
        private const long Spread = 48611007, Gather = 61518143;

        /// <summary>The seed a number stands for: 0 to one less than <see cref="Seeds"/>.</summary>
        public static int Fold(int seed) => (int)(((long)seed % Seeds + Seeds) % Seeds);

        public static string Code(int seed)
        {
            int mixed = (int)(Fold(seed) * Spread % Seeds), words = mixed / 10000;
            return WorldCode.Words[words / 256 * 8 + First] + "-" + WorldCode.Words[words % 256] + "-" + (mixed % 10000).ToString("0000");
        }

        /// <summary>Read a typed or sent code; false if it is not one. Spaces and capitals are forgiven, and so is a missing nought.</summary>
        public static bool Seed(string code, out int seed)
        {
            seed = 0;
            if (string.IsNullOrWhiteSpace(code)) return false;
            string[] parts = code.Trim().ToLowerInvariant().Split(new[] { '-', ' ', '_', '.', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != 3 || parts[2].Length > 4) return false;
            int first = Word(parts[0]), second = Word(parts[1]), number = 0;
            if (first < 0 || second < 0 || first % 8 != First) return false;
            foreach (char c in parts[2])
            {
                if (c < '0' || c > '9') return false;
                number = number * 10 + c - '0';
            }
            seed = (int)(((first / 8 * 256 + second) * 10000L + number) * Gather % Seeds);
            return true;
        }

        private static int Word(string word)
        {
            for (int i = 0; i < WorldCode.Words.Count; i++)
                if (WorldCode.Words[i] == word)
                    return i;
            return -1;
        }
    }
}
