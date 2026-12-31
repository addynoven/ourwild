using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The overlay's sums, shown to the tests: these see the adventure's assembly and not the studio's, and
    /// the input system cannot be loaded outside Unity, so keys are words here.
    /// </summary>
    public sealed class TouchSums
    {
        private readonly KeyTaps<string> taps = new KeyTaps<string>();

        public static float Least => TouchMath.Least;
        public static float Point(float dpi, float safeWide, float safeHigh) => TouchMath.Point(dpi, safeWide, safeHigh);
        public static int Pick(IReadOnlyList<Rect> spots, Vector2 p, float min) => TouchMath.Pick(spots, p, min);

        /// <summary>A row of the paper pages under a finger, and the pitch of the store's places, in paper units.</summary>
        public const float Row = 118f, Place = 116f;

        /// <summary>Pixels to a paper unit: the sheet's desk is 1680 by 950 of them.</summary>
        public static float PaperScale(float wide, float high) => Mathf.Min(high / 950f, wide / 1680f);

        /// <summary>The buttons that can be up together.</summary>
        public static Rect[] Walking(Rect safe) => new[]
        {
            TouchMath.Jump(safe), TouchMath.Use(safe), TouchMath.Held(safe), TouchMath.Creep(safe), TouchMath.Books(safe),
            TouchMath.Extra(safe, 0), TouchMath.Extra(safe, 1)
        };

        public static Rect Tool(Rect safe, int i, int count) => TouchMath.Tool(safe, i, count);
        public static Rect Book(Rect safe, int i) => TouchMath.Book(safe, i);

        public void Press(string key) => taps.Press(key);
        public void Release(string key) => taps.Release(key);
        public void Tap(string key) => taps.Tap(key);
        public bool Step() => taps.Step();
        public string Down => string.Join(" ", new SortedSet<string>(taps.Down));
    }
}
