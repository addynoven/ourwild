#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Wildbrush.Studio
{
    public static partial class WebPage
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void WildTouch(string state);
        [DllImport("__Internal")] private static extern void WildTouchReady(string receiver);

        /// <summary>What the page's buttons should show now.</summary>
        public static void Touch(string state) => WildTouch(state);
        /// <summary>This object takes the fingers' messages.</summary>
        public static void TouchReady(string receiver) => WildTouchReady(receiver);
#else
        public static void Touch(string state) { }
        public static void TouchReady(string receiver) { }
#endif
    }
}
