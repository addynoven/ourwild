using System;
using System.Collections.Generic;
using Wildbrush.Core;

namespace Wildbrush.World
{
    /// <summary>The maps every world has. What brushes grow is in <see cref="WorldData.Painted"/>.</summary>
    public enum Layer
    {
        Water,
        Sea,
        Cliff,
        /// <summary>Painted ground, see <see cref="GroundPaint"/>.</summary>
        Ground
    }

    public enum GroundKind
    {
        Auto,
        Sand,
        Grass,
        Rock
    }

    /// <summary>One cell of painted ground: what, and how strongly, in one byte. 0 is untouched.</summary>
    public static class GroundPaint
    {
        public const int Strongest = 63;

        public static byte Pack(GroundKind kind, int strength)
        {
            strength = Math.Max(0, Math.Min(Strongest, strength));
            return kind == GroundKind.Auto || strength == 0 ? (byte)0 : (byte)(((int)kind << 6) | strength);
        }

        public static GroundKind Kind(byte cell) => (GroundKind)(cell >> 6);
        public static int Strength(byte cell) => cell & Strongest;
    }

    /// <summary>The time of year. Summer is the look worlds always had.</summary>
    public enum Season
    {
        Summer,
        Autumn,
        Winter,
        Spring
    }

    /// <summary>What a name on the map belongs to. Saved as a number: add only at the end.</summary>
    public enum PlaceKind
    {
        Land,
        Sea,
        Lake,
        River,
        Hill,
        Cliff,
        Wood,
        Meadow,
        Beach,
        Cabin,
        Lighthouse,
        Pier,
        // The map's further kinds. Land is the name of the whole world.
        Pond,
        Bay,
        Island,
        Cape
    }

    public struct PlaceName
    {
        public PlaceKind Kind;
        public float X, Z;
        public string Text;
        /// <summary>Typed by the player.</summary>
        public bool Own;
    }

    public struct Cabin
    {
        public float X, Z, Yaw; // yaw in degrees
    }

    /// <summary>Where and how the walker was when they last went back to painting.</summary>
    public struct Departure
    {
        public float X, Y, Z, Yaw, Pitch;
        public bool Flying;
        /// <summary>One more than the number of the thing one sat rowing in; 0 on foot.</summary>
        public int Boat;
    }

    /// <summary>
    /// The painted world: a grid of one metre cells, a list of cabins and a seed. No Unity types, so
    /// it can be tested and saved.
    /// </summary>
    public sealed class WorldData : ILand
    {
        /// <summary>The two sizes a world comes in, in one metre cells each way.</summary>
        public const int SmallSize = 384, BigSize = 1536;
        /// <summary>Kept in chunks (<see cref="Chunks"/>), not in the arrays. A huge world is big in all else.</summary>
        public const int HugeSize = 4096;
        /// <summary>The chunks of a huge world; null for the other sizes, whose <see cref="Land"/> and <see cref="Maps"/> are whole.</summary>
        public ChunkMap Chunks { get; private set; }
        public bool Huge => Chunks != null;
        /// <summary>A huge world as it is seen from afar: cells come from the plan and nothing is laid.</summary>
        private bool afar;
        /// <summary>Between the walking ground and the edge of the grid, in metres.</summary>
        public const float WalkMargin = 27f;
        /// <summary>Cells each way.</summary>
        public int Size { get; private set; }
        /// <summary>The grid runs from -Half to +Half.</summary>
        public float Half { get; private set; }
        /// <summary>165 m in a small world, about two minutes on foot across; 741 m in a big one.</summary>
        public float WalkRadius { get; private set; }
        public bool Big => Size > SmallSize;
        public const float WaterLevel = -.78f, Bed = -1.7f;
        public const int Layers = 4;
        public const float CliffHeight = 6f;
        public const int MostPainted = 16;
        public const int MostNames = 64, LongestName = 32, LongestMadeFrom = 80;
        public const int PlaceKinds = (int)PlaceKind.Cape + 1;
        /// <summary><see cref="Seen"/> has <see cref="SeenSize"/> squares each way, each this many metres.</summary>
        public const int SeenCell = 8;
        public int SeenSize => Size / SeenCell;

        /// <summary>Land raised or lowered, in sixteenths of a metre. The hills brush stops at
        /// <see cref="HillsTop"/>; the other brushes may go as far down as up.</summary>
        public short[] Land { get; private set; }
        public const float LandStep = 1f / 16f;
        public const int HillsTop = 255 * 4;
        /// <summary>Water, sea and cliff 0 to 255; ground as <see cref="GroundPaint"/> packs it.</summary>
        public byte[][] Maps { get; } = new byte[Layers][];
        /// <summary>Where the brushes that grow things were, in the order they were first used.</summary>
        public readonly List<PaintLayer> Painted = new List<PaintLayer>();
        public readonly List<Cabin> Cabins = new List<Cabin>();
        public readonly List<Thing> Things = new List<Thing>();
        /// <summary>How far each spot is from the sea's shore.</summary>
        public readonly Coast Coast;
        public int Seed;
        /// <summary>Not part of the painting: undo leaves it alone and <see cref="SameAs"/> ignores it.</summary>
        public Departure? Left;
        /// <summary>Trees cut down, by <see cref="Plant.Id"/>: the game that fells them keeps them, not the world's file.</summary>
        public readonly HashSet<long> Felled = new HashSet<long>();
        /// <summary>Counts the changes of <see cref="Felled"/>, and where the last one was: what keeps trees looks again.</summary>
        public int FelledTurn;
        /// <summary>Where something lies flat on the ground that grass must not hide: the adventure's paw prints.</summary>
        public readonly System.Collections.Generic.List<(float X, float Z)> Trodden = new System.Collections.Generic.List<(float, float)>();
        public Area FelledArea;
        /// <summary>The time of day, 0 to 24, and whether the clock stands.</summary>
        public float Hour = DayClock.Start;
        public bool Stopped;
        public Season Season;
        public readonly List<PlaceName> Names = new List<PlaceName>();
        /// <summary>The places a map maker has put down (Spots.cs). Only a big world keeps them.</summary>
        public readonly List<MapPlace> Spots = new List<MapPlace>();
        /// <summary>What a kind of game keeps in the world file, by name. Only a big world keeps them, and
        /// names this game does not know stay as they are.</summary>
        public readonly SortedDictionary<string, byte[]> Blocks = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        public const int MostBlocks = 64, LongestBlockName = 32, LargestBlock = 1 << 20;

        /// <summary>The block that names the world's look (Scenery/WorldLooks.cs). None: Classic, as every old world.</summary>
        public const string LookBlock = "look";

        public string Look
        {
            get => Blocks.TryGetValue(LookBlock, out byte[] name) ? System.Text.Encoding.UTF8.GetString(name) : "";
            set
            {
                if (string.IsNullOrEmpty(value)) Blocks.Remove(LookBlock);
                else Blocks[LookBlock] = System.Text.Encoding.UTF8.GetBytes(value);
            }
        }

        /// <summary>Every block goes but the look, which is the land's own.</summary>
        public void ForgetBlocks()
        {
            string look = Look;
            Blocks.Clear();
            Look = look;
        }
        /// <summary>The generator's code this world was made from; empty when it was not.</summary>
        public string MadeFrom = "";
        /// <summary>Ends <see cref="MadeFrom"/> once somebody has drawn in a made world; it needs no room of its own in the file.</summary>
        public const char DrawnMark = '*';
        /// <summary>The generator's code alone.</summary>
        public string Code => MadeFrom.TrimEnd(DrawnMark);
        /// <summary>Made by the generator and not drawn in since.</summary>
        public bool Untouched => MadeFrom.Length > 0 && MadeFrom[MadeFrom.Length - 1] != DrawnMark;
        /// <summary>
        /// Where the walker has been, one bit a square, row by row from -Half (bit i: byte i / 8, bit i % 8).
        /// Like <see cref="Left"/> it is not part of the painting.
        /// </summary>
        public byte[] Seen { get; private set; }

        /// <param name="maker">Which maker lays a huge world, see <see cref="WorldPlans"/>.</param>
        public WorldData(int seed, int size = SmallSize, int maker = WorldPlans.Blank)
        {
            Seed = seed;
            Coast = new Coast(this);
            Shape(size, maker);
        }

        /// <summary>
        /// For the far land and the paper map of a huge world: the same world, read from the plan and from the
        /// changed chunks only. Things built or felled later are not in it, so ask again. Other sizes: this.
        /// </summary>
        public WorldData Afar()
        {
            if (!Huge) return this;
            var far = new WorldData(this) { afar = true };
            for (int i = 0; i < far.Painted.Count; i++)
                if (far.Painted[i].Under != null)
                    far.Painted[i] = far.Painted[i].Over(far.Painted[i].Under.Afar());
            far.Felled.UnionWith(Felled);
            return far;
        }

        /// <summary>One cell of the land, counted from the corner, inside the world.</summary>
        public short LandCell(int x, int z) => Chunks == null ? Land[Cell(x, z)] : afar ? Chunks.FarLand(x, z) : Chunks.Land(x, z);

        public byte MapCell(Layer layer, int x, int z) =>
            Chunks == null ? Maps[(int)layer][Cell(x, z)] : afar ? Chunks.FarMap(layer, x, z) : Chunks.Map(layer, x, z);

        /// <summary>
        /// For writing the world down while the game goes on: the same land, maps and paint, which stay as they are
        /// for as long as nobody draws, and copies of all that changes while one walks.
        /// </summary>
        public WorldData Beside()
        {
            var copy = new WorldData(this);
            // A saving thread walks through this: it gets the changed chunks as they are now, not the ones the game
            // lays and lets go meanwhile.
            if (Huge) copy.Chunks = Chunks.Snapshot(() => copy.Seed);
            return copy;
        }

        private WorldData(WorldData walked)
        {
            Seed = walked.Seed;
            Size = walked.Size;
            Half = walked.Half;
            WalkRadius = walked.WalkRadius;
            Coast = walked.Coast;
            Land = walked.Land;
            Chunks = walked.Chunks;
            for (int i = 0; i < Layers; i++) Maps[i] = walked.Maps[i];
            Painted.AddRange(walked.Painted);
            Cabins.AddRange(walked.Cabins);
            Things.AddRange(walked.Things);
            Names.AddRange(walked.Names);
            Spots.AddRange(walked.Spots);
            foreach (KeyValuePair<string, byte[]> block in walked.Blocks) Blocks[block.Key] = block.Value;
            MadeFrom = walked.MadeFrom;
            Season = walked.Season;
            Seen = (byte[])walked.Seen.Clone();
            Left = walked.Left;
            Hour = walked.Hour;
            Stopped = walked.Stopped;
        }

        /// <summary>Empty maps of this size.</summary>
        private void Shape(int size, int maker)
        {
            if (size != SmallSize && size != BigSize && size != HugeSize) throw new ArgumentOutOfRangeException(nameof(size));
            Size = size;
            Half = size / 2f;
            WalkRadius = Half - WalkMargin;
            Chunks = size == HugeSize ? new ChunkMap(size, maker, () => Seed) : null;
            // Empty for a huge world: whoever indexes them then fails at once, and reads LandCell and MapCell.
            int cells = Chunks == null ? size * size : 0;
            Land = new short[cells];
            for (int i = 0; i < Layers; i++) Maps[i] = new byte[cells];
            Seen = new byte[SeenSize * SeenSize / 8];
            BindPaint();
        }

        /// <summary>A huge world has a layer for each brush its plan paints with, over the chunks as they now are.</summary>
        private void BindPaint()
        {
            BrushRecipe[] planned = Huge ? WorldPlans.Brushes(Chunks.Maker) : Array.Empty<BrushRecipe>();
            foreach (BrushRecipe recipe in planned)
                if (Find(recipe.Id) == null)
                    Painted.Add(new PaintLayer(recipe, Size));
            foreach (PaintLayer layer in Painted)
            {
                int at = Array.FindIndex(planned, r => r.Id == layer.Id);
                layer.Under = at < 0 ? null : new ChunkPaint(Chunks, at, false);
            }
        }

        public int Cell(int x, int z) => z * Size + x;

        /// <summary>How far round the walker the land counts as seen, in metres.</summary>
        public const float SeenReach = 24f;

        /// <summary>The walker stands here.</summary>
        public void See(float x, float z)
        {
            int Index(float v) => (int)Math.Floor((v + Half) / SeenCell);
            if (x < -Half || z < -Half || x >= Half || z >= Half) return;
            int own = Index(z) * SeenSize + Index(x);
            for (int iz = Math.Max(0, Index(z - SeenReach)); iz <= Math.Min(SeenSize - 1, Index(z + SeenReach)); iz++)
            for (int ix = Math.Max(0, Index(x - SeenReach)); ix <= Math.Min(SeenSize - 1, Index(x + SeenReach)); ix++)
            {
                float dx = (ix + .5f) * SeenCell - Half - x, dz = (iz + .5f) * SeenCell - Half - z;
                int bit = iz * SeenSize + ix;
                if (bit == own || dx * dx + dz * dz <= SeenReach * SeenReach) Seen[bit >> 3] |= (byte)(1 << (bit & 7));
            }
        }

        /// <summary>Has the walker been in this square of <see cref="Seen"/>?</summary>
        public bool WasSeen(int ix, int iz)
        {
            if (ix < 0 || iz < 0 || ix >= SeenSize || iz >= SeenSize) return false;
            int bit = iz * SeenSize + ix;
            return (Seen[bit >> 3] & (1 << (bit & 7))) != 0;
        }

        /// <summary>A layer at a point, blended between cells, 0 to 255.</summary>
        public float Sample(Layer layer, float x, float z)
        {
            float gx = x + Half - .5f, gz = z + Half - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            byte[] map = Maps[(int)layer];
            float At(int a, int b) => a < 0 || b < 0 || a >= Size || b >= Size ? 0f : Chunks == null ? map[Cell(a, b)] : MapCell(layer, a, b);
            float near = At(ix, iz) + (At(ix + 1, iz) - At(ix, iz)) * fx;
            float far = At(ix, iz + 1) + (At(ix + 1, iz + 1) - At(ix, iz + 1)) * fx;
            return near + (far - near) * fz;
        }

        /// <summary>How far the land here was raised or lowered, in metres.</summary>
        public float LandAt(float x, float z)
        {
            float gx = x + Half - .5f, gz = z + Half - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            float At(int a, int b) => a < 0 || b < 0 || a >= Size || b >= Size ? 0f : Chunks == null ? Land[Cell(a, b)] : LandCell(a, b);
            float near = At(ix, iz) + (At(ix + 1, iz) - At(ix, iz)) * fx;
            float far = At(ix, iz + 1) + (At(ix + 1, iz + 1) - At(ix, iz + 1)) * fx;
            return (near + (far - near) * fz) * LandStep;
        }

        /// <summary><see cref="LandAt"/> of the hand-shaped cells alone: those that are no whole quarter metres.</summary>
        internal float ShapedAt(float x, float z)
        {
            float gx = x + Half - .5f, gz = z + Half - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            float At(int a, int b)
            {
                if (a < 0 || b < 0 || a >= Size || b >= Size) return 0f;
                short v = Chunks == null ? Land[Cell(a, b)] : LandCell(a, b);
                return (v & 3) == 0 ? 0f : v;
            }
            float near = At(ix, iz) + (At(ix + 1, iz) - At(ix, iz)) * fx;
            float far = At(ix, iz + 1) + (At(ix + 1, iz + 1) - At(ix, iz + 1)) * fx;
            return (near + (far - near) * fz) * LandStep;
        }

        /// <summary>The painted ground of the cell under this point; 0 where none.</summary>
        public byte GroundCell(float x, float z)
        {
            int ix = (int)Math.Floor(x + Half), iz = (int)Math.Floor(z + Half);
            return ix < 0 || iz < 0 || ix >= Size || iz >= Size ? (byte)0 : MapCell(Layer.Ground, ix, iz);
        }

        public PaintLayer Find(string id)
        {
            foreach (PaintLayer layer in Painted)
                if (layer.Id == id)
                    return layer;
            return null;
        }

        /// <summary>One brush's paint at a point, 0 to 255.</summary>
        public float Sample(string id, float x, float z) => Find(id)?.Sample(x, z) ?? 0f;

        /// <summary>The strongest paint here among the brushes that give cover, 0 to 1.</summary>
        public float Cover(float x, float z)
        {
            float most = 0f;
            foreach (PaintLayer layer in Painted)
                if (layer.Recipe != null && layer.Recipe.Woods)
                    most = Math.Max(most, layer.Sample(x, z) / 255f);
            return most;
        }

        /// <summary>The strongest paint here among the brushes that bring this animal, 0 to 1.</summary>
        public float Attraction(Draws animal, float x, float z)
        {
            float most = 0f;
            foreach (PaintLayer layer in Painted)
                if (layer.Recipe != null && (layer.Recipe.Attracts & animal) != 0)
                    most = Math.Max(most, layer.Sample(x, z) / 255f);
            return most;
        }

        /// <summary>Is stony ground painted here, however faintly?</summary>
        public bool Stony(float x, float z)
        {
            foreach (PaintLayer layer in Painted)
                if (layer.Recipe != null && layer.Recipe.Ground == GroundLook.Stones && layer.Sample(x, z) > .3f)
                    return true;
            return false;
        }

        /// <summary>Take away everything painted and built.</summary>
        public void Clear()
        {
            foreach (byte[] map in Maps) Array.Clear(map, 0, map.Length);
            Array.Clear(Land, 0, Land.Length);
            // The layers stay, so that undo still finds them.
            foreach (PaintLayer layer in Painted) Array.Clear(layer.Tiles, 0, layer.Tiles.Length);
            Cabins.Clear();
            Things.Clear();
            Names.Clear();
            Spots.Clear();
            Blocks.Clear();
            MadeFrom = "";
            if (Huge) Chunks = new ChunkMap(Size, WorldPlans.Blank, () => Seed);
            BindPaint();
            Coast.Dirty();
            CliffChanged();
        }

        /// <summary>The meadow before anyone painted on it: gentle, never below the water.</summary>
        public float Base(float x, float z)
        {
            float ox = (Seed % 97) * 13.1f, oz = (Seed % 89) * 7.7f;
            float h = .1f + Noise.Value(x * .045f + ox, z * .045f + oz) * 1.3f + Noise.Value(x * .13f + oz, z * .13f + ox) * .35f;
            float r = (float)Math.Sqrt(x * x + z * z);
            // Past the walking ground the land rises into wooded hills.
            h += Noise.Smooth(WalkRadius + 5, WalkRadius + 110, r) * (7f + 9f * Noise.Value(x * .02f + ox, z * .02f));
            return h;
        }

        /// <summary>Metres inland to sea: positive out at sea, far below zero when there is none.</summary>
        public float Shore(float x, float z) => Coast.At(x, z);

        /// <summary>How deep the sea is this far from its shore: a shallow shelf, then deeper.</summary>
        public static float SeaDepth(float out_) => .04f + .9f * Noise.Smooth(0f, 6f, out_) + 2.7f * Noise.Smooth(5f, 24f, out_);

        private bool cliffStale = true, anyCliff;

        public void CliffChanged() => cliffStale = true;

        /// <summary>Is there any cliff? Most worlds have none, and heights are asked for all the time.</summary>
        public bool AnyCliff
        {
            get
            {
                if (!cliffStale) return anyCliff;
                cliffStale = false;
                anyCliff = false;
                if (Huge) return anyCliff = Chunks.Plan.Cliffs || Chunks.AnyCliff();
                foreach (byte v in Maps[(int)Layer.Cliff])
                    if (v > 0)
                        return anyCliff = true;
                return false;
            }
        }

        /// <summary>The cliff brush's say at a point, 0 to 1, with a ragged edge.</summary>
        public float CliffAt(float x, float z)
        {
            if (!AnyCliff) return 0f;
            float wx = x + (Noise.Value(x * .3f, z * .3f) - .5f) * 3f + (Noise.Value(x * .11f + 7f, z * .11f) - .5f) * 4f;
            float wz = z + (Noise.Value(z * .3f + 40f, x * .3f) - .5f) * 3f + (Noise.Value(z * .11f + 2f, x * .11f) - .5f) * 4f;
            return Sample(Layer.Cliff, wx, wz) / 255f;
        }

        /// <summary>
        /// On the steep face of a cliff, where nothing grows: the painted band, or any steep slope of shaped land.
        /// Only shaped land is asked for its slope, so worlds from before keep every tree and blade.
        /// </summary>
        public bool OnWall(float x, float z)
        {
            float c = CliffAt(x, z);
            if (c > .3f && c < .72f) return true;
            if (ShapedAt(x, z) == 0f) return false;
            const float r = .75f;
            float gx = (Height(x + r, z) - Height(x - r, z)) / (2 * r), gz = (Height(x, z + r) - Height(x, z - r)) / (2 * r);
            // Steeper than any hill is (hills are Land too): the Hills brush reaches about .9.
            return gx * gx + gz * gz > 1.15f * 1.15f;
        }

        public float Height(float x, float z)
        {
            float h = Base(x, z) + LandAt(x, z);
            float shore = Coast.At(x, z);
            if (shore >= 0f) h = WaterLevel - SeaDepth(shore);
            else if (shore > -13f)
            {
                // The beach rises gently from the water, then gives way to the land behind it.
                float beach = WaterLevel - shore * .085f + (Noise.Value(x * .35f, z * .35f) - .5f) * .12f * Math.Min(1f, -shore * .4f);
                float inland = Noise.Smooth(6f, 13f, -shore);
                // The beach gives way to land shaped by hand, so that raising and digging show at once.
                h = beach + (h - beach) * inland + ShapedAt(x, z) * (1f - inland);
            }
            float cliff = CliffAt(x, z);
            if (cliff > .08f)
            {
                // Broad strength, so that ends come out round and tops fall away towards them.
                float broad = (cliff + CliffAt(x - 3.5f, z) + CliffAt(x + 3.5f, z) + CliffAt(x, z - 3.5f) + CliffAt(x, z + 3.5f)) * .2f;
                float top = Math.Max(h, WaterLevel) + CliffHeight * (.62f + .38f * Noise.Smooth(.45f, .92f, broad)) + Noise.Value(x * .09f, z * .09f) * 2f - .6f;
                // Scree sloping into the land, then the wall, then a rounded brow.
                float shape = Noise.Smooth(.08f, .44f, cliff) * .24f + Noise.Smooth(.42f, .58f, cliff) * .6f + Noise.Smooth(.55f, .95f, cliff) * .16f;
                h += (top - h) * shape;
            }
            // The banks wander a little, so a straight drag does not leave a ruled edge.
            float wx = x + (Noise.Value(x * .16f, z * .16f) - .5f) * 4.5f, wz = z + (Noise.Value(z * .16f + 40f, x * .16f) - .5f) * 4.5f;
            float water = Sample(Layer.Water, wx, wz) / 255f;
            if (water <= 0f) return h;
            float carved = h + (Bed - h) * Noise.Smooth(.12f, .75f, water);
            return shore > 0f ? Math.Min(h, carved) : carved;
        }

        public bool Underwater(float x, float z) => Height(x, z) < WaterLevel;

        public WorldData Clone()
        {
            var copy = new WorldData(Seed, Size, Chunks?.Maker ?? WorldPlans.Blank) { Hour = Hour, Stopped = Stopped };
            copy.CopyFrom(this);
            return copy;
        }

        /// <summary>Become that world, in this same object. The clock stays as it is.</summary>
        public void CopyFrom(WorldData other)
        {
            if (other == this) return;
            Seed = other.Seed;
            if (other.Huge)
            {
                Shape(other.Size, other.Chunks.Maker);
                Chunks.TakeChanged(other.Chunks);
            }
            else if (Size != other.Size) Shape(other.Size, WorldPlans.Blank);
            for (int i = 0; i < Layers; i++) Array.Copy(other.Maps[i], Maps[i], Maps[i].Length);
            Array.Copy(other.Land, Land, Land.Length);
            Painted.Clear();
            foreach (PaintLayer layer in other.Painted) Painted.Add(layer.Clone());
            BindPaint();
            Cabins.Clear();
            Cabins.AddRange(other.Cabins);
            Things.Clear();
            Things.AddRange(other.Things);
            Names.Clear();
            Names.AddRange(other.Names);
            Spots.Clear();
            Spots.AddRange(other.Spots);
            Blocks.Clear();
            foreach (KeyValuePair<string, byte[]> block in other.Blocks) Blocks[block.Key] = block.Value;
            MadeFrom = other.MadeFrom;
            Season = other.Season;
            Array.Copy(other.Seen, Seen, Seen.Length);
            Left = other.Left;
            Coast.Dirty();
            CliffChanged();
        }

        public bool SameAs(WorldData other)
        {
            if (Seed != other.Seed || Size != other.Size || Cabins.Count != other.Cabins.Count) return false;
            if (Season != other.Season || MadeFrom != other.MadeFrom || Names.Count != other.Names.Count) return false;
            for (int i = 0; i < Names.Count; i++)
                if (!Names[i].Equals(other.Names[i]))
                    return false;
            for (int i = 0; i < Cabins.Count; i++)
                if (!Cabins[i].Equals(other.Cabins[i]))
                    return false;
            if (Things.Count != other.Things.Count) return false;
            for (int i = 0; i < Things.Count; i++)
                if (!Things[i].Equals(other.Things[i]))
                    return false;
            if (Huge && !Chunks.Same(other.Chunks)) return false;
            if (!((ReadOnlySpan<short>)Land).SequenceEqual(other.Land)) return false;
            for (int i = 0; i < Layers; i++)
                if (!((ReadOnlySpan<byte>)Maps[i]).SequenceEqual(other.Maps[i]))
                    return false;
            // A layer that was painted and wiped again is as good as none.
            foreach (PaintLayer layer in Painted)
                if (!layer.SamePaint(other.Find(layer.Id)))
                    return false;
            foreach (PaintLayer layer in other.Painted)
                if (Find(layer.Id) == null && !layer.Empty)
                    return false;
            return true;
        }
    }
}
