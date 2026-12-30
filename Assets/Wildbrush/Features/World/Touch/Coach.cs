using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Wildbrush.World
{
    public enum Lesson
    {
        Move,
        Look,
        Jump
    }

    /// <summary>
    /// What the screen says while one walks: each control once, until it is used, and then nothing. A short
    /// tap brings the buttons back for a moment. What has been learned is kept on the device.
    /// </summary>
    public sealed class Coach
    {
        public const float Stays = 4f, Recall = 3f, SameThing = 5f;
        public const int Arrivals = 3, Words = 2;
        private const int Lessons = 3;

        private readonly bool[] learned = new bool[Lessons], showing = new bool[Lessons];
        private readonly int[] arrived = new int[Lessons];
        private readonly Dictionary<string, int> worded = new Dictionary<string, int>();
        private float clock, since = Stays, recall, leftAt;
        private bool arrival, always, word;
        private string near, last;

        /// <summary>True when there is something new to keep.</summary>
        public bool Changed { get; set; }

        public bool Always
        {
            get => always;
            set
            {
                Changed |= always != value;
                always = value;
            }
        }

        public Coach(string kept = null)
        {
            string[] parts = (kept ?? "").Split(';');
            if (parts.Length < 3) return;
            always = parts[0] == "1";
            string[] lessons = parts[1].Split(',');
            for (int i = 0; i < Lessons && i < lessons.Length; i++)
            {
                if (!int.TryParse(lessons[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int n)) continue;
                learned[i] = n < 0;
                arrived[i] = Math.Max(0, n);
            }
            foreach (string thing in parts[2].Split(','))
            {
                int at = thing.IndexOf(':');
                if (at > 0 && int.TryParse(thing.Substring(at + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                    worded[thing.Substring(0, at)] = n;
            }
        }

        public string Keep()
        {
            var text = new StringBuilder(always ? "1;" : "0;");
            for (int i = 0; i < Lessons; i++)
                text.Append(i > 0 ? "," : "").Append((learned[i] ? -1 : arrived[i]).ToString(CultureInfo.InvariantCulture));
            text.Append(';');
            foreach (KeyValuePair<string, int> thing in worded)
                text.Append(thing.Key).Append(':').Append(thing.Value.ToString(CultureInfo.InvariantCulture)).Append(',');
            return text.ToString();
        }

        /// <summary>The walker has come down: show what is still to be learned.</summary>
        public void Arrive()
        {
            arrival = false;
            for (int i = 0; i < Lessons; i++)
            {
                showing[i] = !learned[i] && arrived[i] < Arrivals;
                if (!showing[i]) continue;
                arrived[i]++;
                arrival = Changed = true;
            }
            since = 0f;
            recall = 0f;
        }

        /// <summary>The player has done this: its hint goes, and never comes again.</summary>
        public void Did(Lesson lesson)
        {
            int i = (int)lesson;
            showing[i] = false;
            if (learned[i]) return;
            learned[i] = Changed = true;
        }

        public void Tap() => recall = Recall;

        public void Tick(float seconds)
        {
            clock += seconds;
            since += seconds;
            recall = Math.Max(0f, recall - seconds);
        }

        public bool Hint(Lesson lesson) => showing[(int)lesson] && since < Stays;

        /// <summary>Menu, map and jump: on arrival, after a tap, or for those who want them always.</summary>
        public bool Buttons => always || recall > 0f || arrival && since < Stays;

        /// <summary>
        /// Told every step what is in reach (null: nothing). True while its word is to be shown, which is the
        /// first two times for each kind; afterwards a dot is enough. Looking away for a moment is not a new time.
        /// </summary>
        public bool Near(string kind)
        {
            if (kind == near) return word;
            if (near != null)
            {
                last = near;
                leftAt = clock;
            }
            near = kind;
            if (kind == null) return word = false;
            if (kind == last && clock - leftAt < SameThing) return word = lastWord;
            worded.TryGetValue(kind, out int times);
            word = lastWord = times < Words;
            if (word)
            {
                worded[kind] = times + 1;
                Changed = true;
            }
            return word;
        }

        private bool lastWord;

        /// <summary>The kind of thing a line such as "E  open the door" is about.</summary>
        public static string Kind(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            foreach ((string part, string kind) in new[]
            {
                ("get out", "oars"), ("door", "door"), ("lamp off", "lamp"), ("lamp on", "lamp"), ("lie down", "bed"), ("sleep", "bed"),
                ("sit by", "chair"), ("desk", "desk"), ("log", "fire"), ("stove", "fire"), ("great", "light"), ("telescope", "telescope"),
                ("row", "boat")
            })
                if (line.Contains(part))
                    return kind;
            return "other";
        }

        /// <summary>A short touch that stays put, and not the start of a drag.</summary>
        public static bool IsTap(float seconds, float pixels) => seconds < .3f && pixels < 10f;
    }
}
