namespace WorldCreator.Core
{
    /// <summary>Every tunable number of the town rules. World units: 1 cell = 1 x 1 x 1.</summary>
    public static class Config
    {
        // Clay grid: cells of size 1. The grid is centred on the world origin in x/z.
        public const int Nx = 160, Ny = 64, Nz = 160;
        public const int OriginX = -80, OriginY = -20, OriginZ = -80;

        // Brush.
        public const float BrushRadius = 2.6f;
        public const float BrushDepthHalf = 2.2f;
        public const float BrushSmooth = 0.7f;

        // Lots.
        public const int TileX = 12, TileY = 6, TileZ = 12;
        public const int MaxBoxesPerLot = 4;
    }
}
