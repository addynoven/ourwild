using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>"Graphics" in the settings: the game chooses, or the player does.</summary>
    public enum Picture { Auto, Light, Fine }

    /// <summary>
    /// The player's two choices about what the game may use, kept, and what it is using now. App/Pace.cs and
    /// App/Calm.cs act on the choices and write down the rest.
    /// </summary>
    public static class PictureChoice
    {
        private const string PictureKey = "picture", FramesKey = "frames";

        public static Picture Wanted { get; private set; }
        /// <summary>At most this many frames a second: 30 or 60.</summary>
        public static int Frames { get; private set; } = 60;

        /// <summary>What the paced picture still allows: 30 when the card cannot do 60 at any picture.</summary>
        public static int Cap = 60;
        /// <summary>Frames drawn a second, lately.</summary>
        public static float Rate;
        /// <summary>The share of the time the graphics card is at work, 0 to 1; under 0 where it does not tell.</summary>
        public static float CardShare = -1f;
        public static int Wide, High, Step;
        /// <summary>Nothing is drawn, or a held picture: not a time to measure.</summary>
        public static bool Resting;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Load()
        {
            Wanted = (Picture)Mathf.Clamp(PlayerPrefs.GetInt(PictureKey, 0), 0, 2);
            Frames = PlayerPrefs.GetInt(FramesKey, PlayerPrefs.GetInt("rate", 0) == 2 ? 30 : 60) == 30 ? 30 : 60;
            Cap = 60;
            Rate = 0f;
            CardShare = -1f;
        }

        public static string Graphics => "Graphics: " + (Wanted == Picture.Light ? "light" : Wanted == Picture.Fine ? "fine" : "auto");

        public static void NextPicture()
        {
            Wanted = (Picture)(((int)Wanted + 1) % 3);
            PlayerPrefs.SetInt(PictureKey, (int)Wanted);
            PlayerPrefs.Save();
        }

        public static void NextFrames()
        {
            Frames = Frames == 60 ? 30 : 60;
            PlayerPrefs.SetInt(FramesKey, Frames);
            PlayerPrefs.Save();
        }

        /// <summary>For people who ask what their computer is busy with.</summary>
        public static string[] Uses() => new[]
        {
            $"Frames: {Rate:F0} a second, at most {Mathf.Min(Frames, Cap)}",
            CardShare < 0f ? "Graphics card: this machine does not say" : $"Graphics card: busy {CardShare * 100f:F0} % of the time",
            $"Picture: {Wide} x {High}, screen {Screen.width} x {Screen.height}",
            Application.platform == RuntimePlatform.WebGLPlayer
                ? "Alone, the page counts only that it was used."
                : "Playing alone, the game opens no connection.",
            "With friends: our server, Cloudflare's address",
            "finder, then straight to your friends.",
            "Sharing a world or brush: our server."
        };
    }
}
