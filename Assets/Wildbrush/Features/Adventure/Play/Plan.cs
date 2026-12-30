using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A box of a plan. Step 0 counts always, 1 to 3 only while that step of its room stands.</summary>
    public struct PlanPiece
    {
        public string Name;
        public float X0, X1, Y0, Y1, Z0, Z1;
        public int Step;

        public bool Over(float x, float z) => x >= X0 && x <= X1 && z >= Z0 && z <= Z1;
    }

    /// <summary>A named spot of a plan: a seat, a lamp, a station, a place for a find.</summary>
    public struct PlanPlace
    {
        public string Name, Kind;
        public Vector3 At;
        public float Yaw;
        public int Step;
        /// <summary>Greenhouse beds: where plants stand.</summary>
        public Vector3[] Pots;
    }

    /// <summary>
    /// A Plan&lt;Name&gt;.json from Resources/Models (docs/adventure-parts.md), in the metres of its model. What this
    /// does not read (a cave's grid) is in <see cref="All"/>.
    /// </summary>
    public sealed class Plan
    {
        private static readonly Dictionary<string, Plan> read = new Dictionary<string, Plan>();

        public readonly List<PlanPiece> Floors = new List<PlanPiece>(), Walls = new List<PlanPiece>(),
            Furniture = new List<PlanPiece>(), Openings = new List<PlanPiece>(), Plugs = new List<PlanPiece>();
        public readonly List<PlanPlace> Sit = new List<PlanPlace>(), Lamps = new List<PlanPlace>(),
            Stations = new List<PlanPlace>(), Spots = new List<PlanPlace>(), Places = new List<PlanPlace>();
        /// <summary>The whole file: maps, lists, doubles and strings.</summary>
        public Dictionary<string, object> All { get; private set; } = new Dictionary<string, object>();

        /// <summary>By the file's name without its ending: "PlanKitchen", "CabinPlan". Null when there is none.</summary>
        public static Plan Load(string file)
        {
            if (read.TryGetValue(file, out Plan known)) return known;
            var text = Resources.Load<TextAsset>("Models/" + file);
            Plan plan = null;
            if (text != null)
            {
                try { plan = Read(text.text); }
                catch (System.Exception e) { Debug.LogError($"plan {file} not read: {e.Message}"); }
            }
            return read[file] = plan;
        }

        public static Plan Read(string json)
        {
            var plan = new Plan { All = (Dictionary<string, object>)Json.Read(json) };
            Pieces(plan.All, "floors", plan.Floors);
            Pieces(plan.All, "walls", plan.Walls);
            Pieces(plan.All, "furniture", plan.Furniture);
            Pieces(plan.All, "openings", plan.Openings);
            Pieces(plan.All, "plugs", plan.Plugs);
            Points(plan.All, "sit", plan.Sit);
            Points(plan.All, "lamps", plan.Lamps);
            Points(plan.All, "stations", plan.Stations);
            Points(plan.All, "spots", plan.Spots);
            Points(plan.All, "places", plan.Places);
            return plan;
        }

        public static float Number(Dictionary<string, object> from, string name, float otherwise = 0f) =>
            from.TryGetValue(name, out object value) && value is double number ? (float)number : otherwise;
        public static string Text(Dictionary<string, object> from, string name) =>
            from.TryGetValue(name, out object value) ? value as string : null;

        private static IEnumerable<Dictionary<string, object>> Each(Dictionary<string, object> from, string name)
        {
            if (!from.TryGetValue(name, out object value) || !(value is List<object> list)) yield break;
            foreach (object one in list)
                if (one is Dictionary<string, object> map)
                    yield return map;
        }

        private static void Pieces(Dictionary<string, object> from, string name, List<PlanPiece> into)
        {
            foreach (Dictionary<string, object> b in Each(from, name))
            {
                float y = Number(b, "y", Number(b, "y1"));
                into.Add(new PlanPiece
                {
                    Name = Text(b, "name") ?? "", X0 = Number(b, "x0"), X1 = Number(b, "x1"), Z0 = Number(b, "z0"), Z1 = Number(b, "z1"),
                    Y0 = Number(b, "y0", y), Y1 = Number(b, "y1", y), Step = (int)Number(b, "step"),
                });
            }
        }

        private static void Points(Dictionary<string, object> from, string name, List<PlanPlace> into)
        {
            foreach (Dictionary<string, object> p in Each(from, name))
            {
                Vector3[] pots = null;
                if (p.TryGetValue("pots", out object value) && value is List<object> list)
                    pots = list.ConvertAll(one => one is List<object> at && at.Count > 2
                        ? new Vector3((float)(double)at[0], (float)(double)at[1], (float)(double)at[2]) : Vector3.zero).ToArray();
                into.Add(new PlanPlace
                {
                    Name = Text(p, "name") ?? "", Kind = Text(p, "kind") ?? "", Yaw = Number(p, "yaw"), Step = (int)Number(p, "step"),
                    At = new Vector3(Number(p, "x"), Number(p, "y"), Number(p, "z")), Pots = pots,
                });
            }
        }
    }

    /// <summary>
    /// A house, a ruin or a pier one can walk through, made of the plans of its rooms: <see cref="Set"/> puts a
    /// room there at a step, or takes it away. Put it in with Play.Walker.Add(building).
    /// </summary>
    public class PlanBuilding : Building
    {
        public const float MaxStep = .42f, Eye = 1.65f;

        private sealed class Room
        {
            public Plan Plan;
            public int Step;
        }

        private readonly Dictionary<string, Room> rooms = new Dictionary<string, Room>();
        private readonly float sin, cos;

        public Vector3 At { get; }
        public override float Yaw { get; }
        /// <summary>Names of plugs, walls and furniture that are not there now: an open door, an opening.</summary>
        public readonly HashSet<string> Gone = new HashSet<string>();

        public PlanBuilding(Vector3 at, float yaw)
        {
            At = at;
            Yaw = yaw;
            // Plain maths, not Quaternion: then the tests outside Unity can walk through a house too.
            sin = (float)System.Math.Sin(yaw * System.Math.PI / 180.0);
            cos = (float)System.Math.Cos(yaw * System.Math.PI / 180.0);
        }

        /// <summary>This room is there at this step; step 0 or no plan takes it away.</summary>
        public void Set(string room, Plan plan, int step = 1)
        {
            if (plan == null || step <= 0) rooms.Remove(room);
            else rooms[room] = new Room { Plan = plan, Step = step };
        }

        /// <summary>From the plan's metres to the world, and back.</summary>
        public Vector3 Out(Vector3 local) => new Vector3(At.x + local.x * cos + local.z * sin, At.y + local.y, At.z + local.z * cos - local.x * sin);
        public Vector3 In(Vector3 world)
        {
            float x = world.x - At.x, z = world.z - At.z;
            return new Vector3(x * cos - z * sin, world.y - At.y, x * sin + z * cos);
        }

        /// <summary>Floors under a roof: all but decks, steps, piers and paths.</summary>
        protected virtual bool Roofed(in PlanPiece floor) =>
            !(floor.Name.Contains("deck") || floor.Name.Contains("step") || floor.Name.Contains("pier") || floor.Name.Contains("path"));

        public override bool Indoors(Vector3 feet)
        {
            Vector3 p = In(feet);
            foreach (Room room in rooms.Values)
                foreach (PlanPiece f in room.Plan.Floors)
                    if (Here(f, room) && Roofed(f) && f.Over(p.x, p.z) && p.y > f.Y1 - .6f && p.y < f.Y1 + 2.6f) return true;
            return false;
        }

        public override bool Covers(Vector3 at)
        {
            Vector3 p = In(at);
            foreach (Room room in rooms.Values)
                foreach (PlanPiece f in room.Plan.Floors)
                    if (Here(f, room) && f.Over(p.x, p.z)) return true;
            return false;
        }

        public override float Support(float x, float z, float height)
        {
            Vector3 p = In(new Vector3(x, height, z));
            float best = float.NegativeInfinity;
            foreach (Room room in rooms.Values)
                foreach (PlanPiece f in room.Plan.Floors)
                    if (f.Y1 <= p.y + MaxStep + 1e-4f && f.Y1 > best && Here(f, room) && f.Over(p.x, p.z)) best = f.Y1;
            return At.y + best;
        }

        public override float CeilingAt(Vector3 feet)
        {
            Vector3 p = In(feet);
            float best = float.PositiveInfinity;
            foreach (Room room in rooms.Values)
                foreach (PlanPiece f in room.Plan.Floors)
                    if (f.Y1 > p.y + MaxStep && f.Y1 < best && Here(f, room) && f.Over(p.x, p.z)) best = f.Y1;
            return At.y + best;
        }

        public override bool Blocked(Vector3 feet, float girth, bool leaving)
        {
            Vector3 p = In(feet);
            foreach (Room room in rooms.Values)
            {
                foreach (PlanPiece f in room.Plan.Floors)
                    if (f.Y1 > p.y + MaxStep && f.Y1 < p.y + Eye && Here(f, room) && f.Over(p.x, p.z)) return true;
                if (Hits(room.Plan.Walls, room, p, girth) || Hits(room.Plan.Furniture, room, p, girth) || Hits(room.Plan.Plugs, room, p, girth)) return true;
            }
            return false;
        }

        private bool Hits(List<PlanPiece> boxes, Room room, Vector3 p, float girth)
        {
            foreach (PlanPiece b in boxes)
            {
                if (b.Y1 <= p.y + MaxStep || b.Y0 >= p.y + Eye || !Here(b, room)) continue;
                float dx = p.x - Mathf.Clamp(p.x, b.X0, b.X1), dz = p.z - Mathf.Clamp(p.z, b.Z0, b.Z1);
                if (dx * dx + dz * dz < girth * girth) return true;
            }
            return false;
        }

        private bool Here(in PlanPiece piece, Room room) => (piece.Step == 0 || piece.Step == room.Step) && !Gone.Contains(piece.Name);

        /// <summary>Everything of one kind that is there now, in the world: Each(p => p.Stations).</summary>
        public IEnumerable<(string room, PlanPlace place)> Each(System.Func<Plan, List<PlanPlace>> which)
        {
            foreach (KeyValuePair<string, Room> room in rooms)
                foreach (PlanPlace one in which(room.Value.Plan))
                {
                    if (one.Step != 0 && one.Step != room.Value.Step) continue;
                    PlanPlace there = one;
                    there.At = Out(one.At);
                    there.Yaw = Mathf.Repeat(one.Yaw + Yaw, 360f);
                    if (one.Pots != null) there.Pots = System.Array.ConvertAll(one.Pots, Out);
                    yield return (room.Key, there);
                }
        }

        /// <summary>E sits down on the seats of the plans.</summary>
        public override bool Deed(Explorer walker, Vector3 ahead, out string hint, out System.Action press)
        {
            foreach ((string _, PlanPlace seat) in Each(p => p.Sit))
            {
                Vector3 to = seat.At - walker.Position;
                if (Mathf.Abs(to.y - .45f) > .4f || new Vector2(to.x, to.z).magnitude > 1.1f) continue;
                Offer = seat.At;
                hint = "E  sit";
                press = () => walker.SitAt(seat.At + Vector3.up * .7f, seat.Yaw, 5f, false);
                return true;
            }
            hint = null;
            press = null;
            return false;
        }
    }
}
