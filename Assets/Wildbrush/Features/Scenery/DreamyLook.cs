using System;
using System.Collections.Generic;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The second set of values, "dreamy": layered glowing fog, a near front dark as cut paper and colours that
    /// melt into one another. <c>"dreamy": 1</c> in look.json or <c>-dreamy</c> turns it on. In look.json each
    /// of its values is named <c>dream.</c> and then today's name. What it does not name is as today.
    /// </summary>
    public sealed partial class Look
    {
        /// <summary>What <c>dreamy</c> is before a look.json says: 1 with <c>-dreamy</c> on the command line.</summary>
        public static float ByDefault;

        private readonly Dictionary<string, string> dreams = new Dictionary<string, string>();

        /// <summary>How much of the dreamy look shows, 0 to 1.</summary>
        public float Dreamy => values.TryGetValue("dreamy", out float[] found) ? Math.Min(Math.Max(found[0], 0f), 1f) : 0f;

        private void Dreams()
        {
            // By mood: morning (pale gold), day (light green, airy), evening (peach to orange), night (blue).
            Dream("fogStart", 3f, 9f, 5f, 6f);
            Dream("fogDensity", .042f, .020f, .033f, .031f);
            Dream("haze", 1.35f, .9f, 1.2f, 1.1f);
            Dream("mist", .68f, .36f, .56f, .44f);
            Dream("richness", .42f, .18f, .46f, .42f);
            Dream("front", .66f, .50f, .72f, .70f);
            Dream("paintFront", .68f, .56f, .72f, .62f);
            DreamColours("frontColour", new[] { .36f, .46f, .62f }, new[] { .44f, .60f, .62f }, new[] { .34f, .38f, .60f }, new[] { .30f, .42f, .74f });
            DreamColours("air", new[] { 1f, .87f, .58f, .62f }, new[] { .72f, .90f, .72f, .30f }, new[] { 1f, .60f, .38f, .56f }, new[] { .28f, .40f, .70f, .50f });
            Dream("airSun", .35f, .15f, .8f, 0f);
            Dream("fogLayers", .48f, .26f, .42f, .32f);
            Dream("fogGlow", .55f, .18f, .70f, 0f);
            Dream("beams", .30f, 0f, .34f, 0f);
            DreamOne("front.down", .88f);
        }

        /// <summary>The dreamy twin of a value: a name of its own, so a look.json can set it.</summary>
        private void DreamOne(string key, params float[] value)
        {
            string name = "dream." + key;
            Set(name, value);
            dreams[key] = name;
        }

        private void Dream(string key, float morning, float day, float evening, float night)
        {
            DreamOne(Moods[Morning] + "." + key, morning);
            DreamOne(Moods[Day] + "." + key, day);
            DreamOne(Moods[Evening] + "." + key, evening);
            DreamOne(Moods[Night] + "." + key, night);
        }

        private void DreamColours(string key, float[] morning, float[] day, float[] evening, float[] night)
        {
            DreamOne(Moods[Morning] + "." + key, morning);
            DreamOne(Moods[Day] + "." + key, day);
            DreamOne(Moods[Evening] + "." + key, evening);
            DreamOne(Moods[Night] + "." + key, night);
        }
    }
}
