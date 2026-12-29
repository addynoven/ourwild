using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;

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

            view.targetTexture = null;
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
