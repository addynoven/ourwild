using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>What the map page needs of the game: the studio, or a stand-in for tests.</summary>
    public interface IMapHost
    {
        Painting Brush { get; }
        bool Visiting { get; }
        void Painted(Area area);
        void Edited();
        void Undo();
        void Redo();
    }

    /// <summary>
    /// What the pointer does on the map, in metres of the world: drawing, placing, moving, renaming.
    /// A visitor may look and walk but change nothing; a map held while walking is not drawn on.
    /// </summary>
    public sealed class MapDesk
    {
        /// <summary>How near the pointer must be to take hold of a thing, in metres.</summary>
        private const float Grab = 9f;

        private readonly IMapHost host;
        private readonly MapStroke stroke;
        private int held = -1;
        private bool heldCabin;

        public MapTool Tool = MapTool.Hand;
        public bool Walking;
        /// <summary>Why the last press did nothing, or null.</summary>
        public string Said;

        public MapDesk(IMapHost host)
        {
            this.host = host;
            stroke = new MapStroke(host.Brush);
        }

        public bool CanDraw => !host.Visiting && !Walking;
        public bool Drawing => stroke.Drawing;
        public bool Holding => held >= 0;

        private WorldData World => host.Brush.World;

        public void Press(float x, float z)
        {
            Said = null;
            held = -1;
            if (!CanDraw) return;
            if (MapStroke.Paints(Tool))
            {
                Painted(stroke.Begin(Tool, x, z));
                return;
            }
            // A thing already there is picked up, whatever is in hand.
            if (Hold(x, z) || Tool == MapTool.Hand) return;
            Place(x, z);
        }

        public void Drag(float x, float z)
        {
            if (CanDraw && stroke.Drawing) Painted(stroke.Extend(x, z));
        }

        public void Release(float x, float z)
        {
            if (stroke.Drawing)
            {
                Painted(stroke.Extend(x, z));
                Painted(stroke.End());
            }
            else if (held >= 0) Move(x, z);
            held = -1;
        }

        public void Undo()
        {
            if (CanDraw) host.Undo();
        }

        public void Redo()
        {
            if (CanDraw) host.Redo();
        }

        /// <summary>A typed name is kept for good; the world's own name is one of them.</summary>
        public bool Rename(int name, string text)
        {
            text = text?.Trim();
            if (host.Visiting || name < 0 || name >= World.Names.Count || string.IsNullOrEmpty(text)) return false;
            if (text.Length > WorldData.LongestName) text = text.Substring(0, WorldData.LongestName);
            PlaceName n = World.Names[name];
            if (n.Text == text) return false;
            n.Text = text;
            n.Own = true;
            World.Names[name] = n;
            host.Edited();
            return true;
        }

        /// <summary>Where to set off from when the player asks to go there.</summary>
        public Departure GoThere(float x, float z, float yaw)
        {
            float r = (float)Math.Sqrt(x * x + z * z), most = WorldData.WalkRadius - 2f;
            if (r > most)
            {
                x *= most / r;
                z *= most / r;
            }
            return new Departure { X = x, Y = Math.Max(World.Height(x, z), WorldData.WaterLevel), Z = z, Yaw = yaw, Pitch = -3f };
        }

        private void Painted(Area area)
        {
            if (!area.Empty) host.Painted(area);
        }

        private bool Hold(float x, float z)
        {
            float best = Grab * Grab;
            for (int i = 0; i < World.Cabins.Count; i++)
            {
                Cabin c = World.Cabins[i];
                float d = (c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z);
                if (d >= best) continue;
                best = d;
                held = i;
                heldCabin = true;
            }
            for (int i = 0; i < World.Things.Count; i++)
            {
                Thing t = World.Things[i];
                if (t.Kind != ThingKind.Pier && t.Kind != ThingKind.Boat && t.Kind != ThingKind.Lighthouse) continue;
                Things.Way(t.Yaw, out float wx, out float wz);
                float along = Math.Max(0f, Math.Min(t.Length, (x - t.X) * wx + (z - t.Z) * wz));
                float dx = t.X + wx * along - x, dz = t.Z + wz * along - z, d = dx * dx + dz * dz;
                if (d >= best) continue;
                best = d;
                held = i;
                heldCabin = false;
            }
            return held >= 0;
        }

        private void Place(float x, float z)
        {
            global::Wildbrush.World.Tool with = Tool == MapTool.Cabin ? global::Wildbrush.World.Tool.Cabin
                : global::Wildbrush.World.Tool.Place(Tool == MapTool.Pier ? ThingKind.Pier : Tool == MapTool.Boat ? ThingKind.Boat : ThingKind.Lighthouse);
            Area area = host.Brush.Begin(with, 3f, x, z);
            host.Brush.End();
            if (area.Empty) Said = Tool == MapTool.Cabin ? "no room for a cabin there" : ThingRules.Of(with.Thing).Refusal;
            else Painted(area);
        }

        /// <summary>Set the held thing down somewhere else, if it can stand there; one step of undo.</summary>
        private void Move(float x, float z)
        {
            var area = new Area();
            if (heldCabin)
            {
                if (held >= World.Cabins.Count) return;
                Cabin c = World.Cabins[held];
                if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < 1f) return;
                if (!CabinFits(x, z, held))
                {
                    Said = "no room for a cabin there";
                    return;
                }
                Open();
                host.Brush.TakeAway(c.X, c.Z, .05f, ref area);
                World.Cabins.Add(new Cabin { X = x, Z = z, Yaw = c.Yaw });
                area.Add(Area.Around(x, z, 8f));
            }
            else
            {
                if (held >= World.Things.Count) return;
                Thing old = World.Things[held];
                if ((old.X - x) * (old.X - x) + (old.Z - z) * (old.Z - z) < 1f) return;
                World.Things.RemoveAt(held);
                bool fits = ThingRules.Of(old.Kind).Fits(World, x, z, 0f, old.Seed, out Thing made);
                World.Things.Insert(held, old);
                if (!fits)
                {
                    Said = ThingRules.Of(old.Kind).Refusal;
                    return;
                }
                made.Size = old.Size;
                made.Seed = old.Seed;
                if (old.Kind == ThingKind.Lighthouse) made.Yaw = old.Yaw;
                Open();
                host.Brush.TakeAway(old.X, old.Z, .05f, ref area);
                host.Brush.Add(made);
                area.Add(Area.Around(made.X, made.Z, ThingRules.Of(made.Kind).Reach(made)));
            }
            host.Brush.End();
            Painted(area);
        }

        /// <summary>A step of undo with nothing in it yet: a cabin asked for outside the world is not built.</summary>
        private void Open() => host.Brush.Begin(global::Wildbrush.World.Tool.Cabin, 3f, 10000f, 10000f);

        private bool CabinFits(float x, float z, int but)
        {
            if (x * x + z * z > WorldData.WalkRadius * WorldData.WalkRadius || !Dry(x, z)) return false;
            for (int i = 0; i < World.Cabins.Count; i++)
                if (i != but && (World.Cabins[i].X - x) * (World.Cabins[i].X - x) + (World.Cabins[i].Z - z) * (World.Cabins[i].Z - z) < 9f * 9f)
                    return false;
            return true;
        }

        private bool Dry(float x, float z) => Dry(World, x, z);

        private static bool Dry(WorldData world, float x, float z)
        {
            for (int i = -1; i <= 1; i++)
            for (int j = -1; j <= 1; j++)
                if (world.Height(x + i * 3.5f, z + j * 3.5f) < WorldData.WaterLevel + .25f)
                    return false;
            return true;
        }

        /// <summary>
        /// What can no longer stand where the land is now: it is kept, and the map marks it. A lighthouse
        /// stands on its own rock anywhere.
        /// </summary>
        public static List<(float x, float z)> Stranded(WorldData world)
        {
            var found = new List<(float, float)>();
            foreach (Cabin c in world.Cabins)
                if (!Dry(world, c.X, c.Z))
                    found.Add((c.X, c.Z));
            foreach (Thing t in world.Things)
            {
                Things.Way(t.Yaw, out float wx, out float wz);
                if (t.Kind == ThingKind.Boat && WorldData.WaterLevel - world.Height(t.X, t.Z) < Things.Draught * .5f
                    || t.Kind == ThingKind.Pier && world.Height(t.X + wx * t.Length, t.Z + wz * t.Length) > WorldData.WaterLevel)
                    found.Add((t.X, t.Z));
            }
            return found;
        }
    }
}
