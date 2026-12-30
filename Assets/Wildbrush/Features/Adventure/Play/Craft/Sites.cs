using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Where the fire and the two small beds beside the cabin go. Numbers only: the cabin's middle, its turn in
    /// degrees (0: the front looks to +z) and the height of the land.
    /// </summary>
    public static class Sites
    {
        /// <summary>The door, in the cabin's own metres: the middle of the front wall.</summary>
        public const float DoorZ = 3f, FromDoor = 9f;
        private static readonly float[] Turns = { 65f, -65f, 75f, -75f, 55f, -55f, 85f, -85f };

        public static void Out(float cabinX, float cabinZ, float yaw, float x, float z, out float worldX, out float worldZ)
        {
            double a = yaw * Math.PI / 180.0, c = Math.Cos(a), s = Math.Sin(a);
            worldX = (float)(cabinX + x * c + z * s);
            worldZ = (float)(cabinZ - x * s + z * c);
        }

        /// <summary>How uneven the land is round a point, plus much for water.</summary>
        public static float Rough(Func<float, float, float> height, float water, float x, float z)
        {
            float middle = height(x, z), low = middle, high = middle;
            for (int i = 0; i < 4; i++)
            {
                float h = height(x + (i == 0 ? 1.2f : i == 1 ? -1.2f : 0f), z + (i == 2 ? 1.2f : i == 3 ? -1.2f : 0f));
                low = Math.Min(low, h);
                high = Math.Max(high, h);
            }
            return high - low + (low < water + .25f ? 100f : 0f);
        }

        /// <summary>The flattest dry spot about nine metres from the door, clear of the deck and the pier; in the cabin's metres.</summary>
        public static void Fire(Func<float, float, float> height, float water, float cabinX, float cabinZ, float yaw, out float localX, out float localZ)
        {
            float best = float.MaxValue;
            localX = 8f;
            localZ = 7f;
            foreach (float turn in Turns)
            {
                double a = turn * Math.PI / 180.0;
                float x = (float)(Math.Sin(a) * FromDoor), z = DoorZ + (float)(Math.Cos(a) * FromDoor);
                Out(cabinX, cabinZ, yaw, x, z, out float wx, out float wz);
                float rough = Rough(height, water, wx, wz);
                // An earlier choice stays unless a later one is clearly better.
                if (rough >= best - .05f) continue;
                best = rough;
                localX = x;
                localZ = z;
            }
        }
    }
}
