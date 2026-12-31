using System;
using System.Globalization;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The map's code on the start page, and the words drawn while the land is made. The map part gives codes of
    /// two words and a number (<c>AdventureMaker.Code</c> and <c>Seed</c>).
    /// </summary>
    public static class StartRules
    {
        private const int Numbers = 10000000;

        /// <summary>
        /// What was typed as a map's seed and code. Empty is a surprise (<paramref name="surprise"/>). False
        /// when it is no code.
        /// </summary>
        public static bool Read(string typed, int surprise, out int number, out string written)
        {
            typed = (typed ?? "").Trim();
            number = Math.Abs(surprise % Numbers);
            written = "";
            if (typed.Length > 0)
            {
                // Called by name before; the build for the browser strips what is only reached by name.
                if (AdventureMaker.Seed(typed, out int seed)) number = seed;
                else if (!int.TryParse(typed, NumberStyles.None, CultureInfo.InvariantCulture, out number)) return false;
            }
            written = AdventureMaker.Code(number);
            return true;
        }

        private static readonly string[] steps =
        {
            "raising the hills", "filling the lake", "planting the forest", "hiding a cave", "leaving old things about",
            "lighting a window"
        };

        /// <summary>What is being made at this share of the whole, 0 to 1.</summary>
        public static string Making(float share) => steps[Math.Max(0, Math.Min(steps.Length - 1, (int)(share * steps.Length)))];
    }
}
