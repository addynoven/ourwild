using System;
using System.Collections.Generic;
using System.Globalization;

namespace Wildbrush.Adventure.Play
{
    public enum TitleWord { GoOn, NewAdventure, BuildWorld, Leave, Friends }

    /// <summary>What the title says and how its camera drifts, without a picture.</summary>
    public static class TitleRules
    {
        /// <param name="together">This build can play together.</param>
        public static List<TitleWord> Words(bool kept, bool together = false)
        {
            var words = new List<TitleWord> { TitleWord.NewAdventure, TitleWord.BuildWorld, TitleWord.Leave };
            if (together) words.Insert(1, TitleWord.Friends);
            if (kept) words.Insert(0, TitleWord.GoOn);
            return words;
        }

        public static string Text(TitleWord word) =>
            word == TitleWord.GoOn ? "Go on" : word == TitleWord.Friends ? "Play with friends" : word == TitleWord.NewAdventure ? "New adventure"
            : word == TitleWord.BuildWorld ? "Build my own world" : "Leave";

        /// <summary>Seconds the still picture takes to drift in, and as long to drift back.</summary>
        private const double Drift = 40.0;

        /// <summary>
        /// Where the still picture lies on a screen of any shape: it covers all of it and keeps its own shape.
        /// At 0 it stands as the loading page shows it (CSS "cover", centred), then it slowly comes nearer and wanders.
        /// </summary>
        public static (float x, float y, float wide, float high) Cover(float screenWide, float screenHigh, float wide, float high, float since)
        {
            double turn = Math.PI * since / Drift;
            float scale = Math.Max(screenWide / wide, screenHigh / high) * (float)(1.0 + .04 * (1.0 - Math.Cos(turn)));
            float w = wide * scale, h = high * scale;
            // Never more than part of what hangs over, so no edge comes into sight.
            float x = (screenWide - w) * (float)(.5 + .4 * Math.Sin(turn * .5)), y = (screenHigh - h) * (float)(.5 + .2 * Math.Sin(turn * .7));
            return (x, y, w, h);
        }

        /// <summary>Under fingers: where the first word begins, so that all of them fit, but no higher than they need.</summary>
        /// <param name="under">The small line under "Go on", 0 without it.</param>
        public static float Top(float roomY, float roomHigh, int words, float pitch, float under) =>
            Math.Min(roomY + roomHigh * .37f, roomY + roomHigh - words * pitch - under - roomHigh * .02f);

        /// <summary>
        /// Where the mark stands over the words: as tall as wanted and with its middle where asked, but under the
        /// room's top and over the first word, smaller when there is not the room.
        /// </summary>
        public static (float y, float high) Mark(float roomY, float wordsTop, float middle, float want, float gap)
        {
            float high = Math.Max(0f, Math.Min(want, wordsTop - roomY - gap * 2f));
            float y = Math.Max(roomY + gap, Math.Min(middle - high * .5f, wordsTop - gap - high));
            return (y, high);
        }

        /// <summary>
        /// The hour the title shows for the clock's: the same, but the flat light of midday leans to the softer one
        /// of late afternoon, coming and going over an hour.
        /// </summary>
        public static float SoftLight(float hour)
        {
            float lean = Math.Max(0f, Math.Min(1f, Math.Min(hour - 10f, 16f - hour)));
            return hour + (16f - hour) * lean;
        }

        /// <summary>The hour each still picture shows, <c>title-1</c> on. The web page keeps the same list.</summary>
        public static readonly float[] PictureHours = { 6f, 8f, 12f, 15.5f, 17.5f, 19f, 20.5f, 23f };

        /// <summary>Hours by which pictures may be farther from the clock than the nearest and still be about as near.</summary>
        private const float AboutAsNear = 1.5f;

        /// <summary>
        /// The number of a still picture: one near the clock's hour, midnight being no edge, and not the last one
        /// while another is about as near.
        /// </summary>
        public static int Picture(float hour, int last, Random random)
        {
            var off = new float[PictureHours.Length];
            float least = float.MaxValue;
            for (int i = 0; i < off.Length; i++)
            {
                float apart = Math.Abs(PictureHours[i] - hour);
                off[i] = Math.Min(apart, 24f - apart);
                least = Math.Min(least, off[i]);
            }
            var near = new List<int>();
            for (int i = 0; i < off.Length; i++)
                if (off[i] <= least + AboutAsNear)
                    near.Add(i + 1);
            if (near.Count > 1) near.Remove(last);
            return near[random.Next(near.Count)];
        }

        /// <summary>"Day 3, 1 h 20" or "Day 1, 12 min".</summary>
        public static string Kept(int day, double seconds)
        {
            int minutes = (int)(seconds / 60);
            string time = minutes < 60 ? minutes.ToString(CultureInfo.InvariantCulture) + " min"
                : minutes / 60 + " h " + (minutes % 60).ToString("00", CultureInfo.InvariantCulture);
            return "Day " + day + ", " + time;
        }

        /// <summary>Degrees the camera has turned after so many seconds: a few to one side and softly back.</summary>
        public static float Sway(float since) => (float)(4.0 * Math.Sin(Math.PI * since / 40.0));
    }
}
