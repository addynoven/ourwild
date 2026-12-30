using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>The app's life on a phone: the words while it starts, and going to the background.</summary>
    internal sealed class PhoneApp : MonoBehaviour
    {
        private StudioScreen studio;
        private float painted;
        private GUIStyle words;

        public void Painting(float done) => painted = done;
        public void Ready(StudioScreen screen) => studio = screen;

        /// <summary>Away: keep the world, be silent, give memory back. Android may not let us return.</summary>
        private void OnApplicationPause(bool away)
        {
            AudioListener.pause = away;
            if (!away || studio == null) return;
            studio.PageHidden();
            PlayerPrefs.Save();
            Resources.UnloadUnusedAssets();
            System.GC.Collect();
        }

        private void OnGUI()
        {
            if (studio != null) return;
            if (words == null) words = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter };
            words.fontSize = Screen.height / 16;
            words.normal.textColor = new Color(1f, .95f, .9f);
            GUI.Label(new Rect(0, 0, Screen.width, Screen.height), "Wildbrush\nPainting the trees... " + Mathf.RoundToInt(painted * 100f) + "%", words);
        }
    }
}
