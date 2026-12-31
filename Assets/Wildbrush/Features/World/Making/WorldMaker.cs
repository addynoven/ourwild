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
        /// 0 to 1. <paramref name="into"/> is filled when the last piece is done. A piece is small enough to fit
        /// into a frame: the long parts of the making pause in themselves, which changes nothing of what is made.
        /// </summary>
        public static IEnumerable<float> Steps(WorldCode code, Made into)
        {
            var plan = new Plan(code);
            yield return .02f;
            foreach (bool _ in plan.Shape()) yield return .02f;
            yield return .2f;
            foreach (bool _ in plan.Waters()) yield return .2f;
            yield return .3f;
            for (int i = 0; i < 3; i++)
            {
                plan.Weather(4);
                yield return .35f + i * .05f;
            }
            foreach (bool _ in plan.Gullies()) yield return .45f;
            yield return .55f;
            foreach (bool _ in plan.River()) yield return .55f;
            yield return .65f;
            foreach (bool _ in plan.Places()) yield return .65f;
            yield return .75f;
            foreach (bool _ in plan.Cover()) yield return .75f;
            yield return .92f;
            foreach (bool _ in plan.Finish(into)) yield return .92f;
            yield return 1f;
        }
    }
}
