#if WILDBRUSH_SPEEDTEST
using UnityEngine;

namespace Wildbrush.App
{
    /// <summary>Test builds only: what the app was started with (adb: am start -S -n ... --ez speedtest true).</summary>
    internal static class TestStart
    {
        public static bool Flag(string name)
        {
            using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            using AndroidJavaObject intent = activity.Call<AndroidJavaObject>("getIntent");
            return intent.Call<bool>("getBooleanExtra", name, false);
        }
    }
}
#endif
