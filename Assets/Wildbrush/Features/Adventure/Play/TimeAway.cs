using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The time that went by while nobody was in a shared valley (docs/adventure-valley.md, section 3): how many
    /// game hours, how many mornings among them, and what o'clock it is after. No Unity.
    /// </summary>
    public readonly struct TimeAway
    {
        /// <summary>Real seconds to one hour of the game, and the most that ever pass.</summary>
        public const float SecondsPerHour = 300f, Most = 72f;

        public readonly float Hours, Hour;
        public readonly int Dawns;

        private TimeAway(float hours, int dawns, float hour)
        {
            Hours = hours;
            Dawns = dawns;
            Hour = hour;
        }

        /// <param name="hour">The hour it was when the last one left.</param>
        /// <param name="seconds">Real seconds since then.</param>
        public static TimeAway Of(float hour, float seconds)
        {
            float hours = seconds > 0f ? Math.Min(Most, seconds / SecondsPerHour) : 0f;
            // Who stood at six sharp has had that morning already (Dawn).
            float since = ((hour - Dawn.Hour) % 24f + 24f) % 24f;
            return new TimeAway(hours, (int)((since + hours) / 24f), (hour + hours) % 24f);
        }
    }

    public sealed partial class AdventurePlay
    {
        /// <summary>
        /// Nobody was in the valley for this many real seconds. Once, after the adventure has begun and before the
        /// first picture, and only by who leads; save at once afterwards. The clock and the day go on and every part
        /// that is <see cref="ITimeAway"/> catches up. Nothing is told, so no story and no goal comes of it.
        /// </summary>
        public void PassAway(float seconds)
        {
            TimeAway away = TimeAway.Of(World.Hour, seconds);
            if (away.Hours <= 0f) return;
            State.Day += away.Dawns;
            if (away.Dawns > 0) State.Numbers[AdventureState.DaysAway] = State.Number(AdventureState.DaysAway) + away.Dawns;
            World.Hour = away.Hour;
            // The clock was set, it did not run: the jump is no morning of its own.
            dawn.Sleeps(away.Hour);
            foreach (Part part in parts)
                if (!part.Off && part is ITimeAway one)
                    Safe(part, () => one.Pass(away.Hours, away.Dawns), "Pass");
        }
    }
}
