namespace WorldCreator.Town
{
    /// <summary>The colour palette of a town: few strong colours, warm against teal.</summary>
    public sealed class Look
    {
        public int[] Walls, Trims, Roofs, Accents, Leaves, Rock;
        public int Window, WindowLit, Wood, Lamp, Moss;

        public static readonly Look Ember = new Look
        {
            Walls = new[] { 0xf2d9b4, 0xe8a86a, 0xf4e3c1, 0xd9785a, 0xeec089 },
            Trims = new[] { 0xfff0d6, 0xf6dfba },
            Roofs = new[] { 0xb23a2a, 0x8c2f36, 0x2f5e66, 0xc8552d },
            Accents = new[] { 0x2e6f75, 0xc4442f, 0xe39a2d, 0x3d5a80 },
            Leaves = new[] { 0x2f5d4a, 0x3f6f4c, 0xd2742a, 0xb9962f },
            Rock = new[] { 0x6d5566, 0x5b4a62, 0x7d5f62 },
            Window = 0x2b3a57,
            WindowLit = 0xffc766,
            Wood = 0x6e4331,
            Lamp = 0xff9a45,
            Moss = 0x6b7b3f
        };
    }
}
