using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>Something worth coming across, away from the start.</summary>
    public enum SightKind { Hermit, StoneRing, Meadow, Boat }

    public struct Sight
    {
        public SightKind Kind;
        public float X, Z;
    }

    /// <summary>A made world and where its important places are, in metres.</summary>
    public sealed class Made
    {
        public WorldData World;
        public WorldCode Code;
        /// <summary>The kind built: never <see cref="WorldKind.Surprise"/>.</summary>
        public WorldKind Kind;
        public float StartX, StartZ;
        /// <summary>The lighthouse, or the middle of the bare hilltop.</summary>
        public float LandmarkX, LandmarkZ;
        public bool Lighthouse;
        public readonly List<Sight> Sights = new List<Sight>();
    }

    /// <summary>
    /// Makes a world from a code: land from noise and rules of nature, in whole numbers, so that the same
    /// code gives the same world on every machine. It writes only what a brush could have painted.
    /// </summary>
    public static partial class WorldMaker
    {
        public static WorldData Make(WorldCode code) => Build(code).World;

        public static Made Build(WorldCode code)
        {
            var made = new Made();
            foreach (float _ in Steps(code, made)) { }
            return made;
        }

        /// <summary>
        /// The same, a piece at a time, for a screen that shows progress: each value is the share done,
        /// 0 to 1. <paramref name="into"/> is filled when the last piece is done.
        /// </summary>
        public static IEnumerable<float> Steps(WorldCode code, Made into)
        {
            var plan = new Plan(code);
            yield return .02f;
            plan.Shape();
            yield return .2f;
            plan.Waters();
            yield return .3f;
            for (int i = 0; i < 3; i++)
            {
                plan.Weather(4);
                yield return .35f + i * .05f;
            }
            plan.Gullies();
            yield return .55f;
            plan.River();
            yield return .65f;
            plan.Places();
            yield return .75f;
            plan.Cover();
            yield return .92f;
            plan.Finish(into);
            yield return 1f;
        }
    }
}
