using System;

namespace Wildbrush.Scenery
{
    /// <summary>Which square patches of a world can lie within reach, so that no frame has to ask them all.</summary>
    public static class PatchWindow
    {
        /// <summary>
        /// One axis: the first and last of <paramref name="side"/> patches whose middle may lie within
        /// <paramref name="keep"/> of <paramref name="at"/>. The world's middle is 0.
        /// </summary>
        public static void Of(float at, float keep, float size, float half, int side, out int from, out int to)
        {
            from = Math.Max(0, Math.Min(side - 1, (int)Math.Floor((at - keep + half) / size)));
            to = Math.Max(0, Math.Min(side - 1, (int)Math.Floor((at + keep + half) / size)));
        }
    }
}
