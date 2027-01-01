using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// Where one brush was, 0 to 255 for each cell, kept only for the tiles that have paint. The layer
    /// carries its recipe, so that the world opens elsewhere.
    /// </summary>
    public sealed class PaintLayer
    {
        public const int Tile = 32, TileCells = Tile * Tile;
        /// <summary>The size of the world it is painted in, and how many tiles that is each way.</summary>
        public readonly int Size, Across;

        public readonly string Id;
        /// <summary>Null if the text could not be understood: the layer is then kept, but not drawn.</summary>
        public readonly BrushRecipe Recipe;
        /// <summary>The recipe as the world's file has it, saved again just so.</summary>
        public readonly string Text;
        /// <summary>Null where nothing is painted.</summary>
        public readonly byte[][] Tiles;

        public PaintLayer(BrushRecipe recipe, int size = WorldData.SmallSize)
        {
            Size = size;
            Across = size / Tile;
            Tiles = new byte[Across * Across][];
            Id = recipe.Id;
            Recipe = recipe;
            Text = BrushFile.Write(recipe);
        }

        public PaintLayer(string id, string text, int size = WorldData.SmallSize)
        {
            Size = size;
            Across = size / Tile;
            Tiles = new byte[Across * Across][];
            Id = id;
            Text = text;
            BrushRecipe read = BrushFile.Read(text, new List<string>());
            Recipe = read != null && read.Id == id ? read : null;
        }

        private PaintLayer(PaintLayer other)
        {
            Id = other.Id;
            Size = other.Size;
            Across = other.Across;
            Tiles = new byte[Across * Across][];
            Recipe = other.Recipe;
            Text = other.Text;
            Under = other.Under;
            for (int i = 0; i < Tiles.Length; i++) Tiles[i] = (byte[])other.Tiles[i]?.Clone();
        }

        public PaintLayer Clone() => new PaintLayer(this);

        /// <summary>
        /// The paint a huge world's plan lays under this brush, else null. A tile of <see cref="Tiles"/> is then what a
        /// player changed: whole, over the plan, and kept even when all of it was wiped.
        /// </summary>
        internal ChunkPaint Under;

        /// <summary>The same paint over another reading of the plan.</summary>
        internal PaintLayer Over(ChunkPaint under) => new PaintLayer(this, Tiles) { Under = under };

        private PaintLayer(PaintLayer other, byte[][] tiles)
        {
            Id = other.Id;
            Size = other.Size;
            Across = other.Across;
            Tiles = tiles;
            Recipe = other.Recipe;
            Text = other.Text;
        }

        public byte At(int x, int z)
        {
            byte[] tile = Tiles[z / Tile * Across + x / Tile];
            return tile != null ? tile[z % Tile * Tile + x % Tile] : Under?.At(x, z) ?? 0;
        }

        public void Set(int x, int z, byte value)
        {
            int t = z / Tile * Across + x / Tile;
            if (Tiles[t] == null)
            {
                if (value == (Under?.At(x, z) ?? 0)) return;
                Tiles[t] = new byte[TileCells];
                if (Under != null)
                    for (int j = 0, i = 0; j < Tile; j++)
                    for (int k = 0; k < Tile; k++, i++)
                        Tiles[t][i] = Under.At(x / Tile * Tile + k, z / Tile * Tile + j);
            }
            Tiles[t][z % Tile * Tile + x % Tile] = value;
        }

        /// <summary>The strength at a point in metres, blended between cells, 0 to 255.</summary>
        public float Sample(float x, float z)
        {
            float gx = x + Size / 2f - .5f, gz = z + Size / 2f - .5f;
            int ix = (int)Math.Floor(gx), iz = (int)Math.Floor(gz);
            float fx = gx - ix, fz = gz - iz;
            float Read(int a, int b) => a < 0 || b < 0 || a >= Size || b >= Size ? 0f : At(a, b);
            float near = Read(ix, iz) + (Read(ix + 1, iz) - Read(ix, iz)) * fx;
            float far = Read(ix, iz + 1) + (Read(ix + 1, iz + 1) - Read(ix, iz + 1)) * fx;
            return near + (far - near) * fz;
        }

        public static bool Blank(byte[] tile)
        {
            if (tile == null) return true;
            foreach (byte b in tile)
                if (b != 0)
                    return false;
            return true;
        }

        public bool Empty
        {
            get
            {
                if (Under != null) return false;
                foreach (byte[] tile in Tiles)
                    if (!Blank(tile))
                        return false;
                return true;
            }
        }

        /// <summary>Is there anything of this brush for the file?</summary>
        internal bool Kept
        {
            get
            {
                if (Under == null) return !Empty;
                foreach (byte[] tile in Tiles)
                    if (tile != null)
                        return true;
                return false;
            }
        }

        /// <summary>Does this tile go into the file?</summary>
        internal bool Keeps(int t) => Under == null ? !Blank(Tiles[t]) : Tiles[t] != null;

        /// <summary>Is there a tile with paint anywhere in this rectangle of metres?</summary>
        public bool Touches(float x0, float z0, float x1, float z1)
        {
            int Index(float v) => Math.Max(0, Math.Min(Across - 1, (int)Math.Floor((v + Size / 2f) / Tile)));
            if (Under != null && Under.Any(x0 + Size / 2f, z0 + Size / 2f, x1 + Size / 2f, z1 + Size / 2f)) return true;
            for (int z = Index(z0); z <= Index(z1); z++)
            for (int x = Index(x0); x <= Index(x1); x++)
                if (Tiles[z * Across + x] != null)
                    return true;
            return false;
        }

        public bool SamePaint(PaintLayer other)
        {
            if (other != null && other.Size != Size) return false;
            for (int i = 0; i < Tiles.Length; i++)
            {
                byte[] a = Tiles[i], b = other?.Tiles[i];
                if (Under != null || other?.Under != null)
                {
                    if (a == null && b == null) continue;
                    for (int n = 0; n < TileCells; n++)
                    {
                        int x = i % Across * Tile + n % Tile, z = i / Across * Tile + n / Tile;
                        if (At(x, z) != (other?.At(x, z) ?? 0)) return false;
                    }
                    continue;
                }
                if (a == null ? !Blank(b) : b == null ? !Blank(a) : !((ReadOnlySpan<byte>)a).SequenceEqual(b)) return false;
            }
            return true;
        }
    }
}
