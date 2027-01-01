#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// Started only by <c>-daily folder -seed n</c>: one day in a world picked by the number. Writes the pictures
    /// (<c>pic-*.jpg</c>), the parts of the film (<c>clips/</c>, joined by tools/daily.sh) and <c>day.json</c>.
    /// The playing is the self-playing player's. Plays no sound aloud and touches no save of the player.
    /// </summary>
    internal sealed class Daily : MonoBehaviour, IDailyCrew
    {
        private const int Width = 1920, Height = 1080, Fps = 30, FadeFrames = 8;
        /// <summary>Real seconds after which the run ends with what it has; the script's limit is 900.</summary>
        private const float Longest = 840f;

        [Serializable]
        private sealed class Shot
        {
            public string file, sees;
            public float hour;
            public int faults;
        }

        [Serializable]
        private sealed class Scene
        {
            public string what;
            public float at, seconds;
        }

        [Serializable]
        private sealed class Day
        {
            public int seed;
            public string kind, season, weather;
            public float hour;
            public List<Shot> pictures = new List<Shot>();
            public string video = "video.mp4";
            public float videoSeconds;
            public bool sound;
            public List<Scene> scenes = new List<Scene>();
            public List<string> leftOut = new List<string>();
            public List<string> errors = new List<string>();
        }

        private readonly Day day = new Day();
        private readonly List<string> list = new List<string>();
        private Camera view;
        private string folder, clips, what;
        private Recorder record;
        private float peak;
        private bool wrapped;

        public int Seed => day.seed;
        public bool Rolling => record != null;
        public bool Paused { get; set; }
        public float Clip => record == null ? 0f : record.Frames / (float)Fps;
        public float Kept => day.videoSeconds;
        public bool Listening => record != null && record.Sound;

        public static void Begin(StudioScreen studio, Kit kit, Camera camera, string folder, string number)
        {
            var daily = studio.gameObject.AddComponent<Daily>();
            daily.view = camera;
            daily.folder = folder;
            daily.clips = Path.Combine(folder, "clips");
            if (!int.TryParse(number, out int seed)) seed = 1;
            daily.day.seed = seed;
            Directory.CreateDirectory(daily.clips);
            Application.logMessageReceived += daily.Log;

            (Season season, float hour, string weather) = Sky(seed);
            WeatherPart.Forced = weather == "clear" ? null : weather;
            daily.day.season = season.ToString().ToLowerInvariant();
            daily.day.hour = hour;
            daily.day.weather = weather == "rain" && season == Season.Winter ? "snow" : weather;
            daily.day.kind = BigMaker.LandOf(AdventureMaker.Fold(seed)).ToString().ToLowerInvariant();
            daily.Save();

            try { Play(studio, kit, folder, seed, season, hour, daily); }
            catch (Exception e)
            {
                AutoRun.Abort(e);
                daily.Save();
                return;
            }
            daily.StartCoroutine(daily.Frames());
        }

        /// <summary>The day of a number: all of it comes from that.</summary>
        internal static (Season season, float hour, string weather) Sky(int seed)
        {
            var dice = new System.Random(seed);
            var season = (Season)dice.Next(4);
            float hour = 8f + .5f * dice.Next(20);
            int sky = dice.Next(20);
            return (season, hour, sky < 11 ? "clear" : sky < 13 ? "rain" : sky < 15 ? "after" : sky < 18 ? "mist" : "wind");
        }

        /// <summary>The self-playing player sets out on that day, and <paramref name="crew"/> films it.</summary>
        internal static void Play(StudioScreen studio, Kit kit, string folder, int seed, Season season, float hour, IDailyCrew crew)
        {
            string path = Path.Combine(folder, "adventure.wild");
            File.Delete(path);
            AutoRun.Prepare("daily", folder, seed, path);
            DailyRun.Crew = crew;
            float began = Time.realtimeSinceStartup;
            WorldData world = AdventureMaker.Whole(seed);
            world.Season = season;
            world.Hour = hour;
            world.Stopped = true;
            studio.Quiet = true;
            AdventurePlay.New(studio, kit, world, AdventureMaker.Code(seed), 1, path);
            AutoRun.Go(studio, Time.realtimeSinceStartup - began, kit);
        }

        private void Log(string message, string stack, LogType type)
        {
            if (type != LogType.Error && type != LogType.Exception && type != LogType.Assert) return;
            if (day.errors.Count < 40) day.errors.Add(message.Split('\n')[0]);
        }

        public void Note(string note)
        {
            Debug.Log("daily: " + note);
            day.leftOut.Add(note);
            Save();
        }

        public IEnumerator Picture(string sees, float hour, int faults)
        {
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            view.targetTexture = target;
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
            RenderTexture.active = target;
            var picture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            picture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            picture.Apply();
            RenderTexture.active = null;
            view.targetTexture = null;
            string file = $"pic-{day.pictures.Count + 1:00}.jpg";
            File.WriteAllBytes(Path.Combine(folder, file), picture.EncodeToJPG(95));
            Destroy(picture);
            target.Release();
            Destroy(target);
            day.pictures.Add(new Shot { file = file, sees = sees, hour = Mathf.Round(hour * 10f) / 10f, faults = faults });
            Save();
        }

        public void Roll(string name)
        {
            what = name;
            Paused = false;
            record = new Recorder(Path.Combine(clips, $"{day.scenes.Count + 1:00}.mp4"), view, Width, Height, Fps);
            record.Begin();
        }

        private IEnumerator Frames()
        {
            var end = new WaitForEndOfFrame();
            while (true)
            {
                yield return end;
                if (record == null) continue;
                if (Paused) record.Skip();
                else record.Take(1f - Mathf.Clamp01((record.Frames + 1f) / FadeFrames));
            }
        }

        public void Cut(bool keep)
        {
            if (record == null) return;
            Recorder done = record;
            string file = $"{day.scenes.Count + 1:00}.mp4";
            float seconds = Clip, loud = done.Peak;
            // No sound is let out once the mix is no longer written.
            AudioListener.volume = 0f;
            AudioListener.pause = true;
            record = null;
            try
            {
                done.Finish();
                if (keep && done.Frames > 0)
                {
                    peak = Mathf.Max(peak, loud);
                    day.sound = peak > .001f;
                    day.scenes.Add(new Scene { what = what, at = day.videoSeconds, seconds = seconds });
                    day.videoSeconds += seconds;
                    list.Add($"file '{file}'");
                    File.WriteAllLines(Path.Combine(clips, "list.txt"), list);
                }
                else File.Delete(Path.Combine(clips, file));
            }
            catch (Exception e) { Debug.LogException(e); }
            done.Release(view);
            // The next part is filmed by the same clock.
            Time.captureFramerate = Fps;
            Save();
        }

        public void Wrap()
        {
            wrapped = true;
            Save();
        }

        private void Update()
        {
            if (wrapped || Time.realtimeSinceStartup < Longest) return;
            Note($"stopped after {Longest.ToString("F0", CultureInfo.InvariantCulture)} s");
            Cut(false);
            wrapped = true;
            Application.Quit(1);
        }

        private void Save()
        {
            try { File.WriteAllText(Path.Combine(folder, "day.json"), JsonUtility.ToJson(day, true)); }
            catch (IOException e) { Debug.LogWarning("daily: day.json not written: " + e.Message); }
        }

        private void OnDestroy() => Application.logMessageReceived -= Log;
    }
}
#endif
