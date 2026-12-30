#if !UNITY_WEBGL || UNITY_EDITOR
// The app only: in a browser the page does this.
using System;
using UnityEngine;

namespace Wildbrush.Studio
{
    /// <summary>What only the phone can do (Plugins/Android/Wild.java). Elsewhere each does nothing.</summary>
    internal static class Phone
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        private static bool Call(string method, params object[] args)
        {
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var wild = new AndroidJavaClass("com.addynoven.wildbrush.Wild");
                var all = new object[args.Length + 1];
                all[0] = activity;
                Array.Copy(args, 0, all, 1, args.Length);
                return wild.CallStatic<bool>(method, all);
            }
            catch (AndroidJavaException e)
            {
                Debug.LogWarning(method + " failed: " + e.Message);
                return false;
            }
        }

        private static sbyte[] Signed(byte[] bytes) => (sbyte[])(Array)bytes;

        public static bool Share(string text) => Call("share", text);
        public static bool SavePicture(byte[] png, string name) => Call("savePicture", Signed(png), name);
        public static bool SaveDownload(byte[] file, string name) => Call("saveDownload", Signed(file), name);
        public static bool Pick(string receiver) => Call("pick", receiver);
#else
        public static bool Share(string text)
        {
            GUIUtility.systemCopyBuffer = text;
            return true;
        }

        public static bool SavePicture(byte[] png, string name) => false;
        public static bool SaveDownload(byte[] file, string name) => false;
        public static bool Pick(string receiver) => false;
#endif
    }
}
#endif
