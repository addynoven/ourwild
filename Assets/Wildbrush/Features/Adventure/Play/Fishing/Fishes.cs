using System;
using System.Collections.Generic;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    public enum WaterKind { SmallLake, BigLake, CaveLake, Stream }

    /// <summary>What a fish knows of a cast: the water, the hour, and what hangs on the hook.</summary>
    public struct Cast
    {
        public WaterKind Water;
        /// <summary>0 at the edge to 1 far out and deep.</summary>
        public float Depth;
        public bool Reeds;
        public float Hour;
        public Season Season;
        /// <summary>0 dry to 1 pouring.</summary>
        public float Rain;
        /// <summary>An item id, or null for the bare hook.</summary>
        public string Bait;
        /// <summary>From the fishing place of the pier or the deck.</summary>
        public bool GoodSpot;
        /// <summary>How many fish were let go so far: the lake remembers.</summary>
        public double LetGo;
        /// <summary>A meal's kindness: Play.Kind("bite").</summary>
        public float Calm;
    }

    /// <summary>One kind of fish: how heavy, how strong, and where and when it bites.</summary>
    public sealed class FishKind
    {
        public string Id, Name;
        /// <summary>Kilograms: the smallest, the usual one, and the largest there is.</summary>
        public double Least, Usual, Most;
        /// <summary>0 gives up at once to 1 fights to the end.</summary>
        public float Vigour;
        /// <summary>From this weight on it is a big one, and jumps.</summary>
        public double Big;
        public Func<Cast, double> Likes;
    }

    /// <summary>Which fish bites, how heavy it is and how long it takes. Rules only: no scene, no engine.</summary>
    public static class Fishes
    {
        /// <summary>How wide the weights spread; the few large ones come from here.</summary>
        private const double Spread = .5, RareSpread = 1.05, RareShare = .1;
        private const double ShortestWait = 5, LongestWait = 42, UsualWait = 19;

        public static readonly IReadOnlyList<FishKind> All = new[]
        {
            new FishKind
            {
                Id = "fish_minnow", Name = "minnow", Least = .005, Usual = .02, Most = .07, Vigour = .05f, Big = 1,
                Likes = c => .35 * (1.3 - c.Depth) * (c.Water == WaterKind.CaveLake ? .5 : 1) * (Baited(c, Baits.Minnow) ? .05 : 1) * (c.Bait == null ? 1.6 : 1),
            },
            new FishKind
            {
                Id = "fish_perch", Name = "perch", Least = .08, Usual = .3, Most = 2.4, Vigour = .35f, Big = 1,
                Likes = c => c.Water == WaterKind.CaveLake ? 0 : 1.2 * Day(c.Hour) * (c.Reeds ? 1.7 : .6) * (c.Water == WaterKind.Stream ? .4 : 1)
                    * (Baited(c, Baits.Minnow) ? 1.5 : Baited(c, Baits.Berry) ? 1.3 : 1) * (c.Season == Season.Winter ? 1.6 : 1),
            },
            new FishKind
            {
                Id = "fish_trout", Name = "trout", Least = .2, Usual = .8, Most = 6.5, Vigour = .65f, Big = 2.2,
                Likes = c => c.Water == WaterKind.CaveLake ? 0 : (.15 + 1.5 * Bump(c.Hour, 6, 2.4) + .5 * Bump(c.Hour, 20, 1.6)) * Cold(c)
                    * (c.Water == WaterKind.Stream ? 2.2 : c.Water == WaterKind.BigLake ? 1.1 : .5) * (Baited(c, Baits.Feather) ? 2.2 : Baited(c, Baits.Berry) ? 1.4 : 1) * (1 + .6 * c.Rain),
            },
            new FishKind
            {
                Id = "fish_pike", Name = "pike", Least = .8, Usual = 2.6, Most = 14, Vigour = .9f, Big = 5,
                Likes = c => c.Water == WaterKind.CaveLake || c.Water == WaterKind.Stream ? 0 : (.08 + 1.1 * Bump(c.Hour, 19, 2.6)) * (c.Reeds ? 1.3 : .25)
                    * (c.Water == WaterKind.BigLake ? 1.2 : .7) * (Baited(c, Baits.Minnow) ? 2.6 : .5) * (c.Season == Season.Winter ? 4 : c.Season == Season.Autumn ? 1.4 : 1),
            },
            new FishKind
            {
                Id = "fish_char", Name = "Arctic char", Least = .3, Usual = 1.1, Most = 8, Vigour = .75f, Big = 2.8,
                Likes = c => c.Water == WaterKind.CaveLake ? 1.6 * Tempting(c)
                    : c.Water == WaterKind.Stream || c.Depth < .55f ? 0 : 1.1 * (c.Depth - .5) * Cold(c) * (c.Water == WaterKind.BigLake ? 1.4 : .4) * Tempting(c),
            },
            new FishKind
            {
                Id = "fish_eel", Name = "eel", Least = .2, Usual = .7, Most = 4.2, Vigour = .7f, Big = 1.8,
                Likes = c => 1.3 * Night(c.Hour) * (c.Water == WaterKind.CaveLake ? .5 : c.Water == WaterKind.Stream ? .7 : 1)
                    * (Baited(c, Baits.Glow) ? 2.6 : Baited(c, Baits.Mushroom) ? 1.7 : 1) * (1 + .5 * c.Rain) * (c.Season == Season.Winter ? .15 : 1),
            },
        };

        public static FishKind Of(string id)
        {
            foreach (FishKind kind in All)
                if (kind.Id == id)
                    return kind;
            return null;
        }

        private static bool Baited(in Cast c, string group) => Baits.Group(c.Bait) == group;

        /// <summary>What a char thinks of the hook.</summary>
        private static double Tempting(in Cast c) => Baited(c, Baits.Feather) ? 2.2 : Baited(c, Baits.Mushroom) ? 1.6 : 1;

        /// <summary>1 at this hour, falling off softly over so many hours, round midnight too.</summary>
        internal static double Bump(double hour, double at, double wide)
        {
            double off = Math.Abs(hour - at) % 24;
            if (off > 12) off = 24 - off;
            return Math.Exp(-off * off / (wide * wide));
        }

        private static double Smooth(double from, double to, double x)
        {
            double t = Math.Max(0, Math.Min(1, (x - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }

        internal static double Day(double hour) => Smooth(5, 8, hour) * (1 - Smooth(18.5, 21, hour));
        internal static double Night(double hour) => Math.Max(Smooth(20, 22, hour), 1 - Smooth(3.5, 5.5, hour));

        /// <summary>How well cold-water fish feel: poor in a warm small lake at noon.</summary>
        private static double Cold(in Cast c)
        {
            double cold = c.Season == Season.Summer ? .6 : c.Season == Season.Winter ? 1.1 : 1;
            if (c.Water == WaterKind.Stream) cold += .3;
            return cold + .4 * c.Depth;
        }

        /// <summary>The fish that finds this cast. Always one: a minnow is everywhere.</summary>
        public static FishKind Pick(in Cast cast, Random random)
        {
            double all = 0;
            foreach (FishKind kind in All) all += Math.Max(0, kind.Likes(cast));
            double at = random.NextDouble() * all;
            foreach (FishKind kind in All)
            {
                at -= Math.Max(0, kind.Likes(cast));
                if (at < 0) return kind;
            }
            return All[0];
        }

        /// <summary>
        /// Kilograms: most are near the usual, one in ten comes from a much wider spread, so that after a hundred
        /// fish there is still a larger one to come. A minnow as bait, glowing bait by night and a good place help a little.
        /// </summary>
        public static double Weigh(FishKind kind, in Cast cast, Random random)
        {
            double wide = random.NextDouble() < RareShare ? RareSpread : Spread;
            double bell = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
            double more = (Baited(cast, Baits.Minnow) ? 1.15 : 1) * (cast.GoodSpot ? 1.1 : 1) * (Baited(cast, Baits.Glow) ? 1 + .35 * Night(cast.Hour) : 1);
            double kg = kind.Usual * more * Math.Exp(wide * bell);
            // Never exactly the same largest one twice.
            if (kg > kind.Most) kg = kind.Most * (.9 + .1 * random.NextDouble());
            return Math.Max(kind.Least, kg);
        }

        /// <summary>Seconds until the bite: shorter at dawn and dusk, with bait, in a good place and in the rain.</summary>
        public static double Wait(in Cast cast, Random random)
        {
            double eager = 1 + .5 * Bump(cast.Hour, 6, 2) + .5 * Bump(cast.Hour, 19.5, 2.2) + .25 * cast.Rain;
            if (cast.Bait != null) eager += .45;
            if (cast.GoodSpot) eager += .3;
            eager += .3 * (1 - Math.Exp(-cast.LetGo / 12));
            eager *= 1 + cast.Calm;
            // Two dice: the middle is more likely than the ends.
            double chance = .4 + .6 * (random.NextDouble() + random.NextDouble());
            return Math.Max(ShortestWait, Math.Min(LongestWait, UsualWait * chance / eager * 1.25));
        }
    }

    /// <summary>What can go on the hook, by what it is to a fish.</summary>
    public static class Baits
    {
        public const string Berry = "berries", Mushroom = "mushroom", Minnow = "minnow", Feather = "feather", Glow = "glow";

        /// <summary>The ids that work as bait, in the order they are offered.</summary>
        public static readonly IReadOnlyList<string> All = new[]
        {
            "berry_red", "berry_blue", "mush_bolete", "mush_chanterelle", "mush_morel", "mush_ink", "fish_minnow", "feather", "mush_glow"
        };

        public static string Group(string item) =>
            item == null ? null
            : item == "fish_minnow" ? Minnow
            : item == "feather" ? Feather
            : item == "mush_glow" ? Glow
            : item.StartsWith("berry_", StringComparison.Ordinal) ? Berry
            : item.StartsWith("mush_", StringComparison.Ordinal) ? Mushroom
            : null;

        /// <summary>What has to be learned before this goes on a hook (a card of the cabin opens it), or null.</summary>
        public static string Behind(string item)
        {
            string group = Group(item);
            return group == Minnow || group == Feather || group == Glow ? "bait_" + group : null;
        }

        /// <summary>A fly is tied once and used again; all else is eaten.</summary>
        public static bool Eaten(string item) => item != null && Group(item) != Feather;

        public static bool Ready(AdventureState state, string item) =>
            Group(item) != null && state.Me.Bag.Count(item) > 0 && (Behind(item) == null || state.Known.Contains(Behind(item)));

        /// <summary>The next bait in the bag after the one now on the hook; the bare hook comes last, then round again.</summary>
        public static string Next(AdventureState state, string now)
        {
            int from = -1;
            for (int i = 0; i < All.Count; i++)
                if (All[i] == now)
                    from = i;
            for (int i = from + 1; i < All.Count; i++)
                if (Ready(state, All[i]))
                    return All[i];
            return null;
        }
    }
}
