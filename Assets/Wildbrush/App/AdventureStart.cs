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

        public static void Begin(StudioScreen studio, Kit kit, string folder, string seed, string players, string without, string resume)
        {
            if (without != null)
                foreach (string name in without.Split(',')) Parts.Without.Add(name.Trim());
            if (resume != null)
            {
                AdventurePlay.Continue(studio, kit, Path.GetFullPath(resume));
                return;
            }
            if (!int.TryParse(seed, out int from)) from = Random.Range(1, 100000);
            if (!int.TryParse(players, out int many)) many = 1;
            float began = Time.realtimeSinceStartup;
            WorldData world = AdventureMaker.Whole(from, many);
            if (Hour.HasValue)
            {
                world.Hour = Hour.Value;
                world.Stopped = true;
            }
            Debug.Log($"adventure {from}: made in {Time.realtimeSinceStartup - began:F1} s, {world.Spots.Count} places");
            AdventurePlay.New(studio, kit, world, from.ToString(), many, Path.Combine(folder, "adventure.wild"));
        }
    }
}
