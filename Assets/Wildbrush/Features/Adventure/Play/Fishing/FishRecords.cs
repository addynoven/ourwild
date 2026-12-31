using System;
using System.Globalization;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The largest of each kind, kept in <see cref="AdventureState.Numbers"/>, and the words for a catch.</summary>
    public static class FishRecords
    {
        /// <summary>Kilograms of the largest of all, and how many were caught.</summary>
        public const string Biggest = "fish.biggest", Caught = "fish.caught";
        /// <summary>How many were let go. Others may read it: the fox, the lake.</summary>
        public const string LetGo = "let_go";

        public static string BestOf(string fish) => "fish.best." + fish;

        /// <summary>Count this catch and remember it when it is the largest. Says so in a few words, or null.</summary>
        public static string Note(AdventureState state, FishKind kind, double kg)
        {
            double best = state.Number(BestOf(kind.Id)), all = state.Number(Biggest);
            state.Numbers[Caught] = state.Number(Caught) + 1;
            if (kg > all) state.Numbers[Biggest] = kg;
            if (kg <= best) return null;
            state.Numbers[BestOf(kind.Id)] = kg;
            if (best <= 0) return "your first " + kind.Name;
            return kg > all ? "your largest fish of all" : "your largest " + kind.Name;
        }

        /// <summary>"35 g", "340 g", "2.4 kg".</summary>
        public static string Weight(double kg)
        {
            if (kg >= .995) return kg.ToString("0.0", CultureInfo.InvariantCulture) + " kg";
            double grams = kg * 1000;
            grams = grams < 100 ? Math.Max(1, Math.Round(grams)) : Math.Round(grams / 10) * 10;
            return grams.ToString("0", CultureInfo.InvariantCulture) + " g";
        }

        private static readonly string[] gone =
        {
            "It is off. It will be a little wiser now.", "Gone, and good luck to it.", "The line is light again. There are others.",
            "It wanted to stay. Fair enough."
        };
        private static readonly string[] thanks =
        {
            "It waits a moment, then it is gone.", "The lake will remember.", "A flick of the tail, and rings.", "Somewhere a fox looks up."
        };
        private static readonly string[] missed =
        {
            "It only tasted. Wait a little.", "Too late, and no matter.", "It let go. It may come back."
        };

        public static string Lost(Random random) => gone[random.Next(gone.Length)];
        public static string Thanks(Random random) => thanks[random.Next(thanks.Length)];
        public static string Missed(Random random) => missed[random.Next(missed.Length)];
    }
}
