#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// The same pictures of every build: <c>-shots folder</c> paints a fixed coast and takes eleven of
    /// them, with <c>-bay</c> it takes the one of Lighthouse Bay. Silent; never touches a saved world.
    /// Keep names, seeds and spots as they are, or builds can no longer be compared.
    /// </summary>
    internal sealed class Shots : MonoBehaviour
    {
        private const int Step = 30; // frames to a second, however fast the machine is
        private StudioScreen studio;
        private string folder;

        public static void Start(StudioScreen studio, string folder)
        {
            var shots = studio.gameObject.AddComponent<Shots>();
            shots.studio = studio;
            shots.folder = folder;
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
            Application.targetFrameRate = -1;
            Time.captureDeltaTime = 1f / Step;
            Scripted.TakeOver();
            studio.Quiet = true;
            yield return Wait(2f);
            while (studio.Moving) yield return null;
            if (studio.World.Things.Count > 0)
            {
                studio.World.Stopped = true;
                studio.World.Hour = 17f;
                yield return Picture("08-bay");
            }
            else yield return Coast();
            Application.Quit();
        }

        private static IEnumerator Wait(float seconds)
        {
            for (int i = 0; i < seconds * Step; i++) yield return null;
        }

        private IEnumerator Picture(string name)
        {
            yield return Wait(1f);
            while (studio.View.Waiting > 0) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), shot.EncodeToPNG());
            Destroy(shot);
        }

        private void Stroke(Tool tool, float radius, params float[] path)
        {
            studio.Draw(tool, radius, new Vector2(path[0], path[1]), true);
            for (int i = 2; i < path.Length; i += 2)
                studio.Draw(tool, radius, new Vector2(path[i], path[i + 1]), false);
            studio.Lift();
        }

        private void Put(float x, float z, float yaw, float pitch) =>
            studio.Walker.Put(new Vector3(x, Mathf.Max(studio.World.Height(x, z), WorldData.WaterLevel), z), yaw, pitch, false);

        private IEnumerator Coast()
        {
            WorldData world = studio.World;
            world.Seed = 4711;
            world.Hour = 16.5f;
            world.Stopped = true;
            studio.ShowWorld();
            Stroke(Tool.Sea, 30f, 75, -150, 62, -60, 48, -10, 46, 40, 30, 90, 10, 140);
            Stroke(Tool.Sea, 30f, 110, -100, 100, 0, 90, 60, 70, 110, 45, 150);
            Stroke(Tool.Sea, 30f, 140, -60, 140, 40, 110, 110);
            Stroke(Tool.Water, 6f, -70, 20, -30, 6, 0, 8, 34, 2);
            Stroke(Tool.Forest, 14f, -40, -30, -46, 20, -30, 50);
            Stroke(Tool.Meadow, 10f, -6, -28, -4, -6, -10, 30);
            Stroke(Tool.Cliff, 9f, -18, 66, -4, 74, 14, 78, 30, 84);
            Stroke(Tool.Cliff, 6f, -62, 2, -40, -4, -26, -6);
            Stroke(Tool.Rocks, 8f, 4, -30, 14, -36);
            float shore = -30f;
            while (shore < 100f && world.Shore(shore, -5f) < -3f) shore += .5f;
            studio.Draw(Tool.Place(ThingKind.Lighthouse), 8f, new Vector2(56f, 46f), true);
            studio.Lift();
            studio.ShowWorld();

            studio.Orbit.Place(20f, 40f, 90f, new Vector3(14, 0, 8));
            studio.Hand = null;
            yield return Picture("01-above");
            studio.Draw(Tool.Meadow, 10f, new Vector2(0f, -10f), true); // the ring and the brush in hand
            studio.Orbit.Place(0f, 45f, 60f, new Vector3(0, 0, -6));
            yield return Picture("02-painting");
            studio.Lift();
            studio.Orbit.Place(10f, 30f, 55f, new Vector3(4, 0, 76));
            yield return Picture("06-cliff-above");

            studio.StepIn(true);
            yield return Wait(2.6f);
            Put(shore, -5f, 40f, -3f);
            yield return Picture("03-beach");
            Put(shore, -5f, 95f, 26f);
            yield return Picture("04-waves");
            Put(-14, 44, -8f, -8f);
            yield return Picture("05-cliff-beach");
            Put(0, -38, 68f, 12f);
            yield return Picture("07-rocks");
            // Out over the water, so held in the air: on foot one would sink to the bed.
            studio.Walker.Put(new Vector3(36f, 2f, 36f), 63f, -8f, true);
            yield return Picture("09-lighthouse");
            Put(56, 46, 0f, 0f);
            yield return Picture("10-lighthouse-inside");
            world.Hour = 23.5f;
            Put(shore, -5f, 52f, -6f);
            yield return Picture("11-night");
            world.Hour = 16.5f;
            Put(-36, 0, 10f, -6f);
            yield return Picture("12-forest");
        }
    }
}
#endif
