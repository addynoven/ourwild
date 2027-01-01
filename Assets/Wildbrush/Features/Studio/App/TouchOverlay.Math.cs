// The sums behind touch: how big a point is, where the adventure's buttons stand, how far a small thing
// reaches for a finger, and the keys the buttons press. Plain functions, so that tests can ask them.
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Studio
{
    internal static class TouchMath
    {
        /// <summary>Nothing to press is smaller than this many points a side.</summary>
        public const float Least = 44f;

        /// <summary>Pixels to a point: 160 to the inch, but a small screen still fits 640 by 340 points.</summary>
        public static float Point(float dpi, float safeWide, float safeHigh) =>
            Mathf.Min(dpi > 0f ? dpi / 160f : 2f, safeWide / 640f, safeHigh / 340f);

        /// <summary><see cref="Least"/> in pixels of this screen.</summary>
        public static float Finger => Least * Point(Screen.dpi, Screen.safeArea.width, Screen.safeArea.height);

        /// <summary>Grown about its middle to at least <paramref name="min"/> a side.</summary>
        public static Rect Grow(Rect at, float min)
        {
            float wide = Mathf.Max(at.width, min), high = Mathf.Max(at.height, min);
            return new Rect(at.center.x - wide / 2f, at.center.y - high / 2f, wide, high);
        }

        /// <summary>How far a point lies outside a rect, 0 inside it.</summary>
        public static float Away(Rect at, Vector2 p) =>
            new Vector2(Mathf.Max(at.xMin - p.x, 0f, p.x - at.xMax), Mathf.Max(at.yMin - p.y, 0f, p.y - at.yMax)).magnitude;

        /// <summary>
        /// Which of these a finger meant: each reaches at least <paramref name="min"/> a side, and of those that
        /// reach it the nearest as drawn wins (the later of two as near: it lies on top). -1 for none.
        /// </summary>
        public static int Pick(IReadOnlyList<Rect> spots, Vector2 p, float min)
        {
            int best = -1;
            float near = float.PositiveInfinity;
            for (int i = 0; i < spots.Count; i++)
            {
                // Scrolled out of sight.
                if (spots[i].width <= 0f || !Grow(spots[i], min).Contains(p)) continue;
                float away = Away(spots[i], p);
                if (away > near) continue;
                near = away;
                best = i;
            }
            return best;
        }

        // ---- the adventure's buttons, in points, y from the top ----

        public static Rect Jump(Rect safe) => new Rect(safe.xMax - 96f, safe.yMax - 96f, 72f, 72f);
        public static Rect Use(Rect safe) => new Rect(safe.xMax - 196f, safe.yMax - 112f, 84f, 84f);
        /// <summary>The rod's button in a boat, left of the use button, which there gets one out.</summary>
        public static Rect Boat(Rect safe) => new Rect(safe.xMax - 292f, safe.yMax - 112f, 84f, 84f);
        public static Rect Held(Rect safe) => new Rect(safe.xMax - 96f, safe.yMax - 184f, 72f, 72f);
        public static Rect Creep(Rect safe) => new Rect(safe.xMax - 268f, safe.yMax - 84f, 56f, 56f);
        /// <summary>Bag, map, book and plans: where the map button stands in the building game.</summary>
        public static Rect Books(Rect safe) => new Rect(safe.xMax - 70f, safe.y + 8f, 56f, 56f);
        /// <summary>The list left of <see cref="Books"/>: it ends above the thumb buttons on the shortest screen.</summary>
        public static Rect Book(Rect safe, int i) => new Rect(safe.xMax - 262f, safe.y + 8f + i * 50f, 120f, 48f);
        /// <summary>Small words over the use button: stop, put back, bait.</summary>
        public static Rect Extra(Rect safe, int i) => new Rect(safe.xMax - 196f, safe.yMax - 164f - i * 50f, 84f, 48f);
        /// <summary>The strip that opens leftward from the held tool.</summary>
        public static Rect Tool(Rect safe, int i, int count)
        {
            Rect held = Held(safe);
            return new Rect(held.x - (count - i) * 62f, held.y + 6f, 60f, 60f);
        }
    }

    /// <summary>
    /// Keys as buttons press them. A press lasts at least one frame, however quick the finger was, so that
    /// whoever asks "pressed in this frame" hears of it.
    /// </summary>
    internal sealed class KeyTaps<TKey>
    {
        private readonly HashSet<TKey> down = new HashSet<TKey>(), fresh = new HashSet<TKey>(), lifting = new HashSet<TKey>();
        private bool changed;

        public IEnumerable<TKey> Down => down;

        public void Press(TKey key)
        {
            lifting.Remove(key);
            if (!down.Add(key)) return;
            fresh.Add(key);
            changed = true;
        }

        public void Release(TKey key)
        {
            if (down.Contains(key)) lifting.Add(key);
        }

        public void Tap(TKey key)
        {
            Press(key);
            Release(key);
        }

        /// <summary>Once a frame. True when what is down has changed and the keyboard should be told.</summary>
        public bool Step()
        {
            var kept = new List<TKey>();
            foreach (TKey key in lifting)
                if (fresh.Contains(key)) kept.Add(key);
                else changed |= down.Remove(key);
            lifting.Clear();
            foreach (TKey key in kept) lifting.Add(key);
            fresh.Clear();
            bool was = changed;
            changed = false;
            return was;
        }
    }
}
