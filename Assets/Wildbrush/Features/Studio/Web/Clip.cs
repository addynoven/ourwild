using UnityEngine;
#if UNITY_WEBGL && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace Wildbrush.Studio
{
    /// <summary>
    /// The clipboard. In a browser the page does it (clip.js), and answers later; elsewhere Unity's own.
    /// </summary>
    public static class Clip
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] private static extern void WildClipCopy(string words);
        [DllImport("__Internal")] private static extern void WildClipPaste();
        [DllImport("__Internal")] private static extern int WildClipCopied();
        // A string returned by a browser function is read and freed by the engine.
        [DllImport("__Internal")] private static extern string WildClipPasted();
        [DllImport("__Internal")] private static extern void WildClipWants(int wanted);
        [DllImport("__Internal")] private static extern int WildClipBoxed();
        private static bool boxed;

        public static void Copy(string words) => WildClipCopy(words);
        public static void Paste() => WildClipPaste();
        public static bool Copied() => WildClipCopied() != 0;
        public static string Pasted() => WildClipPasted();

        /// <summary>Asked in every frame the sheet is up.</summary>
        public static void Wants(bool paste)
        {
            WildClipWants(paste ? 1 : 0);
            // The page's box needs the keys while it is up.
            bool now = WildClipBoxed() != 0;
            if (now == boxed) return;
            boxed = now;
            WebGLInput.captureAllKeyboardInput = !now;
        }
#else
        private static bool copied;
        private static string pasted;

        public static void Copy(string words)
        {
            GUIUtility.systemCopyBuffer = words;
            copied = GUIUtility.systemCopyBuffer == words;
        }

        public static void Paste() => pasted = GUIUtility.systemCopyBuffer;

        public static bool Copied()
        {
            bool was = copied;
            copied = false;
            return was;
        }

        public static string Pasted()
        {
            string was = pasted;
            pasted = null;
            return was;
        }

        public static void Wants(bool paste) { }
#endif
    }
}
