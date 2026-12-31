using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    public sealed partial class Explorer
    {
        /// <summary>
        /// A place to stand <paramref name="far"/> metres from <paramref name="from"/> that way (degrees, as
        /// <see cref="Yaw"/>): reached over ground at about the same height, through no wall, not in water, a trunk,
        /// a boulder or a tower.
        /// </summary>
        public bool Beside(Vector3 from, float way, float far, out Vector3 there)
        {
            var ahead = new Vector3(Mathf.Sin(way * Mathf.Deg2Rad), 0f, Mathf.Cos(way * Mathf.Deg2Rad));
            there = from;
            // In short steps, so that no wall is stepped over.
            const int Steps = 6;
            for (int i = 1; i <= Steps; i++)
            {
                Vector3 p = from + ahead * (far * i / Steps);
                float y = Ground(p.x, p.z, there.y + .3f);
                there = new Vector3(p.x, y, p.z);
                if (Mathf.Abs(y - from.y) > .5f || y < WorldData.WaterLevel - .05f) return false;
                if (new Vector2(p.x, p.z).magnitude > world.WalkRadius || InTower(p.x, p.z, BodyRadius) || InCabin(there, false)) return false;
                if ((Trunks(there) - there).sqrMagnitude > 1e-6f) return false;
                if (Boulders != null && (Boulders(there, BodyRadius) - there).sqrMagnitude > 1e-6f) return false;
            }
            return true;
        }
    }
}
