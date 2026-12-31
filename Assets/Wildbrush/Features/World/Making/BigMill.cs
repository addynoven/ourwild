using static Wildbrush.World.Field;

namespace Wildbrush.World
{
    public static partial class BigMaker
    {
        private sealed partial class Plan
        {
            /// <summary>In river land a mill once stood on the bank; it looks at the water it ran on.</summary>
            private void Mill()
            {
                if (kind != LandKind.River) return;
                if (!Spot(13, 120, 220, 80, 420, true, out int x, out int z)
                    && !Spot(13, 90, 320, 60, 600, true, out x, out z)) return;
                int wx = lake[At(x - 16, z)] - lake[At(x + 16, z)], wz = lake[At(x, z - 16)] - lake[At(x, z + 16)];
                Put(PlaceType.Ruin, x, z, wx == 0 && wz == 0 ? DownYaw(x, z) : Yaw(wx, wz), 11, 6);
            }
        }
    }
}
