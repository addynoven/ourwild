using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Explore;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Nobody stands inside another: who comes into a valley, or is put somewhere (the start, the cabin), with
    /// somebody there already, stands beside. Only who came moves; who was there stays.
    /// </summary>
    internal sealed class Aside
    {
        public const float Near = 1f, Far = 1.3f;
        /// <summary>A step longer than this in one tick was no walking: one was put there.</summary>
        private const float Jump = 3f, Walked = .3f, WaitFor = 8f;

        private Vector3 last, came;
        private float wait = WaitFor;
        private bool first = true;

        /// <param name="seat">Each seat tries another direction first.</param>
        /// <param name="fires">Where fires are: not to be stood in.</param>
        public void Tick(Explorer walker, IReadOnlyList<Friend> friends, int seat, Func<Vector3, bool> fires, float step)
        {
            Vector3 at = walker.Position;
            if (first || (at - last).sqrMagnitude > Jump * Jump)
            {
                came = at;
                wait = WaitFor;
                first = false;
            }
            last = at;
            if (wait <= 0f) return;
            // Who walks, rows or sits has found a place.
            if ((at - came).sqrMagnitude > Walked * Walked || walker.Seated || walker.Rowing > 0)
            {
                wait = 0f;
                return;
            }
            wait -= step;
            bool all = true;
            foreach (Friend friend in friends)
            {
                if (!friend.Here) continue;
                if (!friend.Seen) all = false;
                else if (Close(at, friend))
                {
                    if (Find(walker, seat, friends, fires, out Vector3 there))
                    {
                        walker.Put(there, walker.Yaw, walker.Pitch, false);
                        last = there;
                    }
                    wait = 0f;
                    return;
                }
            }
            // All who are here have said where: there is room.
            if (all) wait = 0f;
        }

        private static bool Close(Vector3 at, Friend friend) =>
            Mathf.Abs(friend.Y - at.y) < 1.5f && new Vector2(friend.X - at.x, friend.Z - at.z).sqrMagnitude < Near * Near;

        /// <summary>A quarter turn for each seat, then by eighths to both sides until there is room.</summary>
        private static bool Find(Explorer walker, int seat, IReadOnlyList<Friend> friends, Func<Vector3, bool> fires, out Vector3 there)
        {
            Vector3 from = walker.Position;
            for (int i = 0; i < 8; i++)
            {
                float way = seat * 90f + (i + 1) / 2 * (i % 2 == 0 ? -45f : 45f);
                if (!walker.Beside(from, way, Far, out there) || fires != null && fires(there)) continue;
                bool taken = false;
                foreach (Friend friend in friends) taken |= friend.Here && friend.Seen && Close(there, friend);
                if (!taken) return true;
            }
            there = from;
            return false;
        }
    }
}
