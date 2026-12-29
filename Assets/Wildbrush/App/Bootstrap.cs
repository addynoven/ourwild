using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// Starts the game. <c>-look [-shot file]</c> shows the fixed test scene of the approved picture;
    /// <c>-tour folder</c> plays the game by itself, with pictures and frame times; <c>-world file</c>
    /// saves somewhere else.
    /// </summary>
    internal sealed class Bootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch() => new GameObject("App").AddComponent<Bootstrap>();

        private static string Argument(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, name);
            return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
        }

        private IEnumerator Start()
        {
            var camera = Camera.main;
            if (camera == null)
            {
                camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                camera.gameObject.AddComponent<AudioListener>();
            }
            Kit kit = Kit.Make();
            Atmosphere.Build(camera);

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-look") >= 0)
            {
                Showcase.Showcase.Open(kit, camera);
                string shot = Argument("-shot");
                if (shot == null) yield break;
                Application.runInBackground = true;
                yield return Capture(camera, shot, 1600, 900);
                Application.Quit();
                yield break;
            }

            string tour = Argument("-tour");
            string save = Argument("-world") ?? (tour != null
                ? Path.Combine(tour, "tour.world")
                : Path.Combine(Application.persistentDataPath, "world.wild"));
            // The scripted play starts from an empty meadow every time, not from what its last run left.
            if (tour != null) File.Delete(Path.Combine(tour, "tour.world"));
            StudioScreen studio = StudioScreen.Open(kit, camera, Path.GetFullPath(save));
            if (tour != null) Tour.Start(studio, camera, Path.GetFullPath(tour));
        }

        /// <summary>A picture of exactly this size, whatever the window is.</summary>
        private static IEnumerator Capture(Camera camera, string path, int width, int height)
        {
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            camera.targetTexture = target;
            for (int i = 0; i < 30; i++) yield return null;
            yield return new WaitForEndOfFrame();
            RenderTexture.active = target;
            var picture = new Texture2D(width, height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Destroy(picture);
            target.Release();
        }

        private void Update() => Shader.SetGlobalFloat("_Now", Time.time);
    }
}
