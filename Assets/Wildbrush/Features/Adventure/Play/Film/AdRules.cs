using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What the scenes of <c>-adfilm</c> may and may not show, as plain sums.</summary>
    public static class AdRules
    {
        public const string Hills = "hills", River = "river-forest", Tower = "lighthouse", Drop = "drop",
            WalkHome = "walk-home", Campfire = "campfire", BoatCarry = "boat-carry", BoatRow = "boat-row",
            Drive = "drive", Chop = "chop", Lanterns = "lanterns";

        /// <summary>Every scene in the order of the film.</summary>
        public static readonly string[] Scenes =
            { Hills, River, Tower, Drop, WalkHome, Campfire, BoatCarry, BoatRow, Drive, Chop, Lanterns };

        public const float Shortest = 4f, Longest = 6f;
        /// <summary>Two people nearer than this, middle to middle, stand in one another.</summary>
        public const float Apart = .7f;

        public static bool Wanted(string only, string scene) => string.IsNullOrEmpty(only) || only == scene;

        public static bool Known(string only) => string.IsNullOrEmpty(only) || Array.IndexOf(Scenes, only) >= 0;

        public static float Seconds(float asked) => Mathf.Clamp(asked, Shortest, Longest);

        /// <summary>A scene is kept when it ran its time, less a frame.</summary>
        public static bool Long(float seconds) => seconds >= Shortest - .05f && seconds <= Longest + .05f;

        /// <summary>Slow out of rest and slow into it.</summary>
        public static float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }

        public static bool Spaced(IReadOnlyList<Vector3> feet)
        {
            for (int i = 0; i < feet.Count; i++)
            for (int j = i + 1; j < feet.Count; j++)
            {
                float x = feet[i].x - feet[j].x, z = feet[i].z - feet[j].z;
                if (x * x + z * z < Apart * Apart) return false;
            }
            return true;
        }

        /// <summary>How far a point lies from the way between two others, seen from above.</summary>
        public static float Off(Vector2 point, Vector2 from, Vector2 to)
        {
            Vector2 way = to - from;
            float length = way.sqrMagnitude;
            float t = length < 1e-6f ? 0f : Mathf.Clamp01(Vector2.Dot(point - from, way) / length);
            return Vector2.Distance(point, from + way * t);
        }

        /// <summary>No trunk stands between the eye and what it should see.</summary>
        public static bool Sees(Vector3 eye, Vector3 at, IReadOnlyList<Vector2> trunks, float radius)
        {
            var from = new Vector2(eye.x, eye.z);
            var to = new Vector2(at.x, at.z);
            foreach (Vector2 trunk in trunks)
                if (Off(trunk, from, to) < radius) return false;
            return true;
        }
    }
}
