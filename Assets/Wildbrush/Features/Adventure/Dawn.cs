namespace Wildbrush.Adventure
{
    /// <summary>
    /// Tells when a day begins: whenever the clock passes six in the morning, awake or asleep, and once for each
    /// time it does. No Unity.
    /// </summary>
    public sealed class Dawn
    {
        public const float Hour = 6f;
        /// <summary>The clock never runs further than this in one frame, also not after T. More is somebody setting it.</summary>
        private const float Longest = 4f;

        private float was = -1f;

        /// <summary>The hour it is in this frame. True when a day has begun since the last one.</summary>
        public bool Runs(float hour)
        {
            float from = was, ahead = Ahead(was, hour);
            was = hour;
            return from >= 0f && ahead <= Longest && Passes(from, ahead);
        }

        /// <summary>Slept from the last hour told to this one. True when a day began meanwhile.</summary>
        public bool Sleeps(float hour)
        {
            float from = was < 0f ? hour : was, ahead = Ahead(from, hour);
            was = hour;
            // From seven to seven is a whole day.
            return Passes(from, ahead > 0f ? ahead : 24f);
        }

        private static float Ahead(float from, float to) => to >= from ? to - from : to - from + 24f;

        private static bool Passes(float from, float ahead)
        {
            // Who stands at six sharp has had it already.
            float left = from < Hour ? Hour - from : Hour - from + 24f;
            return left <= ahead;
        }
    }
}
