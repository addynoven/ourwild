#if WILDBRUSH_SPEEDTEST
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// Test builds only (--ez shots true): pictures of one painted place with sea, beach, cliff and cabin, in
    /// summer, winter and night, written to the app's own files. Never saves the world.
    /// </summary>
    internal sealed class PhoneShots : MonoBehaviour
    {
        private StudioScreen studio;
        private Camera view;
        private string folder;

        public static void Start(StudioScreen studio, Camera view, Pace pace)
        {
            var shots = studio.gameObject.AddComponent<PhoneShots>();
            shots.studio = studio;
            shots.view = view;
            pace.enabled = false;
        }

        private IEnumerator Start()
        {
            studio.Frozen = true;
            AudioListener.volume = 0f;
            folder = Path.Combine(Application.persistentDataPath, PhoneLookName());
            Directory.CreateDirectory(folder);
            yield return Frames(5);
            // The same rows and grass whichever way it draws.
            var pipeline = (UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset)UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
            pipeline.renderScale = Mathf.Min(1f, 720f / Mathf.Min(Screen.width, Screen.height));
            studio.View.GrassFar = 40f;
            Scenery.Quality.Set(1);
            Touching(true);

            WorldData world = studio.World;
            world.Seed = 4711;
            world.Hour = 16.5f;
            world.Stopped = true;
            world.Season = Season.Summer;
            studio.ShowWorld();
            Stroke(Tool.Sea, 30f, 75, -150, 62, -60, 48, -10, 46, 40, 30, 90, 10, 140);
            Stroke(Tool.Sea, 30f, 110, -100, 100, 0, 90, 60, 70, 110, 45, 150);
            Stroke(Tool.Sea, 30f, 140, -60, 140, 40, 110, 110);
            studio.Draw(Tool.Place(ThingKind.Cabin), 8f, new Vector2(-12f, -22f), true);
            studio.Lift();
            Stroke(Tool.Forest, 14f, -44, -30, -50, 20, -34, 50);
            Stroke(Tool.Meadow, 10f, -6, -28, -4, -6, -10, 30);
            Stroke(Tool.Cliff, 9f, -18, 66, -4, 74, 14, 78, 30, 84);
            Stroke(Tool.Cliff, 6f, -62, 2, -40, -4, -26, -6);
            studio.Orbit.Place(20f, 40f, 90f, new Vector3(14, 0, 8));
            yield return Picture("1-above");

            studio.StepIn(true);
            while (studio.Moving) yield return null;
            float x = -30f;
            while (x < 100f && world.Shore(x, -5f) < -3f) x += .5f;
            Put(x, -5f, 40f, -3f);
            yield return Picture("2-beach");
            Put(x, -5f, 80f, 14f);
            yield return Picture("3-sea");
            Put(-14f, 44f, -8f, -8f);
            yield return Picture("4-cliff");

            world.Season = Season.Winter;
            world.Hour = 12f;
            Put(-14f, 44f, -8f, -8f);
            yield return Picture("5-winter-cliff");
            Put(x, -5f, 40f, -3f);
            yield return Picture("6-winter-beach");

            world.Season = Season.Summer;
            world.Hour = 23f;
            Put(x, -5f, 40f, -3f);
            yield return Picture("7-night");

            if (world.Cabins.Count > 0)
            {
                Cabin cabin = world.Cabins[0];
                float ground = CabinPlan.Base(world, cabin);
                var out_ = CabinPlan.ToWorld(cabin, -1.5f, -8f);
                Put(out_.x, out_.z, cabin.Yaw + 10f, -4f);
                yield return Picture("8-night-cabin");
                var in_ = CabinPlan.ToWorld(cabin, .5f, -.3f);
                studio.Walker.Put(new Vector3(in_.x, ground + CabinPlan.Floor, in_.z), cabin.Yaw - 68f, 10f, false);
                yield return Picture("9-lamp");
            }
            else Debug.Log("shots: the cabin was not placed");
            Debug.Log("shots: done " + folder);
        }

        private static string PhoneLookName() => Scenery.PhoneLook.On ? "shots-new" : "shots-old";

        private static void Touching(bool hidden) => TouchOverlay.Hidden = hidden;

        private void Stroke(Tool tool, float radius, params float[] path)
        {
            studio.Draw(tool, radius, new Vector2(path[0], path[1]), true);
            for (int i = 2; i < path.Length; i += 2)
                studio.Draw(tool, radius, new Vector2(path[i], path[i + 1]), false);
            studio.Lift();
        }

        private void Put(float x, float z, float yaw, float pitch) =>
            studio.Walker.Put(new Vector3(x, Mathf.Max(studio.World.Height(x, z), WorldData.WaterLevel), z), yaw, pitch, false);

        private static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        private IEnumerator Picture(string name)
        {
            yield return Frames(20);
            while (studio.View.Waiting > 0) yield return null;
            yield return Frames(10);
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".png"), shot.EncodeToPNG());
            Destroy(shot);
            Debug.Log("shots: " + name);
        }
    }
}
#endif
