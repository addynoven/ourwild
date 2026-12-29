using System;
using System.Collections.Generic;
using WorldCreator.Core;

namespace WorldCreator.Town
{
    /// <summary>Roof every part of a box that has nothing built on top: gable, pyramid or terrace.</summary>
    internal static class Roofs
    {
        private const float HalfPi = (float)(Math.PI / 2);

        public static void Build(Context ctx, in Box b)
        {
            int top = b.J + b.H;
            var open = new bool[b.W * b.D];
            for (int z = 0; z < b.D; z++)
            for (int x = 0; x < b.W; x++)
                open[z * b.W + x] = !ctx.Occ.Solid(b.I + x, top, b.K + z);

            List<CellRect> rects = Boxes.CoverWithRects(open, b.W, b.D);
            for (int n = 0; n < rects.Count; n++)
            {
                CellRect r = rects[n];
                string id = $"{b.Id}:roof{n}";
                int w = r.X1 - r.X0, d = r.Z1 - r.Z0;
                float x = b.I + r.X0 + w / 2f, z = b.K + r.Z0 + d / 2f;
                int tile = Hash.Pick(ctx.Look.Roofs, ctx.Rnd(b.Id, "tile"));
                int trim = Hash.Pick(ctx.Look.Trims, ctx.Rnd(b.Id, "trim"));
                double roll = ctx.Rnd(id);

                if (roll < 0.3 && w * d >= 2)
                {
                    Terrace(ctx, id, x, top, z, w, d, trim);
                    continue;
                }

                const float over = 0.3f;
                float h = (float)(0.35 + 0.22 * Math.Min(w, d) + 0.4 * ctx.Rnd(id, "pitch"));
                var prims = new List<Prim>
                {
                    new Prim(Shape.Box, x, top + 0.04f, z, w + over, 0.08f, d + over, trim)
                };
                if (w == d && roll > 0.8)
                {
                    prims.Add(new Prim(Shape.Pyramid, x, top + 0.08f + h * 0.7f, z, w + over, h * 1.4f, d + over, tile));
                    prims.Add(new Prim(Shape.Ball, x, top + 0.12f + h * 1.4f, z, 0.16f, 0.16f, 0.16f, ctx.Look.WindowLit));
                }
                else
                {
                    // The ridge runs along the longer side.
                    bool alongX = w >= d;
                    float len = (alongX ? w : d) + over;
                    float span = (alongX ? d : w) + over;
                    float ry = alongX ? 0f : HalfPi;
                    prims.Add(new Prim(Shape.Gable, x, top + 0.08f + h / 2, z, len, h, span, tile, ry));
                    prims.Add(new Prim(Shape.Box, x, top + 0.09f + h, z, len + 0.06f, 0.07f, 0.1f, trim, ry));
                    if (ctx.Rnd(id, "chimney") < 0.35)
                    {
                        float cx = x + (alongX ? w / 4f : w / 5f);
                        float cz = z + (alongX ? d / 5f : d / 4f);
                        ctx.Add(id + ":chimney", PartKind.Chimney, new List<Prim>
                        {
                            new Prim(Shape.Box, cx, top + h * 0.75f, cz, 0.22f, h, 0.22f, Hash.Pick(ctx.Look.Walls, roll)),
                            new Prim(Shape.Box, cx, top + h * 1.25f + 0.03f, cz, 0.3f, 0.07f, 0.3f, ctx.Look.Wood)
                        });
                    }
                }
                ctx.Add(id, PartKind.Roof, prims);
            }
        }

        /// <summary>Flat roof with a parapet, often a tree or a water tank.</summary>
        private static void Terrace(Context ctx, string id, float x, int top, float z, int w, int d, int trim)
        {
            var prims = new List<Prim> { new Prim(Shape.Box, x, top + 0.04f, z, w, 0.08f, d, ctx.Look.Wood) };
            for (int s = -1; s <= 1; s += 2)
            {
                prims.Add(new Prim(Shape.Box, x, top + 0.17f, z + s * d / 2f, w + 0.1f, 0.26f, 0.09f, trim));
                prims.Add(new Prim(Shape.Box, x + s * w / 2f, top + 0.17f, z, 0.09f, 0.26f, d + 0.1f, trim));
            }
            ctx.Add(id, PartKind.Roof, prims);
            double r = ctx.Rnd(id, "top");
            float px = x + (float)((ctx.Rnd(id, "px") - 0.5) * (w - 0.6));
            float pz = z + (float)((ctx.Rnd(id, "pz") - 0.5) * (d - 0.6));
            if (r < 0.75)
            {
                Trees.Add(ctx, id + ":tree", px, top + 0.08f, pz, (float)(1.2 + r));
            }
            else if (r < 0.9)
            {
                ctx.Add(id + ":tank", PartKind.Roof, new List<Prim>
                {
                    new Prim(Shape.Cylinder, px, top + 0.5f, pz, 0.55f, 0.55f, 0.55f, Hash.Pick(ctx.Look.Accents, r)),
                    new Prim(Shape.Cone, px, top + 0.89f, pz, 0.66f, 0.24f, 0.66f, trim),
                    new Prim(Shape.Box, px, top + 0.16f, pz, 0.36f, 0.16f, 0.36f, ctx.Look.Wood)
                });
            }
        }
    }
}
