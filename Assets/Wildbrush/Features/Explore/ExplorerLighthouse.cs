using Wildbrush.World;

namespace Wildbrush.Explore
{
    /// <summary>The lighthouse's own file: its inside, as a <see cref="Building"/>.</summary>
    internal static class ExplorerLighthouse
    {
        /// <summary>Null while the tower is solid. Return the building once it can be entered.</summary>
        public static Building Of(WorldData world, in Thing house) => null;
    }
}
