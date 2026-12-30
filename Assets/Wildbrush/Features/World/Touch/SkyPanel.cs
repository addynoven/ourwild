using System;

namespace Wildbrush.World
{
    /// <summary>
    /// Where the Sky panel's parts stand: a row of times of day, a row of seasons (not in a shared world) and
    /// the switch for time moving by itself. Pixels, y from the top.
    /// </summary>
    public sealed class SkyPanel
    {
        public readonly PageRect Panel, Switch;
        public readonly PageRect[] Times = new PageRect[4], Seasons;
        public readonly float Unit;

        /// <summary>
        /// <paramref name="unit"/>: pixels to a point. The panel hangs from <paramref name="top"/>, against the
        /// left edge at <paramref name="x"/>, or with <paramref name="fromRight"/> against the right one.
        /// </summary>
        public SkyPanel(float wide, float high, float unit, float x, float top, bool seasons, bool fromRight)
        {
            // A small screen still holds it whole.
            Unit = Math.Min(unit, Math.Min(wide / 340f, high / 290f));
            float u = Unit, card = 68f * u, tall = 80f * u, gap = 6f * u, pad = 12f * u;
            float width = 4f * card + 3f * gap + 2f * pad;
            float height = pad * 2f + tall + (seasons ? tall + gap : 0f) + gap + 48f * u;
            float left = Math.Max(0f, Math.Min(wide - width, fromRight ? x - width : x));
            float y = Math.Max(0f, Math.Min(high - height, top));
            Panel = new PageRect(left, y, width, height);
            for (int i = 0; i < 4; i++) Times[i] = new PageRect(left + pad + i * (card + gap), y + pad, card, tall);
            if (seasons)
            {
                Seasons = new PageRect[4];
                for (int i = 0; i < 4; i++) Seasons[i] = new PageRect(left + pad + i * (card + gap), y + pad + tall + gap, card, tall);
            }
            Switch = new PageRect(left + pad, y + height - pad - 48f * u, width - 2f * pad, 48f * u);
        }

        /// <summary>The part of the day nearest this hour: 0 dawn, 1 day, 2 evening, 3 night.</summary>
        public static int Part(float hour)
        {
            int best = 0;
            float near = 24f;
            for (int i = 0; i < DayClock.Parts.Length; i++)
            {
                float far = Math.Abs(DayClock.Wrap(hour - DayClock.Parts[i] + 12f) - 12f);
                if (far >= near) continue;
                near = far;
                best = i;
            }
            return best;
        }
    }
}
