#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// <c>-title folder</c>: the title without and with a kept adventure, with "New adventure" open, and the Esc
    /// page, each as a picture; then it leaves. The adventure it keeps is in that folder. Silent.
    /// </summary>
    internal sealed class TitleShots : MonoBehaviour
    {
        private StudioScreen studio;
        private string folder;

        public static void Start(StudioScreen studio, string folder)
        {
            var shots = studio.gameObject.AddComponent<TitleShots>();
            shots.studio = studio;
            shots.folder = folder;
        }

        private void LateUpdate()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
        }

        private IEnumerator Picture(string name)
        {
            yield return new WaitForSecondsRealtime(4f);
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), shot.EncodeToJPG(90));
            Destroy(shot);
        }

        /// <summary>Until the land behind the title is there, or a minute has gone.</summary>
        private IEnumerator Land()
        {
            float until = Time.realtimeSinceStartup + 60f;
            while (studio.Adventure == null && Time.realtimeSinceStartup < until) yield return null;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            Scripted.TakeOver();
            string kept = Path.Combine(folder, "adventure.wild");
            TitleScreen.KeepIn(kept);
            File.Delete(kept);

            TitleScreen title = TitleScreen.Open(studio);
            yield return Land();
            yield return Picture("1-title-first-time");

            // Set out from it once, so that there is an adventure to go on with.
            title.PictureSetOut();
            while (TitleScreen.Up) yield return null;
            yield return new WaitForSecondsRealtime(3f);
            studio.PictureMenu();
            yield return Picture("4-esc-page");

            // Quiet, so that no journal picture of this run is kept.
            studio.Quiet = true;
            studio.EndAdventure();
            studio.Quiet = false;
            title = TitleScreen.Open(studio);
            yield return Land();
            yield return Picture("2-title-kept");
            title.PictureNew();
            yield return Picture("3-title-new-adventure");
            Application.Quit();
        }
    }
}
#endif
