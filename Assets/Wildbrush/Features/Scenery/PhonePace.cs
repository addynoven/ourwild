using System;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// How fine a phone draws, at a steady 30 frames a second: it starts coarse and climbs while the rate
    /// stays there. Steps count from 0, the finest.
    /// </summary>
    public sealed class PhonePace
    {
        /// <summary>Rows drawn (never more than about 720), how far the grass goes, and <see cref="Quality"/>.</summary>
        public static readonly (int rows, float grass, int quality)[] Steps =
        {
            (720, 40f, 1), (640, 36f, 1), (560, 32f, 1), (480, 28f, 0), (400, 24f, 0)
        };

        public const int Start = 2, Target = 30;
        private const float Hopeless = 15f, Slow = 27f, Steady = 29f;
        private const int Patience = 6;

        private int good, finest;

        public int Step { get; private set; } = Start;

        /// <summary>Take the rate of the last few seconds; true if the step moved.</summary>
        public bool Measured(float rate)
        {
            int was = Step;
            good = rate >= Steady ? good + 1 : 0;
            if (rate < Hopeless) Step = Steps.Length - 1;
            else if (rate < Slow) Step = Math.Min(Step + 1, Steps.Length - 1);
            else if (good >= Patience && Step > finest) Step--;
            if (Step == was) return false;
            // A step that was too slow is not tried again, so that the picture does not swing to and fro.
            if (Step > was) finest = Math.Min(was + 1, Steps.Length - 1);
            good = 0;
            return true;
        }
    }
}
