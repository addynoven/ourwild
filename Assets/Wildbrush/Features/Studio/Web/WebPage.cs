#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Wildbrush.Studio
{
    /// <summary>The web page around the game. Every call does nothing outside a browser.</summary>
    public static partial class WebPage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void WildProgress(float done);
        [DllImport("__Internal")] private static extern void WildPreparing(float done);
        [DllImport("__Internal")] private static extern void WildReady();
        [DllImport("__Internal")] private static extern int WildTitle();
        [DllImport("__Internal")] private static extern void WildWalking(int walking);
        [DllImport("__Internal")] private static extern int WildHidden();
        /// <summary>The tab is not to be seen. A click beside the game is not that.</summary>
        public static bool Hidden => WildHidden() != 0;
        [DllImport("__Internal")] private static extern void WildFlush();
        [DllImport("__Internal")] private static extern void WildOnHide(string receiver);

        public const bool InBrowser = true;
        private static bool walkingNow;

        /// <summary>How much of the painting of the pictures is done, 0 to 1.</summary>
        public static void Progress(float done) => WildProgress(done);
        /// <summary>How much of the graphics is built, 0 to 1: the last wait before the title.</summary>
        public static void Preparing(float done) => WildPreparing(done);
        public static void Ready() => WildReady();
        /// <summary>Which still picture the loading page shows (<c>title-N.jpg</c>), or 0.</summary>
        public static int TitlePicture => WildTitle();

        /// <summary>While walking, the page asks for a click whenever the mouse is not held.</summary>
        public static void Walking(bool walking)
        {
            if (walking == walkingNow) return;
            walkingNow = walking;
            WildWalking(walking ? 1 : 0);
        }

        /// <summary>Push what was written into the browser's storage.</summary>
        public static void Flush() => WildFlush();

        /// <summary>Send <c>PageHidden</c> to this object when the tab is hidden or closed.</summary>
        public static void OnHide(string receiver) => WildOnHide(receiver);
#else
        public const bool InBrowser = false;
        public static bool Hidden => false;
        public static void Progress(float done) { }
        public static void Preparing(float done) { }
        public static void Ready() { }
        public static int TitlePicture => 0;
        public static void Walking(bool walking) { }
        public static void Flush() { }
        public static void OnHide(string receiver) { }
#endif
    }
}
