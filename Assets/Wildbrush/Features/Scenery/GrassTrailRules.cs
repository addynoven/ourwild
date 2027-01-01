using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The numbers of the grass's trail picture, and what its shader (Resources/GrassTrail.shader) does to one pixel,
    /// written once more where tests can run it. Change both together.
    /// </summary>
    public static class GrassTrailRules
    {
        /// <summary>Pixels along one side, and the metres they cover.</summary>
        public const int Side = 512;
        public const float Across = 40f, Pixel = Across / Side;
        /// <summary>Seconds a blade stays down, and seconds it then takes to stand again from flat.</summary>
        public const float Hold = 6f, Rise = 19f;

        /// <summary>The window's first pixel, counted in whole pixels of the world: it never moves by less than one.</summary>
        public static int Corner(float eye) => Mathf.FloorToInt(eye / Pixel) - Side / 2;

        /// <summary>The pixel of the last picture that shows the same ground as this one, or -1 when it was outside.</summary>
        public static int Before(int pixel, int shift)
        {
            int was = pixel + shift;
            return was >= 0 && was < Side ? was : -1;
        }

        /// <summary>One frame of rising back. No time, no change.</summary>
        public static void Step(ref float press, ref float hold, float dt)
        {
            if (dt <= 0f) return;
            float after = hold - dt;
            hold = Mathf.Max(after, 0f);
            // What is left of this frame once the hold has run out.
            if (after < 0f) press = Mathf.Max(0f, press + after / Rise);
        }

        /// <summary>How much of a stamp lands this far from its middle line: whole to three quarters of its width, then soft.</summary>
        public static float Soft(float distance, float width)
        {
            float t = Mathf.Clamp01((distance - width * .75f) / (width * .25f));
            return 1f - t * t * (3f - 2f * t);
        }
    }
}
