// Walking: the picture stays clear. The stick is wherever the left thumb lands, faint while held; menu, map
// and jump come on arrival and after a tap (World/Touch/Coach.cs says when). Jump works unseen.
#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    public sealed partial class TouchOverlay
    {
        /// <summary>How clearly the buttons and each word are seen, 0 to 1.</summary>
        private float seen, moveSeen, lookSeen, jumpSeen;
        private Vector2 stickAt;
        private readonly Dictionary<int, (float time, Vector2 at, Vector2 pixel)> taps = new Dictionary<int, (float, Vector2, Vector2)>();

        /// <summary>The left lower part of the screen, where a thumb becomes the stick.</summary>
        private bool ForStick(Vector2 at) => at.x < safe.x + safe.width * .45f && at.y > safe.y + safe.height * .35f;

        /// <summary>Where the stick is while held, else where it is shown to those learning it.</summary>
        private Rect Stick
        {
            get
            {
                Vector2 c = thumb >= 0 ? stickAt : new Vector2(safe.x + 94f, safe.yMax - 90f);
                return new Rect(c.x - 64f, c.y - 64f, 128f, 128f);
            }
        }

        private void FadeWalk()
        {
            float step = Time.unscaledDeltaTime * 2f;
            bool walking = state.mode == "walk";
            seen = Mathf.MoveTowards(seen, walking && (state.shown || menu) ? 1f : 0f, step);
            moveSeen = Mathf.MoveTowards(moveSeen, walking && state.moveHint ? 1f : 0f, step);
            lookSeen = Mathf.MoveTowards(lookSeen, walking && state.lookHint ? 1f : 0f, step);
            jumpSeen = Mathf.MoveTowards(jumpSeen, walking && state.jumpHint ? 1f : 0f, step);
        }

        private void Touched(int id, Vector2 at, Vector2 pixel) => taps[id] = (Time.unscaledTime, at, pixel);

        /// <summary>A finger lifted from the picture itself: was it a tap?</summary>
        private void Tapping(int id, Vector2 at, Vector2 pixel)
        {
            if (!taps.TryGetValue(id, out var from)) return;
            taps.Remove(id);
            // On the Sky panel a slow press counts as well.
            float held = state.mode == "sky" ? 0f : Time.unscaledTime - from.time;
            if (Coach.IsTap(held, Vector2.Distance(from.at, at)))
                Say("tap", pixel.x / Screen.width, pixel.y / Screen.height);
        }

        private void DrawStick()
        {
            float alpha = thumb >= 0 ? .5f : .8f * Mathf.Max(moveSeen, state.always ? .6f : 0f);
            if (alpha <= 0f) return;
            Fill(Stick, disc, new Color(Night.r, Night.g, Night.b, .5f * alpha));
            Fill(Stick, ring, new Color(Ink.r, Ink.g, Ink.b, .7f * alpha));
            Vector2 c = Stick.center + (thumb >= 0 ? knob : Vector2.zero);
            Fill(new Rect(c.x - 26f, c.y - 26f, 52f, 52f), disc, new Color(Ink.r, Ink.g, Ink.b, alpha));
        }

        private void DrawHints()
        {
            Hint(new Rect(safe.x + 34f, safe.yMax - 182f, 120f, 24f), "Move", moveSeen);
            Hint(new Rect(safe.x + safe.width * .55f, safe.center.y - 12f, safe.width * .3f, 24f), "Drag to look", lookSeen);
            Hint(new Rect(safe.xMax - 127f, safe.yMax - 134f, 120f, 24f), "Jump", jumpSeen);
        }

        private void Hint(Rect at, string what, float alpha)
        {
            if (alpha <= 0f) return;
            // A shadow, so the word reads over snow and sky alike.
            Line(new Rect(at.x + 1f, at.y + 1f, at.width, at.height), what, 17, new Color(.08f, .05f, .12f, .7f * alpha));
            Line(at, what, 17, new Color(Ink.r, Ink.g, Ink.b, alpha));
        }
    }
}
#endif
