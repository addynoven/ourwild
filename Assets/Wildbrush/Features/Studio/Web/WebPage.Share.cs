#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Wildbrush.Studio
{
    public static partial class WebPage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern int WildVisiting();
        [DllImport("__Internal")] private static extern void WildAwaitWorld();
        [DllImport("__Internal")] private static extern void WildVisitFailed(int newer);
        [DllImport("__Internal")] private static extern void WildWorld(byte[] file, int length);
        [DllImport("__Internal")] private static extern void WildPhoto(byte[] png, int length);
        [DllImport("__Internal")] private static extern void WildOwn(int painted, int kept);
        [DllImport("__Internal")] private static extern void WildKept();

        /// <summary>Does the page's address name a world to visit?</summary>
        public static bool Visiting => WildVisiting() != 0;
        public static void AwaitWorld() => WildAwaitWorld();
        public static void VisitFailed(bool newer) => WildVisitFailed(newer ? 1 : 0);
        public static void World(byte[] file) => WildWorld(file, file.Length);
        public static void Photo(byte[] png) => WildPhoto(png, png.Length);
        public static void Own(bool painted, bool kept) => WildOwn(painted ? 1 : 0, kept ? 1 : 0);
        /// <summary>Tell the page once the files are really in the browser's storage.</summary>
        public static void Kept() => WildKept();
#else
        public static bool Visiting => false;
        public static void AwaitWorld() { }
        public static void VisitFailed(bool newer) { }
        public static void World(byte[] file) { }
        public static void Photo(byte[] png) { }
        public static void Own(bool painted, bool kept) { }
        public static void Kept() { }
#endif
    }
}
