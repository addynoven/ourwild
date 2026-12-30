using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    public sealed partial class Explorer
    {
        /// <summary>
        /// How far the walker could go straight ahead before a wall or a trunk, in metres, at most
        /// <paramref name="far"/>. For the hands, which draw back from a wall; ask a few times a second.
        /// </summary>
        public float Ahead(float far)
        {
            const float part = .15f;
            Vector3 ahead = Quaternion.Euler(0f, Yaw, 0f) * Vector3.forward;
            for (float d = part; d < far; d += part)
            {
                Vector3 there = feet + ahead * d;
                if (InCabin(there, false)) return d - part;
                // The trunks round here are known already; asking for others would be slow.
                foreach (Plant tree in trunks)
                {
                    if (feet.y > tree.Y + tree.Height) continue;
                    float keep = BodyRadius + .1f + tree.Height * .012f, x = there.x - tree.X, z = there.z - tree.Z;
                    if (x * x + z * z < keep * keep) return d - part;
                }
            }
            return far;
        }
    }
}
