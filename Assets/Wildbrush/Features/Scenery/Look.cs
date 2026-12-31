using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The look of the world on foot, as numbers: fog, the dark front, the forest floor, night, fire and water,
    /// for the four moods of a day. Every one can be set in a <c>look.json</c> beside the game (LookFile), so a
    /// new look needs no new build. No engine in here: the rules are tested as they are.
    /// </summary>
    public sealed partial class Look
    {
        public const int Morning = 0, Day = 1, Evening = 2, Night = 3;
        public static readonly string[] Moods = { "morning", "day", "evening", "night" };

        /// <summary>The hours where one mood has handed over to the next, and how long the handing over takes.</summary>
        private static readonly float[] Turns = { 5f, 9f, 16f, 20.5f };
        private const float Glide = 1.6f;

        private readonly Dictionary<string, float[]> values = new Dictionary<string, float[]>();
        private readonly Dictionary<string, string[]> moodKeys = new Dictionary<string, string[]>();
        private readonly List<string> order = new List<string>();

        public Look()
        {
            // 0: the look as it is. 1: the dreamy one (DreamyLook.cs); between, a blend of the two.
            Set("dreamy", ByDefault);
            // New with the dreamy look, so nothing of them today.
            Each("fogLayers", 0f, 0f, 0f, 0f);
            Each("fogGlow", 0f, 0f, 0f, 0f);
            Each("beams", 0f, 0f, 0f, 0f);
            // By mood: morning, day, evening, night.
            Each("fogStart", 6f, 16f, 10f, 9f);                 // metres to where the fog begins
            Each("fogDensity", .040f, .014f, .027f, .030f);
            Each("haze", 1.25f, .6f, 1f, 1f);                   // the low mist of the palette, times this
            Each("mist", .50f, .10f, .32f, .28f);               // fog lying in layers between the trees
            Each("richness", .35f, 0f, .35f, .35f);             // how much stronger than the palette the colours are
            Each("front", .42f, .24f, .52f, .58f);              // how deep the dark front is
            Each("paintFront", .50f, .40f, .55f, .50f);         // the painted filter's dark front and edges
            Each("stars", 0f, 0f, 0f, 1.6f);
            Each("window", 0f, 0f, .35f, .60f);                 // windows glowing warm from outside
            Colours("frontColour", new[] { .50f, .62f, .80f }, new[] { .62f, .74f, .82f }, new[] { .46f, .58f, .80f }, new[] { .40f, .52f, .84f });
            // The low air: rgb, and how much of it. Pale gold, clear green, orange, a lighter blue behind the trees.
            Colours("air", new[] { 1f, .86f, .62f, .42f }, new[] { .74f, .86f, .80f, .12f }, new[] { 1f, .56f, .30f, .30f }, new[] { .30f, .40f, .66f, .40f });
            Each("airSun", .3f, 0f, .85f, 0f);                  // 1: only towards the sun
            Colours("rim", new[] { .30f, .22f, .10f }, new[] { .16f, .15f, .06f }, new[] { .36f, .18f, .07f }, new[] { 0f, 0f, 0f });
            Colours("moon", new[] { 0f, 0f, 0f }, new[] { 0f, 0f, 0f }, new[] { 0f, 0f, 0f }, new[] { .35f, .45f, .70f });

            Set("floor.strength", 1f);
            Set("floor.moss", .8f);
            Set("floor.leaves", .7f);
            Set("floor.damp", .8f);
            Set("front.painted", .35f);   // how much of the painted game's own near shade stays under it
            Set("front.down", .8f);       // looking down at the boots lifts the dark front this much
            Set("fire.warm", .7f);        // firelight keeps its own warm colour in the blue of the night
            Set("fire.fog", .5f);         // its glow in the fog
            Set("fire.reach", 8f);        // metres a fire lights at least
            Set("lamps.fire", 1.7f);      // strength of fires and of lamps
            Set("lamps.lamp", 2f);         // a lamp from dusk on, and by day
            Set("lamps.day", .45f);
            Set("lamps.reach", 6f);        // metres a lamp lights at least, with a soft falloff
            Set("room.day", .80f, .84f, .90f);    // a room's light: by day from its windows
            Set("room.warm", 1.25f, .98f, .66f);  // with lamps or stove on: brown and honey
            Set("room.corners", .45f);    // how much darker where two faces meet
            Set("room.glass", .75f);       // a lit room's glass glowing from outside, by dusk and night
            Set("room.glassDay", .25f);
            Set("water.calm", .7f);       // lakes: smaller, weaker pale patches
            Set("water.mirror", .35f);    // more of sky and far trees on them
            Set("water.edge", .6f);       // a dark edge under the bank
            Set("paint.near", 1f);
            // The weather (Adventure/Play/Weather). When it rains is the plan of the map; how it looks is here.
            Set("weather.strokes", .34f);            // the fine strokes near the eye
            Set("weather.curtains", .20f);           // the soft grey curtains far off
            Set("weather.rings", .5f);               // rings on every water
            Set("weather.slant", .16f);              // how far the rain leans, and more in wind
            Set("weather.wet", .74f, .78f, .86f);    // what wetness does to a colour
            Set("weather.sheen", .30f);              // the sky on what is wet
            Set("weather.puddles", 1f);
            Set("weather.dull", .55f);               // clouds on sky and land: duller, never flat
            Set("weather.air", .8f);                 // thicker air in rain: trees behind it paler
            Set("weather.break", .55f);              // the warm break in the clouds afterwards
            Set("weather.mist", 1.1f);               // the thick mist on the morning after
            Set("weather.snowBetween", .3f);         // winter: the share of the snow that falls between snowfalls        // the painting fades out near the eye
            Dreams();
        }

        private void Set(string key, params float[] value)
        {
            if (!values.ContainsKey(key)) order.Add(key);
            values[key] = value;
        }

        private void Each(string key, float morning, float day, float evening, float night)
        {
            Set(Moods[Morning] + "." + key, morning);
            Set(Moods[Day] + "." + key, day);
            Set(Moods[Evening] + "." + key, evening);
            Set(Moods[Night] + "." + key, night);
        }

        private void Colours(string key, float[] morning, float[] day, float[] evening, float[] night)
        {
            Set(Moods[Morning] + "." + key, morning);
            Set(Moods[Day] + "." + key, day);
            Set(Moods[Evening] + "." + key, evening);
            Set(Moods[Night] + "." + key, night);
        }

        /// <summary>Every name a look.json may set.</summary>
        public IReadOnlyList<string> Keys => order;

        /// <summary>A value by name; 0 for a name there is not, so a wrong name never throws.</summary>
        public float Get(string key, int part = 0)
        {
            if (!values.TryGetValue(key, out float[] found) || part >= found.Length) return 0f;
            float amount = Dreamy;
            if (amount <= 0f || !dreams.TryGetValue(key, out string name)) return found[part];
            return found[part] + (values[name][part] - found[part]) * amount;
        }

        /// <summary>A value of the hour: the four moods' values in their shares (<see cref="Weights"/>).</summary>
        public float Mood(string key, float[] shares, int part = 0)
        {
            if (!moodKeys.TryGetValue(key, out string[] names))
            {
                names = new string[Moods.Length];
                for (int i = 0; i < names.Length; i++) names[i] = Moods[i] + "." + key;
                moodKeys[key] = names;
            }
            float sum = 0f;
            for (int i = 0; i < names.Length; i++) sum += Get(names[i], part) * shares[i];
            return sum;
        }

        /// <summary>
        /// The shares of morning, day, evening and night at an hour. They always sum to 1 and glide from one
        /// mood into the next, so the look never jumps.
        /// </summary>
        public static void Weights(float hour, float[] into)
        {
            hour = ((hour % 24f) + 24f) % 24f;
            for (int i = 0; i < Moods.Length; i++) into[i] = 0f;
            // The mood before the first turn of the day is night.
            int now = Night;
            for (int i = 0; i < Turns.Length; i++)
                if (hour >= Turns[i] - Glide * .5f) now = i;
            float turn = Turns[now == Night ? Night : now];
            // Night's turn lies in the evening; in the small hours it has long been reached.
            float since = now == Night && hour < Turns[0] ? Glide : hour - (turn - Glide * .5f);
            float t = Math.Min(Math.Max(since / Glide, 0f), 1f);
            t = t * t * (3f - 2f * t);
            int before = (now + Moods.Length - 1) % Moods.Length;
            into[now] = t;
            into[before] += 1f - t;
        }

        /// <summary>0 by day, 1 from dusk through the night: when lamps carry the picture.</summary>
        public static float Dusk(float[] shares) => Math.Min(shares[Evening] + shares[Night], 1f);

        /// <summary>How strong a lamp still is that far outside its reach: fading out over the last metres, never popping.</summary>
        public static float Fade(float far, float gone = 60f, float over = 14f)
        {
            float t = Math.Min(Math.Max((gone - far) / over, 0f), 1f);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// Take the values of a look.json: <c>{ "evening": { "fogStart": 12 }, "fire.fog": 0.7 }</c>. Names can be
        /// nested or joined with a dot; colours are lists. What it does not name stays. A broken file changes
        /// nothing and gives false; names that are not ours, or of the wrong length, are listed in <paramref name="unknown"/>.
        /// </summary>
        public bool Read(string json, List<string> unknown = null)
        {
            if (string.IsNullOrEmpty(json)) return false;
            var found = new Dictionary<string, float[]>();
            try
            {
                int at = 0;
                Skip(json, ref at);
                if (Peek(json, at) != '{') return false;
                Object(json, ref at, "", found);
            }
            catch (FormatException)
            {
                return false;
            }
            foreach (KeyValuePair<string, float[]> pair in found)
                if (values.TryGetValue(pair.Key, out float[] old) && old.Length == pair.Value.Length) values[pair.Key] = pair.Value;
                else unknown?.Add(pair.Key);
            return true;
        }

        /// <summary>All values as a look.json, to begin a new look from.</summary>
        public string ToJson()
        {
            var text = new StringBuilder("{\n");
            for (int i = 0; i < order.Count; i++)
            {
                float[] value = values[order[i]];
                text.Append("  \"").Append(order[i]).Append("\": ");
                if (value.Length > 1) text.Append('[');
                for (int k = 0; k < value.Length; k++)
                    text.Append(k > 0 ? ", " : "").Append(value[k].ToString("0.####", CultureInfo.InvariantCulture));
                if (value.Length > 1) text.Append(']');
                text.Append(i < order.Count - 1 ? ",\n" : "\n");
            }
            return text.Append('}').ToString();
        }

        private static char Peek(string s, int at) => at < s.Length ? s[at] : '\0';

        /// <summary>Over blanks and <c>// notes</c>.</summary>
        private static void Skip(string s, ref int at)
        {
            while (at < s.Length)
            {
                if (char.IsWhiteSpace(s[at])) at++;
                else if (s[at] == '/' && Peek(s, at + 1) == '/')
                    while (at < s.Length && s[at] != '\n') at++;
                else return;
            }
        }

        private static string Text(string s, ref int at)
        {
            if (Peek(s, at) != '"') throw new FormatException("name");
            int from = ++at;
            while (at < s.Length && s[at] != '"') at += s[at] == '\\' ? 2 : 1;
            if (at >= s.Length) throw new FormatException("name");
            return s.Substring(from, at++ - from);
        }

        private static string Word(string s, ref int at)
        {
            int from = at;
            while (at < s.Length && s[at] != ',' && s[at] != '}' && s[at] != ']' && !char.IsWhiteSpace(s[at])) at++;
            return s.Substring(from, at - from);
        }

        private static float Number(string s, ref int at)
        {
            if (!float.TryParse(Word(s, ref at), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) || float.IsNaN(value) || float.IsInfinity(value))
                throw new FormatException("number");
            return value;
        }

        private static float[] Numbers(string s, ref int at)
        {
            var list = new List<float>();
            at++;
            Skip(s, ref at);
            if (Peek(s, at) == ']')
            {
                at++;
                return list.ToArray();
            }
            while (true)
            {
                Skip(s, ref at);
                list.Add(Number(s, ref at));
                Skip(s, ref at);
                char c = Peek(s, at++);
                if (c == ']') return list.ToArray();
                if (c != ',') throw new FormatException("list");
            }
        }

        private static void Object(string s, ref int at, string prefix, Dictionary<string, float[]> into)
        {
            at++;
            Skip(s, ref at);
            if (Peek(s, at) == '}')
            {
                at++;
                return;
            }
            while (true)
            {
                Skip(s, ref at);
                string key = Text(s, ref at);
                Skip(s, ref at);
                if (Peek(s, at++) != ':') throw new FormatException(key);
                Skip(s, ref at);
                string name = prefix.Length == 0 ? key : prefix + "." + key;
                char c = Peek(s, at);
                if (c == '{') Object(s, ref at, name, into);
                else if (c == '[') into[name] = Numbers(s, ref at);
                else if (c == '"') Text(s, ref at);
                else
                {
                    int from = at;
                    string word = Word(s, ref at);
                    if (word != "true" && word != "false" && word != "null")
                    {
                        at = from;
                        into[name] = new[] { Number(s, ref at) };
                    }
                }
                Skip(s, ref at);
                c = Peek(s, at++);
                if (c == '}') return;
                if (c != ',') throw new FormatException("object");
            }
        }
    }
}
