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

        /// <summary><paramref name="unit"/>: pixels to a point. It all stands low in the middle of the screen.</summary>
        public SkyPanel(float wide, float high, float unit, bool seasons)
        {
            // A small screen still holds it whole.
            Unit = Math.Min(unit, Math.Min(wide / 600f, high / 270f));
            float u = Unit, card = 132f * u, tall = 82f * u, gap = 14f * u, row = 44f * u, edge = 10f * u;
            float width = 4f * card + 3f * gap;
            float height = tall + (seasons ? tall + gap / 2f : 0f) + row;
            float left = (wide - width) / 2f, y = high - edge - height;
            Panel = new PageRect(left, y, width, height);
            for (int i = 0; i < 4; i++) Times[i] = new PageRect(left + i * (card + gap), y, card, tall);
            if (seasons)
            {
                Seasons = new PageRect[4];
                for (int i = 0; i < 4; i++) Seasons[i] = new PageRect(left + i * (card + gap), y + tall + gap / 2f, card, tall);
            }
            Switch = new PageRect((wide - 290f * u) / 2f, y + height - row, 290f * u, row);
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
