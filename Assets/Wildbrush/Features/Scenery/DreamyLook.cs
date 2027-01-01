using System;
using System.Collections.Generic;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The second set of values, "dreamy": layered glowing fog, a near front dark as cut paper and colours that
    /// melt into one another. It is the game's look; "Soft fog" in the settings turns it off, and
    /// <c>"dreamy": 0.5</c> in look.json dials it. In look.json each of its values is named <c>dream.</c> and
    /// then today's name. What it does not name is as without it.
    /// </summary>
    public sealed partial class Look
    {
        /// <summary>What <c>dreamy</c> is before a look.json says: the game sets 1 (Atmosphere).</summary>
        public static float ByDefault;
        /// <summary>The player has turned "Soft fog" off: nothing of it shows, whatever else asks.</summary>
        public static bool SwitchedOff;

        private readonly Dictionary<string, string> dreams = new Dictionary<string, string>();

        /// <summary>How much of the dreamy look shows, 0 to 1.</summary>
        public float Dreamy => !SwitchedOff && values.TryGetValue("dreamy", out float[] found) ? Math.Min(Math.Max(found[0], 0f), 1f) : 0f;

        private void Dreams()
        {
            // By mood: morning (pale gold), day (light green, airy), evening (peach to orange), night (blue).
            // Noon stays clear enough to find the way, night dark but not black. How much of a thing at 60 m the
            // fog may take is held in Air.hlsl (HazeSlow, HazeThick).
            Dream("fogStart", 3f, 12f, 5f, 6f);
            Dream("fogDensity", .042f, .017f, .033f, .028f);
            Dream("haze", 1.35f, .75f, 1.2f, 1.05f);
            Dream("mist", .60f, .24f, .50f, .38f);
            Dream("richness", .42f, .18f, .46f, .42f);
            Dream("front", .60f, .40f, .62f, .60f);
            Dream("paintFront", .58f, .46f, .60f, .54f);
            DreamColours("frontColour", new[] { .36f, .46f, .62f }, new[] { .48f, .63f, .66f }, new[] { .36f, .40f, .62f }, new[] { .34f, .46f, .78f });
            DreamColours("air", new[] { 1f, .87f, .58f, .62f }, new[] { .72f, .90f, .72f, .26f }, new[] { 1f, .60f, .38f, .56f }, new[] { .28f, .40f, .70f, .50f });
            Dream("airSun", .35f, .15f, .8f, 0f);
            Dream("fogLayers", .46f, .18f, .40f, .28f);
            Dream("fogGlow", .55f, .18f, .70f, 0f);
            Dream("beams", .30f, .10f, .34f, 0f);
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
