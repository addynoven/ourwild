using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// Scripted pictures and frame rates of a painted sample world: <c>-stills folder</c>. It never
    /// touches anyone's saved world.
    /// </summary>
    internal sealed class Stills : MonoBehaviour
    {
        private StudioScreen studio;
        private Camera view;
        private string folder;
        private RenderTexture target;

        public static void Start(StudioScreen studio, Camera view, string folder)
        {
            var stills = studio.gameObject.AddComponent<Stills>();
            stills.studio = studio;
            stills.view = view;
            stills.folder = folder;
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(folder);
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            Scripted.TakeOver();
            DemoWorld.Paint(studio.World);
            studio.ShowWorld();
            yield return new WaitForSeconds(1.5f);
            studio.StepIn(true);
            yield return new WaitForSeconds(2.6f);
            target = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            view.targetTexture = target;

            for (int i = 0; i < 8; i++) yield return Shot($"ground-{i * 45:000}", new Vector3(-6, 0, -14), i * 45, -4, false);
            for (int i = 0; i < 8; i++) yield return Shot($"air-{i * 45:000}", new Vector3(-4, 24, -10), i * 45, 8, true);

            // Inside the cabin: in the cabin's own measures.
            Cabin cabin = studio.World.Cabins[0];
            float ground = CabinPlan.Base(studio.World, cabin);
            studio.Life.Of(cabin).Door.Press();
            var inside = new (string name, float x, float y, float z, float yaw, float pitch)[]
            {
                ("out-porch", -.2f, .17f, -5.6f, 2, 2), ("in-door", 0f, .17f, -1.55f, -4, 4), ("in-fire", .5f, .17f, -.3f, -68, 10),
                ("in-kitchen", -.3f, .17f, .3f, 118, 14), ("in-back", -1.9f, .17f, -1.2f, 45, 6), ("in-loft", 1.2f, 2.7f, -.35f, -112, 22),
                ("in-window", .2f, 2.7f, -.2f, 180, -2), ("in-down", 1.0f, 2.7f, -.1f, -35, 36), ("in-stairs", -.9f, .17f, -.4f, 62, -10)
            };
            foreach (var s in inside)
            {
                var at = CabinPlan.ToWorld(cabin, s.x, s.z);
                studio.Walker.Put(new Vector3(at.x, ground + s.y, at.z), s.yaw + cabin.Yaw, s.pitch, false);
                for (int i = 0; i < 90; i++) yield return null;
                yield return new WaitForEndOfFrame();
                Save(Path.Combine(folder, s.name + ".png"));
            }
            float began = Time.unscaledTime;
            int frames = Time.frameCount;
            view.targetTexture = null;
            var put = CabinPlan.ToWorld(cabin, 0f, -1.5f);
            studio.Walker.Put(new Vector3(put.x, ground + .17f, put.z), cabin.Yaw - 20, 5, false);
            yield return new WaitForSeconds(5f);
            float fps = (Time.frameCount - frames) / (Time.unscaledTime - began);
            File.WriteAllText(Path.Combine(folder, "fps.txt"), $"inside {Screen.width}x{Screen.height}: {fps:F0} fps\n");
            Application.Quit();
        }

        private IEnumerator Shot(string name, Vector3 at, float yaw, float pitch, bool flying)
        {
            if (!flying) at.y = studio.World.Height(at.x, at.z);
            studio.Walker.Put(at, yaw, pitch, flying);
            for (int i = 0; i < 20; i++) yield return null;
            yield return new WaitForEndOfFrame();
            Save(Path.Combine(folder, name + ".png"));
        }

        private void Save(string path)
        {
            RenderTexture.active = target;
            var picture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Destroy(picture);
        }
    }
}
