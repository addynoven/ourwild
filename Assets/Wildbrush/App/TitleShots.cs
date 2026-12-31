#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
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

        private Mouse mouse;

        /// <summary>Until the title takes clicks, or a minute has gone; how long that was goes to the log.</summary>
        private static IEnumerator Ready(TitleScreen title, string what, float from)
        {
            while (!title.PictureReady && Time.realtimeSinceStartup < from + 60f) yield return null;
            float took = Time.realtimeSinceStartup - from;
            Debug.Log((took > 8f ? "TITLE FAILED: " : "TITLE: ") + what + $" takes clicks after {took:F1} s");
        }

        private IEnumerator Click(Vector2 at)
        {
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at, delta = Vector2.one });
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at }.WithButton(MouseButton.Left));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = at });
            yield return null;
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
            float opened = Time.realtimeSinceStartup;
            yield return Ready(title, "the first title", opened);
            yield return Picture("1-title-first-time");

            // Set out from it once, so that there is an adventure to go on with.
            // By the pointer, as a player does.
            mouse = InputSystem.AddDevice<Mouse>();
            yield return Click(title.PictureNewAt);
            yield return new WaitForSecondsRealtime(1f);
            float set = Time.realtimeSinceStartup;
            yield return Click(title.PictureSetOutAt);
            while (TitleScreen.Up && Time.realtimeSinceStartup < set + 60f) yield return null;
            Debug.Log(TitleScreen.Up ? "TITLE FAILED: the clicks did not set out" : $"TITLE: set out by clicks in {Time.realtimeSinceStartup - set:F1} s");
            if (TitleScreen.Up) { Application.Quit(1); yield break; }
            yield return new WaitForSecondsRealtime(3f);
            studio.PictureMenu();
            yield return Picture("4-esc-page");

            // Quiet, so that no journal picture of this run is kept.
            studio.Quiet = true;
            studio.EndAdventure();
            studio.Quiet = false;
            title = TitleScreen.Open(studio);
            yield return Ready(title, "the title with an adventure kept", Time.realtimeSinceStartup);
            yield return Picture("2-title-kept");
            title.PictureNew();
            yield return Picture("3-title-new-adventure");
            Application.Quit();
        }
    }
}
#endif
