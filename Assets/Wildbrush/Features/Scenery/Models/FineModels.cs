namespace Wildbrush.Scenery
{
    /// <summary>
    /// The PC's finer trees, rocks, ruins and ground plants (tools/models/fine*). Same names, heights and
    /// footprints as today's, so collision, saves and playing together do not know which are drawn.
    /// </summary>
    public static class FineModels
    {
        /// <summary>Set by the PC look (PcLook). Off: today's models (browser, Android, the light picture, -oldlook).</summary>
        public static bool On;

        /// <summary>Their Resources folder. A model that has no finer one is today's.</summary>
        public const string Folder = "ModelsFine";
    }
}
