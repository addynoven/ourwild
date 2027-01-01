#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.App
{
    /// <summary>
    /// Started only by <c>-adfilm folder [-only scene] [-seed n]</c>: the scenes for the ad, a clip each
    /// (<c>NN-scene.mp4</c>, 1920x1080 at 30) with the game's sound written and not played, and <c>adfilm.json</c>,
    /// which says per scene what was kept and why one failed. Then the game quits.
    /// </summary>
    internal sealed partial class AdFilm : MonoBehaviour, IAdCrew
    {
        private const int Width = 1920, Height = 1080, Fps = 30;

        [Serializable]
        private sealed class Scene
        {
            public string scene, file = "", why = "";
            public bool kept, sound;
            public float seconds;
        }

        [Serializable]
        private sealed class Report
        {
            public int seed;
            public List<Scene> scenes = new List<Scene>();
            public List<string> errors = new List<string>();
            public bool done;
        }

        private readonly Report report = new Report();
        private StudioScreen studio;
        private Camera view;
        private string folder, file;
        private Recorder record;

        public bool Rolling => record != null;
        public float Clip => record == null ? 0f : record.Frames / (float)Fps;

        public static void Begin(StudioScreen studio, Kit kit, Camera camera, string folder, string only, string number)
        {
            var film = studio.gameObject.AddComponent<AdFilm>();
            film.studio = studio;
            film.view = camera;
            film.folder = folder;
            if (!int.TryParse(number, out int seed)) seed = 1;
            film.report.seed = seed;
            Directory.CreateDirectory(folder);
            Application.logMessageReceived += film.Log;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Fps; // no faster than the film: the PC stays cooler
            Time.captureFramerate = Fps;
            AudioListener.volume = 0f;
            AudioListener.pause = true;
            Scripted.TakeOver();
            studio.Quiet = true;

            AdDirector director = AdDirector.Make(studio.gameObject, film, camera, only);
            if (!AdRules.Known(only))
            {
                film.report.errors.Add($"no scene is called {only}; there are {string.Join(", ", AdRules.Scenes)}");
                film.Wrap();
                return;
            }
            // Shaping first, in the painter's screen; the friends begin an adventure.
            film.Shaping(director);
            AdFriends.Add(director, studio, kit, folder, seed);
            film.StartCoroutine(film.Frames());
            director.Run();
        }

        public void Roll(string scene)
        {
            file = $"{Array.IndexOf(AdRules.Scenes, scene) + 1:00}-{scene}.mp4";
            record = new Recorder(Path.Combine(folder, file), view, Width, Height, Fps);
            record.Begin();
            AudioListener.volume = record.Sound ? 1f : 0f;
            AudioListener.pause = !record.Sound;
        }

        private IEnumerator Frames()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                record?.Take(studio.Veil);
            }
        }

        public void Cut(string scene, string why)
        {
            var entry = new Scene { scene = scene, why = why ?? "", seconds = Clip };
            report.scenes.Add(entry);
            if (record != null)
            {
                Recorder done = record;
                // No sound is let out once the mix is no longer written.
                AudioListener.volume = 0f;
                AudioListener.pause = true;
                record = null;
                try
                {
                    entry.sound = done.Peak > .001f;
                    done.Finish();
                    entry.kept = why == null;
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    entry.why = e.Message;
                }
                done.Release(view);
                if (entry.kept) entry.file = file;
                else File.Delete(Path.Combine(folder, file));
                // The next scene goes by the same clock.
                Time.captureFramerate = Fps;
            }
            Save();
        }

        public void Wrap()
        {
            report.done = true;
            Save();
            Application.Quit();
        }

        private void Log(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (report.errors.Count < 40) report.errors.Add(message.Split('\n')[0]);
        }

        private void Save()
        {
            try { File.WriteAllText(Path.Combine(folder, "adfilm.json"), JsonUtility.ToJson(report, true)); }
            catch (IOException e) { Debug.LogWarning("adfilm: report not written: " + e.Message); }
        }

        private void OnDestroy() => Application.logMessageReceived -= Log;
    }
}
#endif
