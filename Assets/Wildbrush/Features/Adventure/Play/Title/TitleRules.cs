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
        /// The hour the title shows for the clock's: the same, but the flat light of midday leans to the softer one
        /// of late afternoon, coming and going over an hour.
        /// </summary>
        public static float SoftLight(float hour)
        {
            float lean = Math.Max(0f, Math.Min(1f, Math.Min(hour - 10f, 16f - hour)));
            return hour + (16f - hour) * lean;
        }

        /// <summary>The still pictures of a browser and a phone, taking turns; those not there are passed over.</summary>
        public static readonly string[] Pictures = { "First", "Second", "Third", "Fourth" };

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
