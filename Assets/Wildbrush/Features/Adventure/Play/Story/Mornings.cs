using System;
using System.Collections.Generic;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What a morning changes besides its words.</summary>
    public enum MorningKind { Words, Leaves, Parcel, Drips, Calls }

    /// <summary>One small thing of a morning. None is needed for anything.</summary>
    public sealed class Morning
    {
        public string Id, Words;
        public MorningKind Kind;
        /// <summary>For <see cref="MorningKind.Leaves"/>: what lies on the deck.</summary>
        public string Item;
        public int Count;
        /// <summary>Only in this season; null: any.</summary>
        public Season? Only;
    }

    /// <summary>Which small thing a morning brings: from the map's seed and the day, the same every time.</summary>
    public static class Mornings
    {
        private static readonly List<Morning> all = new List<Morning>();
        public static IReadOnlyList<Morning> All => all;

        static Mornings()
        {
            Add("fog", "Fog lies on the lake this morning.");
            Add("feather", "There is a feather on the deck, blue at the edge.", MorningKind.Leaves, "feather", 1);
            Add("deer", "Deer walked through the garden in the night.");
            Add("rain", "It rained before dawn. The eaves are still dripping.", MorningKind.Drips);
            Add("snow", "The first snow. Everything is holding its breath.", only: Season.Winter);
            Add("parcel", "A parcel is waiting by the old path.", MorningKind.Parcel);
            Add("sticks", "The wind left sticks by the steps.", MorningKind.Leaves, "stick", 3);
            Add("berries", "Someone with a beak left berries on the deck.", MorningKind.Leaves, "berry_red", 3);
            Add("moss", "Soft moss has crept over the deck boards.", MorningKind.Leaves, "moss", 2);
            Add("resin", "A pine has wept a little resin by the deck.", MorningKind.Leaves, "resin", 1);
            Add("reeds", "The lake pushed a few reeds up to the deck.", MorningKind.Leaves, "reed", 3);
            Add("stone", "A flat skipping stone sits on the top step.", MorningKind.Leaves, "stone", 1);
            Add("geese", "Geese went over, arguing about the way.", MorningKind.Calls);
            Add("still", "The water is so still it holds two skies.");
            Add("spider", "A spider has strung the whole rail with beads.");
            Add("prints", "Small paw prints go round the cabin, twice.");
            Add("frost", "Frost has drawn ferns on the window.", only: Season.Winter);
            Add("petals", "Petals on the water, drifting in no hurry.", only: Season.Spring);
            Add("leaf", "A yellow leaf came in under the door.", only: Season.Autumn);
            Add("bees", "The bees were up before you.", only: Season.Summer);
        }

        private static void Add(string id, string words, MorningKind kind = MorningKind.Words, string item = null, int count = 0, Season? only = null) =>
            all.Add(new Morning { Id = id, Words = words, Kind = kind, Item = item, Count = count, Only = only });

        public static Morning Of(string id) => all.Find(m => m.Id == id);

        /// <summary>
        /// The thing of this day, or null on the first. The second morning is always fog; the first winter
        /// morning is the snow, until <paramref name="snowSeen"/>; after rain in the night it is the rain.
        /// </summary>
        public static Morning Pick(int seed, int day, Season season, bool snowSeen)
        {
            if (day < 2) return null;
            if (day == 2) return Of("fog");
            if (season == Season.Winter && !snowSeen) return Of("snow");
            // The rain line belongs to the weather (WeatherPlan): only on a morning after rain in the night.
            if (WeatherPlan.RainMorning(seed, day, season == Season.Winter)) return Of("rain");
            List<Morning> fit = all.FindAll(m => m.Id != "snow" && m.Id != "rain" && (m.Only == null || m.Only == season));
            // A shuffle of our own: System.Random need not be the same on every machine.
            uint next = unchecked((uint)seed * 2654435761u + 1u);
            for (int i = fit.Count - 1; i > 0; i--)
            {
                next = unchecked(next * 1664525u + 1013904223u);
                int j = (int)((next >> 16) % (uint)(i + 1));
                (fit[i], fit[j]) = (fit[j], fit[i]);
            }
            return fit[(day - 3) % fit.Count];
        }
    }

    /// <summary>The one soft line at half past seven. No line comes twice within a week.</summary>
    public static class Evenings
    {
        public const float From = 19.5f, Till = 20.5f;

        private static readonly string[] lines =
        {
            "The light is going gold.",
            "The birds are settling their arguments.",
            "The lake has turned the colour of tea.",
            "Somewhere a frog is warming up.",
            "The shadows are longer than the trees.",
            "A good hour to put the kettle on.",
            "The far shore is going blue.",
            "The first bat is out, looking busy.",
            "The wind has gone to bed early.",
            "One star is already showing off."
        };

        public static int Count => lines.Length;

        public static string Line(int seed, int day) => lines[(int)(((long)(uint)seed + Math.Max(0, day)) % lines.Length)];
    }

    /// <summary>Which letters are due, and whether the end has come. It is no end: the game goes on.</summary>
    public static class Tale
    {
        private static readonly string[] rooms = { "kitchen", "workshop", "reading", "pier", "greenhouse", "bedroom" };

        public static bool Finished(AdventureState state)
        {
            foreach (string room in rooms)
                if (!state.Built.Contains(room + "_3"))
                    return false;
            return state.Known.Contains("radio");
        }

        /// <summary>
        /// The letter that waits on the table, or null. One comes with every second day and with every second
        /// thing built, in their order; the last only when the cabin is finished.
        /// </summary>
        public static string Waiting(AdventureState state)
        {
            string last = Letters.Numbered(Letters.Last);
            if (Finished(state) && !state.Known.Contains(last)) return last;
            int due = Math.Min(Letters.BeforeTheEnd, 1 + (state.Day - 1) / 2 + state.Built.Count / 2);
            for (int i = 1; i <= due; i++)
                if (!state.Known.Contains(Letters.Numbered(i)))
                    return Letters.Numbered(i);
            return null;
        }
    }
}
