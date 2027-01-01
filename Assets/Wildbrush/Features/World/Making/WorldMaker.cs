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
            float at = .02f;
            yield return at;
            // How many pieces a part has is not known before: each comes closer to the part's end, never to it,
            // so that the bar goes on with every one.
            float Nearer(float until) => at += (until - at) * .01f;
            foreach (bool _ in plan.Shape()) yield return Nearer(.2f);
            yield return at = .2f;
            foreach (bool _ in plan.Waters()) yield return Nearer(.3f);
            yield return at = .3f;
            for (int i = 0; i < 3; i++)
            {
                plan.Weather(4);
                yield return at = .35f + i * .05f;
            }
            foreach (bool _ in plan.Gullies()) yield return Nearer(.55f);
            yield return at = .55f;
            foreach (bool _ in plan.River()) yield return Nearer(.65f);
            yield return at = .65f;
            foreach (bool _ in plan.Places()) yield return Nearer(.75f);
            yield return at = .75f;
            foreach (bool _ in plan.Cover()) yield return Nearer(.92f);
            yield return at = .92f;
            foreach (bool _ in plan.Finish(into)) yield return Nearer(1f);
            yield return 1f;
        }
    }
}
