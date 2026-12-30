using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>The kinds of world the maker knows. Saved inside codes as these numbers: add at the end only.</summary>
    public enum WorldKind
    {
        Valley,
        Island,
        Lakes,
        Mountains,
        Coast,
        DeepWoods,
        Surprise
    }

    /// <summary>In the order of the save format's seasons; Summer is today's look.</summary>
    public enum CodeSeason { Summer, Autumn, Winter, Spring }
    public enum CodeTime { Auto, Dawn, Noon, Evening, Night }
    public enum Amount { Auto, None, Few, Many }
    public enum Hills { Auto, Flat, Gentle, High }
    public enum LakeSize { Auto, Small, Big }
    public enum Choice { Auto, No, Yes }
    public enum CabinCount { Auto, None, One, Few }
    /// <summary>A place on the map, north up: left is west.</summary>
    public enum Place { Auto, Middle, North, South, East, West, NorthEast, NorthWest, SouthEast, SouthWest }
    public enum Side { Auto, North, East, South, West }
    public enum IslandShape { Auto, Round, Crescent, Long, Isles, Lagoon, Skerries }

    /// <summary>
    /// What a world is made from: a kind, a seed and a few settings. As text it is two words and a number,
    /// "fern-lantern-4821", with a word or a few more when settings differ from the usual. The same text
    /// makes the same world for ever, so the word list and the order of the settings never change.
    /// </summary>
    public struct WorldCode : IEquatable<WorldCode>
    {
        /// <summary>Seeds run from 0 to one less than this: 32 first words, 256 second words, 10000 numbers.</summary>
        public const int Seeds = 32 * 256 * 10000;

        public WorldKind Kind;
        public int Seed;
        public CodeSeason Season;
        public CodeTime Time;
        public Amount Trees, Flowers, Rocks, Lakes;
        public Hills Hills;
        public LakeSize LakeSize;
        public Choice River, Lighthouse;
        public CabinCount Cabin;
        public Place LakePlace, CabinPlace, LighthousePlace, HillPlace;
        public Side Sea;
        public IslandShape Shape;
        /// <summary>A world of land only: no sea is painted. Lakes and rivers are not sea.</summary>
        public bool NoSea;

        /// <summary>A code with the usual settings.</summary>
        public static WorldCode Of(WorldKind kind, int seed) =>
            new WorldCode { Kind = kind, Seed = (int)(((long)seed % Seeds + Seeds) % Seeds) };

        // The settings as one number, the most asked for first, so that codes stay short.
        private static readonly int[] Sizes = { 4, 5, 7, 4, 4, 4, 3, 3, 10, 4, 10, 4, 4, 3, 10, 5, 10, 2 };

        private int[] Settings() => new[]
        {
            (int)Season, (int)Time, (int)Shape, (int)Trees, (int)Lakes, (int)Hills, (int)LakeSize, (int)River, (int)LakePlace,
            (int)Cabin, (int)CabinPlace, (int)Flowers, (int)Rocks, (int)Lighthouse, (int)LighthousePlace, (int)Sea, (int)HillPlace, NoSea ? 1 : 0
        };

        private void Settings(int[] v)
        {
            int i = 0;
            Season = (CodeSeason)v[i++]; Time = (CodeTime)v[i++]; Shape = (IslandShape)v[i++]; Trees = (Amount)v[i++];
            Lakes = (Amount)v[i++]; Hills = (Hills)v[i++]; LakeSize = (LakeSize)v[i++]; River = (Choice)v[i++];
            LakePlace = (Place)v[i++]; Cabin = (CabinCount)v[i++]; CabinPlace = (Place)v[i++]; Flowers = (Amount)v[i++];
            Rocks = (Amount)v[i++]; Lighthouse = (Choice)v[i++]; LighthousePlace = (Place)v[i++]; Sea = (Side)v[i++];
            HillPlace = (Place)v[i++]; NoSea = v[i++] == 1;
        }

        public override string ToString()
        {
            int seed = Seed;
            int number = seed % 10000, second = seed / 10000 % 256, first = seed / 10000 / 256 % 32;
            var text = new System.Text.StringBuilder();
            text.Append(Words[first * 8 + (int)Kind]).Append('-').Append(Words[second]).Append('-').Append(number.ToString("0000"));
            ulong all = 0;
            int[] settings = Settings();
            for (int i = Sizes.Length - 1; i >= 0; i--) all = all * (ulong)Sizes[i] + (ulong)settings[i];
            for (; all > 0; all >>= 8) text.Append('-').Append(Words[(int)(all & 255)]);
            return text.ToString();
        }

        /// <summary>Read a typed or sent code; false if it is not one. Spaces and capitals are forgiven.</summary>
        public static bool TryParse(string text, out WorldCode code)
        {
            code = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Trim().ToLowerInvariant().Split(new[] { '-', ' ', '_', '.' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3 || parts.Length > 9) return false;
            int first = Index(parts[0]), second = Index(parts[1]);
            if (first < 0 || second < 0 || first % 8 > (int)WorldKind.Surprise) return false;
            if (parts[2].Length != 4) return false;
            int number = 0;
            foreach (char c in parts[2])
            {
                if (c < '0' || c > '9') return false;
                number = number * 10 + c - '0';
            }
            ulong all = 0;
            for (int i = parts.Length - 1; i >= 3; i--)
            {
                int word = Index(parts[i]);
                if (word < 0) return false;
                all = all << 8 | (uint)word;
            }
            var settings = new int[Sizes.Length];
            for (int i = 0; i < Sizes.Length; i++)
            {
                settings[i] = (int)(all % (ulong)Sizes[i]);
                all /= (ulong)Sizes[i];
            }
            if (all != 0) return false;
            code = new WorldCode { Kind = (WorldKind)(first % 8), Seed = (first / 8 * 256 + second) * 10000 + number };
            code.Settings(settings);
            return true;
        }

        public bool Equals(WorldCode other) => ToString() == other.ToString();
        public override bool Equals(object other) => other is WorldCode code && Equals(code);
        public override int GetHashCode() => ToString().GetHashCode();

        private static int Index(string word)
        {
            for (int i = 0; i < Words.Count; i++)
                if (Words[i] == word)
                    return i;
            return -1;
        }

        /// <summary>256 short words, easy to say and to tell apart.</summary>
        public static readonly IReadOnlyList<string> Words = (
            "acorn alder amber anchor apple apron arch ash aspen autumn badger bank barley basin bay beach " +
            "beacon bean bear beech bell berry birch bird bloom boat bough boulder bower bramble branch brass " +
            "bread breeze brick bridge brook broom bud bulb burrow butter cabin cairn candle canoe cape cedar " +
            "chalk cherry chest cider cliff cloud clover coal coast cobble comet copper coral cork cottage cove " +
            "crane creek crest crocus crow crumb cup curlew daisy dale dawn deer dell dew dock dove " +
            "down drift drum duck dune dusk eagle earth east echo eel egg elder elm ember fable " +
            "falcon farm fawn feather fell fen fern ferry field fig finch fir fire fish flax flint " +
            "flock flour flower foam fog ford forest fountain fox frog frost garden gate gem ginger glade " +
            "glen glow goat gold goose gorse grain grape grass gravel grove gull harbor hare harp hatch " +
            "haven hawk hay hazel heath hedge heron hill hive holly honey hood hook horn house ice " +
            "inlet iris iron isle ivy jam jar jay jetty juniper kelp kettle key kite knoll lace " +
            "lake lamb lamp lane lantern lark laurel leaf ledge lemon lichen light lily lime linden linen " +
            "loaf loch log loom lotus lynx maple marble marsh mast meadow melon mill mint mist mitten " +
            "mole moon moor moss moth mound mouse mug nest nettle night north nut oak oar oat " +
            "olive orchard otter owl paddle pail path peach peak pear pearl pebble perch petal pier pine " +
            "plum pond poppy porch quail quartz quill quilt rabbit raft rain raven reed reef ridge river").Split(' ');
    }
}
