#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// Pictures of the studio's pages at the window's size: <c>-pages folder</c>. The brush maker with three
    /// brushes and with its list, then each of our brushes painted on the same piece of land, from above and
    /// at eye level. Silent; touches neither a saved world nor the player's brushes.
    /// </summary>
    internal sealed class PageStills : MonoBehaviour
    {
        private const int Step = 30, Seed = 4127;
        private StudioScreen studio;
        private string folder;
        private string title;
        private GUIStyle style;

        public static void Start(StudioScreen studio, string folder)
        {
            var stills = studio.gameObject.AddComponent<PageStills>();
            stills.studio = studio;
            stills.folder = folder;
        }

        private void LateUpdate()
        {
            AudioListener.volume = 0f;
            AudioListener.pause = true;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Step;
            Time.captureDeltaTime = 1f / Step;
            Scripted.TakeOver();
            DemoWorld.Paint(studio.World);
            studio.World.Hour = 15f;
            studio.World.Stopped = true;
            studio.ShowWorld();
            yield return Wait(2f);

            // A list of the player's own, long enough for a second leaf, with a name too long for its card.
            string brushes = Path.Combine(folder, "brushes");
            if (Directory.Exists(brushes)) Directory.Delete(brushes, true);
            var mine = new MyBrushes(brushes);
            string[] names =
            {
                "Evening birch walk", "Quiet hollow", "A very long name for a little brush", "Pond edge", "Red hill",
                "Old wall", "First frost", "Fox path", "Blue hour", "Sheep meadow", "Low wood", "Far bell", "Warm stones", "Wren"
            };
            for (int i = 0; i < names.Length; i++)
            {
                BrushRecipe copy = mine.Copy(OurBrushes.All[i % OurBrushes.All.Count]);
                copy.Name = names[i];
                mine.Save(copy, copy.Id);
            }

            foreach (int i in new[] { 0, 6, 9 })
                yield return Page(OurBrushes.All[i], false, brushes, $"maker-{OurBrushes.All[i].Id}");
            yield return Page(OurBrushes.All[5], true, brushes, "list-ours");
            yield return Page(mine.All()[0], true, brushes, "list-yours");
            studio.ClosePages();
            yield return Picture("painting");

            studio.Quiet = true;
            for (int n = 0; n < OurBrushes.All.Count; n++)
            {
                BrushRecipe recipe = OurBrushes.All[n];
                studio.Wipe();
                studio.World.Seed = Seed;
                Tool tool = Tool.Grow(recipe);
                studio.Draw(tool, 15f, new Vector2(-5f, 0f), true);
                studio.Draw(tool, 15f, new Vector2(5f, 0f), false);
                studio.Lift();
                studio.Orbit.Place(0f, 46f, 52f, new Vector3(0f, 0f, -13f));
                studio.ShowWorld();
                title = recipe.Name;
                yield return Wait(2f);
                yield return Picture($"above-{n:00}");
                studio.StepIn(true);
                while (studio.Moving) yield return null;
                var at = new Vector3(0f, studio.World.Height(0f, -23f), -23f);
                studio.Walker.Put(at, 0f, -3f, false);
                yield return Wait(2f);
                yield return Picture($"eye-{n:00}");
            }
            Application.Quit();
        }

        private IEnumerator Page(BrushRecipe recipe, bool list, string brushes, string name)
        {
            if (!studio.PictureBrushMaker(recipe, list, brushes))
            {
                Debug.LogError("The brush maker did not open for " + name);
                yield break;
            }
            yield return Wait(3f);
            yield return Picture(name);
        }

        private static IEnumerator Wait(float seconds)
        {
            for (int i = 0; i < seconds * Step; i++) yield return null;
        }

        private IEnumerator Picture(string name)
        {
            while (studio.View.Waiting > 0) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), shot.EncodeToPNG());
            Destroy(shot);
        }

        // The brush's name in the corner, so that a sheet of them can be read.
        private void OnGUI()
        {
            if (title == null) return;
            if (style == null) style = new GUIStyle(GUI.skin.label) { font = Resources.Load<Font>("Fonts/Fraunces-Light"), wordWrap = false };
            style.fontSize = Screen.height / 14;
            var at = new Rect(Screen.height / 40f, Screen.height / 60f, Screen.width, style.fontSize * 1.6f);
            style.normal.textColor = new Color(.05f, .03f, .1f, .9f);
            GUI.Label(new Rect(at.x + 2, at.y + 2, at.width, at.height), title, style);
            style.normal.textColor = new Color(1f, .96f, .9f, 1f);
            GUI.Label(at, title, style);
        }
    }
}
#endif
