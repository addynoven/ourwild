namespace Wildbrush.Explore
{
    /// <summary>What a player can do. All up to the sketchbook belongs in a story; the rest is the painter's.</summary>
    public enum Power
    {
        Walk, Jump, Use, ReadMap, NamePlaces, Photo, Sound, Sketchbook,
        Fly, HighJump, MapTravel, Time, Season, Undo, Paint, ReplaceWorld, NewSeed, ShareWorld, KeepWorld
    }

    /// <summary>The one question, "is this allowed here?", and what the line at the foot names by its answer.</summary>
    public static class Powers
    {
        /// <param name="story">In an adventure, where one has no painter's powers.</param>
        public static bool Allowed(Power power, bool story) => !story || power <= Power.Sketchbook;

        /// <summary>The help line on foot; the last four are what this platform and visit add.</summary>
        public static string WalkingHelp(bool story, string visit, string map, string mute, string photo)
        {
            bool May(Power power) => Allowed(power, story);
            return "WASD move, Shift run  ·  Space jump" + (May(Power.HighJump) ? ", Shift+Space high" : "")
                + (May(Power.Fly) ? "  ·  Space again or F flies (Space up, C down)" : "") + "  ·  E uses  ·  "
                + (May(Power.Paint) ? visit ?? "Tab paints  ·  " : "")
                + (May(Power.Time) ? "T time (hold stops)  ·  " : "") + (May(Power.Season) ? "O season  ·  " : "")
                + map + mute + " mute, - = volume" + photo + "  ·  H hide";
        }
    }
}
