using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>The measures of a small world, for tests that build one cell by cell.</summary>
    internal static class Classic
    {
        public const int Size = WorldData.SmallSize;
        public const float Half = Size / 2f;
        public const float WalkRadius = Half - WorldData.WalkMargin;
        public static int Cell(int x, int z) => z * Size + x;
    }
}
