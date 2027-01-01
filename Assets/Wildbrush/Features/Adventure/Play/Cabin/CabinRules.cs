using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Which rooms the cabin has, how far each has grown, and which openings that leaves closed.</summary>
    public static class CabinRooms
    {
        public const string Main = "main";
        /// <summary>In the order they are shown and their lamps go on.</summary>
        public static readonly string[] All = { "kitchen", "workshop", "greenhouse", "reading", "bedroom", "pier" };

        /// <summary>0 while the room is not there, else the highest step built: "kitchen_2" makes 2.</summary>
        public static int Step(ICollection<string> built, string room)
        {
            if (room == Main) return 1;
            if (built == null || Array.IndexOf(All, room) < 0) return 0;
            for (int step = 3; step > 0; step--)
                if (built.Contains(room + "_" + step))
                    return step;
            return 0;
        }

        /// <summary>The room a card grows, or null: "greenhouse_3" grows "greenhouse".</summary>
        public static string Of(string card)
        {
            int cut = card == null ? -1 : card.LastIndexOf('_');
            if (cut <= 0) return null;
            string room = card.Substring(0, cut);
            return Array.IndexOf(All, room) >= 0 ? room : null;
        }

        /// <summary>"kitchen" is "Kitchen": the word model and plan names begin with.</summary>
        public static string Word(string room) => room == Main ? "Cabin" : char.ToUpperInvariant(room[0]) + room.Substring(1);
        public static string PlanFile(string room) => room == Main ? "CabinPlan" : "Plan" + Word(room);
        /// <summary>The walls of a room; the pier has none, its steps are each complete.</summary>
        public static string Shell(string room) => room == "pier" || room == Main ? null : Word(room) + "Shell";
        public static string Inside(string room, int step) => Word(room) + Mathf.Clamp(step, 1, 3);

        /// <summary>The five plugs: their model, the room that owns them, and the room that opens them.</summary>
        public static readonly (string model, string owner, string side, string opens)[] Plugs =
        {
            ("CabinPlugBack", Main, "back", "kitchen"),
            ("CabinPlugLeft", Main, "left", "reading"),
            ("CabinPlugLoft", Main, "loft", "bedroom"),
            ("KitchenPlugLeft", "kitchen", "left", "greenhouse"),
            ("KitchenPlugRight", "kitchen", "right", "workshop"),
        };

        /// <summary>
        /// The room a plug box of a plan waits for, or null when the box is no plug. Plans name their boxes
        /// freely ("CabinPlugBack", "plug_back"), so only the side is read.
        /// </summary>
        public static string Opens(string owner, string box)
        {
            if (string.IsNullOrEmpty(box)) return null;
            string low = box.Replace("_", "").ToLowerInvariant();
            if (!low.Contains("plug")) return null;
            foreach ((string _, string of, string side, string opens) in Plugs)
                if (of == owner && low.EndsWith(side, StringComparison.Ordinal))
                    return opens;
            return null;
        }

        /// <summary>Is this plug in its opening now? Only while its own room stands and the next does not.</summary>
        public static bool Plugged(ICollection<string> built, string owner, string opens) => Step(built, owner) > 0 && Step(built, opens) == 0;
    }

    /// <summary>The loft and alcove places: beds for as many as play, the others nooks to read, for plants, to store.</summary>
    public static class CabinBeds
    {
        public static readonly string[] Nooks = { "sleep", "read", "plant", "store" };

        public static int Count(int players) => Mathf.Clamp(players, 1, 4);
        /// <summary>The station kind of place <paramref name="index"/> (0 to 3).</summary>
        public static string Kind(int index, int players) => index < Count(players) ? "sleep" : Nooks[Mathf.Clamp(index, 0, Nooks.Length - 1)];
        /// <summary>
        /// The hour one wakes when lying down at this hour. Always 7 at first; once one may sleep at any time
        /// (<paramref name="any"/>) a morning in bed ends at noon and an afternoon in the evening.
        /// </summary>
        public static float Wake(float hour, bool any) => !any || hour < 5f || hour >= 17f ? 7f : hour < 11f ? 12f : 18f;

        /// <summary>Slept well in a real bed: lighter feet for six hours, never less than a meal already gives.</summary>
        public static void Rested(AdventureState state, float hour)
        {
            const double hours = 6;
            double now = state.Clock(hour);
            float much = Math.Max(.06f, state.Kind("walk", hour));
            double till = Math.Max(now + hours, state.Kind("walk", hour) > 0f ? state.Number("kind.walk.till") : 0);
            state.Numbers["kind.walk"] = much;
            state.Numbers["kind.walk.till"] = till;
            state.Numbers["kind.walk.hours"] = till - now;
        }

        /// <summary>The model of that place: the first of <paramref name="models"/> is the bed.</summary>
        public static string Model(int index, int players, IReadOnlyList<string> models)
        {
            if (models == null || models.Count == 0) return null;
            return index < Count(players) ? models[0] : models[Mathf.Min(index, models.Count - 1)];
        }
    }

    /// <summary>The stove: it takes logs, burns them down over the evening, and its glow comes and goes softly.</summary>
    public sealed class StoveFire
    {
        /// <summary>One log lasts four minutes; three fill it for the twelve dark minutes of a day.</summary>
        public const float Log = 240f, Most = 3f * Log, Embers = 60f;

        /// <summary>Seconds of burning left.</summary>
        public float Wood { get; private set; }
        /// <summary>0 cold to 1 full fire, never jumping.</summary>
        public float Glow { get; private set; }
        public bool Burning => Wood > 0f;
        public bool Takes => Wood <= Most - Log + 1f;
        /// <summary>Out, or down to the embers of its last minute: a log on it now lights it.</summary>
        public bool Sunk => Wood <= Embers;

        public StoveFire(float wood = 0f)
        {
            Wood = Mathf.Clamp(wood, 0f, Most);
            Glow = Wanted;
        }

        /// <summary>Low embers for the last minute, a full fire with a log and more.</summary>
        private float Wanted => Wood <= 0f ? 0f : Mathf.Lerp(.35f, 1f, Mathf.Clamp01(Wood / Embers));

        public bool Add()
        {
            if (!Takes) return false;
            Wood += Log;
            return true;
        }

        /// <summary>Twigs under a pot: two minutes of fire where there was none.</summary>
        public void Kindle() => Wood = Mathf.Max(Wood, 2f * Embers);

        /// <summary>Burnt out while nobody looked: after a night's sleep.</summary>
        public void Out()
        {
            Wood = 0f;
            Glow = 0f;
        }

        /// <summary>The night is over: only the embers of its last minute are left.</summary>
        public void Low() => Wood = Mathf.Min(Wood, Embers);

        public void Tick(float step)
        {
            Wood = Mathf.Max(0f, Wood - step);
            // Catching takes three seconds, dying down ten.
            Glow = Mathf.MoveTowards(Glow, Wanted, step / (Wanted > Glow ? 3f : 10f));
        }
    }

    /// <summary>
    /// How a new room comes: the view dims softly, at the darkest moment the room is there, the view clears, and
    /// then the lamps go on one after the other. Nothing is ever shown changing.
    /// </summary>
    public sealed class CabinGrowth
    {
        public const float Dim = .8f, Swap = 1f, Clear = 2f, Between = .45f, Fade = .6f;

        public float Time { get; private set; } = float.PositiveInfinity;
        public int Lamps { get; private set; }
        private bool swapped;

        public bool Running => Time < Clear + Lamps * Between + Fade;
        /// <summary>The walker stands still while it cannot see.</summary>
        public bool Holds => Time < Clear;
        /// <summary>0 clear to 1 dark.</summary>
        public float Veil => Time < Swap ? Smooth(Time / Dim) : Time < Clear ? 1f - Smooth((Time - Swap - .2f) / (Clear - Swap - .2f)) : 0f;

        public void Begin(int lamps)
        {
            Time = 0f;
            Lamps = Math.Max(0, lamps);
            swapped = false;
        }

        /// <summary>True once, at the darkest moment: now put the room there.</summary>
        public bool Tick(float step)
        {
            if (!Running) return false;
            Time += Math.Min(step, .1f);
            if (swapped || Time < Swap) return false;
            return swapped = true;
        }

        /// <summary>How bright the new room's lamp of this place in the row is, 0 to 1.</summary>
        public float Lamp(int index) => float.IsPositiveInfinity(Time) ? 1f : Smooth((Time - Clear - index * Between) / Fade);

        private static float Smooth(float t)
        {
            t = Mathf.Clamp01(t);
            return t * t * (3f - 2f * t);
        }
    }

    /// <summary>The cabin as the walker meets it: the plans of its rooms, the door that E swings, and a way out of any wall.</summary>
    public sealed class CabinHouse : PlanBuilding
    {
        /// <summary>The shut door's box in the plan's metres; no width while there is none.</summary>
        public PlanPiece Door;
        public bool DoorShut;

        public CabinHouse(Vector3 at, float yaw) : base(at, yaw) { }

        /// <summary>The rooms that stand, by what is built, with the plugs of every opening that leads on taken out.</summary>
        public void Grow(ICollection<string> built, Func<string, Plan> plans)
        {
            Gone.Clear();
            Room(CabinRooms.Main, 1, plans, built);
            foreach (string room in CabinRooms.All) Room(room, CabinRooms.Step(built, room), plans, built);
        }

        private void Room(string room, int step, Func<string, Plan> plans, ICollection<string> built)
        {
            Plan plan = step > 0 ? plans(room) : null;
            Set(room, plan, step);
            if (plan == null) return;
            foreach (PlanPiece plug in plan.Plugs) Open(room, plug.Name, built);
            foreach (PlanPiece wall in plan.Walls) Open(room, wall.Name, built);
        }

        private void Open(string room, string box, ICollection<string> built)
        {
            string opens = CabinRooms.Opens(room, box);
            if (opens != null && CabinRooms.Step(built, opens) > 0) Gone.Add(box);
        }

        /// <summary>
        /// The main house's roof is no floor, so it is not among the plan's ceilings: two slopes from the ridge, and
        /// under them the rafters. One ducks under them, or the eye looks into the roof by the eaves.
        /// </summary>
        public override float CeilingAt(Vector3 feet)
        {
            Vector3 p = In(feet);
            float best = base.CeilingAt(feet);
            if (Mathf.Abs(p.x) < RoofX && Mathf.Abs(p.z) < RoofZ) best = Mathf.Min(best, At.y + Ridge - Slope * Mathf.Abs(p.x) - Rafter);
            return best;
        }

        /// <summary>As tools/models/cabin/shell.py builds them (ceil_y), in the plan's metres.</summary>
        private const float Ridge = 4.95f, Slope = .3f, Rafter = .1f, RoofX = 3.8f, RoofZ = 2.8f;

        public override bool Blocked(Vector3 feet, float girth, bool leaving)
        {
            if (DoorShut && !leaving && Door.X1 > Door.X0)
            {
                Vector3 p = In(feet);
                float dx = p.x - Mathf.Clamp(p.x, Door.X0, Door.X1), dz = p.z - Mathf.Clamp(p.z, Door.Z0, Door.Z1);
                if (Door.Y1 > p.y + MaxStep && Door.Y0 < p.y + Eye && dx * dx + dz * dz < girth * girth) return true;
            }
            return base.Blocked(feet, girth, leaving);
        }

        /// <summary>
        /// The nearest place to stand to <paramref name="feet"/> that is in no wall, on a floor of the house or on
        /// the land around it: where the walker goes when a room grew around it.
        /// </summary>
        public Vector3 Free(Vector3 feet, float girth, Func<float, float, float> land)
        {
            for (int ring = 0; ring <= 40; ring++)
            {
                float far = ring * .25f;
                int around = ring == 0 ? 1 : 8 + ring * 2;
                for (int i = 0; i < around; i++)
                {
                    double turn = i * 2.0 * Math.PI / around;
                    float x = feet.x + far * (float)Math.Sin(turn), z = feet.z + far * (float)Math.Cos(turn);
                    float floor = Support(x, z, feet.y + .1f), ground = land != null ? land(x, z) : float.NegativeInfinity;
                    // A floor at the feet's own height first; outside the house the land.
                    float y = floor > ground - MaxStep ? floor : Covers(new Vector3(x, 0, z)) ? float.NegativeInfinity : ground;
                    if (float.IsNegativeInfinity(y) || Math.Abs(y - feet.y) > 1.2f) continue;
                    var there = new Vector3(x, y, z);
                    if (!Blocked(there, girth + .05f, false)) return there;
                }
            }
            return feet;
        }
    }
}
