namespace Wildbrush.Land
{
    /// <summary>Is a piece of work half done still for the place it was begun for?</summary>
    public static class RockKept
    {
        /// <summary>No, too, when the world that took its place is a smaller one and has no such place.</summary>
        public static bool Same<T>(T[] all, int at, T held) where T : class => at >= 0 && at < all.Length && all[at] == held;
    }
}
