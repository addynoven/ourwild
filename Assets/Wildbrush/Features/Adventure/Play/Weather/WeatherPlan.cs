using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>One soft rain. <see cref="From"/> counts hours from the morning of its day (7 o'clock); it may run into the next.</summary>
    public struct Spell
    {
        public bool Any;
        public float From, Hours;
        public float End => From + Hours;
    }

    /// <summary>The weather of one moment, each 0 to 1.</summary>
    public struct WeatherNow
    {
        /// <summary>Falling now.</summary>
        public float Rain;
        /// <summary>The sky closing in: half an hour before the rain, till a little after it.</summary>
        public float Clouds;
        /// <summary>Ground, deck and trunks: wet in the rain, dry an hour after it.</summary>
        public float Wet;
        /// <summary>Thick mist on the morning after a rain.</summary>
        public float Mist;
        public float Wind;
        /// <summary>The warm break in the clouds when the rain has gone.</summary>
        public float Break;
    }

    /// <summary>
    /// The weather of an adventure, from the map's seed and the day: the same every time, with nothing to keep.
    /// A day here is as the game counts it: from waking at 7 to the next waking. About every fourth day has one
    /// rain of 2 to 5 hours, often at dusk or in the night; never on the first two days, which stay the golden,
    /// foggy evening and the fog morning of the beginning. No rule here punishes: rain is only weather.
    /// </summary>
    public static class WeatherPlan
    {
        /// <summary>Days in a stretch that has one rain, or now and then none.</summary>
        public const int Stretch = 4;
        public const float Wake = 7f, MinHours = 2f, MaxHours = 5f, CloudsBefore = .5f, DryHours = 1f;
        /// <summary>The share of stretches that stay dry.</summary>
        private const float Dry = .12f;

        /// <summary>Hours since the morning of the day: 0 at 7 o'clock, 10 at 17, 17 at midnight.</summary>
        public static float Since(float hour)
        {
            hour = ((hour % 24f) + 24f) % 24f;
            return hour >= Wake ? hour - Wake : hour + 24f - Wake;
        }

        /// <summary>Our own numbers: the same on every machine.</summary>
        private static float Unit(int seed, int n, uint salt)
        {
            uint h = unchecked((uint)seed * 2654435761u ^ ((uint)n + 0x9E3779B9u) * 2246822519u ^ salt * 3266489917u);
            h ^= h >> 15;
            h = unchecked(h * 2246822519u);
            h ^= h >> 13;
            h = unchecked(h * 3266489917u);
            h ^= h >> 16;
            return (h >> 8) / 16777216f;
        }

        /// <summary>The day of this stretch that has the rain, or 0.</summary>
        private static int RainDay(int seed, int stretch)
        {
            if (stretch < 0 || Unit(seed, stretch, 1u) < Dry) return 0;
            int first = 2 + stretch * Stretch;
            int pick = first + Math.Min(Stretch - 1, (int)(Unit(seed, stretch, 2u) * Stretch));
            // The second day is the fog morning of the beginning.
            if (pick < 3) pick = 3;
            // Never two days running: a rain is something special.
            if (pick == first && RainDay(seed, stretch - 1) == first - 1) pick++;
            return pick;
        }

        /// <summary>The rain that begins on this day, if one does.</summary>
        public static Spell Of(int seed, int day)
        {
            if (day < 3 || RainDay(seed, (day - 2) / Stretch) != day) return default;
            float when = Unit(seed, day, 3u), u = Unit(seed, day, 4u);
            // Often at dusk (17 to 20 o'clock) or in the night (21 to 3), sometimes by day (9 to 15).
            float from = when < .45f ? 10f + 3f * u : when < .75f ? 14f + 6f * u : 2f + 6f * u;
            return new Spell { Any = true, From = from, Hours = MinHours + (MaxHours - MinHours) * Unit(seed, day, 5u) };
        }

        private static float Smooth(float t)
        {
            t = Math.Min(Math.Max(t, 0f), 1f);
            return t * t * (3f - 2f * t);
        }

        public static WeatherNow At(int seed, int day, float hour)
        {
            var now = new WeatherNow();
            float h = Since(hour);
            for (int back = 0; back <= 1; back++)
            {
                Spell s = Of(seed, day - back);
                if (!s.Any) continue;
                // Hours since it began; a rain of yesterday may still fall, or still be drying.
                float t = h + 24f * back - s.From, over = t - s.Hours;
                now.Clouds = Math.Max(now.Clouds, Smooth((t + CloudsBefore) / CloudsBefore) * (1f - Smooth(over / .75f)));
                now.Rain = Math.Max(now.Rain, Smooth(t / .4f) * Smooth(-over / .5f));
                float wet = t <= 0f ? 0f : over < 0f ? Smooth(t / .25f) : Math.Max(0f, 1f - over / DryHours);
                now.Wet = Math.Max(now.Wet, wet);
                if (over > 0f) now.Break = Math.Max(now.Break, Smooth(over / .3f) * (1f - Smooth((over - .3f) / 1.5f)));
                // Mist rises before the morning after and lies till about ten.
                if (back == 1) now.Mist = Math.Max(now.Mist, 1f - Smooth((h - 1.5f) / 2f));
                else if (over > 0f) now.Mist = Math.Max(now.Mist, Smooth((h - 21.5f) / 1.5f));
            }
            // Now and then a windy hour by day; and the rain comes with a little wind of its own.
            if (day > 1 && Unit(seed, day, 6u) < .3f)
            {
                float x = h - (1f + 9f * Unit(seed, day, 7u));
                now.Wind = Smooth(x / .15f) * Smooth((1f - x) / .15f);
            }
            now.Wind = Math.Max(now.Wind, .35f * now.Rain);
            return now;
        }

        /// <summary>Did rain fall in the night before this morning, between 21 o'clock and half past six?</summary>
        public static bool RainedBeforeDawn(int seed, int day)
        {
            Spell s = Of(seed, day - 1);
            return s.Any && s.From < 23.5f && s.End > 14f;
        }

        /// <summary>
        /// Is this the morning for "It rained before dawn"? Only when it did, not in winter (then it snowed),
        /// and not twice within a week.
        /// </summary>
        public static bool RainMorning(int seed, int day, bool winter)
        {
            if (winter || !RainedBeforeDawn(seed, day)) return false;
            for (int back = 1; back < 7; back++)
                if (RainedBeforeDawn(seed, day - back)) return false;
            return true;
        }
    }
}
