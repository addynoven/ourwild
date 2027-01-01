namespace Wildbrush.Scenery
{
    /// <summary>
    /// The PC's finer trees, rocks, ruins and ground plants (tools/models/fine*). Same names, heights and
    /// footprints as today's, so collision, saves and playing together do not know which are drawn.
    /// </summary>
    public static class FineModels
    {
        /// <summary>On with the PC look (<see cref="PcLook"/>). Off: today's models (browser, Android, the light picture, -oldlook).</summary>
        public static bool On
        {
            get => said ?? PcLook.On;
            set => said = value;
        }

        private static bool? said;

        /// <summary>Their Resources folder. A model that has no finer one is today's.</summary>
        public const string Folder = "ModelsFine";
    }
}
