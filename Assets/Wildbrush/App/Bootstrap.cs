using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.App
{
    internal sealed class Bootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Start_() => new GameObject("App").AddComponent<Bootstrap>();

        private IEnumerator Start()
        {
            var camera = Camera.main;
            if (camera == null) camera = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>();
            Kit kit = Kit.Make();
            Atmosphere.Build(camera);
            Showcase.Showcase.Open(kit, camera);

            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-shot");
            if (at < 0 || at + 1 >= args.Length) yield break;
            Application.runInBackground = true;
            if (Array.IndexOf(args, "-nofilter") >= 0) PaintedFilter.Off = true;
            yield return Capture(camera, args[at + 1], 1600, 900);
            Application.Quit();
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
