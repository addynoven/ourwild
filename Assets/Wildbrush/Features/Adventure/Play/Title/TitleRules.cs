using System;
using System.Collections.Generic;
using System.Globalization;

namespace Wildbrush.Adventure.Play
{
    public enum TitleWord { GoOn, NewAdventure, BuildWorld, Leave, JoinFriend }

    /// <summary>What the title says and how its camera drifts, without a picture.</summary>
    public static class TitleRules
    {
        /// <param name="together">This build can play together.</param>
        public static List<TitleWord> Words(bool kept, bool together = false)
        {
            var words = new List<TitleWord> { TitleWord.NewAdventure, TitleWord.BuildWorld, TitleWord.Leave };
            if (together) words.Insert(1, TitleWord.JoinFriend);
            if (kept) words.Insert(0, TitleWord.GoOn);
            return words;
        }

        public static string Text(TitleWord word) =>
            word == TitleWord.GoOn ? "Go on" : word == TitleWord.JoinFriend ? "Join a friend" : word == TitleWord.NewAdventure ? "New adventure"
            : word == TitleWord.BuildWorld ? "Build my own world" : "Leave";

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
