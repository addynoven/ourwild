using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>How a friend's light looks, as plain sums (docs/adventure-together.md, section 4).</summary>
    public static class FriendsViewSums
    {
        /// <summary>A name reads fully up to here, and is gone at <see cref="NameGone"/>. Metres.</summary>
        public const float NameClear = 18f, NameGone = 27f;
        /// <summary>Seconds a light takes to go out or to come.</summary>
        public const float Fade = 1.5f;
        /// <summary>Only so many friends ask for a light: there are four real ones in all.</summary>
        public const int Lit = 2;
        /// <summary>Where one can no longer read names through a hill's inside (a cave): metres.</summary>
        public const float NameUnder = 8f;

        /// <summary>Metres over the feet at which the light is carried.</summary>
        public static float Height(TogetherFlags flags) =>
            (flags & TogetherFlags.Asleep) != 0 ? .3f
            : (flags & TogetherFlags.Boat) != 0 ? .65f
            : (flags & TogetherFlags.Sitting) != 0 ? .55f
            : .95f;

        /// <summary>The lamp's strength: dim in sleep, gentler between walls.</summary>
        public static float Strength(TogetherFlags flags) =>
            (flags & TogetherFlags.Asleep) != 0 ? .22f
            : (flags & TogetherFlags.Inside) != 0 ? .65f
            : (flags & TogetherFlags.Sitting) != 0 ? .8f
            : 1f;

        /// <summary>
        /// The lamp is there to find each other by: full far off, small beside one, where several of them would
        /// blind the picture, and least by day. <paramref name="dusk"/>: 0 by day, 1 at night.
        /// </summary>
        public static float Found(float distance, float dusk)
        {
            float close = .07f + .2f * Clamp(dusk), far = Clamp((distance - 12f) / 28f);
            return close + (1f - close) * far * far;
        }

        public static float Name(float distance) => Clamp((NameGone - distance) / (NameGone - NameClear));

        /// <summary>One step of a light coming or going out: 0 to 1.</summary>
        public static float Level(float level, bool here, float step) => Clamp(level + (here ? step : -step) / Fade);

        /// <summary>The lantern's swing in degrees: with the metres walked, and by how fast one walks.</summary>
        public static float Sway(float walked, float moving) => (float)Math.Sin(walked * 3.4) * 14f * Clamp(moving);

        /// <summary>The tool's stir while a deed is done, in degrees.</summary>
        public static float Deed(string deed, float time) => string.IsNullOrEmpty(deed) ? 0f : (float)Math.Sin(time * 7.0) * 22f;

        /// <summary>
        /// The places of the <paramref name="most"/> nearest, by their distances; a negative distance is nobody.
        /// </summary>
        public static int Nearest(float[] distances, int most, bool[] taken)
        {
            Array.Clear(taken, 0, taken.Length);
            int count = 0;
            while (count < most)
            {
                int best = -1;
                for (int i = 0; i < distances.Length; i++)
                    if (!taken[i] && distances[i] >= 0f && (best < 0 || distances[i] < distances[best]))
                        best = i;
                if (best < 0) break;
                taken[best] = true;
                count++;
            }
            return count;
        }

        /// <summary>
        /// May a name be seen: not where ground stands between the eye and it. Under a hill (the eye below the
        /// ground) the ground says nothing, so only near ones are named.
        /// </summary>
        public static bool Seen(float ex, float ey, float ez, float x, float y, float z, Func<float, float, float> ground)
        {
            float dx = x - ex, dy = y - ey, dz = z - ez;
            float far = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (far > NameGone) return false;
            if (ground(ex, ez) > ey) return far <= NameUnder;
            int steps = (int)Math.Ceiling(far);
            for (int i = 1; i < steps; i++)
            {
                float t = i / (float)steps;
                if (ground(ex + dx * t, ez + dz * t) > ey + dy * t) return false;
            }
            return true;
        }

        private static float Clamp(float v) => v < 0f ? 0f : v > 1f ? 1f : v;
    }
}
