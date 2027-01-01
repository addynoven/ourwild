#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.Globalization;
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

        private bool views, wordless;

        public static void Start(StudioScreen studio, string folder, bool views = false, bool wordless = false)
        {
            var shots = studio.gameObject.AddComponent<TitleShots>();
            shots.studio = studio;
            shots.folder = folder;
            shots.views = views;
            shots.wordless = wordless;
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

        /// <summary>A dozen worlds behind the title, each at another hour of the day.</summary>
        private IEnumerator Views()
        {
            TitleScreen.KeepIn(Path.Combine(folder, "none.wild"));
            float[] hours = { 7f, 9f, 11f, 13f, 15f, 16.5f, 17.5f, 18.5f, 20f, 22f, 1f, 5.5f };
            int first = System.Environment.TickCount & 0xffff;
            for (int i = 0; i < hours.Length; i++)
            {
                TitleScreen.PictureSeed = first + i;
                TitleScreen.PictureHour = hours[i];
                TitleScreen title = TitleScreen.Open(studio);
                float from = Time.realtimeSinceStartup;
                while (!title.PictureShown && Time.realtimeSinceStartup < from + 30f) yield return null;
                yield return new WaitForSecondsRealtime(1f);
                yield return new WaitForEndOfFrame();
                Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, $"{i:00}-{hours[i]:00.0}h.jpg"), shot.EncodeToJPG(90));
                Destroy(shot);
                title.PictureBuild();
                while (TitleScreen.Up) yield return null;
                if (studio.PageOpen || studio.Visiting) Debug.Log("TITLE FAILED: one's own world did not come back");
            }
            Application.Quit();
        }

        /// <summary>
        /// The pictures that stand in a browser and on a phone until the live world is there: two worlds for each of
        /// these hours, in the light the title has when the clock says so, with nothing but the world on them.
        /// </summary>
        private IEnumerator Stills()
        {
            TitleScreen.KeepIn(Path.Combine(folder, "none.wild"));
            TitleScreen.PictureWordless = true;
            Cursor.visible = false;
            float[] hours = { 6f, 8f, 12f, 15.5f, 17.5f, 19f, 20.5f, 23f };
            int first = System.Environment.TickCount & 0xffff;
            for (int i = 0; i < hours.Length * 2; i++)
            {
                float hour = hours[i / 2];
                string name = hour.ToString("00.0", CultureInfo.InvariantCulture) + (i % 2 == 0 ? "-a" : "-b");
                TitleScreen.PictureSeed = first + i;
                TitleScreen.PictureHour = TitleRules.SoftLight(hour);
                TitleScreen title = TitleScreen.Open(studio);
                float from = Time.realtimeSinceStartup;
                while ((!title.PictureShown || studio.View.Left > 0) && Time.realtimeSinceStartup < from + 30f) yield return null;
                if (!title.PictureShown) Debug.Log("TITLE FAILED: no world for " + name);
                else
                {
                    yield return new WaitForSecondsRealtime(1f);
                    yield return new WaitForEndOfFrame();
                    Small(Path.Combine(folder, name + ".jpg"));
                }
                title.PictureBuild();
                while (TitleScreen.Up) yield return null;
            }
            TitleScreen.PictureWordless = false;
            Application.Quit();
        }

        /// <summary>The screen as it is, 1280 wide and about 150 kB.</summary>
        private static void Small(string path)
        {
            Texture2D whole = ScreenCapture.CaptureScreenshotAsTexture();
            int high = Mathf.RoundToInt(1280f * whole.height / whole.width);
            RenderTexture less = RenderTexture.GetTemporary(1280, high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            whole.filterMode = FilterMode.Bilinear;
            Graphics.Blit(whole, less);
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = less;
            var shot = new Texture2D(1280, high, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0f, 0f, 1280f, high), 0, 0);
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(less);
            int quality = 90;
            byte[] jpg = shot.EncodeToJPG(quality);
            while (jpg.Length > 165000 && quality > 40) jpg = shot.EncodeToJPG(quality -= 6);
            File.WriteAllBytes(path, jpg);
            Destroy(whole);
            Destroy(shot);
        }

        private Mouse mouse;

        /// <summary>A click on a word of the sheet "Play with friends"; it is waited for.</summary>
        private IEnumerator Sheet(string words, float longest = 5f)
        {
            float until = Time.realtimeSinceStartup + longest;
            while (TitleScreen.PictureSheetAt(words) == null && Time.realtimeSinceStartup < until) yield return null;
            Vector2? at = TitleScreen.PictureSheetAt(words);
            if (at == null) Debug.Log("TITLE FAILED: not on the sheet: " + words);
            else yield return Click(at.Value);
        }

        /// <summary>The sheets of "Play with friends", by clicks. With the local valley server also a valley made of the kept adventure.</summary>
        private IEnumerator Friends()
        {
            TitleScreen title = TitleScreen.Open(studio);
            yield return Ready(title, "the title for the sheets", Time.realtimeSinceStartup);
            yield return Click(title.PictureFriendsAt);
            yield return Picture("6-friends");
            yield return Sheet("I have a code");
            yield return Picture("7-code");
            yield return Sheet("Go in");
            yield return Picture("8-code-too-short");
            yield return Sheet("Back");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Sheet("Start a valley");
            yield return Picture("9-start");
            yield return Sheet("From my adventure");
            yield return Picture("9b-nobody-chosen");
            yield return Sheet("the explorer");
            yield return Picture("9c-the-explorer");
            TitleScreen.PictureName("Ana");
            yield return Sheet("Back");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Sheet("Back");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Click(title.PictureFriendsAt);
            yield return new WaitForSecondsRealtime(.5f);
            yield return Sheet("Start a valley");
            yield return new WaitForSecondsRealtime(.5f);
            yield return Sheet("A new one");
            yield return Picture("10-new-land");
            yield return Sheet("Back");
            yield return new WaitForSecondsRealtime(.5f);
            float from = Time.realtimeSinceStartup;
            yield return Sheet("From my adventure");
            while (TitleScreen.PictureSheetAt("Copy invitation") == null && Time.realtimeSinceStartup < from + 40f) yield return null;
            Debug.Log(TitleScreen.PictureSheetAt("Copy invitation") == null ? "TITLE FAILED: no valley was made" : $"TITLE: a valley was made in {Time.realtimeSinceStartup - from:F1} s");
            yield return Picture("11-in-the-valley");
            yield return Sheet("Leave the valley");
            from = Time.realtimeSinceStartup;
            while (!TitleScreen.Up && Time.realtimeSinceStartup < from + 20f) yield return null;
            Debug.Log(TitleScreen.Up ? "TITLE: back at the title after leaving" : "TITLE FAILED: leaving did not lead to the title");
            yield return Picture("12-title-after");
        }

        /// <summary>Until the title takes clicks, or a minute has gone; how long that was goes to the log.</summary>
        private static IEnumerator Ready(TitleScreen title, string what, float from)
        {
            while (!title.PictureReady && Time.realtimeSinceStartup < from + 60f) yield return null;
            float took = Time.realtimeSinceStartup - from;
            Debug.Log((took > 2f ? "TITLE FAILED: " : "TITLE: ") + what + $" takes clicks after {took:F1} s");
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
            if (views)
            {
                yield return wordless ? Stills() : Views();
                yield break;
            }
            string kept = Path.Combine(folder, "adventure.wild");
            TitleScreen.KeepIn(kept);
            File.Delete(kept);

            TitleScreen title = TitleScreen.Open(studio);
            float opened = Time.realtimeSinceStartup;
            yield return Ready(title, "the first title", opened);
            while (!title.PictureShown && Time.realtimeSinceStartup < opened + 60f) yield return null;
            yield return Picture("1-title-first-time");

            // Set out from it once, so that there is an adventure to go on with.
            // By the pointer, as a player does.
            mouse = InputSystem.AddDevice<Mouse>();
            yield return Click(title.PictureNewAt);
            yield return new WaitForSecondsRealtime(1f);
            float set = Time.realtimeSinceStartup;
            yield return Click(title.PictureSetOutAt);
            while ((TitleScreen.Up || studio.Settling) && Time.realtimeSinceStartup < set + 60f) yield return null;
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

            // And go on with the kept one, by the pointer.
            float went = Time.realtimeSinceStartup;
            yield return Click(title.PictureGoOnAt);
            while ((TitleScreen.Up || studio.Settling) && Time.realtimeSinceStartup < went + 40f) yield return null;
            bool on = !TitleScreen.Up && studio.Adventure != null && !studio.Visiting && !studio.PageOpen;
            Debug.Log(on ? $"TITLE: went on by a click in {Time.realtimeSinceStartup - went:F1} s" : "TITLE FAILED: the click did not go on");
            yield return Picture("5-gone-on");
            studio.Quiet = true;
            studio.EndAdventure();
            studio.Quiet = false;
            yield return Friends();
            Application.Quit();
        }
    }
}
#endif
