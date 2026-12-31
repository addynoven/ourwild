using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class BigMaker
    {
        private sealed partial class Plan
        {
            /// <summary>In river land a mill once stood on the bank; one comes upon it with the water it ran on behind.</summary>
            private void Mill()
            {
                if (kind != LandKind.River) return;
                if (!Spot(13, 170, 270, 80, 420, true, out int x, out int z)
                    && !Spot(13, 120, 340, 60, 600, true, out x, out z)) return;
                // The yaw is the way in, as for every ruin (Turn has the last word).
                Put(PlaceType.Ruin, x, z, (ToWater(x, z) + 180) % 360, 11, 6);
            }

            /// <summary>Degrees towards the nearest water, looked for in sixteen ways; downhill when there is none near.</summary>
            private int ToWater(int x, int z)
            {
                for (int far = 4; far <= 48; far += 2)
                for (int turn = 0; turn < 16; turn++)
                {
                    Way(turn, out int wx, out int wz);
                    if (lake[At(x + wx * far / 1024, z + wz * far / 1024)] < 0) return Yaw(wx, wz);
                }
                return DownYaw(x, z);
            }
        }
    }
}
