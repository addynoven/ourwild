using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    /// <summary>
    /// Winter: lakes and rivers carry a walker and the boats lie frozen in them. The ice never breaks. The sea
    /// stays open; how all of it looks is SeasonIce (Scenery/Resources/Season.hlsl).
    /// </summary>
    public sealed partial class Explorer
    {
        /// <summary>Where feet stand on the ice: a hand over the sheet of water.</summary>
        public const float IceTop = WorldData.WaterLevel + .09f;
        /// <summary>This near the sea's shore the water is the sea's, as the shader has it.</summary>
        private const float SeaWater = -2.2f;

        public static bool IceAt(WorldData world, float x, float z) =>
            world.Season == Season.Winter && world.Shore(x, z) < SeaWater && world.Height(x, z) < WorldData.WaterLevel;

        /// <summary>Standing on the ice.</summary>
        public bool OnIce => grounded && Rowing == 0 && IceAt(world, feet.x, feet.z) && Mathf.Abs(feet.y - IceTop) < .02f;

        /// <summary>A boat in the ice close enough to get into, as its number plus one; 0 if there is none.</summary>
        public int FrozenBoatNear()
        {
            if (Rowing > 0 || pilot.Flying || world.Season != Season.Winter) return 0;
            for (int i = 0; i < world.Things.Count; i++)
            {
                Thing t = world.Things[i];
                if (t.Kind == ThingKind.Boat && (t.X - feet.x) * (t.X - feet.x) + (t.Z - feet.z) * (t.Z - feet.z) < BoardReach * BoardReach
                    && IceAt(world, t.X, t.Z)) return i + 1;
            }
            return 0;
        }
    }
}
