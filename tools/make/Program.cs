// Writes made worlds and plain pictures of them: land shaded by height, coloured by what covers it.
// Cabin red, lighthouse yellow, start white with a line towards the landmark, boat brown,
// the ring is as far as one can walk. North is up.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using Wildbrush.World;

internal static class Program
{
    private const int N = WorldData.Size;

    private static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "sheets")
        {
            int seeds = args.Length > 2 ? int.Parse(args[2]) : 12;
            foreach (WorldKind kind in (WorldKind[])Enum.GetValues(typeof(WorldKind)))
            {
                const int across = 4;
                int down = (seeds + across - 1) / across;
                var sheet = new byte[across * N * down * N * 3];
                var clock = Stopwatch.StartNew();
                for (int s = 0; s < seeds; s++)
                {
                    Made made = WorldMaker.Build(WorldCode.Of(kind, s * 7919 + 4821));
                    Draw(made, sheet, across * N, s % across * N, s / across * N);
                    Console.WriteLine($"  {made.Code}  {made.Kind}  {string.Join(",", made.Sights.ConvertAll(f => f.Kind.ToString()))}");
                }
                string path = Path.Combine(args[1], $"sheet-{kind.ToString().ToLowerInvariant()}.png");
                Png(path, sheet, across * N, down * N);
                Console.WriteLine($"{path}  ({clock.ElapsedMilliseconds / seeds} ms a world with its picture)");
            }
            return 0;
        }
        if (args.Length == 3 && args[0] == "one")
        {
            if (!WorldCode.TryParse(args[1], out WorldCode code))
            {
                WorldWords.Reading read = WorldWords.Read(args[1]);
                code = read.Code;
                Console.WriteLine("understood: " + string.Join("; ", read.Understood));
                Console.WriteLine("not used: " + string.Join(", ", read.Unused));
            }
            var clock = Stopwatch.StartNew();
            Made made = WorldMaker.Build(code);
            Console.WriteLine($"{made.Code}  {made.Kind}  made in {clock.ElapsedMilliseconds} ms");
            WorldStore.Save(made.World, Path.Combine(args[2], made.Code + ".wild"));
            var picture = new byte[N * N * 3];
            Draw(made, picture, N, 0, 0);
            Png(Path.Combine(args[2], made.Code + ".png"), picture, N, N);
            return 0;
        }
        Console.Error.WriteLine("make.sh sheets <folder> [seeds] | one <code or sentence> <folder>");
        return 1;
    }

    private static void Draw(Made made, byte[] into, int width, int left, int top)
    {
        WorldData world = made.World;
        var height = new float[N * N];
        for (int z = 0; z < N; z++)
        for (int x = 0; x < N; x++)
            height[z * N + x] = world.Height(x + .5f - WorldData.Half, z + .5f - WorldData.Half);

        void Put(int x, int z, float r, float g, float b)
        {
            if (x < 0 || z < 0 || x >= N || z >= N) return;
            int o = ((top + N - 1 - z) * width + left + x) * 3;
            into[o] = (byte)Math.Clamp(r, 0, 255);
            into[o + 1] = (byte)Math.Clamp(g, 0, 255);
            into[o + 2] = (byte)Math.Clamp(b, 0, 255);
        }

        for (int z = 0; z < N; z++)
        for (int x = 0; x < N; x++)
        {
            float wx = x + .5f - WorldData.Half, wz = z + .5f - WorldData.Half, h = height[z * N + x];
            float r = 150, g = 176, b = 100;
            void Mix(float nr, float ng, float nb, float t)
            {
                r += (nr - r) * t;
                g += (ng - g) * t;
                b += (nb - b) * t;
            }
            float high = Math.Clamp((h - 3f) / 28f, 0, 1);
            Mix(205, 190, 160, high);
            float shore = world.Shore(wx, wz);
            if (shore > -7f) Mix(226, 208, 160, Math.Clamp((7f + shore) / 3f, 0, 1));
            Mix(232, 120, 170, world.Sample("meadow", wx, wz) / 255f * .65f);
            Mix(36, 84, 52, world.Sample("forest", wx, wz) / 255f * .9f);
            Mix(120, 118, 122, world.Sample("rocks", wx, wz) / 255f * .8f);
            byte cell = world.GroundCell(wx, wz);
            if (GroundPaint.Kind(cell) == GroundKind.Rock) Mix(135, 128, 125, GroundPaint.Strength(cell) / 63f);
            float cliff = world.CliffAt(wx, wz);
            if (cliff > .3f) Mix(150, 105, 80, cliff < .72f ? 1f : .5f);
            // Light from the north west.
            float dx = height[z * N + Math.Min(N - 1, x + 1)] - height[z * N + Math.Max(0, x - 1)];
            float dz = height[Math.Min(N - 1, z + 1) * N + x] - height[Math.Max(0, z - 1) * N + x];
            float light = Math.Clamp(1f + (dx - dz) * .22f, .6f, 1.35f);
            r *= light;
            g *= light;
            b *= light;
            if (h < WorldData.WaterLevel)
            {
                float deep = Math.Clamp((WorldData.WaterLevel - h) / 2.5f, 0, 1);
                r = 110 - 70 * deep;
                g = 180 - 80 * deep;
                b = 205 - 50 * deep;
            }
            float ring = (float)Math.Sqrt(wx * wx + wz * wz) - WorldData.WalkRadius;
            if (Math.Abs(ring) < .7f) Mix(255, 255, 255, .5f);
            if (ring > 0) Mix(30, 30, 30, .3f);
            if (x == 0 || z == 0 || x == N - 1 || z == N - 1) Mix(255, 255, 255, 1f);
            Put(x, z, r, g, b);
        }

        void Dot(float wx, float wz, int size, float r, float g, float b)
        {
            int x = (int)(wx + WorldData.Half), z = (int)(wz + WorldData.Half);
            for (int j = -size - 1; j <= size + 1; j++)
            for (int i = -size - 1; i <= size + 1; i++)
            {
                bool rim = Math.Abs(i) > size || Math.Abs(j) > size;
                Put(x + i, z + j, rim ? 20 : r, rim ? 20 : g, rim ? 20 : b);
            }
        }

        for (int s = 4; s < 26; s++)
        {
            float dx = made.LandmarkX - made.StartX, dz = made.LandmarkZ - made.StartZ, far = (float)Math.Sqrt(dx * dx + dz * dz) + .01f;
            Put((int)(made.StartX + dx / far * s + WorldData.Half), (int)(made.StartZ + dz / far * s + WorldData.Half), 255, 255, 255);
        }
        foreach (Thing t in world.Things)
            if (t.Kind == ThingKind.Lighthouse) Dot(t.X, t.Z, 3, 255, 220, 60);
            else if (t.Kind == ThingKind.Boat) Dot(t.X, t.Z, 1, 120, 70, 30);
            else if (t.Kind == ThingKind.Boulder) Dot(t.X, t.Z, 0, 90, 90, 95);
        // A purple ring marks what is there to be found.
        foreach (Sight f in made.Sights)
            for (int a = 0; a < 64; a++)
            for (int r = 9; r <= 10; r++)
                Put((int)(f.X + WorldData.Half + Math.Sin(a * Math.PI / 32) * r), (int)(f.Z + WorldData.Half + Math.Cos(a * Math.PI / 32) * r), 150, 40, 200);
        foreach (Cabin c in world.Cabins) Dot(c.X, c.Z, 3, 220, 50, 40);
        Dot(made.StartX, made.StartZ, 1, 255, 255, 255);
        if (!made.Lighthouse) Dot(made.LandmarkX, made.LandmarkZ, 1, 255, 220, 60);
    }

    private static void Png(string path, byte[] rgb, int width, int height)
    {
        var raw = new MemoryStream();
        using (var zip = new ZLibStream(raw, CompressionLevel.Optimal, true))
            for (int y = 0; y < height; y++)
            {
                zip.WriteByte(0);
                zip.Write(rgb, y * width * 3, width * 3);
            }
        using var file = File.Create(path);
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });

        void Chunk(string name, byte[] data)
        {
            var all = new byte[4 + data.Length];
            for (int i = 0; i < 4; i++) all[i] = (byte)name[i];
            data.CopyTo(all, 4);
            uint crc = 0xffffffff;
            foreach (byte b in all)
            {
                crc ^= b;
                for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xedb88320 ^ (crc >> 1) : crc >> 1;
            }
            file.Write(Big((uint)data.Length));
            file.Write(all);
            file.Write(Big(crc ^ 0xffffffff));
        }

        static byte[] Big(uint v) => new[] { (byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v };
        var head = new byte[13];
        Big((uint)width).CopyTo(head, 0);
        Big((uint)height).CopyTo(head, 4);
        head[8] = 8;
        head[9] = 2;
        Chunk("IHDR", head);
        Chunk("IDAT", raw.ToArray());
        Chunk("IEND", new byte[0]);
    }
}
