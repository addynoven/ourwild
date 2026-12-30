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
            if (kept == null || kept.Seed != now.Seed)
                area = new Area { MinX = -WorldData.Half, MinZ = -WorldData.Half, MaxX = WorldData.Half, MaxZ = WorldData.Half };
            else Compare(kept, now, ref area);
            kept = now.Clone();
            return area;
        }

        private static void Compare(WorldData was, WorldData now, ref Area area)
        {
            const int n = WorldData.Size;
            int x0 = n, z0 = n, x1 = -1, z1 = -1;
            void Cell(int i)
            {
                int x = i % n, z = i / n;
                x0 = Math.Min(x0, x);
                x1 = Math.Max(x1, x);
                z0 = Math.Min(z0, z);
                z1 = Math.Max(z1, z);
            }
            for (int i = 0; i < n * n; i++)
                if (was.Land[i] != now.Land[i])
                    Cell(i);
            for (int m = 0; m < WorldData.Layers; m++)
            {
                byte[] a = was.Maps[m], b = now.Maps[m];
                for (int i = 0; i < n * n; i++)
                    if (a[i] != b[i])
                        Cell(i);
            }
            // Painted brushes, a tile at a time.
            void Tiles(PaintLayer layer, PaintLayer other)
            {
                for (int t = 0; t < layer.Tiles.Length; t++)
                {
                    byte[] a = layer.Tiles[t], b = other?.Tiles[t];
                    if (a == null ? PaintLayer.Blank(b) : b == null ? PaintLayer.Blank(a) : ((ReadOnlySpan<byte>)a).SequenceEqual(b)) continue;
                    int cell = t / PaintLayer.Across * PaintLayer.Tile * n + t % PaintLayer.Across * PaintLayer.Tile;
                    Cell(cell);
                    Cell(cell + (PaintLayer.Tile - 1) * (n + 1));
                }
            }
            foreach (PaintLayer layer in now.Painted) Tiles(layer, was.Find(layer.Id));
            foreach (PaintLayer layer in was.Painted)
                if (now.Find(layer.Id) == null)
                    Tiles(layer, null);
            if (x1 >= 0)
                area = new Area { MinX = x0 - WorldData.Half, MinZ = z0 - WorldData.Half, MaxX = x1 + 1 - WorldData.Half, MaxZ = z1 + 1 - WorldData.Half };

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
            for (int iz = 0; iz < WorldData.SeenSize; iz++)
            for (int ix = 0; ix < WorldData.SeenSize; ix++)
                if (was.WasSeen(ix, iz) != now.WasSeen(ix, iz))
                {
                    float x = (ix + .5f) * WorldData.SeenCell - WorldData.Half, z = (iz + .5f) * WorldData.SeenCell - WorldData.Half;
                    area.Add(Area.Around(x, z, WorldData.SeenCell));
                }
        }
    }
}
