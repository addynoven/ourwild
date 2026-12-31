using System.Diagnostics;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    public sealed partial class WorldView
    {
        /// <summary>Lawns laid by the last tick: while there are any, more may be wanting.</summary>
        private int lastLawned;

        /// <summary>Patches and cliffs still to be made, for a bar.</summary>
        public int Left
        {
            get
            {
                int left = dirty.Count + craggy.Count;
                if (streaming != null)
                    foreach (int block in streaming.Open)
                    for (int n = 0; n < Streaming.PatchesInBlock; n++)
                    {
                        Patch patch = patches[streaming.PatchOf(block, n)];
                        if (patch == null || !patch.Built) left++;
                    }
                return left;
            }
        }

        /// <summary>
        /// What <see cref="Finish"/> does in one go, a slice at a time: builds round <paramref name="focus"/> for
        /// about this long. True when all stands.
        /// </summary>
        public bool Settle(Vector3 focus, Camera camera, double milliseconds)
        {
            var clock = Stopwatch.StartNew();
            // A new place to stand is no jump: that would build everything at once.
            if (world.Big) lastFocus = focus;
            bool more;
            do
            {
                Tick(focus, camera, true, 1);
                more = world.Big && Step();
                more |= dirty.Count > 0 || craggy.Count > 0 || rockWork.Busy || lastLawned > 0;
            } while (more && clock.Elapsed.TotalMilliseconds < milliseconds);
            return !more;
        }
    }
}
