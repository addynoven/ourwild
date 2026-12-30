using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// The words of one language, as data: each line is "type value: phrase, phrase, ...". Another
    /// language is another such text. Types: kind, thing (one), things (several), amount, place (said
    /// before what it speaks of), placeafter (said after), season, time, mist, skip (needs no mention).
    /// </summary>
    public sealed class WordList
    {
        private readonly Dictionary<string, (string type, string value)> words = new Dictionary<string, (string, string)>();
        /// <summary>The most words in one phrase.</summary>
        public int Longest { get; private set; } = 1;

        public WordList(string text)
        {
            foreach (string line in text.Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon < 0) continue;
                string[] head = line.Substring(0, colon).Trim().Split(' ');
                foreach (string part in line.Substring(colon + 1).Split(','))
                {
                    string phrase = part.Trim();
                    if (phrase.Length == 0) continue;
                    words[phrase] = (head[0], head.Length > 1 ? head[1] : "");
                    Longest = Math.Max(Longest, phrase.Split(' ').Length);
                }
            }
        }

        public bool Find(string phrase, out string type, out string value)
        {
            bool found = words.TryGetValue(phrase, out var word);
            type = word.type;
            value = word.value;
            return found;
        }

        public static readonly WordList English = new WordList(@"
skip: a, an, the, with, and, or, of, in, on, at, to, some, there, is, are, be, i, me, my, want, would, like, make, please, world, map, place, land, side, that, has, have, it, its, surrounded, by, near, next, sheltered
kind Island: island, isle, islet
shape Isles: islands, isles, archipelago, islets
shape Lagoon: lagoon, atoll, ring island, coral reef
shape Crescent: bay, cove, crescent, crescent island, sheltered bay
shape Long: long island, long narrow island, narrow island, long thin island
shape Skerries: skerries, rocky islets, sea rocks
kind Coast: coast, coastline, beach, seaside, shore
kind Valley: valley, valleys, dale, glen
kind Mountains: mountains, mountain, mountainous, alps, alpine, peaks
kind Lakes: lake district, lakeland, land of lakes
kind DeepWoods: deep woods, deep forest, dense forest, dense woods, thick forest, thick woods, jungle
thing lake: lake, pond, tarn
things lake: lakes, ponds
thing river: river, stream, creek, brook
things river: rivers, streams
thing tree: tree, wood, forest, grove, pine
things tree: trees, woods, forests, pines
thing flower: flower, meadow, blossom
things flower: flowers, meadows, blossoms
thing rock: rock, boulder
things rock: rocks, rocky, boulders, stones, cliffs
thing hill: hill, hillside
things hill: hills, hilly
thing flat: flat, plains, level
thing cabin: cabin, hut, house, cottage, lodge, home
things cabin: cabins, huts, houses, cottages, village
thing lighthouse: lighthouse, light house, beacon
thing sea: sea, ocean, water by the sea
nosea: only land, just land, inland
amount none: no, without, not any, zero, treeless
amount few: few, a few, little, a little, sparse, couple, a couple
amount many: many, lots, lots of, a lot of, plenty, plenty of, much, dense, thick, full of, covered in
amount big: big, large, huge, great, wide, giant, high, tall, steep
amount small: small, tiny, little bit of, gentle, low
amount one: one, single
placeafter Middle: in the middle, in the center, in the centre, at the center, at the centre, in its middle, in middle
placeafter North: in the north, to the north, on the north, at the top, on top
placeafter South: in the south, to the south, on the south, at the bottom
placeafter East: in the east, to the east, on the east, on the right, to the right, at the right
placeafter West: in the west, to the west, on the west, on the left, to the left, at the left
placeafter NorthEast: in the north east, in the northeast, top right, in the top right
placeafter NorthWest: in the north west, in the northwest, top left, in the top left
placeafter SouthEast: in the south east, in the southeast, bottom right, in the bottom right
placeafter SouthWest: in the south west, in the southwest, bottom left, in the bottom left
place Middle: middle, central, center, centre
place North: north, northern
place South: south, southern
place East: east, eastern, right
place West: west, western, left
season Spring: spring, springtime
season Summer: summer, summertime
season Autumn: autumn, fall, autumnal
season Winter: winter, wintry, snow, snowy
time Dawn: dawn, sunrise, morning, early
time Noon: noon, midday, daytime, day, afternoon
time Evening: evening, sunset, dusk, golden hour
time Night: night, midnight, moonlit, nighttime
mist: fog, foggy, mist, misty, hazy
");
    }
}
