using System;
using System.IO;
using UnityEngine;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The game that plays itself (<c>-auto</c>), takes its pictures (<c>-look</c>) or crosses the map
    /// (<c>-walk</c>). The start says <see cref="Prepare"/> before the map is made, so that no error is lost,
    /// and <see cref="Go"/> when the adventure has begun.
    /// </summary>
    public static class AutoRun
    {
        internal static AutoReport Report;
        internal static string Folder, SavePath;
        /// <summary>The looks of the game, for a run that begins no adventure of its own.</summary>
        internal static Wildbrush.Scenery.Kit Kit;

        public static void Prepare(string mode, string folder, int seed, string savePath)
        {
            Folder = folder;
            SavePath = savePath;
            Report = new AutoReport(mode, seed);
            Directory.CreateDirectory(folder);
            // A report of an earlier run must not be taken for this one.
            File.Delete(Path.Combine(folder, "report.md"));
            Application.logMessageReceived += Log;
        }

        private static void Log(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert) Report.Fault(message, stack);
            else if (message.IndexOf("model missing", StringComparison.OrdinalIgnoreCase) >= 0) Report.Note(message.Split('\n')[0]);
        }

        public static void Go(StudioScreen studio, float mapSeconds, Wildbrush.Scenery.Kit kit = null)
        {
            Kit = kit;
            Report.MapSeconds = mapSeconds;
            if (Parts.Without.Count > 0) Report.Note("left out on request: " + string.Join(", ", Parts.Without));
            studio.gameObject.AddComponent<AutoPlayer>().Begin(studio);
        }

        /// <summary>The player stops where it stands: nothing more is walked, done or timed.</summary>
        public static void Halt(StudioScreen studio)
        {
            var player = studio.GetComponent<AutoPlayer>();
            if (player == null) return;
            player.StopAllCoroutines();
            player.enabled = false;
        }

        /// <summary>The adventure never began: say why and leave.</summary>
        public static void Abort(Exception why)
        {
            Debug.LogException(why);
            Save(true);
            Application.Quit(1);
        }

        internal static void Save(bool done)
        {
            try { File.WriteAllText(Path.Combine(Folder, "report.md"), Report.Text(done)); }
            catch (IOException e) { Debug.LogWarning("auto: report not written: " + e.Message); }
        }
    }

    /// <summary>Only to hear what the parts tell.</summary>
    public sealed class AutoPart : Part
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("auto", 95, () => new AutoPart());

        public override void Heard(in Happening what) => AutoPlayer.Current?.Hear(what);
    }
}
