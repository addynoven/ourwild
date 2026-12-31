using System.IO;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>An adventure from the command line: for tests, pictures and the game that plays itself.</summary>
    internal static class AdventureStart
    {
        /// <summary>The clock stands at this hour (-time).</summary>
        public static float? Hour;
        /// <summary>How long the map took to make; 0 when it was loaded.</summary>
        private static float mapSeconds;

        /// <param name="mode">"auto", "look" or "walk" for a run by itself into the folder <paramref name="run"/>, else null.</param>
        public static void Begin(StudioScreen studio, Kit kit, string folder, string seed, string players, string without, string resume,
            string mode = null, string run = null)
        {
            if (without != null)
                foreach (string name in without.Split(',')) Parts.Without.Add(name.Trim());
            // A run by itself has no chance in it that is not of its seed.
            if (!int.TryParse(seed, out int from) && !AdventureMaker.Seed(seed, out from)) from = mode != null ? 77 : Random.Range(1, 100000);
            if (mode == null)
            {
                Start(studio, kit, folder, from, players, resume != null ? Path.GetFullPath(resume) : null);
                return;
            }
            run = Path.GetFullPath(run);
            string path = Path.Combine(run, "adventure.wild");
            AutoRun.Prepare(mode, run, from, path);
            mapSeconds = 0f;
            try
            {
                // Such a run writes over its file: it goes on in a copy, never in the one given.
                if (resume != null && Path.GetFullPath(resume) != path) File.Copy(resume, path, true);
                // -back: a game started again, which goes into its valley from the list; its adventure file is not opened.
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-back") < 0)
                    Start(studio, kit, run, from, players, resume != null ? path : null);
            }
            catch (System.Exception e)
            {
                AutoRun.Abort(e);
                return;
            }
            AutoRun.Go(studio, mapSeconds, kit);
        }

        private static void Start(StudioScreen studio, Kit kit, string folder, int from, string players, string resume)
        {
            if (resume != null)
            {
                AdventurePlay.Continue(studio, kit, resume);
                return;
            }
            if (!int.TryParse(players, out int many)) many = 1;
            float began = Time.realtimeSinceStartup;
            WorldData world = AdventureMaker.Whole(from, many);
            if (Hour.HasValue)
            {
                world.Hour = Hour.Value;
                world.Stopped = true;
            }
            mapSeconds = Time.realtimeSinceStartup - began;
            Debug.Log($"adventure {from}: made in {mapSeconds:F1} s, {world.Spots.Count} places");
            AdventurePlay.New(studio, kit, world, AdventureMaker.Code(from), many, Path.Combine(folder, "adventure.wild"));
        }
    }
}
