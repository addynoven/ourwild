using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Explore;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Dead trees and boulders as the walker feels them: one goes round them, or jumps onto a low trunk.</summary>
    internal sealed class GatherSolids : Building
    {
        private const float StepUp = .32f, Beside = .5f;
        /// <summary>Those near the walker, filled a few times a second.</summary>
        public readonly List<Lying> Near = new List<Lying>();
        private float yaw;

        public override float Yaw => yaw;
        public override bool Indoors(Vector3 feet) => false;

        private static float Top(Lying one) => one.At.y + (Low(one) ? Mathf.Min(one.High * .85f, .85f * one.Scale * one.Size) : one.High * .85f);
        private static bool Low(Lying one) => one.Half > 0f;

        /// <summary>True beside one of them: the walker then slides along it.</summary>
        public override bool Covers(Vector3 at)
        {
            foreach (Lying one in Near)
            {
                if (one.Away(at.x, at.z) > Beside) continue;
                yaw = one.Half > 0f ? one.Yaw : Mathf.Atan2(at.x - one.At.x, at.z - one.At.z) * Mathf.Rad2Deg;
                return true;
            }
            return false;
        }

        public override bool Blocked(Vector3 feet, float girth, bool leaving)
        {
            foreach (Lying one in Near)
                if (feet.y > one.At.y - 3f && feet.y < Top(one) - StepUp && one.Away(feet.x, feet.z) < girth)
                    return true;
            return false;
        }

        public override float Support(float x, float z, float height)
        {
            float best = float.NegativeInfinity;
            foreach (Lying one in Near)
                if (Low(one) && height >= Top(one) - StepUp && one.Away(x, z) < 0f)
                    best = Mathf.Max(best, Top(one));
            return best;
        }
    }
}
