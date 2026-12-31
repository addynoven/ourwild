using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Studio
{
    /// <summary>
    /// What each thing in the picture costs the graphics card: <c>-weigh folder</c> stands still, leaves out one kind
    /// of material after the other for a few frames and writes the milliseconds that saves to weigh.txt, then ends.
    /// </summary>
    internal sealed class Weigh : MonoBehaviour
    {
        private const int Settle = 6, Frames = 30;
        private string folder;
        private float now;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Ask()
        {
            string[] args = System.Environment.GetCommandLineArgs();
            int at = System.Array.IndexOf(args, "-weigh");
            if (at < 0 || at + 1 >= args.Length) return;
            var home = new GameObject("Weigh");
            DontDestroyOnLoad(home);
            home.AddComponent<Weigh>().folder = args[at + 1];
        }

        private IEnumerator Start()
        {
            // Till the map stands and the woods round the start have grown in.
            yield return new WaitForSecondsRealtime(25f);
            QualitySettings.vSyncCount = 0;
            var lines = new List<string>();
            Camera eye = Camera.main;
            yield return Look("start view", eye, lines);
            Directory.CreateDirectory(folder);
            File.WriteAllLines(Path.Combine(folder, "weigh.txt"), lines);
            Application.Quit();
        }

        private IEnumerator Look(string name, Camera eye, List<string> lines)
        {
            yield return Measure();
            float all = now;
            var saved = new List<KeyValuePair<string, float>>();
            void Note(string what) => saved.Add(new KeyValuePair<string, float>(what, all - now));

            PaintedFilter.Off = true;
            yield return Measure();
            Note("the painted filter");
            PaintedFilter.Off = false;

            if (eye != null)
            {
                eye.allowMSAA = false;
                yield return Measure();
                Note("smooth edges");
                eye.allowMSAA = true;
            }

            var kinds = new SortedDictionary<string, List<Material>>();
            foreach (Material one in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (one.shader == null || !one.shader.name.Contains("Wildbrush")) continue;
                string kind = one.shader.name + (one.shader.name.EndsWith("/Model") ? " " + one.name.Replace(" (Instance)", "").Replace("(Clone)", "") : "");
                if (!kinds.TryGetValue(kind, out List<Material> list)) kinds[kind] = list = new List<Material>();
                list.Add(one);
            }
            foreach (KeyValuePair<string, List<Material>> kind in kinds)
            {
                foreach (Material one in kind.Value) Show(one, false);
                yield return Measure();
                Note(kind.Key + " (" + kind.Value.Count + ")");
                foreach (Material one in kind.Value) Show(one, true);
            }
            yield return Measure();
            saved.Sort((a, b) => b.Value.CompareTo(a.Value));
            lines.Add(string.Format(CultureInfo.InvariantCulture, "{0}: {1:F1} ms a frame with everything, {2:F1} at the end", name, all, now));
            foreach (KeyValuePair<string, float> one in saved)
                lines.Add(string.Format(CultureInfo.InvariantCulture, "  {0,6:F2} ms  {1}", one.Value, one.Key));
        }

        private static void Show(Material one, bool on)
        {
            one.SetShaderPassEnabled("UniversalForward", on);
            one.SetShaderPassEnabled("DepthOnly", on);
        }

        private IEnumerator Measure()
        {
            Application.targetFrameRate = -1;
            for (int i = 0; i < Settle; i++) yield return null;
            float from = Time.realtimeSinceStartup;
            for (int i = 0; i < Frames; i++) yield return null;
            now = (Time.realtimeSinceStartup - from) * 1000f / Frames;
        }
    }
}
