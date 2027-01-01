using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// The lawn right round the walker: one low clump of blades in every cell of a fine grid that is fixed in
    /// the world, so nothing slides. The square of cells goes with the walker like a wheel: a cell that
    /// comes in at one side takes the place of the one that left at the other, and only that one asks the
    /// world for its ground. All clumps are one mesh, drawn in five instanced calls; the shader sinks them
    /// into the ground towards the rim (Model.shader, _Floor = 3).
    /// </summary>
    internal sealed class ForestLawn
    {
        public const float Gap = .44f;
        public const int Across = 70;
        private const int Batch = 1023, Grid = 49;
        /// <summary>Cells asked of the world in one frame, when the walker was set down somewhere new.</summary>
        private const int MostAFrame = 250;

        private readonly Matrix4x4[] places = new Matrix4x4[Across * Across];
        private readonly int[] heldX = new int[Across * Across], heldZ = new int[Across * Across];
        private Mesh clump;
        private Material paint;
        private MaterialPropertyBlock props;
        private int centreX = int.MinValue, centreZ = int.MinValue;
        private bool behind;
        /// <summary>Made as the PC's meadow (<see cref="GrassTrail.On"/>): many fine blades, knee high.</summary>
        private bool fine;

        public static float Reach => Across * Gap * .5f;
        public int Cells => places.Length;
        public int Triangles => clump == null ? 0 : places.Length * (int)(clump.GetIndexCount(0) / 3);

        public ForestLawn() => Clear();

        /// <summary>Every cell is asked again (another world, or the ground was painted).</summary>
        public void Clear()
        {
            for (int i = 0; i < places.Length; i++)
            {
                heldX[i] = heldZ[i] = int.MinValue;
                places[i] = Matrix4x4.zero;
            }
            centreX = int.MinValue;
        }

        public void Tick(WorldData world, ForestPath path, List<HouseFloor> houses, Vector3 focus, Camera camera, bool all)
        {
            if (clump != null && fine != GrassTrail.On)
            {
                Object.Destroy(clump);
                clump = null;
                Clear();
            }
            if (clump == null) Make();
            int cx = Mathf.FloorToInt(focus.x / Gap), cz = Mathf.FloorToInt(focus.z / Gap);
            long begun = LandCost.Start();
            if (cx != centreX || cz != centreZ || behind) Fill(world, path, houses, cx, cz, all ? int.MaxValue : MostAFrame);
            LandCost.Stop("land: lawn cells", begun);
            // Each clump is whole to 11 m and gone at its own distance before the rim of the square.
            float reach = Reach;
            Shader.SetGlobalVector("_LawnEdge", new Vector4(reach * .83f, reach * .155f, reach * .117f, 0f));
            var how = new RenderParams(paint)
            {
                camera = camera,
                worldBounds = new Bounds(focus, Vector3.one * (2f * reach + 4f)),
                shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = false,
                lightProbeUsage = LightProbeUsage.Off,
                matProps = props
            };
            if (!OnDemandRendering.willCurrentFrameRender) return; // see Instances.Draw
            for (int from = 0; from < places.Length; from += Batch)
                Graphics.RenderMeshInstanced(how, clump, 0, places, Mathf.Min(Batch, places.Length - from), from);
        }

        /// <summary>The cells of the square round this middle that are not held yet, nearest rows first.</summary>
        private void Fill(WorldData world, ForestPath path, List<HouseFloor> houses, int cx, int cz, int most)
        {
            centreX = cx;
            centreZ = cz;
            behind = false;
            int half = Across / 2, made = 0;
            for (int ring = 0; ring < half; ring++)
            for (int side = 0; side < 2; side++)
            {
                // Rows outwards from the walker, so that what is under the feet comes first.
                int gz = side == 0 ? cz + ring : cz - 1 - ring;
                int row = Mod(gz) * Across;
                for (int gx = cx - half; gx < cx + half; gx++)
                {
                    int slot = row + Mod(gx);
                    if (heldX[slot] == gx && heldZ[slot] == gz) continue;
                    if (made >= most)
                    {
                        behind = true;
                        return;
                    }
                    heldX[slot] = gx;
                    heldZ[slot] = gz;
                    places[slot] = Cell(world, path, houses, gx, gz);
                    made++;
                }
            }
        }

        private static int Mod(int v) => (v % Across + Across) % Across;

        /// <summary>The clump of one cell, or nothing: on the way, rock, sand, water and boards.</summary>
        private static Matrix4x4 Cell(WorldData world, ForestPath path, List<HouseFloor> houses, int gx, int gz)
        {
            long id = ForestRules.SpotId(Grid, gx, gz);
            ForestRules.SpotAt(world.Seed, id, gx, gz, Gap, out float x, out float z);
            if (Mathf.Abs(x) >= world.Half - 1f || Mathf.Abs(z) >= world.Half - 1f || ForestRules.Roofed(houses, x, z)) return Matrix4x4.zero;
            float y = world.Height(x, z);
            if (y < WorldData.WaterLevel + .03f) return Matrix4x4.zero;
            // Painted rock and sand, walls, the sand along the sea.
            if (!Shaping.Grows(world, x, z) || world.OnWall(x, z) || world.Shore(x, z) > -4.5f) return Matrix4x4.zero;
            float dx = world.Height(x + Gap, z) - y, dz = world.Height(x, z + Gap) - y;
            bool steep = dx * dx + dz * dz > Gap * Gap * .25f;
            bool wet = y < WorldData.WaterLevel + .4f || world.Sample(Layer.Water, x, z) > 30f;
            float keep = ForestRules.Lawn(ForestRules.Wood(world, x, z), path.Distance(x, z), wet || steep);
            // The PC's meadow is one mass: no holes where anything grows at all.
            if (GrassTrail.On) keep *= 1.6f;
            if (ForestRules.Unit(id, 8) >= keep) return Matrix4x4.zero;
            float scale = ForestRules.LawnScale(id);
            return Matrix4x4.TRS(new Vector3(x, y - .02f, z), Quaternion.Euler(0f, ForestRules.Unit(id, 6) * 360f, 0f), Vector3.one * scale);
        }

        /// <summary>
        /// Five broad blades that fan out from one foot, 0.24 m high and 0.5 m across at full size. The alpha
        /// of the colour is what Model.shader reads: how far up the blade a point is (half of it, so that
        /// the wind, which reads it too, moves the tips by a few centimetres only).
        /// </summary>
        private void Make()
        {
            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color>();
            var uvs = new List<Vector2>();
            var corners = new List<int>();
            var r = new Lcg(31);
            fine = GrassTrail.On;
            // The PC's meadow: twice the blades, a third as wide, knee high; and two stalks with a seed head.
            int blades = fine ? 11 : 5, heads = fine ? 2 : 0;
            for (int b = 0; b < blades; b++)
            {
                float turn = (b + r.Range(-.3f, .3f)) * Mathf.PI * 2f / blades, tall = r.Range(.21f, .27f);
                float wide = r.Range(.07f, .10f), from = r.Range(.04f, .12f), lean = r.Range(.45f, .8f);
                if (fine)
                {
                    tall = r.Range(.28f, .50f);
                    wide = r.Range(.030f, .045f);
                    from = r.Range(.02f, .24f);
                    lean = r.Range(.25f, .65f);
                }
                var away = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                var side = new Vector3(away.z, 0f, -away.x);
                Vector3 foot = away * from, middle = foot + away * (lean * tall * .4f) + Vector3.up * (tall * .58f);
                Vector3 tip = foot + away * (lean * tall) + Vector3.up * tall;
                int first = points.Count;
                Add(points, colours, foot - side * (wide * .5f), 0f);
                Add(points, colours, foot + side * (wide * .5f), 0f);
                Add(points, colours, middle - side * (wide * .36f), .29f);
                Add(points, colours, middle + side * (wide * .36f), .29f);
                Add(points, colours, tip, .5f);
                corners.AddRange(new[] { first, first + 2, first + 1, first + 1, first + 2, first + 3, first + 2, first + 4, first + 3 });
            }
            for (int i = 0; i < points.Count; i++) uvs.Add(Vector2.zero);
            for (int h = 0; h < heads; h++)
            {
                float turn = r.Range(0f, Mathf.PI * 2f), tall = r.Range(.52f, .64f);
                var away = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
                var side = new Vector3(away.z, 0f, -away.x);
                Vector3 foot = away * r.Range(.02f, .18f), neck = foot + away * .05f + Vector3.up * (tall * .80f);
                Vector3 middle = foot + away * .07f + Vector3.up * (tall * .90f), tip = foot + away * .09f + Vector3.up * tall;
                int first = points.Count;
                Add(points, colours, foot - side * .006f, 0f);
                Add(points, colours, foot + side * .006f, 0f);
                Add(points, colours, neck, .38f);
                Add(points, colours, middle - side * .022f, .46f);
                Add(points, colours, middle + side * .022f, .46f);
                Add(points, colours, tip, .5f);
                corners.AddRange(new[] { first, first + 2, first + 1, first + 2, first + 3, first + 4, first + 3, first + 5, first + 4 });
                for (int i = first; i < points.Count; i++) uvs.Add(Vector2.right);
            }
            for (int i = 0; i < points.Count; i++) normals.Add(Vector3.up);
            clump = new Mesh { name = "Lawn clump" };
            clump.SetVertices(points);
            clump.SetNormals(normals);
            clump.SetColors(colours);
            clump.SetUVs(0, uvs);
            clump.SetTriangles(corners, 0);
            clump.bounds = new Bounds(new Vector3(0f, .3f, 0f), new Vector3(1f, .8f, 1f));
            paint = Models.Material("Solid");
            props = new MaterialPropertyBlock();
            props.SetFloat("_Floor", 3f);
        }

        private static void Add(List<Vector3> points, List<Color> colours, Vector3 at, float up)
        {
            points.Add(at);
            colours.Add(new Color(1f, 1f, 1f, up));
        }
    }
}
