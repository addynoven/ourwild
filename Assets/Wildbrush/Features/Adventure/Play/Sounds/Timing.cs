using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>When music may play: rarely, with at least six minutes of nature between two pieces.</summary>
    public sealed class Rare
    {
        public const float Gap = 360f;
        /// <summary>One phrase of <c>Music</c> with its last notes ringing.</summary>
        public const float Piece = 52f;

        private float left, quiet = Gap;

        public bool Playing => left > 0f;

        public void Tick(float step)
        {
            if (left > 0f)
            {
                left -= step;
                if (left <= 0f) quiet = 0f;
            }
            else quiet += step;
        }

        /// <summary>Begin a piece if nature has had its time. True when it begins.</summary>
        public bool Try()
        {
            if (Playing || quiet < Gap) return false;
            left = Piece;
            return true;
        }

        /// <summary>Somebody turned the radio on: that one is asked for.</summary>
        public void Force() => left = Piece;
    }

    /// <summary>Which animal is heard from afar, by hour and place. No scene, no sound.</summary>
    public sealed class Calls
    {
        public enum Who { Owl, Songbird, Duck, Deer, Fox, Bear }
        private const int Count = 6;
        private static readonly float[] Least = { 35f, 3f, 20f, 70f, 90f, 6f }, Most = { 70f, 8f, 45f, 140f, 180f, 11f };

        private readonly Random random;
        private readonly float[] wait = new float[Count];

        public Calls(int seed)
        {
            random = new Random(seed);
            for (int i = 0; i < Count; i++) wait[i] = Between(Least[i], Most[i]) * .5f;
        }

        private float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);

        public static bool Awake(Who who, float hour, float water, float woods, bool bear)
        {
            switch (who)
            {
                case Who.Owl: return Mix.Window(hour, 21f, 4.5f) > .5f;
                case Who.Songbird: return Mix.Window(hour, 5f, 8.5f) > .5f;
                case Who.Duck: return Mix.Window(hour, 6f, 20f) > .5f && water < 30f;
                case Who.Deer: return (Mix.Window(hour, 4.5f, 8f) > .5f || Mix.Window(hour, 18f, 22f) > .5f) && woods > .2f;
                case Who.Fox: return Mix.Window(hour, 19f, 1f) > .5f;
                default: return bear;
            }
        }

        /// <summary>One call due now, or null. Sleeping animals do not count down.</summary>
        public Who? Tick(float step, float hour, float water, float woods, bool bear)
        {
            for (int i = 0; i < Count; i++)
            {
                if (!Awake((Who)i, hour, water, woods, bear) || (wait[i] -= step) > 0f) continue;
                wait[i] = Between(Least[i], Most[i]);
                return (Who)i;
            }
            return null;
        }
    }
}
