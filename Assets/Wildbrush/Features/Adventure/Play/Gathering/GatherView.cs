using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Everything that lies and grows near the walker, cell by cell. What stands still is drawn in one go;
    /// what grows, sways, hops or leaves is drawn by itself until it has come to rest.
    /// </summary>
    internal sealed class GatherView
    {
        /// <summary>Cells this near are kept; within <see cref="AtOnce"/> they are simply there, further out they grow in.</summary>
        private const float Keep = 92f, Forget = 116f, AtOnce = 26f, Shy = 5f;
        private const int LookParts = 15;

        private sealed class Patch
        {
            public Vector2Int Cell;
            public readonly List<Lying> All = new List<Lying>();
            /// <summary>Living trees nobody has come at with an axe: they cost nothing.</summary>
            public readonly List<Grown> Trees = new List<Grown>();
            public bool Dirty;
        }

        private readonly Growth growth;
        private readonly Picks picks;
        private readonly List<Dropped> drops;
        private readonly Dictionary<Vector2Int, Patch> patches = new Dictionary<Vector2Int, Patch>();
        private readonly List<Patch> order = new List<Patch>(), dirty = new List<Patch>();
        private readonly List<Lying> moving = new List<Lying>();
        private readonly List<Grown> grown = new List<Grown>();
        private readonly Instances still = new Instances();
        private readonly Dictionary<string, Model> models = new Dictionary<string, Model>();
        private Model standIn;
        private Vector2Int middle = new Vector2Int(int.MinValue, 0);
        private readonly List<Vector2Int> wanted = new List<Vector2Int>();
        private int cursor;
        /// <summary>Standing trees with a notch in them.</summary>
        private readonly List<Lying> notched = new List<Lying>();
        private readonly DeadCut cut = new DeadCut();
        /// <summary>A trunk begins to go over, and lands.</summary>
        public Action<Lying> Cracks, Lands;

        public GatherView(Growth growth, Picks picks, List<Dropped> drops)
        {
            this.growth = growth;
            this.picks = picks;
            this.drops = drops;
        }

        public int Day, Rain;

        // ---- looks ----

        /// <summary>A model by name, or null while its file is missing: that thing is then left out.</summary>
        private Model Find(string name)
        {
            if (!models.TryGetValue(name, out Model model)) models[name] = model = Models.Get(name);
            return model;
        }

        /// <summary>What was put down must be found again, so a small stone shows it while its model is missing.</summary>
        private Model FindItem(string name, out float fit)
        {
            Model model = Find(name);
            fit = model != null ? 1f : .3f;
            return model ?? (standIn ??= StandIns.Make("rock"));
        }

        /// <summary>What is left standing when it is picked: the bush without berries, the cut reeds, a stump. Null: nothing.</summary>
        private static string Rest(string model)
        {
            switch (model)
            {
                case "BushBerry":
                case "BushBlueberry": return "BushLeafy";
                case "Reeds": return "Reeds";
                case "ClayBank": return "ClayBank";
                case "PineFallen":
                case "PineBroken": return "Stump";
                case "BoulderA":
                case "BoulderC": return "RockPile";
                default: return null;
            }
        }

        private static float ReachOf(in Grown one)
        {
            if (one.By != GrownBy.Hand) return 84f;
            switch (one.Model)
            {
                case "BushBerry":
                case "BushBlueberry":
                case "Reeds":
                case "ClayBank": return 60f;
                case "BranchesFallen":
                case "HerbYarrow": return 45f;
                default: return 34f;
            }
        }

        private static bool Bends(ItemKind kind, string model) =>
            kind == ItemKind.Plant || kind == ItemKind.Mushroom || kind == ItemKind.Food || model == "Reeds" || model == "FeatherLying";

        private Lying MakeTree(in Grown one, Vector2Int cell, int used)
        {
            Model model = Find(one.Model);
            if (model == null) return null;
            Vector3 size = model.Bounds.size;
            var lying = new Lying
            {
                Item = one.Item, Count = one.Count, Times = one.Times, By = one.By, Key = Growth.Key(cell.x, cell.y, one.Number), Cell = cell,
                At = new Vector3(one.X, one.Y, one.Z), Yaw = one.Yaw, Reach = 84f, Model = model, Name = one.Model,
                // As the forest scales it, so that the falling tree is the one that stood.
                Scale = one.Tall / Mathf.Max(.5f, Mathf.Max(size.x, Mathf.Max(size.y, size.z))),
                CutAt = DeadCut.HeightOf(one.Model), Thick = DeadCut.ThickOf(one.Model),
                Dead = true, Living = true, Young = one.Young, Trunkwide = .05f + one.Tall * .012f, Used = used, Grow = 1f, Want = 1f
            };
            lying.CutYaw = DeadTree.Way(used);
            if (lying.Spent) Spend(lying, one.Model);
            return lying;
        }

        /// <summary>A tree somebody comes at: from now on a thing like the others.</summary>
        private Lying Wake(Patch patch, int i, int used)
        {
            Lying one = MakeTree(patch.Trees[i], patch.Cell, used);
            patch.Trees.RemoveAt(i);
            if (one == null) return null;
            patch.All.Add(one);
            if (one.Empty) Stale(patch);
            else if (DeadTree.Felled(used)) Lay(one, patch);
            else if (used > 0) Notch(one);
            return one;
        }

        /// <summary>The trees an axe could reach from here.</summary>
        public void WakeTrees(Vector3 feet)
        {
            Vector2Int own = Instances.CellOf(feet.x, feet.z);
            for (int z = -1; z <= 1; z++)
            for (int x = -1; x <= 1; x++)
            {
                if (!patches.TryGetValue(new Vector2Int(own.x + x, own.y + z), out Patch patch)) continue;
                for (int i = patch.Trees.Count - 1; i >= 0; i--)
                {
                    Grown tree = patch.Trees[i];
                    float dx = tree.X - feet.x, dz = tree.Z - feet.z;
                    if (dx * dx + dz * dz < 16f) Wake(patch, i, 0);
                }
            }
        }

        /// <summary>The nearest living tree that still stands, young ones left out. For the test player's film.</summary>
        public Lying StandingLiving(Vector3 from)
        {
            Lying best = null;
            Patch found = null;
            int index = -1;
            float near = float.MaxValue;
            foreach (Patch patch in order)
            {
                foreach (Lying one in patch.All)
                    if (one.Hidden && !one.Young && (one.At - from).sqrMagnitude < near)
                    {
                        near = (one.At - from).sqrMagnitude;
                        best = one;
                        found = null;
                    }
                for (int i = 0; i < patch.Trees.Count; i++)
                {
                    Grown tree = patch.Trees[i];
                    float far = (new Vector3(tree.X, tree.Y, tree.Z) - from).sqrMagnitude;
                    if (tree.Young || far >= near) continue;
                    near = far;
                    found = patch;
                    index = i;
                }
            }
            return found != null ? Wake(found, index, 0) : best;
        }

        private Lying Make(in Grown one, Vector2Int cell)
        {
            Model model = Find(one.Model);
            if (model == null) return null;
            var lying = new Lying
            {
                Item = one.Item, Count = one.Count, Times = one.Times, By = one.By, Key = Growth.Key(cell.x, cell.y, one.Number), Cell = cell,
                At = new Vector3(one.X, one.Y, one.Z), Yaw = one.Yaw, Reach = ReachOf(one), Soft = Bends(Items.Of(one.Item).Kind, one.Model)
            };
            lying.Used = picks.Used(lying.Key, Day);
            lying.Model = model;
            lying.Scale = one.Scale;
            if (one.Model == Items.Of(one.Item).Model && one.Item != "resin") Rests(lying);
            if (one.Model == "PineFallen" || one.Model == "LogLying")
            {
                // The trunk runs along its model's length and leans with the ground.
                lying.Half = lying.Model.Bounds.extents.x * lying.Scale * .92f;
                Growth.Along(one.Yaw, out float ax, out float az);
                float a = Ground(one.X - ax * lying.Half, one.Z - az * lying.Half), b = Ground(one.X + ax * lying.Half, one.Z + az * lying.Half);
                lying.Lean = Mathf.Atan2(b - a, lying.Half * 2f) * Mathf.Rad2Deg;
            }
            if (one.Model == "PineBroken")
            {
                lying.Dead = true;
                lying.CutYaw = DeadTree.Way(lying.Used);
            }
            if (lying.Spent) Spend(lying, one.Model);
            lying.Size = lying.WantSize;
            return lying;
        }

        /// <summary>The height of the land, set by the part.</summary>
        public Func<float, float, float> Ground;

        /// <summary>Turn it into what is left of it, or into nothing.</summary>
        private void Spend(Lying lying, string from)
        {
            lying.Empty = true;
            string rest = Rest(from);
            bool tree = from == "PineBroken" || lying.Living;
            if (tree) rest = "Stump";
            Model left = tree ? CutStump(lying.Name) : rest != null ? Find(rest) : null;
            if (left == null)
            {
                lying.Want = lying.Grow = 0f;
                lying.Model = null;
                return;
            }
            float high = lying.Model.Bounds.size.y * lying.Scale;
            lying.Model = left;
            lying.Size = 1f;
            if (rest == "Stump" || rest == "RockPile")
            {
                // The stump of a dead tree is as thick as that tree.
                if (!tree) lying.Scale = 1f;
                if (lying.Half > 0f)
                {
                    // Where the roots of the lying trunk were: Unity turns the model's x round.
                    Growth.Along(lying.Yaw, out float ax, out float az);
                    lying.At += new Vector3(ax, 0f, az) * lying.Half;
                    // Still in its own cell: that is where it is drawn and forgotten.
                    lying.At.x = Mathf.Clamp(lying.At.x, lying.Cell.x * Growth.CellSize + .02f, (lying.Cell.x + 1) * Growth.CellSize - .02f);
                    lying.At.z = Mathf.Clamp(lying.At.z, lying.Cell.y * Growth.CellSize + .02f, (lying.Cell.y + 1) * Growth.CellSize - .02f);
                    lying.At.y = Ground(lying.At.x, lying.At.z);
                }
                lying.Half = lying.Lean = 0f;
            }
            else if (rest == from) lying.Scale *= from == "Reeds" ? .4f : .72f;
            else lying.Scale = high * .94f / Mathf.Max(.05f, lying.Model.Bounds.size.y);
        }

        private Lying Make(Dropped drop, Vector2Int cell)
        {
            Model model = FindItem(Items.Of(drop.Item).Model, out float fit);
            var lying = new Lying
            {
                Item = drop.Item, Count = drop.Count, Drop = drop, Cell = cell, At = drop.At, Yaw = drop.Yaw, Reach = 45f, Model = model,
                Scale = fit * (drop.Item == "wood" ? 1.7f : Items.Of(drop.Item).Kind == ItemKind.Tool ? 1f : 1.3f)
            };
            Rests(lying);
            return lying;
        }

        /// <summary>Models for the hand have their origin in the grip: on the ground they rest on their lowest point.</summary>
        private static void Rests(Lying one) => one.At.y -= one.Model.Bounds.min.y * one.Scale * .9f;

        // ---- cells ----

        private void Load(Vector2Int cell, Vector3 walker, bool now)
        {
            var patch = new Patch { Cell = cell };
            patches[cell] = patch;
            order.Add(patch);
            growth.Fill(cell.x, cell.y, Rain, grown);
            foreach (Grown one in grown)
                if (one.Living)
                {
                    patch.Trees.Add(one);
                    // Begun or down: it has something to show.
                    int used = picks.Used(Growth.Key(cell.x, cell.y, one.Number), Day);
                    if (used > 0) Wake(patch, patch.Trees.Count - 1, used);
                }
                else if (Make(one, cell) is Lying made)
                {
                    patch.All.Add(made);
                    if (!made.Dead || made.Empty) continue;
                    if (DeadTree.Felled(made.Used)) Lay(made, patch);
                    else if (made.Used > 0) Notch(made);
                }
            foreach (Dropped drop in drops)
                if (Instances.CellOf(drop.At.x, drop.At.z) == cell)
                    patch.All.Add(Make(drop, cell));
            foreach (Lying one in patch.All)
            {
                if (one.Model == null) continue;
                float far = Flat(one.At, walker);
                if (far > one.Reach) continue;
                one.Want = 1f;
                if (now || far < AtOnce) one.Grow = 1f;
                if (one.Grow < 1f || one.Half > 0f) Move(one);
            }
            Stale(patch);
        }

        private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
        private static float Flat(Vector2Int cell, Vector3 b) =>
            new Vector2((cell.x + .5f) * Growth.CellSize - b.x, (cell.y + .5f) * Growth.CellSize - b.z).magnitude;

        private void Stale(Patch patch)
        {
            if (patch.Dirty) return;
            patch.Dirty = true;
            dirty.Add(patch);
        }

        /// <summary>It begins to move: from now on drawn by itself.</summary>
        private void Move(Lying one)
        {
            if (one.Moving) return;
            one.Moving = true;
            moving.Add(one);
            if (patches.TryGetValue(one.Cell, out Patch patch)) Stale(patch);
        }

        /// <summary>All cells anew: a morning, a new map. What is near is there at once.</summary>
        public void Reset(Vector3 walker)
        {
            foreach (Patch patch in order) still.Remove(patch.Cell);
            patches.Clear();
            order.Clear();
            dirty.Clear();
            notched.Clear();
            ForestRules.Shaking.Clear();
            moving.RemoveAll(m => m.Leaving == Leaving.No);
            middle = new Vector2Int(int.MinValue, 0);
            Around(walker);
            while (wanted.Count > 0 && Flat(wanted[wanted.Count - 1], walker) < 48f) Next(walker, true);
        }

        /// <summary>The stump of a felled tree (null: the dead pine): as thick as its trunk and as high as the cut.</summary>
        private Model CutStump(string tree)
        {
            string called = "StumpCut" + tree;
            if (models.TryGetValue(called, out Model known)) return known;
            Model stump = Find("Stump");
            if (stump == null) return null;
            var made = new Model { Name = called };
            float wide = DeadTree.StumpWide * DeadCut.ThickOf(tree);
            var stretch = Matrix4x4.Scale(new Vector3(wide, DeadCut.HeightOf(tree) / DeadTree.StumpHigh, wide));
            for (int lod = 0; lod < stump.Lods.Count; lod++)
                foreach (ModelPart part in stump.Lods[lod])
                    made.Add(lod, new ModelPart { Mesh = part.Mesh, Materials = part.Materials, Local = stretch * part.Local });
            // By name, so that it is known again like any other model.
            return models[called] = made.Done();
        }

        private static float TrunkRadius(Lying one) => .62f * one.Thick * one.Scale;

        /// <summary>
        /// How a trunk lies from its cut end on: the line of its middle, so that nowhere more than about a third of
        /// its thickness is under the ground, and of all such lines the one with the least air under it.
        /// </summary>
        private void Rest(Vector3 end, Vector3 along, float body, float radius, out float start, out float slope)
        {
            int count = Mathf.Max(8, Mathf.CeilToInt(body / .6f));
            var least = new float[count + 1];
            for (int i = 0; i <= count; i++)
            {
                float far = body * i / count;
                // It tapers to its top, and the middle keeps this much of its radius over the ground.
                least[i] = Ground(end.x + along.x * far, end.z + along.z * far) + radius * (1f - .7f * i / count) * .4f;
            }
            start = slope = 0f;
            float air = float.PositiveInfinity;
            for (int step = -100; step <= 100; step++)
            {
                float rise = step * .01f, low = float.NegativeInfinity, sum = 0f;
                for (int i = 0; i <= count; i++) low = Mathf.Max(low, least[i] - rise * body * i / count);
                for (int i = 0; i <= count; i++) sum += low + rise * body * i / count - least[i];
                if (sum >= air) continue;
                air = sum;
                start = low;
                slope = rise;
            }
        }

        /// <summary>A standing dead tree becomes a trunk on the ground, and its stump stays where it stood.</summary>
        private void Lay(Lying one, Patch patch)
        {
            float way = DeadTree.Way(one.Used), turn = way * Mathf.Deg2Rad;
            var along = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn));
            notched.Remove(one);
            ForestRules.Shaking.Remove(one.At);
            one.Felled = true;
            one.Foot = one.At;
            one.FootYaw = one.Yaw;
            one.FallYaw = way;
            // The tree from the cut up, without its roots.
            // A broken pine of the woods is the dead pine: the same felled model.
            one.Model = Find(one.Living && one.Name != "PineBroken" ? one.Name + "Felled" : "PineFelled") ?? one.Model;
            // Its cut end comes down just off the stump.
            Vector3 end = one.Foot + along * (DeadTree.EndOut * one.Thick * one.Scale);
            float body = one.Long - one.CutAt * one.Scale;
            Rest(end, along, body, TrunkRadius(one), out end.y, out float slope);
            one.EndUp = end.y - one.Foot.y;
            one.Lean = Mathf.Atan(slope) * Mathf.Rad2Deg;
            one.Final = 90f - one.Lean;
            one.Half = body * .47f;
            one.At = end + along * (body * .5f);
            // So that the spot a hand reaches for is on the trunk, also where it spans a hollow.
            one.At.y = end.y + slope * body * .5f - Mathf.Min(.45f, one.High * .6f);
            // Along() of a lying trunk runs the way it fell.
            one.Yaw = way - 90f;
            Model stump = CutStump(one.Name);
            if (stump != null)
                patch.All.Add(new Lying
                {
                    Item = one.Item, By = one.By, Key = one.Key, Cell = one.Cell, Empty = true, Model = stump, At = one.Foot,
                    Yaw = one.FootYaw, Scale = one.Scale, Reach = one.Reach, Grow = 1f, Want = 1f
                });
            Stale(patch);
        }

        /// <summary>The last stroke at a standing tree: it goes over, the way its count now says.</summary>
        public void Fall(Lying one, bool mine)
        {
            if (one.Felled || !patches.TryGetValue(one.Cell, out Patch patch)) return;
            Lay(one, patch);
            one.Falling = true;
            one.Cracked = one.Thumped = one.Looked = false;
            one.Since = one.Look = one.Shake = 0f;
            one.Mine = mine;
            one.Grow = one.Want = 1f;
            Move(one);
        }

        /// <summary>The trunk has given all it had; its stump stays.</summary>
        public void Clear(Lying one)
        {
            one.Empty = true;
            if (!patches.TryGetValue(one.Cell, out Patch patch)) return;
            patch.All.Remove(one);
            moving.Remove(one);
            one.Moving = false;
            Quaternion over = Quaternion.AngleAxis(one.Final, Quaternion.Euler(0f, one.FallYaw, 0f) * Vector3.right);
            moving.Add(new Lying
            {
                Item = one.Item, By = one.By, Model = one.Model, At = one.Origin(over * Quaternion.Euler(0f, one.FootYaw, 0f), 1f),
                Yaw = one.FootYaw, Scale = one.Scale, Grow = 1f, Want = 1f, Moving = true, Cell = one.Cell, Leaving = Leaving.Sinks,
                Sinking = over
            });
            Stale(patch);
        }

        /// <summary>Show the notch of this tree from now on.</summary>
        public void Notch(Lying one)
        {
            if (one.Dead && !one.Felled && !one.Empty && !notched.Contains(one)) notched.Add(one);
        }

        /// <summary>Which cells there should be, the nearest last.</summary>
        private void Around(Vector3 walker)
        {
            Vector2Int own = Instances.CellOf(walker.x, walker.z);
            if (own == middle) return;
            middle = own;
            for (int i = order.Count - 1; i >= 0; i--)
            {
                if (Flat(order[i].Cell, walker) < Forget) continue;
                foreach (Lying one in order[i].All)
                {
                    notched.Remove(one);
                    if (one.Living) ForestRules.Shaking.Remove(one.At);
                    if (one.Moving)
                        moving.Remove(one);
                }
                still.Remove(order[i].Cell);
                patches.Remove(order[i].Cell);
                dirty.Remove(order[i]);
                order.RemoveAt(i);
            }
            wanted.Clear();
            int wide = Mathf.CeilToInt(Keep / Growth.CellSize);
            for (int z = -wide; z <= wide; z++)
            for (int x = -wide; x <= wide; x++)
            {
                var cell = new Vector2Int(own.x + x, own.y + z);
                if (!patches.ContainsKey(cell) && Flat(cell, walker) < Keep) wanted.Add(cell);
            }
            wanted.Sort((a, b) => (b - own).sqrMagnitude.CompareTo((a - own).sqrMagnitude));
        }

        private void Next(Vector3 walker, bool now)
        {
            Vector2Int cell = wanted[wanted.Count - 1];
            wanted.RemoveAt(wanted.Count - 1);
            if (!patches.ContainsKey(cell)) Load(cell, walker, now);
        }

        // ---- every frame ----

        public void Tick(float step, Vector3 walker, Vector3 hand, Camera camera, float now)
        {
            Around(walker);
            if (wanted.Count > 0) Next(walker, false);
            // A part of the cells each frame: what came near grows in, what is far goes.
            for (int n = (order.Count + LookParts - 1) / LookParts; n > 0; n--)
            {
                cursor = (cursor + 1) % Mathf.Max(1, order.Count);
                foreach (Lying one in order[cursor].All)
                {
                    if (one.Model == null) continue;
                    float far = Flat(one.At, walker), want = far < one.Reach ? 1f : far > one.Reach + Shy ? 0f : one.Want;
                    if (want == one.Want) continue;
                    one.Want = want;
                    Move(one);
                }
            }
            for (int i = moving.Count - 1; i >= 0; i--)
            {
                Lying one = moving[i];
                bool goes = one.Tick(step, hand);
                if (one.Cracks()) Cracks?.Invoke(one);
                if (one.Lands()) Lands?.Invoke(one);
                // Only while it shakes is a standing tree ours to draw. A phone draws no forest, only cards: they stay.
                if (one.Living)
                {
                    if (one.Hidden && one.Shake > 0f && !PhoneLook.On)
                    {
                        ForestRules.Shaking.Add(one.At);
                        one.Borrowed = true;
                    }
                    else ForestRules.Shaking.Remove(one.At);
                }
                // The forest may have drawn this frame without it already: one more picture of ours, or it blinks.
                if (goes || one.Borrowed) continue;
                // A leaning trunk cannot be drawn with the others: it stays here while it is seen.
                if (one.Leaving == Leaving.No && one.Half > 0f && one.Grow > 0f) continue;
                moving.RemoveAt(i);
                one.Moving = false;
                if (one.Leaving == Leaving.No && patches.TryGetValue(one.Cell, out Patch patch)) Stale(patch);
            }
            foreach (Patch patch in dirty)
            {
                patch.Dirty = false;
                still.Remove(patch.Cell);
                foreach (Lying one in patch.All)
                    if (!one.Moving && one.Shown && !one.Hidden && !Gone(one))
                        still.Add(one.Model, one.At, one.Yaw, one.Scale * one.Size, one.Reach + Shy * 2f);
            }
            dirty.Clear();
            still.Draw(camera);
            Vector3 eye = camera.transform.position;
            foreach (Lying one in notched)
            {
                if (!one.Shown) continue;
                bool old = DeadTree.Old(one.Used);
                int done = old ? one.Used : DeadTree.Done(one.Used);
                float depth = DeadTree.Depth(done, one.Hits, one.Strokes, old ? one.Times : DeadTree.Standing);
                cut.Draw(one, depth, done > 0 && !old ? DeadTree.Way(one.Used) : one.CutYaw, eye);
            }
            foreach (Lying one in moving)
            {
                if (one.Shown && (!one.Hidden || one.Borrowed) && !Gone(one))
                    Draw(one, eye, now, camera);
                one.Borrowed = one.Borrowed && ForestRules.Shaking.Contains(one.At);
            }
        }

        /// <summary>For staged pictures: dead wood lying here is not drawn.</summary>
        public static Func<Vector3, bool> Cleared;

        private static bool Gone(Lying one) => Cleared != null && !one.Living && (one.Item == "wood" || one.Item == "stick") && Cleared(one.At);

        /// <summary>Lay out anew what stands still.</summary>
        public void Redraw()
        {
            foreach (Patch patch in order) Stale(patch);
        }

        private static void Draw(Lying one, Vector3 eye, float now, Camera camera)
        {
            if (!OnDemandRendering.willCurrentFrameRender) return; // see Instances.Draw
            Matrix4x4 place = one.Place(now);
            int level = Instances.Level(Vector3.Distance(eye, one.At), one.Model.Bounds.size.y * one.Scale, one.Model.Lods.Count);
            foreach (ModelPart part in one.Model.Lods[level])
                for (int sub = 0; sub < part.Mesh.subMeshCount; sub++)
                    Graphics.RenderMesh(new RenderParams(part.Materials[Mathf.Min(sub, part.Materials.Length - 1)]) { camera = camera }, part.Mesh, sub, place * part.Local);
        }

        // ---- deeds ----

        /// <summary>The best aimed thing to take, or null.</summary>
        public Lying Best(Vector3 feet, Func<Vector3, float, float> aim, out float far, bool inHand = false, bool hasAxe = false, Ray sight = default)
        {
            Lying best = null;
            far = float.PositiveInfinity;
            Vector2Int own = Instances.CellOf(feet.x, feet.z);
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
            {
                if (!patches.TryGetValue(new Vector2Int(own.x + x, own.y + z), out Patch patch)) continue;
                foreach (Lying one in patch.All)
                {
                    if (one.Empty || !one.Shown || one.Want < 1f || one.Falling) continue;
                    // A living tree is offered only to the axe.
                    if (one.Living && !(one.Felled ? hasAxe : inHand)) continue;
                    float at = aim(one.Point(feet), one.By == GrownBy.Hand ? 2.6f : 3f);
                    // What lies on or by a trunk is taken before the trunk is worked on.
                    if (one.By != GrownBy.Hand) at += .6f;
                    // With the axe in hand and the eye on a lying trunk, it comes before what lies about it.
                    if (inHand && one.By == GrownBy.Axe && one.Half > 0f && !float.IsInfinity(at) && LooksAt(one, feet, sight)) at = -1f;
                    if (at >= far) continue;
                    far = at;
                    best = one;
                }
            }
            return best;
        }

        /// <summary>Does this line of sight pass through the trunk, near where one stands?</summary>
        private static bool LooksAt(Lying one, Vector3 feet, Ray sight)
        {
            Growth.Along(one.Yaw, out float ax, out float az);
            float own = Mathf.Clamp((feet.x - one.At.x) * ax + (feet.z - one.At.z) * az, -one.Half, one.Half);
            float rise = Mathf.Tan(one.Lean * Mathf.Deg2Rad), up = Mathf.Min(.45f, one.High * .6f), wide = Mathf.Max(.3f, TrunkRadius(one)) + .1f;
            for (float off = -1.5f; off <= 1.5f; off += .2f)
            {
                float along = Mathf.Clamp(own + off, -one.Half, one.Half);
                Vector3 to = one.At + new Vector3(ax * along, along * rise + up, az * along) - sight.origin;
                float ahead = Vector3.Dot(to, sight.direction);
                if (ahead > 0f && (to - sight.direction * ahead).sqrMagnitude < wide * wide) return true;
            }
            return false;
        }

        /// <summary>Dead trees and boulders near enough to walk into.</summary>
        public void Solids(Vector3 feet, List<Lying> into)
        {
            into.Clear();
            Vector2Int own = Instances.CellOf(feet.x, feet.z);
            for (int z = -2; z <= 2; z++)
            for (int x = -2; x <= 2; x++)
                if (patches.TryGetValue(new Vector2Int(own.x + x, own.y + z), out Patch patch))
                    foreach (Lying one in patch.All)
                        // The walker knows the standing trunks of the woods already.
                        if (one.By != GrownBy.Hand && !one.Empty && one.Shown && !one.Falling && !one.Hidden)
                            into.Add(one);
        }

        /// <summary>The nearest dead tree that still stands, of the land now laid out.</summary>
        public Lying StandingDead(Vector3 from)
        {
            Lying best = null;
            foreach (Patch patch in order)
                foreach (Lying one in patch.All)
                    if (one.By == GrownBy.Axe && !one.Living && one.Half <= 0f && !one.Empty && one.Shown && (best == null || (one.At - from).sqrMagnitude < (best.At - from).sqrMagnitude))
                        best = one;
            return best;
        }

        /// <summary>Berries and mushrooms within this far.</summary>
        public void Eatable(Vector3 feet, float within, List<Lying> into)
        {
            foreach (Patch patch in order)
            {
                if (Flat(patch.Cell, feet) > within + Growth.CellSize) continue;
                foreach (Lying one in patch.All)
                {
                    if (one.Empty || one.Drop != null || !one.Shown || Flat(one.At, feet) > within) continue;
                    ItemKind kind = Items.Of(one.Item).Kind;
                    if (kind == ItemKind.Food || kind == ItemKind.Mushroom) into.Add(one);
                }
            }
        }

        public void Look(Lying one, bool on)
        {
            one.Looked = on;
            if (on) Move(one);
        }

        public void Shake(Lying one, float strength = 1f)
        {
            one.Shake = strength;
            Move(one);
        }

        /// <summary>The model now shown goes this way, and what is left of the thing takes its place.</summary>
        public void Leave(Lying one, Leaving how, Vector3 from)
        {
            // Before it moves to its stump: an entry left behind would hide the tree when it is back.
            ForestRules.Shaking.Remove(one.At);
            string name = NameOf(one.Model);
            bool keeps = one.Drop == null && Rest(name) != null && Find(Rest(name)) != null;
            // A bush only loses its berries, a bank gets smaller: it stays itself.
            bool goes = !keeps || one.By != GrownBy.Hand;
            if (goes)
            {
                Vector3 to = one.At - from;
                moving.Add(new Lying
                {
                    Item = one.Item, By = one.By, Model = how == Leaving.Falls && one.Dead ? Find("PineFelled") ?? one.Model : one.Model, At = one.At, Yaw = one.Yaw, Scale = one.Scale, Size = one.Size, Half = one.Half, Lean = one.Lean,
                    Grow = 1f, Want = 1f, Leaving = how, Moving = true, From = from, FallYaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, Cell = one.Cell
                });
            }
            Spend(one, name);
            one.Looked = false;
            if (keeps)
            {
                if (goes) one.Grow = 0f;
                one.Want = 1f;
                Shake(one);
            }
            else if (patches.TryGetValue(one.Cell, out Patch patch))
            {
                if (one.Drop != null) patch.All.Remove(one);
                Stale(patch);
            }
        }

        private string NameOf(Model model)
        {
            foreach (KeyValuePair<string, Model> pair in models)
                if (pair.Value == model)
                    return pair.Key;
            return model.Name;
        }

        /// <summary>Something new lies here; it hops from <paramref name="from"/> to its place.</summary>
        public void Put(Dropped drop, Vector3 from)
        {
            Vector2Int cell = Instances.CellOf(drop.At.x, drop.At.z);
            if (!patches.TryGetValue(cell, out Patch patch)) return; // it is there when the cell comes
            Lying one = Make(drop, cell);
            one.Grow = one.Want = 1f;
            one.From = from;
            one.Hops = true;
            patch.All.Add(one);
            Move(one);
        }

        /// <summary>Somebody else took from this: show what is left. Null: not near, or nothing changed.</summary>
        public Lying Took(int key)
        {
            foreach (Patch patch in order)
                foreach (Lying one in patch.All)
                {
                    if (one.Key != key || one.Empty) continue;
                    if (one.Dead) return TookDead(one, picks.Used(key, Day));
                    one.Used = picks.Used(key, Day);
                    if (one.Used <= 0) return null;
                    if (one.Model != null && one.Used >= one.Times) Leave(one, Leaving.Sinks, one.At);
                    else
                    {
                        one.Empty = one.Used >= one.Times;
                        Shake(one);
                    }
                    return one;
                }
            // A tree nobody here has come at yet: it shows from whole what the friend did.
            foreach (Patch patch in order)
                for (int i = 0; i < patch.Trees.Count; i++)
                    if (Growth.Key(patch.Cell.x, patch.Cell.y, patch.Trees[i].Number) == key)
                        {
                            if (picks.Used(key, Day) <= 0 || !(Wake(patch, i, 0) is Lying woken)) return null;
                            return TookDead(woken, picks.Used(key, Day));
                        }
            return null;
        }

        /// <summary>Somebody else's strokes: the notch, the fall, the logs off the trunk.</summary>
        private Lying TookDead(Lying one, int used)
        {
            if (used <= 0 || used == one.Used) return null;
            one.Used = used;
            one.Hits = 0;
            if (DeadTree.IsGone(used))
            {
                if (one.Felled) Clear(one);
                else
                {
                    notched.Remove(one);
                    Leave(one, Leaving.Sinks, one.At);
                }
            }
            else if (!one.Felled && DeadTree.Felled(used)) Fall(one, false);
            else if (!one.Falling)
            {
                Notch(one);
                Shake(one);
            }
            return one;
        }

        public void Free()
        {
            ForestRules.Shaking.Clear();
            cut.Free();
        }

        /// <summary>Somebody else took the whole heap.</summary>
        public void Gone(Dropped drop)
        {
            if (!patches.TryGetValue(Instances.CellOf(drop.At.x, drop.At.z), out Patch patch)) return;
            Lying one = patch.All.Find(l => l.Drop == drop);
            if (one != null) Leave(one, Leaving.Sinks, one.At);
        }

        /// <summary>Some of this heap was eaten: what is left lies on, and with nothing left it goes.</summary>
        public void Less(Dropped drop)
        {
            if (!patches.TryGetValue(Instances.CellOf(drop.At.x, drop.At.z), out Patch patch)) return;
            Lying one = patch.All.Find(l => l.Drop == drop);
            if (one == null) return;
            one.Count = drop.Count;
            if (drop.Count > 0) Shake(one, .6f);
            else Leave(one, Leaving.Sinks, one.At);
        }

        /// <summary>The nearest grown thing one can take, among the cells near the walker.</summary>
        public bool Nearest(string item, Vector3 from, float within, out Vector3 at)
        {
            at = default;
            float best = within;
            foreach (Patch patch in order)
            {
                if (Flat(patch.Cell, from) > best + Growth.CellSize) continue;
                foreach (Lying one in patch.All)
                {
                    // A standing tree is not wood one can walk up to and take.
                    if (one.Empty || one.Drop != null || one.Item != item || one.Hidden) continue;
                    float far = Flat(one.At, from);
                    if (far > best) continue;
                    best = far;
                    at = one.At;
                }
            }
            return best < within;
        }
    }
}
