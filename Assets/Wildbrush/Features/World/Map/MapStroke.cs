using System;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>What the map's pencil draws. The first nine follow the number keys.</summary>
    public enum MapTool
    {
        Woods,
        Meadow,
        Lake,
        River,
        Hill,
        Mountain,
        Sea,
        Sand,
        Rock,
        /// <summary>The eraser: open ground again, and what was placed there goes.</summary>
        Open,
        Cabin,
        Lighthouse,
        Pier,
        Boat,
        /// <summary>Nothing in hand: move things, click names, go somewhere.</summary>
        Hand
    }

    /// <summary>
    /// Drawing on the map changes the world itself, through the world's one brush. A map stroke says what
    /// should be there; the detail comes from the same code that paints in 3D. One stroke is one step of undo.
    /// </summary>
    public sealed class MapStroke
    {
        private const float RiverSeeks = 70f, MountainHeight = 30f;

        private readonly Painting brush;
        private MapTool tool;
        private float radius, lastX, lastZ, wayX, wayZ;
        private Func<int, int, bool> wet;

        public MapStroke(Painting brush) => this.brush = brush;

        public bool Drawing { get; private set; }

        private WorldData World => brush.World;

        /// <summary>How wide the pencil of each tool is, in metres from its middle.</summary>
        public static float Radius(MapTool tool)
        {
            switch (tool)
            {
                case MapTool.Woods: return 14f;
                case MapTool.Meadow: return 11f;
                case MapTool.Lake: return 13f;
                case MapTool.River: return 5f;
                case MapTool.Hill: return 18f;
                case MapTool.Mountain: return 28f;
                case MapTool.Sea: return 22f;
                case MapTool.Sand: return 9f;
                case MapTool.Rock: return 10f;
                case MapTool.Open: return 12f;
                default: return 3f;
            }
        }

        public static bool Paints(MapTool tool) => tool < MapTool.Cabin;

        private static Tool With(MapTool tool)
        {
            switch (tool)
            {
                case MapTool.Woods: return Tool.Forest;
                case MapTool.Meadow: return Tool.Meadow;
                case MapTool.Lake:
                case MapTool.River: return Tool.Water;
                case MapTool.Hill:
                case MapTool.Mountain: return Tool.Hills;
                case MapTool.Sea: return Tool.Sea;
                case MapTool.Sand: return Tool.Sand;
                case MapTool.Rock: return Tool.BareRock;
                default: return Tool.Erase;
            }
        }

        public Area Begin(MapTool with, float x, float z)
        {
            End();
            if (!Paints(with)) return new Area();
            tool = with;
            radius = Radius(with);
            Drawing = true;
            lastX = x;
            lastZ = z;
            wayX = wayZ = 0f;
            if (with == MapTool.River) wet = WaterNow();
            World.Coast.Lazy = true;
            Area area = brush.Begin(With(with), radius, x, z);
            area.Add(Say(x, z));
            return area;
        }

        public Area Extend(float x, float z)
        {
            var area = new Area();
            if (!Drawing) return area;
            float dx = x - lastX, dz = z - lastZ, length = (float)Math.Sqrt(dx * dx + dz * dz);
            float spacing = radius * .35f;
            if (length < spacing) return area;
            area.Add(brush.Extend(x, z));
            for (int i = 1; i * spacing <= length; i++)
                area.Add(Say(lastX + dx * i * spacing / length, lastZ + dz * i * spacing / length));
            int steps = (int)(length / spacing);
            wayX = wayX * .5f + dx / length;
            wayZ = wayZ * .5f + dz / length;
            lastX += dx * steps * spacing / length;
            lastZ += dz * steps * spacing / length;
            return area;
        }

        public Area End()
        {
            var area = new Area();
            if (!Drawing) return area;
            if (tool == MapTool.River) area.Add(RunToWater());
            Drawing = false;
            wet = null;
            brush.End();
            return area;
        }

        /// <summary>What the tool says beyond its brush, at one dab: all into the same step of undo.</summary>
        private Area Say(float x, float z)
        {
            var area = new Area();
            if (tool == MapTool.Lake || tool == MapTool.River) return area;
            float reach = radius * (tool == MapTool.Mountain ? 1.15f : 1f);
            int x0 = Math.Max(0, (int)Math.Floor(x - reach + World.Half)), x1 = Math.Min(World.Size - 1, (int)Math.Ceiling(x + reach + World.Half));
            int z0 = Math.Max(0, (int)Math.Floor(z - reach + World.Half)), z1 = Math.Min(World.Size - 1, (int)Math.Ceiling(z + reach + World.Half));
            bool land = tool == MapTool.Woods || tool == MapTool.Meadow || tool == MapTool.Sand || tool == MapTool.Rock
                || tool == MapTool.Hill || tool == MapTool.Mountain;
            for (int cz = z0; cz <= z1; cz++)
            for (int cx = x0; cx <= x1; cx++)
            {
                float wx = cx + .5f - World.Half, wz = cz + .5f - World.Half;
                float d = (float)Math.Sqrt((wx - x) * (wx - x) + (wz - z) * (wz - z)) / reach;
                if (d >= 1f) continue;
                float soft = 1f - Noise.Smooth(.45f, 1f, d);
                // Land is land: draw it into a lake or the sea and the water gives way.
                if (land)
                {
                    Lower(Painting.Map(Layer.Water), cx, cz, (int)(soft * 255f));
                    Lower(Painting.Map(Layer.Sea), cx, cz, (int)(soft * 255f));
                }
                if (tool == MapTool.Meadow || tool == MapTool.Sand || tool == MapTool.Rock) Fell(cx, cz, soft);
                if (tool == MapTool.Woods || tool == MapTool.Meadow)
                {
                    int ground = Painting.Map(Layer.Ground);
                    var paint = (byte)brush.Get(ground, cx, cz);
                    if (paint != 0 && soft > .4f) brush.Put(ground, cx, cz, 0);
                }
                if (tool == MapTool.Mountain) Raise(cx, cz, wx, wz, d);
                if (tool == MapTool.Open)
                {
                    int was = brush.Get(Painting.LandMap, cx, cz);
                    if (was != 0) brush.Put(Painting.LandMap, cx, cz, (int)(was * (1f - soft * .75f)));
                }
            }
            return Area.Around(x, z, reach + 1f);
        }

        private void Lower(int map, int x, int z, int by)
        {
            int v = brush.Get(map, x, z);
            if (v > 0 && by > 0) brush.Put(map, x, z, v - by);
        }

        /// <summary>Thin the woods brushes here.</summary>
        private void Fell(int x, int z, float soft)
        {
            for (int i = 0; i < World.Painted.Count; i++)
                if (World.Painted[i].Recipe != null && World.Painted[i].Recipe.Woods)
                    Lower(Painting.FirstPainted + i, x, z, (int)(soft * 255f));
        }

        /// <summary>A mountain: steeper than a hill, with ridges running down it and rock near the top.</summary>
        private void Raise(int cx, int cz, float x, float z, float d)
        {
            // Sharp crests where the noise crosses its middle.
            float ridge = 1f - Math.Abs(Noise.Value(x * .075f + 11f, z * .075f) * 2f - 1f);
            float fine = 1f - Math.Abs(Noise.Value(x * .19f, z * .19f + 5f) * 2f - 1f);
            float shape = (float)Math.Pow(1f - d, 1.45);
            float high = MountainHeight * shape * (.62f + .46f * ridge * ridge + .14f * fine);
            int land = Math.Min(WorldData.HillsTop, (int)(high * 4f + .5f)) * 4;
            if (land > brush.Get(Painting.LandMap, cx, cz)) brush.Put(Painting.LandMap, cx, cz, land);
            if (high > MountainHeight * .38f && ridge > .55f - (high / MountainHeight - .38f))
            {
                int ground = Painting.Map(Layer.Ground);
                byte rock = GroundPaint.Pack(GroundKind.Rock, (int)(GroundPaint.Strongest * Math.Min(1f, .55f + high / MountainHeight)));
                if (GroundPaint.Strength(rock) > GroundPaint.Strength((byte)brush.Get(ground, cx, cz))) brush.Put(ground, cx, cz, rock);
                Fell(cx, cz, 1f);
            }
        }

        /// <summary>Where there is water now, asked about later. A huge world keeps what was changed and reads the
        /// rest from its plan: no square of the whole world.</summary>
        private Func<int, int, bool> WaterNow()
        {
            if (World.Huge)
            {
                WorldData before = World.Beside().Afar();
                return (x, z) => before.MapCell(Layer.Water, x, z) >= 128 || before.MapCell(Layer.Sea, x, z) >= 128;
            }
            var cells = new bool[World.Size * World.Size];
            byte[] water = World.Maps[(int)Layer.Water], sea = World.Maps[(int)Layer.Sea];
            for (int i = 0; i < cells.Length; i++) cells[i] = water[i] >= 128 || sea[i] >= 128;
            int size = World.Size;
            return (x, z) => cells[z * size + x];
        }

        /// <summary>A river flows on from where the line stops to the nearest water that was there before.</summary>
        private Area RunToWater()
        {
            var area = new Area();
            int cx = (int)Math.Floor(lastX + World.Half), cz = (int)Math.Floor(lastZ + World.Half), reach = (int)RiverSeeks;
            float best = float.MaxValue, toX = 0f, toZ = 0f;
            for (int z = Math.Max(0, cz - reach); z <= Math.Min(World.Size - 1, cz + reach); z++)
            for (int x = Math.Max(0, cx - reach); x <= Math.Min(World.Size - 1, cx + reach); x++)
            {
                if (!wet(x, z)) continue;
                float dx = x - cx, dz = z - cz, far = (float)Math.Sqrt(dx * dx + dz * dz);
                if (far > reach) continue;
                // Water ahead is preferred to water the river has come past.
                float ahead = far > 0f ? (dx * wayX + dz * wayZ) / far / Math.Max(1f, (float)Math.Sqrt(wayX * wayX + wayZ * wayZ)) : 1f;
                float score = far * (1.6f - .6f * ahead);
                if (score >= best) continue;
                best = score;
                toX = x + .5f - World.Half;
                toZ = z + .5f - World.Half;
            }
            if (best == float.MaxValue) return area;
            float fromX = lastX, fromZ = lastZ, ex = toX - fromX, ez = toZ - fromZ, length = (float)Math.Sqrt(ex * ex + ez * ez);
            if (length < radius) return area;
            for (float s = 3f; s < length + 3f; s += 3f)
            {
                float t = Math.Min(1f, s / length), wander = (float)Math.Sin(t * Math.PI) * (float)Math.Sin(t * length * .13f) * Math.Min(6f, length * .12f);
                area.Add(Extend(fromX + ex * t - ez / length * wander, fromZ + ez * t + ex / length * wander));
            }
            return area;
        }
    }
}
