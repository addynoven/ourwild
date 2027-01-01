using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>
    /// The painted world on stage, in square chunks, so that a dab of the brush rebuilds only what it
    /// touched. Plants that were not there before grow in softly.
    /// </summary>
    public sealed partial class WorldView
    {
        private const int Chunk = 32;
        private const int GrassChunk = 16;
        /// <summary>Patches and lawns each way of the world shown.</summary>
        private int Chunks, GrassChunks;
        private const float AlreadyThere = -10f;
        /// <summary>How far out the land beyond the grid reaches.</summary>
        private float Outer => world.Half + 138f;
        /// <summary>How far grass is shown; a slow machine draws it in closer.</summary>
        public float GrassFar { get; set; } = 62f;
        private const int Sectors = 8;
        private const float RoomNear = 26f, RoomFar = 34f;

        private sealed class Patch
        {
            public GameObject Root;
            public Mesh Ground, Trees, Tops, Plants, Rocks, Shade, Crags;
            // The painted cards, which give way to models on foot (ForestCards).
            public GameObject TreeCards, TopCards, PlantCards, RockCards;
            public Dictionary<long, float> Births = new Dictionary<long, float>(), Before = new Dictionary<long, float>();
            public bool Built, FarRock;
            // A big world builds a patch in pieces, in full or simpler.
            public bool Stale, Full;
            public int Stage;
        }

        private sealed class Lawn
        {
            public GameObject Root;
            public Mesh Mesh;
            public Dictionary<long, float> Births = new Dictionary<long, float>(), Spare = new Dictionary<long, float>();
            public bool Stale = true, Built;
        }

        private readonly Kit kit;
        private readonly Transform root;
        private Patch[] patches = new Patch[0];
        private Lawn[] lawns = new Lawn[0];
        private readonly HashSet<int> dirty = new HashSet<int>();
        // Cliff rock has its own list: it looks further than the ground and is rebuilt after it, a patch a frame.
        private readonly HashSet<int> craggy = new HashSet<int>();
        /// <summary>The square of cliffs in the making, and the seconds of a frame it may take: on foot, and from above.</summary>
        private readonly CragView.Work rockWork = new CragView.Work();
        private int rockOf;
        private Patch rockPatch;
        private const double RockTime = .0015, RockTimeAbove = .008;
        private const float RockReach = 16f, RockNear = 56f, RockFar = 72f;
        private const int FlatChecks = 8;
        private float touched = -10f;
        private int rockQuality = Quality.Step;
        private readonly List<GameObject> frame = new List<GameObject>();
        private readonly List<GameObject> cabins = new List<GameObject>();
        private readonly List<Transform> cabinDoors = new List<Transform>();
        private readonly Dictionary<int, RoomView> rooms = new Dictionary<int, RoomView>();
        private readonly List<(Vector3 at, Quaternion turn)> cabinSpots = new List<(Vector3, Quaternion)>();
        private readonly List<Plant> plants = new List<Plant>();
        private readonly List<Rock> rocks = new List<Rock>();
        private readonly CardMesh cards = new CardMesh();
        private readonly ShadeMesh blobs = new ShadeMesh();
        private Texture2D shade;
        private Color32[] shadePixels;
        // The shade and leaf pictures: their cells each way and where their corner lies, in cells of the world.
        private int windowSize, windowX, windowZ;
        // What the brushes make of the ground, gathered from their tiles before the shade is worked out.
        private byte[] woods, golden, stony;
        private readonly GameObject specks, rays;
        // Where the birches stand, patch by patch, and the shade they alone cast: there the leaves lie in autumn.
        private readonly Dictionary<int, List<Vector2>> birches = new Dictionary<int, List<Vector2>>();
        private Texture2D leafShade;
        private byte[] leafPixels, leafNext;
        private bool leavesStale, leafBusy;
        private readonly Round<int> leafRound = new Round<int>();
        private System.Action<int> leafOne;
        /// <summary>Time a frame for gathering where the leaves lie, in milliseconds.</summary>
        private const double LeafBudget = 1.0;
        private WorldData world;
        private bool cabinsStale;
        private readonly CoastView coast = new CoastView();
        private readonly ThingsView things;
        private readonly BeachFindsView finds;
        private float horizonAt = -1f;

        public int TreeCount { get; private set; }
        /// <summary>Patches still to be rebuilt.</summary>
        public int Waiting => dirty.Count;

        public WorldView(Kit kit, WorldData world)
        {
            this.kit = kit;
            root = new GameObject("World").transform;
            Shader.SetGlobalFloat("_HasLeafMap", 1f);
            Shader.SetGlobalFloat("_SunPatch", 0f);
            // The sheet of water lies under all the land: drawn after the ground, a phone shades only what shows.
            if (PhoneLook.On) kit.Water.renderQueue = 2100;
            things = new ThingsView(kit, root);
            finds = new BeachFindsView(kit, root);
            Kit.Show(root, "Water", CoastView.SeaMesh(WorldData.WaterLevel), kit.Water);
            specks = Kit.Show(root, "Specks", Specks(), kit.Speck);
            rays = Kit.Show(root, "Rays", Rays(), kit.Ray);
            Load(world);
        }

        /// <summary>Show a whole world, as it is, with nothing growing in.</summary>
        public void Load(WorldData next)
        {
            foreach (float _ in Loading(next)) { }
        }

        /// <summary>
        /// The same a piece at a time, for a screen with a bar; each value is the share done. The first step leaves
        /// nothing of the world before. Until the last nothing else of this view may be asked.
        /// <paramref name="focus"/>: where one will look from, asked when the shade is made.
        /// </summary>
        public IEnumerable<float> Loading(WorldData next, System.Func<Vector3> focus = null)
        {
            PcLook.Show(next.Look);
            kit.Shape();
            PcLook.Land = (x, z) => Mathf.Max(next.Height(x, z), WorldData.WaterLevel);
            if (streaming != null || world != null && patches.Length != next.Size / Chunk * (next.Size / Chunk)) Drop();
            world = next;
            distant = next.Afar();
            Resize();
            birches.Clear();
            leavesStale = true;
            leafBusy = false;
            foreach (GameObject go in frame) Discard(go);
            frame.Clear();
            horizonAt = -1f;
            yield return 0f;
            forest.Load(world);
            yield return .02f;
            coast.Load(world);
            yield return .06f;
            finds.Load(world);
            yield return .08f;
            if (world.Big)
                foreach (float share in LoadingBig()) yield return .08f + .32f * share;
            else for (int i = 0; i < patches.Length; i++)
            {
                patches[i] ??= new Patch();
                patches[i].Built = false;
                if (patches[i].Crags != null) patches[i].Crags.Clear();
                dirty.Add(i);
                craggy.Add(i);
            }
            if (!world.Big) for (int i = 0; i < lawns.Length; i++)
            {
                lawns[i] ??= new Lawn();
                lawns[i].Stale = true;
                lawns[i].Built = false;
                if (lawns[i].Root != null) lawns[i].Root.SetActive(false);
            }
            foreach (float share in Framing()) yield return .4f + .3f * share;
            // 225 to 318 m in the small world, a little before its last land (Outer). Fixed at that, a large one was white from there on.
            float haze = world.Huge ? WorldData.BigSize / 2f - WorldData.WalkMargin : world.WalkRadius;
            Shader.SetGlobalVector("_LandEnd", new Vector4(haze + 60f, haze + 153f));
            Shader.SetGlobalVector("_ShadeRect", new Vector4(-world.Half, -world.Half, 1f / world.Size, 0));
            if (world.Huge) coast.Follow(Vector3.zero, true);
            // The shade of a big world lies round the eye from the start, so that it is not made twice.
            if (world.Big && focus != null)
            {
                windowX = Wanted(focus().x);
                windowZ = Wanted(focus().z);
            }
            Aim(windowX, windowZ);
            foreach (float share in Shading(new Area { MinX = -world.Half, MinZ = -world.Half, MaxX = world.Half, MaxZ = world.Half }))
                yield return .7f + .3f * share;
            cabinsStale = true;
        }

        /// <summary>Arrays and pictures for a world of this size; kept while the size stays.</summary>
        private void Resize()
        {
            Chunks = world.Size / Chunk;
            GrassChunks = world.Size / GrassChunk;
            if (patches.Length != Chunks * Chunks) patches = new Patch[Chunks * Chunks];
            if (lawns.Length != GrassChunks * GrassChunks || world.Big) lawns = new Lawn[GrassChunks * GrassChunks];
            int size = world.Big ? Window : world.Size;
            windowX = windowZ = world.Big ? (world.Size - Window) / 2 : 0;
            if (size == windowSize) return;
            windowSize = size;
            if (shade != null) Object.Destroy(shade);
            if (leafShade != null) Object.Destroy(leafShade);
            shade = new Texture2D(size, size, TextureFormat.RGBA32, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            leafShade = new Texture2D(size, size, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            Shader.SetGlobalTexture("_ShadeMap", shade);
            Shader.SetGlobalTexture("_LeafMap", leafShade);
            Shader.SetGlobalVector("_ShadeRect", new Vector4(-world.Half, -world.Half, 1f / world.Size, 0));
            shadePixels = new Color32[size * size];
            leafPixels = new byte[size * size];
            leafNext = new byte[size * size];
            int wide = size + 2 * (Margin + 4);
            woods = new byte[wide * wide];
            golden = new byte[wide * wide];
            stony = new byte[wide * wide];
        }

        /// <summary>Something in this area was painted.</summary>
        public void Touch(Area area)
        {
            if (area.Empty) return;
            const float spill = 2f; // plants look a little beyond their own cell
            if (coast.Touch(area, out Area moved)) horizonAt = Time.time + .4f;
            area.Add(moved);
            finds.Touch(area);
            forest.Touch(area);
            touched = Time.time;
            if (world.Big) TouchBig(area, spill);
            else
            {
                Mark(area, spill, Chunk, Chunks, i => dirty.Add(i));
                Mark(area, RockReach, Chunk, Chunks, i => craggy.Add(i));
            }
            Mark(area, spill, GrassChunk, GrassChunks, i =>
            {
                if (lawns[i] != null) lawns[i].Stale = true;
            });
            Shade(area);
            cabinsStale = true;
        }

        private void Mark(Area area, float spill, int size, int count, System.Action<int> mark)
        {
            int Index(float v) => Mathf.Clamp(Mathf.FloorToInt((v + world.Half) / size), 0, count - 1);
            for (int z = Index(area.MinZ - spill); z <= Index(area.MaxZ + spill); z++)
            for (int x = Index(area.MinX - spill); x <= Index(area.MaxX + spill); x++)
                mark(z * count + x);
        }

        /// <summary>
        /// Once a frame: rebuild a few stale patches, nearest first, and keep the grass around
        /// <paramref name="focus"/>.
        /// </summary>
        public void Tick(Vector3 focus, Camera camera, bool onGround, int budget = 6, bool indoors = false)
        {
            // Set down far from where one stood (a night out that ends in bed): what lies round the new place stands
            // at once, or one would look at the coarse land from below.
            if (world.Big && (focus - lastFocus).sqrMagnitude > 60f * 60f) budget = int.MaxValue;
            if (world.Big) TickBig(focus, budget == int.MaxValue);
            if (world.Huge) coast.Follow(focus, budget == int.MaxValue);
            for (int n = 0; n < budget && dirty.Count > 0; n++)
            {
                int best = -1;
                float near = float.MaxValue;
                foreach (int i in dirty)
                {
                    float d = (Middle(i, Chunk, Chunks) - new Vector2(focus.x, focus.z)).sqrMagnitude;
                    if (d < near)
                    {
                        near = d;
                        best = i;
                    }
                }
                dirty.Remove(best);
                Build(best);
            }
            if (dirty.Count == 0) Leaves(budget == int.MaxValue);
            if (cabinsStale)
            {
                Cabins(focus);
                things.Build(world);
            }
            // The woods and land beyond follow the sea once the stroke has moved on.
            if (horizonAt >= 0f && (Time.time >= horizonAt || budget == int.MaxValue))
            {
                horizonAt = -1f;
                foreach (GameObject go in frame) Discard(go);
                frame.Clear();
                foreach (float _ in Framing()) { }
            }
            Forest(focus, camera, onGround, budget == int.MaxValue);
            // On foot one lawn a frame: the floor has 1.5 ms for all it makes.
            long from = LandCost.Start();
            int lawned = lastLawned = Grass(focus, walking && budget != int.MaxValue ? 1 : budget);
            LandCost.Stop("land: lawns", from);
            // While a stroke runs the rock waits until nothing else does.
            from = LandCost.Start();
            Rocks(focus, budget == int.MaxValue, Time.time - touched > .4f || (dirty.Count == 0 && lawned == 0));
            LandCost.Stop("land: rocks", from);
            from = LandCost.Start();
            finds.Tick(focus);
            LandCost.Stop("land: beach finds", from);
            specks.transform.position = new Vector3(camera.transform.position.x, 0, camera.transform.position.z);
            rays.transform.position = specks.transform.position;
            specks.SetActive(onGround && !indoors);
            rays.SetActive(onGround && !indoors && !PhoneLook.On);
        }

        private void Rocks(Vector3 focus, bool all, bool free)
        {
            var at = new Vector2(focus.x, focus.z);
            bool other = rockQuality != Quality.Step;
            rockQuality = Quality.Step;
            // A smaller world taken over from a larger one: its squares past the end are no more.
            craggy.RemoveWhere(i => i >= patches.Length);
            for (int i = 0; i < patches.Length; i++)
            {
                if (patches[i] == null || !patches[i].Built) continue;
                float d = (Middle(i, Chunk, Chunks) - at).magnitude;
                if (other || (patches[i].FarRock ? d < RockNear : d > RockFar)) craggy.Add(i);
            }
            // A square of cliffs is 20 to 50 ms of work. On foot it gets a little of each frame.
            long until = all ? long.MaxValue
                : System.Diagnostics.Stopwatch.GetTimestamp() + (long)((walking ? RockTime : RockTimeAbove) * System.Diagnostics.Stopwatch.Frequency);
            int flat = 0;
            while (free && (craggy.Count > 0 || rockWork.Busy))
            {
                if (rockWork.Busy)
                {
                    // Gone, or its land changed under it: whoever still needs it is in the list.
                    if (!RockKept.Same(patches, rockOf, rockPatch) || craggy.Contains(rockOf)) rockWork.Stop();
                    else
                    {
                        rockWork.Go(until);
                        if (!all) return;
                    }
                    continue;
                }
                int best = -1;
                float near = float.MaxValue;
                foreach (int i in craggy)
                {
                    float d = (Middle(i, Chunk, Chunks) - at).sqrMagnitude;
                    if (d < near && patches[i] != null && patches[i].Built && !dirty.Contains(i))
                    {
                        near = d;
                        best = i;
                    }
                }
                if (best < 0) return;
                craggy.Remove(best);
                Patch patch = patches[best];
                patch.FarRock = near > RockNear * RockNear;
                float x0 = best % Chunks * Chunk - world.Half, z0 = best / Chunks * Chunk - world.Half;
                if (rockWork.Begin(patch.Crags, world, x0, z0, Chunk, patch.FarRock))
                {
                    rockOf = best;
                    rockPatch = patch;
                }
                else if (!all && (++flat >= FlatChecks || System.Diagnostics.Stopwatch.GetTimestamp() >= until)) return;
            }
        }

        /// <summary>Build everything now (first picture, tests of the look).</summary>
        /// <summary>
        /// Doors, lamps and fires as they now stand, and the full inside of the cabins that are near.
        /// </summary>
        public void Live(CabinLife life, Vector3 focus, bool onGround)
        {
            for (int i = 0; i < cabinSpots.Count && i < world.Cabins.Count; i++)
            {
                (Vector3 at, Quaternion turn) = cabinSpots[i];
                Cabin cabin = world.Cabins[i];
                CabinState state = life.Of(cabin);
                float open = Mathf.SmoothStep(0f, 1f, state.Door.Open);
                cabinDoors[i].localRotation = Quaternion.Euler(0, -102f * open, 0);
                float far = Vector3.Distance(focus, at);
                bool has = rooms.TryGetValue(i, out RoomView room);
                if (!has && onGround && far < RoomNear)
                {
                    int seed = (int)(Hash.Seeded(world.Seed).Add("room").Add(cabin.X).Add(cabin.Z).Unit * 1000000);
                    rooms[i] = room = new RoomView(kit, root, at, turn, seed);
                    has = true;
                }
                else if (has && (far > RoomFar || !onGround))
                {
                    room.Discard();
                    rooms.Remove(i);
                    has = false;
                }
                if (has) room.Show(state);
            }
        }

        /// <summary>Boats, beams and oars as they now are.</summary>
        public void Things(int rowing, float stroke, float pull) =>
            things.Live(world, rowing, stroke, pull, DayClock.Beacon(world.Hour));

        public void Ripple(float x, float z, float strength) => coast.Ripple(x, z, strength);

        public void Finish(Vector3 focus, Camera camera, bool onGround)
        {
            Tick(focus, camera, onGround, int.MaxValue);
        }

        private Vector2 Middle(int i, int size, int count) =>
            new Vector2((i % count + .5f) * size - world.Half, (i / count + .5f) * size - world.Half);

        private static float Birth(Dictionary<long, float> before, Dictionary<long, float> after, long id, bool built)
        {
            if (!before.TryGetValue(id, out float birth))
                birth = built ? Time.time + (uint)(id * 2654435761L) % 100 / 200f : AlreadyThere;
            after[id] = birth;
            return birth;
        }

        private void Build(int index)
        {
            Patch patch = patches[index];
            if (patch.Root == null) Stage(patch, index);
            float x0 = index % Chunks * Chunk - world.Half, z0 = index / Chunks * Chunk - world.Half;
            Meshes.Terrain(patch.Ground, world, x0, z0, Chunk, Chunk, 1f);
            BuildTrees(patch, index, x0, z0, true);
            BuildPlants(patch, x0, z0);
            patch.Built = true;
        }

        private void BuildTrees(Patch patch, int index, float x0, float z0, bool full)
        {
            // Two lists of births take turns, as the lawns' do: building makes no new ones.
            Dictionary<long, float> births = patch.Before;
            births.Clear();
            plants.Clear();
            Scatter.Trees(world, x0, z0, Chunk, plants);
            Birches(index);
            cards.Clear();
            foreach (Plant p in plants) cards.Tree(p, Birth(patch.Births, births, p.Id, patch.Built));
            cards.Apply(patch.Trees);
            // The plants are built next and ask when they were born before.
            patch.Before = patch.Births;
            patch.Births = births;
            if (!full) return;
            cards.Clear();
            foreach (Plant p in plants) cards.TreeTop(p, births[p.Id]);
            cards.Apply(patch.Tops);
            blobs.Clear();
            foreach (Plant p in plants) blobs.Add(world, p.X, p.Z, p.Width * .42f);
            blobs.Apply(patch.Shade);
        }

        private void BuildPlants(Patch patch, float x0, float z0)
        {
            Dictionary<long, float> births = patch.Births;
            plants.Clear();
            Scatter.Plants(world, x0, z0, Chunk, plants);
            cards.Clear();
            foreach (Plant p in plants) cards.Plant(p, Birth(patch.Before, births, p.Id, patch.Built));
            cards.Apply(patch.Plants);

            rocks.Clear();
            Scatter.Rocks(world, x0, z0, Chunk, rocks);
            var stones = new SolidMesh();
            foreach (Rock rock in rocks) stones.Boulder(rock, 2);
            // The mesh just built is taken as it is: copying it into the old one read every array back.
            Mesh old = patch.Rocks;
            patch.Rocks = stones.Build();
            patch.RockCards.GetComponent<MeshFilter>().sharedMesh = patch.Rocks;
            Object.Destroy(old);
        }

        private void Thin(float wider, float taller) => Thin(plants, wider, taller);

        /// <summary>Every other one, and that one larger: as much green from fewer cards.</summary>
        private static void Thin(List<Plant> all, float wider, float taller)
        {
            int kept = 0;
            for (int i = 0; i < all.Count; i += 2)
            {
                Plant p = all[i];
                p.Width *= wider;
                p.Height *= taller;
                all[kept++] = p;
            }
            all.RemoveRange(kept, all.Count - kept);
        }

        private void Birches(int index)
        {
            if (!birches.TryGetValue(index, out List<Vector2> here)) birches[index] = here = new List<Vector2>();
            int had = here.Count;
            here.Clear();
            foreach (Plant p in plants)
                if (p.Look >= Planting.PineLooks)
                    here.Add(new Vector2(p.X, p.Z));
            leavesStale |= had > 0 || here.Count > 0;
        }

        /// <summary>
        /// Where the leaves lie, under all the birches that stand. Gathered a patch at a time into a second
        /// picture, which is shown when it is whole; what changes meanwhile is for the next round.
        /// </summary>
        private void Leaves(bool all)
        {
            if (!leavesStale && !leafBusy) return;
            long from = LandCost.Start();
            if (leavesStale && (!leafBusy || all))
            {
                leavesStale = false;
                leafBusy = true;
                System.Array.Clear(leafNext, 0, leafNext.Length);
                leafRound.Begin(birches.Keys);
            }
            leafOne ??= LeavesUnder;
            elapsed ??= () => clock.Elapsed.TotalMilliseconds;
            if (leafRound.Step(all ? double.MaxValue : LeafBudget, elapsed, leafOne))
            {
                leafBusy = false;
                (leafPixels, leafNext) = (leafNext, leafPixels);
                leafShade.LoadRawTextureData(leafPixels);
                leafShade.Apply(false);
            }
            LandCost.Stop("land: leaves", from);
        }

        private void LeavesUnder(int patch)
        {
            const float Reach = 5f, Full = 2.5f;
            // Let go since the round began.
            if (!birches.TryGetValue(patch, out List<Vector2> here)) return;
            foreach (Vector2 at in here)
            {
                int x0 = Mathf.FloorToInt(at.x - Reach + world.Half), z0 = Mathf.FloorToInt(at.y - Reach + world.Half);
                for (int z = Mathf.Max(z0, windowZ); z <= Mathf.Min(z0 + 2 * (int)Reach, windowZ + windowSize - 1); z++)
                for (int x = Mathf.Max(x0, windowX); x <= Mathf.Min(x0 + 2 * (int)Reach, windowX + windowSize - 1); x++)
                {
                    float d = (new Vector2(x + .5f - world.Half, z + .5f - world.Half) - at).magnitude;
                    byte v = (byte)(Mathf.Clamp01((Reach - d) / (Reach - Full)) * 255f);
                    int c = (z - windowZ) * windowSize + x - windowX;
                    if (v > leafNext[c]) leafNext[c] = v;
                }
            }
        }

        private void Stage(Patch patch, int index)
        {
            patch.Root = new GameObject("Patch " + index);
            patch.Root.transform.SetParent(root, false);
            Transform at = patch.Root.transform;
            Kit.Show(at, "Ground", patch.Ground = new Mesh(), kit.Ground);
            patch.TreeCards = Kit.Show(at, "Trees", patch.Trees = new Mesh(), kit.Tree);
            patch.TopCards = Kit.Show(at, "Tops", patch.Tops = new Mesh(), kit.TreeTop);
            patch.PlantCards = Kit.Show(at, "Plants", patch.Plants = new Mesh(), kit.Plant);
            patch.RockCards = Kit.Show(at, "Rocks", patch.Rocks = new Mesh(), kit.Stone);
            Kit.Show(at, "Shade", patch.Shade = new Mesh(), kit.Shade);
            patch.Crags = CragView.Stage(at);
        }

        private readonly List<int> nearLawns = new List<int>();

        private int Grass(Vector3 focus, int budget)
        {
            var at = new Vector2(focus.x, focus.z);
            int built = 0;
            if (world.Big) GrassBig(focus, nearLawns);
            for (int k = 0; k < (world.Big ? nearLawns.Count : lawns.Length); k++)
            {
                int i = world.Big ? nearLawns[k] : k;
                Lawn lawn = lawns[i];
                float d = (Middle(i, GrassChunk, GrassChunks) - at).magnitude;
                bool near = d < GrassFar;
                if (lawn.Root != null && lawn.Root.activeSelf != (near && lawn.Built)) lawn.Root.SetActive(near && lawn.Built);
                if (!near || !lawn.Stale || (built >= budget && budget != int.MaxValue)) continue;
                built++;
                if (lawn.Root == null)
                {
                    lawn.Mesh = new Mesh();
                    lawn.Root = Kit.Show(root, "Lawn " + i, lawn.Mesh, kit.Plant);
                }
                float x0 = i % GrassChunks * GrassChunk - world.Half, z0 = i / GrassChunks * GrassChunk - world.Half;
                plants.Clear();
                Scatter.Grass(world, x0, z0, GrassChunk, plants);
                if (PhoneLook.On) Thin(1.5f, 1.1f);
                if (walking) forest.Carpet(plants);
                // Two lists of births take turns: walking makes no new ones.
                Dictionary<long, float> births = lawn.Spare;
                births.Clear();
                cards.Clear();
                foreach (Plant p in plants) cards.Plant(p, Birth(lawn.Births, births, p.Id, lawn.Built));
                cards.Apply(lawn.Mesh);
                lawn.Spare = lawn.Births;
                lawn.Births = births;
                lawn.Built = true;
                lawn.Stale = false;
                lawn.Root.SetActive(true);
            }
            return built;
        }

        /// <summary>The land beyond the brush, its woods and the mist: built once for a world.</summary>
        private IEnumerable<float> Framing()
        {
            float h = world.Half;
            woodCards.Clear();
            var strips = new (float x, float z, float w, float d)[]
            {
                (-Outer, -Outer, 2 * Outer, Outer - h), (-Outer, h, 2 * Outer, Outer - h),
                (-Outer, -h, Outer - h, 2 * h), (h, -h, Outer - h, 2 * h)
            };
            foreach (var s in strips)
            {
                var mesh = new Mesh();
                Meshes.Terrain(mesh, distant, s.x, s.z, s.w, s.d, world.Big ? 24f : 6f);
                frame.Add(Kit.Show(root, "Beyond", mesh, kit.Ground));
                yield return 0f;
            }

            var all = new List<Plant>();
            const int tile = 96;
            // 288 in a small world.
            int reach = Mathf.CeilToInt((world.Half + 96f) / tile) * tile;
            // The rim of a huge world is kilometres off, far past the haze: no woods are made for it yet.
            if (world.Huge) reach = -tile;
            for (int x = -reach; x < reach; x += tile)
            for (int z = -reach; z < reach; z += tile)
            {
                // Far woods stand only past the walking ground.
                float cx = Mathf.Max(Mathf.Abs(x), Mathf.Abs(x + tile)), cz = Mathf.Max(Mathf.Abs(z), Mathf.Abs(z + tile));
                if (cx * cx + cz * cz < world.WalkRadius * world.WalkRadius) continue;
                yield return (x + reach) / (2f * reach);
                all.Clear();
                Scatter.FarTrees(world, x, z, tile, all);
                if (PhoneLook.On) Thin(all, 1.4f, 1.05f);
                if (all.Count == 0) continue;
                var trees = new Mesh();
                var tops = new Mesh();
                cards.Clear();
                foreach (Plant p in all) cards.Tree(p, AlreadyThere);
                cards.Apply(trees);
                frame.Add(Kit.Show(root, "Woods", trees, kit.Tree));
                woodCards.Add((frame[frame.Count - 1], x, z));
                // From above a phone does without the far woods' boughs.
                if (PhoneLook.On)
                {
                    Object.Destroy(tops);
                    continue;
                }
                cards.Clear();
                foreach (Plant p in all) cards.TreeTop(p, AlreadyThere);
                cards.Apply(tops);
                frame.Add(Kit.Show(root, "Wood tops", tops, kit.TreeTop));
                woodCards.Add((frame[frame.Count - 1], x, z));
            }

            // The PC look covers the far hills with pines; its shader keeps them out of every other picture.
            if (!PhoneLook.On && !world.Huge && Application.platform != RuntimePlatform.WebGLPlayer)
                foreach (GameObject go in FarPines.Build(root, distant, world.WalkRadius, Outer))
                    frame.Add(go);

            // The mist puffs are wide and see-through, one over another: too many pixels for a phone.
            if (PhoneLook.On) yield break;
            yield return 1f;
            DreamyBeams.Seed = world.Seed;
            var mist = new List<Wisp>();
            var r = new Lcg(world.Seed + 77);
            for (int i = 0; i < 260; i++)
            {
                float angle = r.Next() * Mathf.PI * 2, far = Mathf.Sqrt(r.Next()) * (world.Half + 58f);
                float x = Mathf.Sin(angle) * far, z = Mathf.Cos(angle) * far;
                float w = r.Range(12, 26), tall = r.Range(2, 5.5f);
                mist.Add(new Wisp
                {
                    X = x, Y = Mathf.Max(world.Base(x, z), 0) + r.Range(.2f, 2.2f), Z = z, Width = w, Height = tall,
                    R = 1f, G = 1f, B = 1f, A = r.Range(.09f, .22f)
                });
            }
            frame.Add(Kit.Show(root, "Mist", Meshes.Wisps(mist), kit.Mist));
        }

        private void Cabins(Vector3 near)
        {
            cabinsStale = false;
            foreach (GameObject go in cabins) Discard(go); // smoke, glow and shade meshes go with them
            cabins.Clear();
            cabinDoors.Clear();
            cabinSpots.Clear();
            foreach (RoomView room in rooms.Values) room.Discard();
            rooms.Clear();
            var smoke = new List<Wisp>();
            var glow = new List<Wisp>();
            foreach (Cabin c in world.Cabins)
            {
                var turn = Quaternion.Euler(0, c.Yaw, 0);
                var at = new Vector3(c.X, CabinPlan.Base(world, c), c.Z);
                cabinSpots.Add((at, turn));
                GameObject shown = kit.ShowCabin(root, at, turn);
                cabins.Add(shown);
                cabinDoors.Add(shown.transform.Find("Door"));
                CabinModel.Airs(at, turn, smoke, glow);
            }
            if (world.Cabins.Count > 0)
            {
                blobs.Clear();
                foreach (Cabin c in world.Cabins) blobs.Add(world, c.X, c.Z, 4.8f);
                var shaded = new Mesh();
                blobs.Apply(shaded);
                cabins.Add(Kit.Show(root, "Cabin shade", shaded, kit.Shade));
                cabins.Add(Kit.Show(root, "Smoke", Meshes.Wisps(smoke), kit.Smoke));
                cabins.Add(Kit.Show(root, "Lamp glow", Meshes.Wisps(glow), kit.Glow));
            }
            Light(near);
        }

        public void Light(Vector3 near) => kit.Light(cabinSpots, near);

        /// <summary>Darker ground under the woods, golden meadow, stony ground.</summary>
        private void Shade(Area area)
        {
            foreach (float _ in Shading(area)) { }
        }

        private IEnumerable<float> Shading(Area area)
        {
            int last = world.Size - 1;
            int Index(float v, int from) => Mathf.Clamp(Mathf.FloorToInt(v + world.Half), from, from + windowSize - 1);
            int x0 = Index(area.MinX - 5, windowX), x1 = Index(area.MaxX + 5, windowX);
            int z0 = Index(area.MinZ - 5, windowZ), z1 = Index(area.MaxZ + 5, windowZ);
            // The woods are blurred, so they are gathered a little beyond the area.
            Ground(woods, GroundLook.Woods, x0 - 4, z0 - 4, x1 + 4, z1 + 4);
            yield return 0f;
            Ground(golden, GroundLook.Meadow, x0, z0, x1, z1);
            yield return .1f;
            Ground(stony, GroundLook.Stones, x0, z0, x1, z1);
            yield return .2f;
            // The shade reaches half a kilometre: of a huge world it asks from afar, so that nothing is laid for it.
            byte[] water = world.Maps[(int)Layer.Water];
            WorldData seen = world.Huge ? distant : null;
            for (int z = z0; z <= z1; z++)
            {
            if ((z - z0) % 16 == 15) yield return .2f + .8f * (z - z0) / (z1 - z0 + 1f);
            for (int x = x0; x <= x1; x++)
            {
                int sum = 0;
                for (int j = -4; j <= 4; j += 2)
                for (int i = -4; i <= 4; i += 2)
                    sum += woods[Scratch(Mathf.Clamp(x + i, 0, last), Mathf.Clamp(z + j, 0, last))];
                int c = Scratch(x, z);
                int wet = 0;
                for (int j = -3; j <= 3; j += 3)
                for (int i = -3; i <= 3; i += 3)
                {
                    int wx = Mathf.Clamp(x + i, 0, last), wz = Mathf.Clamp(z + j, 0, last);
                    wet += seen == null ? water[world.Cell(wx, wz)] : seen.MapCell(Layer.Water, wx, wz);
                }
                shadePixels[(z - windowZ) * windowSize + x - windowX] = new Color32((byte)(sum / 25), golden[c], stony[c], (byte)(wet / 9));
            }
            }
            shade.SetPixels32(shadePixels);
            shade.Apply(false);
        }

        /// <summary>Where a cell of the world lies in the gathering arrays, which reach a little past the window.</summary>
        private int Scratch(int x, int z)
        {
            const int past = Margin + 4;
            return (z - windowZ + past) * (windowSize + 2 * past) + x - windowX + past;
        }

        /// <summary>The strongest of the brushes with this ground, for each cell of the rectangle.</summary>
        private void Ground(byte[] into, GroundLook look, int x0, int z0, int x1, int z1)
        {
            x0 = Mathf.Max(x0, 0);
            z0 = Mathf.Max(z0, 0);
            x1 = Mathf.Min(x1, world.Size - 1);
            z1 = Mathf.Min(z1, world.Size - 1);
            for (int z = z0; z <= z1; z++) System.Array.Clear(into, Scratch(x0, z), x1 - x0 + 1);
            // Of a huge world from afar: nothing is laid for the shade.
            foreach (PaintLayer layer in distant.Painted)
            {
                BrushRecipe recipe = layer.Recipe;
                if (recipe == null || recipe.Underfoot != look) continue;
                if (world.Huge)
                {
                    for (int z = z0; z <= z1; z++)
                    for (int x = x0; x <= x1; x++)
                    {
                        int value = (int)(layer.At(x, z) * recipe.Cover + .5f);
                        int cell = Scratch(x, z);
                        if (value > into[cell]) into[cell] = (byte)value;
                    }
                    continue;
                }
                for (int tz = z0 / PaintLayer.Tile; tz <= z1 / PaintLayer.Tile; tz++)
                for (int tx = x0 / PaintLayer.Tile; tx <= x1 / PaintLayer.Tile; tx++)
                {
                    byte[] tile = layer.Tiles[tz * layer.Across + tx];
                    if (tile == null) continue;
                    int left = tx * PaintLayer.Tile, top = tz * PaintLayer.Tile;
                    for (int z = Mathf.Max(z0, top); z <= Mathf.Min(z1, top + PaintLayer.Tile - 1); z++)
                    for (int x = Mathf.Max(x0, left); x <= Mathf.Min(x1, left + PaintLayer.Tile - 1); x++)
                    {
                        int value = (int)(tile[(z - top) * PaintLayer.Tile + x - left] * recipe.Cover + .5f);
                        int cell = Scratch(x, z);
                        if (value > into[cell]) into[cell] = (byte)value;
                    }
                }
            }
        }

        private static Mesh Specks()
        {
            var specks = new List<Wisp>();
            var r = new Lcg(12);
            for (int i = 0; i < 220; i++)
            {
                float a = r.Range(.025f, .055f), x = r.Range(-22, 22), y = r.Range(.4f, 7f), z = r.Range(-22, 22);
                bool warm = i % 3 != 0;
                specks.Add(new Wisp { X = x, Y = y, Z = z, Width = a, Height = a, R = warm ? 1 : .79f, G = warm ? .93f : .98f, B = warm ? .80f : 1, A = .85f });
            }
            return Meshes.Wisps(specks);
        }

        /// <summary>Shafts of light towards the sun, which stands ahead and a little to the left.</summary>
        private static Mesh Rays()
        {
            var rays = new List<Wisp>();
            var r = new Lcg(5);
            for (int i = 0; i < 13; i++)
                rays.Add(new Wisp
                {
                    X = -17 + i * 1.6f + r.Range(-.5f, .5f), Y = 8f, Z = r.Range(16, 30), Width = r.Range(.7f, 2.8f), Height = 26,
                    R = 1, G = .78f, B = .58f, A = r.Range(.06f, .14f)
                });
            return Meshes.Wisps(rays, .62f);
        }

        private static void Discard(GameObject go)
        {
            var filter = go.GetComponent<MeshFilter>();
            if (filter != null) Object.Destroy(filter.sharedMesh);
            Object.Destroy(go);
        }
    }
}
