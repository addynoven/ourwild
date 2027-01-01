using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// Many copies of models, kept by square cells of the land and drawn instanced, with no game object for
    /// any of them. A cell out of view or too far is skipped whole; each copy left takes the level of detail
    /// its distance asks for. A large world fills and empties cells as the walker moves. All cells' copies of
    /// one model and level go out together, so the number of draw calls follows the models, not the cells.
    /// </summary>
    public sealed class Instances
    {
        public const float CellSize = 16f;
        private const int Batch = 500; // well under what one instanced call takes with two matrices each
        private const int Levels = 4;

        private struct One
        {
            public Matrix4x4 Place;
            public Vector3 At;
            public float Scale, Reach;
        }

        /// <summary>What is seen of one model this frame, from all cells, by level.</summary>
        private sealed class Seen
        {
            public Model Model;
            /// <summary>Grass stands in the ground's own colour whoever draws it (Model.shader, _Floor).</summary>
            public bool Grass;
            /// <summary>Each level has its own box: the near ones lie near, so they are drawn before the far.</summary>
            public readonly Bounds[] Box = new Bounds[Instances.Levels];
            public readonly bool[] Has = new bool[Instances.Levels];
            public readonly List<Matrix4x4>[] Levels = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
            /// <summary>The copies near enough to throw a shadow, in view or not (the PC look).</summary>
            public readonly List<Matrix4x4> Casting = new List<Matrix4x4>();
            public Bounds CastBox;
        }

        private sealed class Kind
        {
            public Seen Seen;
            public float Reach;
            public readonly List<One> Ones = new List<One>();
        }

        private sealed class Cell
        {
            public Bounds Bounds;
            public float Reach;
            /// <summary>How far from the eye, squared, when the cells were last put in order.</summary>
            public float Far;
            public bool Filled;
            public readonly Dictionary<Model, Kind> Kinds = new Dictionary<Model, Kind>();
        }

        private readonly float size;
        private readonly Dictionary<Vector2Int, Cell> cells = new Dictionary<Vector2Int, Cell>();
        private readonly Dictionary<Model, Seen> seen = new Dictionary<Model, Seen>();
        private readonly List<Seen> models = new List<Seen>();
        // Cells given up are filled again further on: no new lists while walking.
        private readonly Stack<Cell> spare = new Stack<Cell>();
        private readonly Plane[] planes = new Plane[6];
        private readonly Matrix4x4[] batch = new Matrix4x4[Batch];
        // The cells from the nearest to the furthest: what stands in front is drawn first and hides the rest.
        private readonly List<Cell> order = new List<Cell>();
        private static readonly Comparison<Cell> Nearer = (a, b) => a.Far.CompareTo(b.Far);
        private Vector3 orderedAt;
        private bool mixed;
        private int waited;

        public Instances(float cell = CellSize) => size = cell;

        /// <summary>Copies standing just here are not drawn: somebody else shows them for now. Null or empty: all are.</summary>
        public HashSet<Vector3> LeftOut { get; set; }

        public int Count { get; private set; }
        /// <summary>Copies drawn by the last <see cref="Draw"/>, and the calls that took.</summary>
        public int Drawn { get; private set; }
        public int Calls { get; private set; }
        /// <summary>
        /// The last part of its reach over which a copy grows out of the ground instead of appearing: 0.2
        /// means from 80 % of the reach inwards it stands full size. 0: it is simply there.
        /// </summary>
        public float Fade { get; set; }
        /// <summary>Above 1 the coarser levels of detail come sooner: for what stands in thousands.</summary>
        public float Detail { get; set; } = 1f;
        /// <summary>What the shader is told about all copies drawn here (the floor's growth says so).</summary>
        public MaterialPropertyBlock Props { get; set; }
        /// <summary>The finest level stands only this near, in metres at a normal view. 0: as far as its size asks.</summary>
        public float Finest { get; set; }
        /// <summary>Beyond this far the air hides everything (<see cref="ForestRules.FogReach"/>): it is not drawn.</summary>
        public float Veil { get; set; } = float.MaxValue;
        /// <summary>False: nothing is left out for the air and the finest level goes as far as it did. For weighing.</summary>
        public static bool Sparing = true;

        public static Vector2Int CellOf(float x, float z) => new Vector2Int(Mathf.FloorToInt(x / CellSize), Mathf.FloorToInt(z / CellSize));

        /// <summary>The cell of this drawer a place lies in.</summary>
        public Vector2Int Key(float x, float z) => new Vector2Int(Mathf.FloorToInt(x / size), Mathf.FloorToInt(z / size));

        /// <summary>
        /// Which level of detail something this big takes at this distance, of as many as it has. The finest
        /// near by, one coarser for every time the distance grows about two and a half times.
        /// </summary>
        public static int Level(float distance, float size, int levels)
        {
            float near = 9f + size * 2.5f;
            int level = distance < near ? 0 : distance < near * 2.3f ? 1 : distance < near * 5f ? 2 : 3;
            return Mathf.Clamp(level, 0, Mathf.Max(0, levels - 1));
        }

        /// <summary>The same, with the finest level kept to what stands nearer than <paramref name="finest"/> metres.</summary>
        public static int Level(float distance, float size, int levels, float metres, float finest)
        {
            int level = Level(distance, size, levels);
            return level == 0 && levels > 1 && finest > 0f && metres >= finest ? 1 : level;
        }

        /// <summary>One more copy. <paramref name="reach"/>: beyond this far it is not drawn.</summary>
        public void Add(Model model, Vector3 at, float yaw, float scale, float reach = 400f) => Add(Key(at.x, at.z), model, at, yaw, scale, reach);

        /// <summary>One more copy, kept with this cell whatever side of its edge it stands on.</summary>
        public void Add(Vector2Int key, Model model, Vector3 at, float yaw, float scale, float reach = 400f)
        {
            if (model == null) return;
            if (!cells.TryGetValue(key, out Cell cell))
            {
                cells[key] = cell = spare.Count > 0 ? spare.Pop() : new Cell();
                order.Add(cell);
                mixed = true;
            }
            if (!cell.Kinds.TryGetValue(model, out Kind kind))
            {
                if (!seen.TryGetValue(model, out Seen all))
                {
                    seen[model] = all = new Seen { Model = model, Grass = ForestRules.IsGrass(model.Name) };
                    models.Add(all);
                }
                cell.Kinds[model] = kind = new Kind { Seen = all };
            }
            kind.Reach = Mathf.Max(kind.Reach, reach);
            cell.Reach = Mathf.Max(cell.Reach, reach);
            kind.Ones.Add(new One { Place = Matrix4x4.TRS(at, Quaternion.Euler(0, yaw, 0), Vector3.one * scale), At = at, Scale = scale, Reach = reach });
            Bounds box = Around(model.Bounds, at, yaw, scale);
            if (cell.Filled) cell.Bounds.Encapsulate(box);
            else cell.Bounds = box;
            cell.Filled = true;
            Count++;
        }

        /// <summary>
        /// The box a copy stands in once it is turned, with some room for the wind. Turned with it, for a
        /// model may lie far from its own foot: a cave's rock begins ten metres away and was left out of the
        /// picture whenever the box stood on the wrong side of the hill.
        /// </summary>
        public static Bounds Around(Bounds own, Vector3 at, float yaw, float scale)
        {
            float sin = Mathf.Sin(yaw * Mathf.Deg2Rad), cos = Mathf.Cos(yaw * Mathf.Deg2Rad);
            Vector3 c = own.center * scale, size = own.size * scale;
            float s = Mathf.Abs(sin), k = Mathf.Abs(cos);
            return new Bounds(at + new Vector3(c.x * cos + c.z * sin, c.y, c.z * cos - c.x * sin),
                new Vector3((size.x * k + size.z * s) * 1.1f, size.y * 1.5f, (size.x * s + size.z * k) * 1.1f) + Vector3.one * .3f);
        }

        /// <summary>Forget a whole cell (it has gone out of the walker's reach).</summary>
        public void Remove(Vector2Int key)
        {
            if (!cells.TryGetValue(key, out Cell cell)) return;
            cells.Remove(key);
            order.Remove(cell);
            Empty(cell);
        }

        /// <summary>Forget everything.</summary>
        public void Clear()
        {
            foreach (Cell cell in cells.Values) Empty(cell);
            cells.Clear();
            order.Clear();
        }

        /// <summary>
        /// Near before far, roughly: put in order again when the eye has gone a quarter of a cell, and now
        /// and then while new cells come.
        /// </summary>
        private void Order(Vector3 eye)
        {
            bool moved = (eye - orderedAt).sqrMagnitude > size * size * .0625f;
            if (!moved && !(mixed && ++waited >= 20)) return;
            mixed = false;
            waited = 0;
            orderedAt = eye;
            for (int i = 0; i < order.Count; i++) order[i].Far = order[i].Bounds.SqrDistance(eye);
            order.Sort(Nearer);
        }

        private void Empty(Cell cell)
        {
            foreach (Kind kind in cell.Kinds.Values)
            {
                Count -= kind.Ones.Count;
                kind.Ones.Clear();
                kind.Reach = 0f;
            }
            cell.Reach = 0f;
            cell.Filled = false;
            spare.Push(cell);
        }

        public void Draw(Camera camera)
        {
            // What is handed over in a frame that is not drawn waits in memory for one that is: a window left behind
            // others for some minutes filled 9 GB with waiting trees and grass (Calm.cs, 2027-01-02).
            if (!OnDemandRendering.willCurrentFrameRender) return;
            GeometryUtility.CalculateFrustumPlanes(camera, planes);
            Vector3 eye = camera.transform.position;
            // A narrow view makes things large: they keep their detail further off.
            float view = Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad / 2f) / Mathf.Tan(Mathf.PI / 6f);
            float zoom = view * Mathf.Max(.1f, Detail);
            float fade = Mathf.Clamp01(Fade);
            float veil = Sparing ? Mathf.Max(0f, Veil) : float.MaxValue, finest = Sparing ? Finest : 0f;
            float veil2 = veil < 1e18f ? veil * veil : float.MaxValue;
            // A phone: nothing behind the air whoever draws it, small things end nearer and coarsen sooner.
            bool phone = PhoneLook.On;
            PhoneTier tier = PhoneDetail.Tier;
            if (phone && Sparing)
            {
                veil = Mathf.Min(veil, AirSeen.Reach(camera));
                veil2 = veil * veil;
            }
            Drawn = 0;
            Calls = 0;
            HashSet<Vector3> out_ = LeftOut != null && LeftOut.Count > 0 ? LeftOut : null;
            Order(eye);
            bool casting = PcLook.Shadows, thinned = PcLook.Simple;
            if (casting) Gather(eye, out_);
            for (int c = 0; c < order.Count; c++)
            {
                Cell cell = order[c];
                if (!cell.Filled) continue;
                float least = cell.Bounds.SqrDistance(eye);
                if (least > cell.Reach * cell.Reach || least > veil2 || !GeometryUtility.TestPlanesAABB(planes, cell.Bounds)) continue;
                foreach (Kind kind in cell.Kinds.Values)
                {
                    List<One> ones = kind.Ones;
                    if (ones.Count == 0) continue;
                    Seen all = kind.Seen;
                    int count = Mathf.Min(Levels, all.Model.Lods.Count);
                    Bounds box = all.Model.Bounds;
                    float tall = box.size.y;
                    // A copy is gone into the air when even its nearest side is.
                    float round = veil2 < float.MaxValue ? box.center.magnitude + box.extents.magnitude : 0f;
                    int hit = 0;
                    for (int i = 0; i < ones.Count; i++)
                    {
                        One one = ones[i];
                        if (out_ != null && out_.Contains(one.At)) continue;
                        // "Graphics: light" in a world with the PC light: every third clump of grass stays away.
                        if (thinned && all.Grass && i % 3 == 0) continue;
                        float far = Vector3.Distance(eye, one.At);
                        float reach = one.Reach, grow = fade, coarser = 1f;
                        if (phone)
                        {
                            float size = tall * one.Scale;
                            reach = PhoneDetail.Reach(one.Reach, size, tier);
                            // What is cut short grows out of the ground too: nothing pops.
                            if (reach < one.Reach) grow = Mathf.Max(fade, PhoneDetail.Grow);
                            coarser = PhoneDetail.Coarser(size, tier);
                        }
                        float full = reach * (1f - grow);
                        if (far >= reach || far - round * one.Scale >= veil) continue;
                        if (far > full)
                        {
                            // Grown from its own foot: nothing appears from one frame to the next.
                            float k = (reach - far) / (reach - full);
                            k = k * k * (3f - 2f * k);
                            one.Place.m00 *= k; one.Place.m10 *= k; one.Place.m20 *= k;
                            one.Place.m01 *= k; one.Place.m11 *= k; one.Place.m21 *= k;
                            one.Place.m02 *= k; one.Place.m12 *= k; one.Place.m22 *= k;
                        }
                        int level = Level(far * zoom * coarser, tall * one.Scale, count, far * view, finest);
                        all.Levels[level].Add(one.Place);
                        hit |= 1 << level;
                    }
                    for (int level = 0; hit != 0 && level < count; level++)
                    {
                        if ((hit & 1 << level) == 0) continue;
                        if (all.Has[level]) all.Box[level].Encapsulate(cell.Bounds);
                        else all.Box[level] = cell.Bounds;
                        all.Has[level] = true;
                    }
                }
            }
            // The finest level of every model first: it stands nearest.
            for (int level = 0; level < Levels; level++)
            for (int m = 0; m < models.Count; m++)
            {
                Seen all = models[m];
                if (!all.Has[level]) continue;
                all.Has[level] = false;
                List<Matrix4x4> places = all.Levels[level];
                Drawn += places.Count;
                Send(all.Model.Lods[level], places, all.Box[level], camera, Props ?? (all.Grass ? GrassProps() : null), ShadowCastingMode.Off);
                places.Clear();
            }
            if (!casting) return;
            foreach (Seen all in models)
            {
                if (all.Casting.Count == 0) continue;
                // A coarser level throws the same shadow for a fraction of the work.
                int level = Mathf.Min(1, all.Model.Lods.Count - 1);
                Send(all.Model.Lods[level], all.Casting, all.CastBox, camera, Props, ShadowCastingMode.ShadowsOnly);
                all.Casting.Clear();
            }
        }

        /// <summary>What is tall enough and near enough to throw a shadow one would see.</summary>
        private void Gather(Vector3 eye, HashSet<Vector3> out_)
        {
            float Far = PcLook.ShadowFar * .75f;
            const float Low = .7f;
            for (int c = 0; c < order.Count; c++)
            {
                Cell cell = order[c];
                if (!cell.Filled || cell.Bounds.SqrDistance(eye) > Far * Far) continue;
                foreach (Kind kind in cell.Kinds.Values)
                {
                    Seen all = kind.Seen;
                    if (all.Grass) continue;
                    float tall = all.Model.Bounds.size.y;
                    foreach (One one in kind.Ones)
                    {
                        if (tall * one.Scale < Low || (one.At - eye).sqrMagnitude > Far * Far || out_ != null && out_.Contains(one.At)) continue;
                        if (all.Casting.Count == 0) all.CastBox = cell.Bounds;
                        else all.CastBox.Encapsulate(cell.Bounds);
                        all.Casting.Add(one.Place);
                    }
                }
            }
        }

        private static MaterialPropertyBlock grassProps;

        private static MaterialPropertyBlock GrassProps()
        {
            if (grassProps != null) return grassProps;
            grassProps = new MaterialPropertyBlock();
            grassProps.SetFloat("_Floor", 1f);
            return grassProps;
        }

        private void Send(List<ModelPart> parts, List<Matrix4x4> places, Bounds bounds, Camera camera, MaterialPropertyBlock props, ShadowCastingMode cast)
        {
            for (int p = 0; p < parts.Count; p++)
            {
                ModelPart part = parts[p];
                int subs = part.Mesh.subMeshCount;
                bool plain = part.Local.isIdentity;
                // The places of a batch are worked out once for all its sub-meshes (trunk and leaves), and
                // not at all for a part that sits where its model does: thousands of trees every frame.
                for (int from = 0; from < places.Count; from += Batch)
                {
                    int n = Mathf.Min(Batch, places.Count - from);
                    if (plain) places.CopyTo(from, batch, 0, n);
                    else
                        for (int i = 0; i < n; i++) batch[i] = places[from + i] * part.Local;
                    for (int sub = 0; sub < subs; sub++)
                    {
                        var how = new RenderParams(part.Materials[Mathf.Min(sub, part.Materials.Length - 1)])
                        {
                            camera = camera,
                            worldBounds = bounds,
                            shadowCastingMode = cast,
                            receiveShadows = false,
                            lightProbeUsage = LightProbeUsage.Off,
                            matProps = props
                        };
                        Graphics.RenderMeshInstanced(how, part.Mesh, sub, batch, n);
                        Calls++;
                    }
                }
            }
        }
    }

    /// <summary>
    /// How far the air let a camera see in the picture it made last. What is drawn is chosen before the
    /// picture, and some air is only set just before it (a cave darkens then, Caves.Darken), so the numbers
    /// are read when the picture is done and used for the next one, with a little to spare for a frame's change.
    /// </summary>
    public static class AirSeen
    {
        /// <summary>The reach is taken this much longer: the air of the next picture may be a little thinner.</summary>
        public const float Spare = 1.15f;
        private static readonly int FogStart = Shader.PropertyToID("_FogStart"), FogDensity = Shader.PropertyToID("_FogDensity"),
            Weather = Shader.PropertyToID("_Weather"), SkyLook = Shader.PropertyToID("_SkyLook"),
            DreamAir = Shader.PropertyToID("_DreamAir");
        private static Camera watched;
        private static float reach;
        private static int frame = -9;
        private static bool hooked;

        /// <summary>Metres this camera sees through the air now. Ask once a frame, before drawing.</summary>
        public static float Reach(Camera camera)
        {
            if (!hooked)
            {
                hooked = true;
                RenderPipelineManager.endCameraRendering += Done;
            }
            bool known = watched == camera && Time.frameCount - frame <= 2;
            watched = camera;
            return ForestRules.Spared(known ? reach : Now(), Spare);
        }

        // The soft fog keeps what is near thin however dense it is (Air.hlsl, HazeSlow): nothing may be left out there.
        private static float Now() => Math.Max(Shader.GetGlobalVector(DreamAir).z > 0f ? 75f : 0f,
            ForestRules.FogReach(Shader.GetGlobalFloat(FogStart), Shader.GetGlobalFloat(FogDensity),
                Shader.GetGlobalVector(Weather).x * Shader.GetGlobalVector(SkyLook).y));

        private static void Done(ScriptableRenderContext context, Camera camera)
        {
            if (camera != watched) return;
            reach = Now();
            frame = Time.frameCount;
        }
    }

    /// <summary>The trees the models give.</summary>
    public enum ForestTree
    {
        PineTallA, PineTallB, PineTallC, PineThin, PineYoungA, PineYoungB, Birch, Larch, PineBroken, PineFallen
    }

    /// <summary>
    /// Which model stands on which spot of the woods, how tall, and how much grows under it. Plain numbers
    /// only, the same for ever for the same world. It lives beside <see cref="Instances"/> because the tests
    /// see this assembly and not the land's; the drawing is Land/ForestView.
    /// </summary>
    public static class ForestRules
    {
        /// <summary>Trees of the forest that shake under an axe, by their foot: the game draws these itself meanwhile.</summary>
        public static readonly HashSet<Vector3> Shaking = new HashSet<Vector3>();

        /// <summary>How far trees, the larger things of the floor and its small growth are drawn.</summary>
        public const float TreeFar = 420f, MidFar = 130f, FloorFar = 46f;
        /// <summary>The share of that reach over which they grow in.</summary>
        public const float TreeFade = .16f, MidFade = .22f, FloorFade = .22f;
        /// <summary>A grown tree stands this tall, so that one feels small under it.</summary>
        public const float TallMin = 14f, TallMax = 26f;
        /// <summary>A tree stands in its finest level only this near: beyond, no eye tells it from the next.</summary>
        public const float TreeFine = 25f;
        /// <summary>What the far air leaves of a thing when it is no longer drawn: 3 in 100.</summary>
        public const float FogLeft = .03f;

        /// <summary>
        /// How far a thing is seen through the air, in metres: where the far colour has taken all but
        /// <paramref name="left"/> of it. The numbers are the air's own of this hour and place (Air.hlsl,
        /// HazeSlow: 1 - exp(-((d - start) * density * (1 + rain)) ^ 1.15)), so a cave's thick air ends the
        /// woods a few steps behind its mouth. No end where there is no fog.
        /// </summary>
        public static float FogReach(float start, float density, float rain = 0f, float left = FogLeft)
        {
            float thick = density * (1f + Math.Max(0f, rain));
            if (!(thick > 1e-6f) || !(left > 0f) || left >= 1f) return float.MaxValue;
            return start + (float)Math.Pow(-Math.Log(left), 1.0 / 1.15) / thick;
        }

        /// <summary>A reach with some to spare; no end stays no end.</summary>
        public static float Spared(float reach, float spare) => reach >= float.MaxValue / 4f ? float.MaxValue : reach * Math.Max(1f, spare);

        /// <summary>The share of the grown trees that stand all the way to the far fog.</summary>
        public const float FarShare = .28f;
        /// <summary>What Scatter made lower than this is a young tree in a gap.</summary>
        public const float Young = 8.5f;
        /// <summary>The trodden middle of the way, and where the growth beside it is whole again.</summary>
        public const float PathBare = 1.3f, PathEdge = 4.5f;
        public static readonly string[] TreeNames =
        {
            "PineTallA", "PineTallB", "PineTallC", "PineThin", "PineYoungA", "PineYoungB", "Birch", "Larch", "PineBroken", "PineFallen"
        };

        /// <summary>A number from 0 to 1 that belongs to this id and this question for ever.</summary>
        public static float Unit(long id, int salt)
        {
            ulong z = (ulong)id * 0x9E3779B97F4A7C15UL + (ulong)(salt + 1) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return (uint)((z ^ (z >> 31)) >> 40) / 16777216f;
        }

        /// <summary>The id of a spot on a grid of its kind, as Scatter names its own.</summary>
        public static long SpotId(int kind, int gx, int gz) => ((long)kind << 48) ^ ((long)(gx + 100000) << 24) ^ (uint)(gz + 100000);

        /// <summary>Where the spot lies in its square of the grid.</summary>
        public static void SpotAt(int seed, long id, int gx, int gz, float gap, out float x, out float z)
        {
            x = (gx + .5f + (Unit(id, seed * 2 + 101) - .5f) * .9f) * gap;
            z = (gz + .5f + (Unit(id, seed * 2 + 102) - .5f) * .9f) * gap;
        }

        /// <summary>
        /// Which of the three old pines: read from the spot's place on its grid, so that the four spots next
        /// to it always get another one.
        /// </summary>
        public static int Variant(long id)
        {
            long gx = (id >> 24) & 0xFFFFFF, gz = id & 0xFFFFFF;
            return (int)((gx + 2 * gz) % 3);
        }

        /// <summary>
        /// The tree of a spot. <paramref name="edge"/>: 0 deep in the woods, 1 at their rim, in a gap or by
        /// the water. Old tall pines deep inside, birch and larch at the edges, a broken or fallen one here
        /// and there, young ones where Scatter kept the tree small.
        /// </summary>
        public static ForestTree Tree(int look, float height, float edge, long id)
        {
            float r = Unit(id, 1);
            if (look >= Planting.PineLooks) return r < .7f ? ForestTree.Birch : ForestTree.Larch;
            if (r < .025f) return ForestTree.PineBroken;
            if (r < .04f) return ForestTree.PineFallen;
            if (height < Young) return Unit(id, 2) < .5f ? ForestTree.PineYoungA : ForestTree.PineYoungB;
            float e = Unit(id, 3);
            if (edge > .5f)
            {
                if (e < .3f * edge) return ForestTree.Larch;
                if (e < .5f * edge) return ForestTree.Birch;
                if (e < .7f * edge) return ForestTree.PineThin;
            }
            else if (e < .1f) return ForestTree.PineThin;
            return (ForestTree)Variant(id);
        }

        /// <summary>How tall it stands, in metres; for a fallen one how long it lies.</summary>
        public static float Tall(ForestTree look, float height, float edge, long id)
        {
            float u = Unit(id, 4);
            switch (look)
            {
                case ForestTree.PineYoungA:
                case ForestTree.PineYoungB: return 5f + 4f * u;
                case ForestTree.PineBroken: return 7f + 5f * u;
                case ForestTree.PineFallen: return 13f + 6f * u;
                case ForestTree.Birch: return TallMin + 5f * u;
                case ForestTree.Larch: return 16f + 7f * u;
                case ForestTree.PineThin: return 16f + 8f * u;
            }
            // What the brush asked for still shows: its tall pines are the tallest here too. Deep inside they are older.
            float asked = Clamp01((height - 9f) / 11f);
            float tall = TallMin + (TallMax - TallMin) * (asked * .55f + u * .45f) * (1f - .2f * Clamp01(edge)) + 2f * (1f - Clamp01(edge));
            return Math.Max(TallMin, Math.Min(TallMax, tall));
        }

        /// <summary>Is this a grown tree, one of those that stand 14 to 26 m?</summary>
        public static bool Grown(ForestTree look) =>
            look != ForestTree.PineYoungA && look != ForestTree.PineYoungB && look != ForestTree.PineBroken && look != ForestTree.PineFallen;

        /// <summary>
        /// How far this tree is drawn. Every fourth grown one stands to the far fog; the others give way one
        /// by one between 130 and 330 m, where trunk hides trunk anyway, so the far woods cost a third. Small
        /// and broken ones are not seen from far.
        /// </summary>
        public static float TreeReach(ForestTree look, long id)
        {
            float u = Unit(id, 9);
            if (!Grown(look)) return 110f + 120f * u;
            return u < FarShare ? TreeFar : 130f + (u - FarShare) / (1f - FarShare) * 200f;
        }

        /// <summary>How thick the woods are painted here: the chance of a tree on a spot, 0 to 1.</summary>
        public static float Wood(WorldData world, float x, float z)
        {
            // The woods beyond the walking ground are never painted and always thick.
            if (x * x + z * z > world.WalkRadius * world.WalkRadius) return 1f;
            float sum = 0f;
            List<PaintLayer> painted = world.Painted;
            for (int i = 0; i < painted.Count; i++)
            {
                BrushRecipe recipe = painted[i].Recipe;
                if (recipe == null) continue;
                Growth[] grows = recipe.Grows;
                for (int g = 0; g < grows.Length; g++)
                {
                    if (grows[g].Kind != GrowKind.Pine) continue;
                    sum += painted[i].Sample(x, z) / 255f * grows[g].Density;
                    break;
                }
            }
            return Math.Min(1f, sum);
        }

        /// <summary>
        /// How much at the rim of the woods one spot is, as the forest's drawing reads it: from the thinnest the
        /// woods are on an 8 m grid round it, and light trees stand by the water.
        /// </summary>
        public static float EdgeAt(WorldData world, float x, float z)
        {
            const float step = 8f;
            float cx = (float)Math.Round(x / step) * step, cz = (float)Math.Round(z / step) * step, least = 1f;
            for (int j = -1; j <= 1; j++)
            for (int i = -1; i <= 1; i++)
                least = Math.Min(least, Wood(world, cx + i * step, cz + j * step));
            float edge = Edge(least);
            return world.Sample(Layer.Water, x, z) > 30f ? Math.Max(edge, .8f) : edge;
        }

        /// <summary>The edge of the woods, from the thinnest they are around a spot.</summary>
        public static float Edge(float leastWood) => 1f - Clamp01(leastWood / .3f);

        /// <summary>
        /// How much of the small growth stays, 0 to 1: nothing on the trodden way and where people live,
        /// thin beside them, all of it in the wild.
        /// </summary>
        public static float Open(WorldData world, ForestPath path, float x, float z)
        {
            float keep = 1f;
            List<MapPlace> spots = world.Spots;
            for (int i = 0; i < spots.Count; i++)
            {
                MapPlace place = spots[i];
                if (place.Type == PlaceType.Lake || place.Type == PlaceType.BerryPatch || place.Type == PlaceType.MushroomWood || place.Type == PlaceType.Clearing) continue;
                float dx = x - place.X, dz = z - place.Z, bare = place.Radius * .6f, whole = place.Radius + 4f;
                float d2 = dx * dx + dz * dz;
                if (d2 >= whole * whole) continue;
                keep = Math.Min(keep, Smooth(bare, whole, (float)Math.Sqrt(d2)));
            }
            List<Cabin> cabins = world.Cabins;
            for (int i = 0; i < cabins.Count; i++)
            {
                float dx = x - cabins[i].X, dz = z - cabins[i].Z, d2 = dx * dx + dz * dz;
                if (d2 < 12f * 12f) keep = Math.Min(keep, Smooth(6f, 12f, (float)Math.Sqrt(d2)));
            }
            if (path != null && keep > 0f) keep = Math.Min(keep, Smooth(PathBare, PathEdge, path.Distance(x, z)));
            return keep;
        }

        /// <summary>The grass of a spot: long in the open, short under the trees and where it is low anyway.</summary>
        public static string Grass(float height, float wood, long id)
        {
            if (height < .5f || wood > .25f) return "GrassShort";
            float r = Unit(id, 5);
            return r < .34f ? "GrassTallA" : r < .67f ? "GrassTallB" : "GrassTallC";
        }

        /// <summary>How much of its size a copy has at this distance: full inside, growing in over the last part of its reach.</summary>
        public static float Shown(float distance, float reach, float fade)
        {
            if (distance >= reach) return 0f;
            float full = reach * (1f - fade);
            return distance <= full ? 1f : Smooth(0f, 1f, (reach - distance) / (reach - full));
        }

        /// <summary>A model of grass, by its name: its colour is the ground's.</summary>
        public static bool IsGrass(string model) => model != null && model.StartsWith("Grass", StringComparison.Ordinal);

        /// <summary>
        /// The share of the clumps of the near lawn that stand: all of them in the open, half on a steep or
        /// wet bank, a fifth deep under old trees, none in the trodden middle of the way.
        /// </summary>
        public static float Lawn(float wood, float way, bool bank) => Carpet(wood, way) * (bank ? .5f : 1f);

        /// <summary>The size of a clump of the near lawn: 0.24 m high and 0.5 m across at 1.</summary>
        public static float LawnScale(long id) => .7f + .6f * Unit(id, 4);

        /// <summary>
        /// Where the foot of a wide thing belongs, turned by so many degrees and reaching so far to its two sides: the
        /// lowest ground under its rim. On a slope it goes into the hill, and nothing hangs in the air downhill.
        /// </summary>
        public static float Foot(WorldData world, float x, float z, float yaw, float halfX, float halfZ)
        {
            double turn = yaw * Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), low = world.Height(x, z);
            // Small things: their four sides are enough.
            int step = Math.Max(halfX, halfZ) > .8f ? 1 : 2;
            for (int i = 0; i < 8; i += step)
            {
                float lx = (float)Math.Sin(i * Math.PI / 4) * halfX, lz = (float)Math.Cos(i * Math.PI / 4) * halfZ;
                low = Math.Min(low, world.Height(x + lx * cos + lz * sin, z - lx * sin + lz * cos));
            }
            return low;
        }

        /// <summary>The bush is small and thin: it stands three or four together, a third sunk into the grass.</summary>
        public const float BushSunk = .32f, BushLargest = 1.35f;
        public static int BushGroup(long id) => 3 + (int)(Unit(id, 3) * 2f);

        /// <summary>Tall grass on foot is knee-high at most.</summary>
        public const float KneeHigh = .5f;
        /// <summary>The middle of the way where no grass card stands, and where the carpet is whole again.</summary>
        public const float WayBare = .6f, WayEdge = 2.4f;

        /// <summary>How tall a tuft of a group stands.</summary>
        public static float TuftTall(long id) => .26f + (KneeHigh - .26f) * Unit(id, 4);

        /// <summary>
        /// The chance of a group of tall tufts on its spot: thick at the edge of a clearing, under the first
        /// trees and at the water, few in the open middle, none deep under old trees.
        /// </summary>
        public static float Tufts(float wood, bool wet)
        {
            float edge = Smooth(.02f, .12f, wood) * (1f - Smooth(.4f, .7f, wood));
            float chance = .16f + .6f * edge;
            if (wet) chance = Math.Max(chance, .7f);
            return chance * (1f - Smooth(.6f, .85f, wood));
        }

        /// <summary>
        /// The share of the grass carpet that stays: all of it in the open, a fifth deep under old trees,
        /// where moss and needles lie, and none in the trodden middle of the way.
        /// </summary>
        public static float Carpet(float wood, float way) => (1f - .8f * Smooth(.45f, .8f, wood)) * Smooth(WayBare, WayEdge, way);

        /// <summary>
        /// Under the cabin, its rooms, its deck or its pier, or on the stone floor of a ruin? Nothing grows up
        /// through boards and slabs. For one question; for thousands of blades gather the <see cref="Houses"/> once.
        /// </summary>
        public static bool Roofed(WorldData world, float x, float z)
        {
            foreach (Cabin cabin in world.Cabins)
                if (new HouseFloor(cabin.X, cabin.Z, cabin.Yaw, 0).Under(x, z))
                    return true;
            foreach (MapPlace place in world.Spots)
                if (HouseFloor.Of(place, out HouseFloor floor) && floor.Under(x, z))
                    return true;
            return false;
        }

        /// <summary>The floors of a world, gathered once.</summary>
        public static void Houses(WorldData world, List<HouseFloor> into)
        {
            into.Clear();
            foreach (Cabin cabin in world.Cabins) into.Add(new HouseFloor(cabin.X, cabin.Z, cabin.Yaw, 0));
            foreach (MapPlace place in world.Spots)
                if (HouseFloor.Of(place, out HouseFloor floor))
                    into.Add(floor);
        }

        public static bool Roofed(List<HouseFloor> houses, float x, float z)
        {
            for (int i = 0; i < houses.Count; i++)
                if (houses[i].Under(x, z))
                    return true;
            return false;
        }

        /// <summary>
        /// Where the carpet of grass cards ends on foot, for lawns shown to <paramref name="grassFar"/>: whole
        /// up to x, gone by y, and z is how many metres apart single cards give up, so that there is no line.
        /// </summary>
        public static void CarpetEdge(float grassFar, out float whole, out float gone, out float spread)
        {
            gone = Math.Max(8f, grassFar - 12f);
            whole = Math.Max(gone - 18f, gone * .6f);
            spread = Math.Min(12f, whole * .4f);
        }

        private static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        private static float Smooth(float from, float to, float v)
        {
            float t = Clamp01((v - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>
    /// A floor nothing grows through: the cabin's with its rooms, what a ruin has left of its own, or the hole in
    /// the land before a cave, where a lawn would hang in the air.
    /// </summary>
    public readonly struct HouseFloor
    {
        private readonly float x, z, cos, sin;
        private readonly int kind; // 0 the cabin, 1 the chapel, 2 the old house, 3 a cave's mouth

        public HouseFloor(float x, float z, float yaw, int kind)
        {
            this.x = x;
            this.z = z;
            this.kind = kind;
            double turn = yaw * Math.PI / 180;
            cos = (float)Math.Cos(turn);
            sin = (float)Math.Sin(turn);
        }

        /// <summary>The floor of this place, if it has one: a wall, an arch, a ring of stones and a well have none.</summary>
        public static bool Of(in MapPlace place, out HouseFloor floor)
        {
            int kind = place.Type == PlaceType.Cabin ? 0 : place.Type == PlaceType.Cave ? 3
                : place.Type == PlaceType.Ruin && place.Look >= 0 && place.Look <= 1 ? 1 + place.Look : -1;
            floor = kind >= 0 ? new HouseFloor(place.X, place.Z, place.Yaw, kind) : default;
            return kind >= 0;
        }

        /// <summary>
        /// The cabin's measures are those of adventure-parts.md (house, rooms and deck in one box, the pier before
        /// it), a ruin's those of the slabs in RuinChapel and RuinHouse, a cave's those of the hole in its plan with
        /// room for a tuft beside it.
        /// </summary>
        public bool Under(float px, float pz)
        {
            float dx = px - x, dz = pz - z;
            if (dx * dx + dz * dz > 17f * 17f) return false;
            float lx = dx * cos - dz * sin, lz = dx * sin + dz * cos;
            if (kind == 1) return lx > -3.7f && lx < 3.7f && lz > -5.7f && lz < 5.7f;
            if (kind == 2) return lx > -3.25f && lx < 3.25f && lz > -2.38f && lz < 2.9f;
            if (kind == 3) return lx > -2.5f && lx < 2.5f && lz > -8f && lz < .5f;
            return lx > -8.4f && lx < 5.9f && lz > -7.4f && lz < 7.2f || lx > -3.4f && lx < 3.6f && lz >= 7.2f && lz < 14.4f;
        }
    }

    /// <summary>
    /// The way the walker takes from where they start to the cabin and on to the lake: a line that sways a
    /// little, as feet would have made it, kept free of what grows on the floor.
    /// </summary>
    public sealed class ForestPath
    {
        private const float Step = 4f, Beside = 8f;
        // Pieces of the way: ax, az, bx, bz.
        private readonly List<float> pieces = new List<float>();
        private float minX = float.MaxValue, minZ = float.MaxValue, maxX = float.MinValue, maxZ = float.MinValue;

        public int Pieces => pieces.Count / 4;

        /// <summary>Where a piece of the way begins.</summary>
        public void Piece(int index, out float x, out float z)
        {
            x = pieces[index * 4];
            z = pieces[index * 4 + 1];
        }
        /// <summary>The most a leg leaves the straight line, in metres.</summary>
        public static float Sway(float length) => Math.Min(9f, length * .07f);

        /// <summary>From the start to the cabin, and from there to the shore of the nearest lake.</summary>
        public static ForestPath Of(WorldData world)
        {
            var path = new ForestPath();
            if (!Spots.First(world, PlaceType.Cabin, out MapPlace cabin)) return path;
            if (Spots.First(world, PlaceType.Start, out MapPlace start)) path.Leg(start.X, start.Z, cabin.X, cabin.Z, world.Seed);
            if (Spots.Nearest(world, PlaceType.Lake, cabin.X, cabin.Z, out MapPlace lake, out float far) && far > lake.Radius + 2f)
            {
                float to = (far - lake.Radius * .9f) / far;
                path.Leg(cabin.X, cabin.Z, cabin.X + (lake.X - cabin.X) * to, cabin.Z + (lake.Z - cabin.Z) * to, world.Seed + 7);
            }
            return path;
        }

        /// <summary>One leg: it begins and ends exactly where asked and sways between.</summary>
        public void Leg(float ax, float az, float bx, float bz, int seed)
        {
            float dx = bx - ax, dz = bz - az, length = (float)Math.Sqrt(dx * dx + dz * dz);
            if (length < 2f) return;
            int n = Math.Max(2, (int)(length / Step));
            float nx = -dz / length, nz = dx / length, sway = Sway(length) / 1.5f, phase = Math.Abs(seed % 628) / 100f;
            float px = ax, pz = az;
            for (int i = 1; i <= n; i++)
            {
                float t = i / (float)n;
                double bend = Math.Sin(t * Math.PI) * (Math.Sin(t * length * .045 + phase) + .5 * Math.Sin(t * length * .11 + phase * 1.7)) * sway;
                float x = i == n ? bx : ax + dx * t + nx * (float)bend, z = i == n ? bz : az + dz * t + nz * (float)bend;
                pieces.Add(px);
                pieces.Add(pz);
                pieces.Add(x);
                pieces.Add(z);
                minX = Math.Min(minX, Math.Min(px, x));
                maxX = Math.Max(maxX, Math.Max(px, x));
                minZ = Math.Min(minZ, Math.Min(pz, z));
                maxZ = Math.Max(maxZ, Math.Max(pz, z));
                px = x;
                pz = z;
            }
        }

        /// <summary>Metres from the middle of the way; very far for everything not beside it.</summary>
        public float Distance(float x, float z)
        {
            if (x < minX - Beside || x > maxX + Beside || z < minZ - Beside || z > maxZ + Beside) return float.MaxValue;
            float least = float.MaxValue;
            for (int i = 0; i < pieces.Count; i += 4)
            {
                float ax = pieces[i], az = pieces[i + 1], dx = pieces[i + 2] - ax, dz = pieces[i + 3] - az;
                float along = ((x - ax) * dx + (z - az) * dz) / Math.Max(1e-6f, dx * dx + dz * dz);
                along = along < 0f ? 0f : along > 1f ? 1f : along;
                float ox = x - ax - dx * along, oz = z - az - dz * along, d2 = ox * ox + oz * oz;
                if (d2 < least) least = d2;
            }
            return least > Beside * Beside ? float.MaxValue : (float)Math.Sqrt(least);
        }
    }
}
