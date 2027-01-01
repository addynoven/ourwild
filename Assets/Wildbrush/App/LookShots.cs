#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// <c>-lookshots folder</c>: a new world in each look from the title and back, without a restart, then the kept
    /// world's look changed on the title; a picture and a line in the log of each step. Its adventure is in the
    /// folder. Silent.
    /// </summary>
    internal sealed class LookShots : MonoBehaviour
    {
        private const string Code = "4211";
        private StudioScreen studio;
        private string folder;
        private int step;

        public static void Start(StudioScreen studio, string folder)
        {
            var shots = studio.gameObject.AddComponent<LookShots>();
            shots.studio = studio;
            shots.folder = folder;
        }

        private void LateUpdate()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
        }

        private IEnumerator Picture(string name, float wait = 3f)
        {
            yield return new WaitForSecondsRealtime(wait);
            yield return new WaitForEndOfFrame();
            name = $"{step++:00}-{name}";
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), shot.EncodeToJPG(90));
            Destroy(shot);
            Debug.Log($"LOOKSHOT {name}: world '{studio.World.Look}', keyword {Shader.IsKeywordEnabled("WILDBRUSH_PC")}, " +
                      $"fine {FineModels.On}, grass {GrassTrail.On}");
        }

        private IEnumerator Title()
        {
            TitleScreen title = TitleScreen.Open(studio);
            float from = Time.realtimeSinceStartup;
            while ((!title.PictureShown || !title.PictureReady) && Time.realtimeSinceStartup < from + 60f) yield return null;
            yield return new WaitForSecondsRealtime(1f);
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            string kept = Path.Combine(folder, "kept.wild");
            if (File.Exists(kept)) File.Delete(kept);
            TitleScreen.KeepIn(kept);
            // One's own game already stands under the title.
            TitleScreen.PictureHour = 18.5f;
            TitleScreen.PictureSeed = 7;
            var looks = new[] { WorldLooks.Classic, WorldLooks.Dreamy, WorldLooks.Classic };
            for (int i = 0; i < looks.Length; i++)
            {
                yield return Title();
                TitleScreen title = FindAnyObjectByType<TitleScreen>();
                title.PictureLook(looks[i].Id, Code);
                yield return Picture($"new-{looks[i].Name}", 2f);
                title.PictureSetOut();
                float from = Time.realtimeSinceStartup;
                while ((TitleScreen.Up || studio.Adventure == null || studio.Settling) && Time.realtimeSinceStartup < from + 180f)
                    yield return null;
                studio.World.Hour = 18.5f;
                yield return Picture($"world-{looks[i].Name}", 6f);
                studio.EndAdventure();
            }
            yield return Title();
            TitleScreen last = FindAnyObjectByType<TitleScreen>();
            yield return Picture("title");
            last.PictureLookPage(true);
            yield return Picture("your-world", 1f);
            last.PictureChange(WorldLooks.Dreamy.Id);
            yield return Picture("your-world-changed", 2f);
            last.PictureLookPage(false);
            while (!last.PictureChangeable) yield return null;
            last.PictureGoOn();
            float began = Time.realtimeSinceStartup;
            while ((TitleScreen.Up || studio.Adventure == null || studio.Settling) && Time.realtimeSinceStartup < began + 180f)
                yield return null;
            studio.World.Hour = 18.5f;
            yield return Picture("went-on", 6f);
            // "Graphics: light" in the Dreamy world, and as it was.
            while (PictureChoice.Wanted != Wildbrush.Scenery.Picture.Light) PictureChoice.NextPicture();
            yield return Picture("went-on-light");
            while (PictureChoice.Wanted != Wildbrush.Scenery.Picture.Auto) PictureChoice.NextPicture();
            studio.EndAdventure();
            Debug.Log("LOOKSHOT done");
            Application.Quit();
        }
    }
}
#endif
