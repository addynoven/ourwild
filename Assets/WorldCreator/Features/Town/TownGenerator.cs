using System;
using System.Collections.Generic;
using WorldCreator.Clay;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    /// <summary>Clay to lots to boxes to parts. Same strokes + seed always give the same town.</summary>
    public static class TownGenerator
    {
        /// <summary>Alley lots are only filled when the clay is this deep.</summary>
        private const double GapDepth = -1.8;

        public static List<Box> FindBoxes(ClayField clay, int seed)
        {
            var boxes = new List<Box>();
            if (!(clay.Bounds is CellBounds b)) return boxes;
            for (int ty = b.J0 / Config.TileY; ty <= b.J1 / Config.TileY; ty++)
            for (int tz = b.K0 / Config.TileZ; tz <= b.K1 / Config.TileZ; tz++)
            for (int tx = b.I0 / Config.TileX; tx <= b.I1 / Config.TileX; tx++)
                foreach (Lot lot in Lots.InTile(seed, tx, ty, tz))
                {
                    var mask = new bool[lot.W * lot.H * lot.D];
                    bool any = false;
                    double limit = lot.Gap ? GapDepth : lot.Bias;
                    for (int y = 0; y < lot.H; y++)
                    for (int z = 0; z < lot.D; z++)
                    for (int x = 0; x < lot.W; x++)
                        if (clay.Sd(lot.X + x, lot.Y + y, lot.Z + z) < limit)
                        {
                            mask[(y * lot.D + z) * lot.W + x] = true;
                            any = true;
                        }
                    if (!any) continue;
                    List<LocalBox> found = Boxes.Extract(mask, lot.W, lot.H, lot.D, Config.MaxBoxesPerLot);
                    for (int n = 0; n < found.Count; n++)
                    {
                        LocalBox l = found[n];
                        boxes.Add(new Box($"{lot.Id}#{n}", lot.X + l.A, lot.Y + l.B, lot.Z + l.C, l.W, l.H, l.D));
                    }
                }
            return boxes;
        }

        public static List<Part> Generate(ClayField clay, int seed, Look look = null)
        {
            List<Box> boxes = FindBoxes(clay, seed);
            if (boxes.Count == 0) return new List<Part>();

            int i0 = int.MaxValue, j0 = int.MaxValue, k0 = int.MaxValue, i1 = 0, j1 = 0, k1 = 0;
            foreach (Box b in boxes)
            {
                i0 = Math.Min(i0, b.I);
                j0 = Math.Min(j0, b.J);
                k0 = Math.Min(k0, b.K);
                i1 = Math.Max(i1, b.I + b.W);
                j1 = Math.Max(j1, b.J + b.H);
                k1 = Math.Max(k1, b.K + b.D);
            }
            var occ = new Occupancy(i0, j0, k0, i1 - i0, j1 - j0, k1 - k0);
            for (int n = 0; n < boxes.Count; n++) occ.Fill(boxes[n], n + 1);

            var ctx = new Context { Seed = seed, Look = look ?? Look.Ember, Occ = occ };
            var gardens = new HashSet<(int, int, int)>();
            foreach (Box box in boxes)
            {
                House.Build(ctx, box);
                Roofs.Build(ctx, box);
                Underside.Build(ctx, box);
                Gardens.Build(ctx, box, gardens);
            }
            Bridges.Build(ctx, boxes);
            return ctx.Parts;
        }
    }
}
