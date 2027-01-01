using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>
    /// The world as the map last drew it. Painting goes on in 3D while the map is shut; when it opens, only
    /// what differs is drawn again.
    /// </summary>
    public sealed class MapMemory
    {
        private WorldData kept;

        /// <summary>Where the world differs from what was remembered (empty: nowhere), and remember it as it is.</summary>
        public Area Changed(WorldData now)
        {
            var area = new Area();
            if (kept == null || kept.Seed != now.Seed || kept.Size != now.Size)
                area = new Area { MinX = -now.Half, MinZ = -now.Half, MaxX = now.Half, MaxZ = now.Half };
            else Compare(kept, now, ref area);
            kept = now.Clone();
            return area;
        }

        private static void Compare(WorldData was, WorldData now, ref Area area)
        {
            int n = now.Size;
            int x0 = n, z0 = n, x1 = -1, z1 = -1;
            void Cell(int i)
            {
                int x = i % n, z = i / n;
                x0 = Math.Min(x0, x);
                x1 = Math.Max(x1, x);
                z0 = Math.Min(z0, z);
                z1 = Math.Max(z1, z);
            }
            if (now.Huge) Chunked();
            for (int i = 0; i < now.Land.Length; i++)
                if (was.Land[i] != now.Land[i])
                    Cell(i);
            for (int m = 0; m < WorldData.Layers; m++)
            {
                byte[] a = was.Maps[m], b = now.Maps[m];
                for (int i = 0; i < a.Length; i++)
                    if (a[i] != b[i])
                        Cell(i);
            }
            // A huge world: a changed chunk at a time, as a whole.
            void Chunked()
            {
                var changed = new HashSet<int>(was.Chunks.Changed());
                changed.UnionWith(now.Chunks.Changed());
                List<int> before = was.Chunks.Changed(), after = now.Chunks.Changed();
                foreach (int i in changed)
                {
                    if (before.BinarySearch(i) >= 0 && after.BinarySearch(i) >= 0 && was.Chunks.At(i).Same(now.Chunks.At(i))) continue;
                    int cell = i / now.Chunks.Across * LandChunk.Size * n + i % now.Chunks.Across * LandChunk.Size;
                    Cell(cell);
                    Cell(cell + (LandChunk.Size - 1) * (n + 1));
                }
            }

            // Painted brushes, a tile at a time.
            void Tiles(PaintLayer layer, PaintLayer other)
            {
                for (int t = 0; t < layer.Tiles.Length; t++)
                {
                    byte[] a = layer.Tiles[t], b = other?.Tiles[t];
                    // Over a plan's paint no tile is not a blank one: there the player has wiped it.
                    bool under = layer.Under != null;
                    if (a == null ? b == null || !under && PaintLayer.Blank(b) : b == null ? !under && PaintLayer.Blank(a) : ((ReadOnlySpan<byte>)a).SequenceEqual(b)) continue;
                    int cell = t / layer.Across * PaintLayer.Tile * n + t % layer.Across * PaintLayer.Tile;
                    Cell(cell);
                    Cell(cell + (PaintLayer.Tile - 1) * (n + 1));
                }
            }
            foreach (PaintLayer layer in now.Painted) Tiles(layer, was.Find(layer.Id));
            foreach (PaintLayer layer in was.Painted)
                if (now.Find(layer.Id) == null)
                    Tiles(layer, null);
            if (x1 >= 0)
                area = new Area { MinX = x0 - now.Half, MinZ = z0 - now.Half, MaxX = x1 + 1 - now.Half, MaxZ = z1 + 1 - now.Half };

            var cabins = new HashSet<Cabin>(was.Cabins);
            foreach (Cabin c in now.Cabins)
                if (!cabins.Remove(c))
                    area.Add(Area.Around(c.X, c.Z, 8f));
            foreach (Cabin c in cabins) area.Add(Area.Around(c.X, c.Z, 8f));
            var things = new HashSet<Thing>(was.Things);
            foreach (Thing t in now.Things)
                if (!things.Remove(t))
                    area.Add(Area.Around(t.X, t.Z, ThingRules.Of(t.Kind).Reach(t)));
            foreach (Thing t in things) area.Add(Area.Around(t.X, t.Z, ThingRules.Of(t.Kind).Reach(t)));

            // What has been walked since.
            for (int iz = 0; iz < now.SeenSize; iz++)
            for (int ix = 0; ix < now.SeenSize; ix++)
                if (was.WasSeen(ix, iz) != now.WasSeen(ix, iz))
                {
                    float x = (ix + .5f) * WorldData.SeenCell - now.Half, z = (iz + .5f) * WorldData.SeenCell - now.Half;
                    area.Add(Area.Around(x, z, WorldData.SeenCell));
                }
        }
    }
}
