using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The one cabin by the lake: it stands at the map's cabin place, grows room by room with the cards that are
    /// built, and is lived in: the door, the lamps, the stove, the seats and the beds. The rules are in
    /// CabinRules.cs; this file is what one sees and does.
    /// </summary>
    public sealed partial class CabinHome : Part, ICabin
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("cabin", 20, () => new CabinHome());

        private const float Girth = .3f;
        /// <summary>Of fire, and of lamps: warm, but wood, sofa and plants keep colours of their own in it.</summary>
        private static readonly Color Warm = new Color(1f, .52f, .2f), Bulb = new Color(1f, .78f, .52f);
        private static readonly Need[] OneLog = { new Need("wood", 1) };

        private sealed class Lamp
        {
            public string Key, Room;
            public Vector3 At, Switch;
            public bool On = true, Fire;
            /// <summary>How bright now, and how bright it was last drawn.</summary>
            public float Glow, Drawn = -1f;
            /// <summary>Its place in the row of a room that is just growing, else -1.</summary>
            public int Row = -1;
        }

        private sealed class Bed
        {
            public Vector3 At, Eye;
            public float Yaw;
        }

        private CabinHouse house;
        private Plan main;
        private Transform root, inner, door;
        private Quaternion doorRest;
        private readonly Dictionary<string, GameObject> shown = new Dictionary<string, GameObject>();
        private readonly List<Lamp> lamps = new List<Lamp>();
        private readonly List<Bed> beds = new List<Bed>();
        private readonly List<StationAt> stations = new List<StationAt>();
        private readonly List<string> placeModels = new List<string>();
        private readonly HashSet<string> off = new HashSet<string>(StringComparer.Ordinal);
        private readonly CabinGrowth growth = new CabinGrowth();
        private readonly List<Wisp> wisps = new List<Wisp>();
        // A fire burns when one first comes home.
        private StoveFire fire = new StoveFire(StoveFire.Log * 1.5f);
        private Action swing, feed, warm, wants, flick, lie;
        private Lamp aimedLamp;
        private Bed aimedBed;
        private string growing;
        private bool there, inside, holding, doorOpen = true;
        private float doorTurn = 1f, doorOpenYaw = -100f, look, near = float.PositiveInfinity, calm, breath, smokeDrawn = -1f;
        private Vector3 doorAt, stoveAt, smokeAt, fireAt;
        private bool lay;
        private int fixedBeds = -1;

        /// <summary>
        /// The hour to wake at for the one who lies in a bed here: 7, or 12 and 18 for a nap once
        /// "sleep_any" is known. The host sets the clock; this only says when.
        /// </summary>
        public float WakeHour { get; private set; } = 7f;
        private bool hasDoor, hasStove;
        private Mesh glowMesh, smokeMesh;
        private MeshFilter glowShown, smokeShown;

        public Vector3 At { get; private set; }
        public float Yaw { get; private set; }
        public Vector3 Out(Vector3 local) => house != null ? house.Out(local) : local;
        public bool Inside => inside;
        public int Step(string room) => there ? CabinRooms.Step(Play.State.Built, room) : 0;
        public IReadOnlyList<StationAt> Stations => stations;

        /// <summary>Pay for a card and build it; the room then grows by itself. False when it cannot be built now.</summary>
        public bool Build(UpgradeCard card)
        {
            if (card == null || !Play.State.Build(Play.Me, card)) return false;
            Play.Tell("built", card.Id, 1f, At);
            return true;
        }

        public override void Begin()
        {
            if (!Spots.First(Play.World, PlaceType.Cabin, out MapPlace place))
            {
                Debug.LogWarning("adventure cabin: this map has no place for it");
                return;
            }
            At = new Vector3(place.X, Play.World.Height(place.X, place.Z), place.Z);
            Yaw = place.Yaw;
            house = new CabinHouse(At, Yaw);
            root = new GameObject("Cabin").transform;
            root.SetParent(Play.Root, false);
            root.SetPositionAndRotation(At, Quaternion.Euler(0, Yaw, 0));
            inner = new GameObject("Inside").transform;
            inner.SetParent(root, false);

            swing = Swing;
            feed = Feed;
            warm = () => Hands("warmhands", fireAt, null);
            wants = () => Play.Say("The stove wants a log of wood");
            flick = Flick;
            lie = Lie;

            main = Plan.Load(CabinRooms.PlanFile(CabinRooms.Main));
            if (main == null) Debug.LogWarning("adventure cabin: CabinPlan is missing, the cabin stands but cannot be walked in");
            Dye(Show("CabinShell", root), place.Look);
            Show("CabinDeck", root);
            Show("CabinRoom", inner);
            if (main != null) Furnish();
            doorTurn = doorOpen ? 1f : 0f;
            Raise();
            foreach (Lamp lamp in lamps) lamp.Glow = Wanted(lamp);
            Play.Walker.Add(house);
            there = true;
        }

        private static Dictionary<string, object> Map(Dictionary<string, object> from, string name) =>
            from != null && from.TryGetValue(name, out object value) ? value as Dictionary<string, object> : null;
        private static List<object> Row(Dictionary<string, object> from, string name) =>
            from != null && from.TryGetValue(name, out object value) ? value as List<object> : null;
        private static Vector3 Point(Dictionary<string, object> from) => new Vector3(Plan.Number(from, "x"), Plan.Number(from, "y"), Plan.Number(from, "z"));

        /// <summary>Outside walls and roof by the land (the cabin place's Look, 1 + LandKind): linear colours.</summary>
        private static readonly (Vector3 wall, Vector3 roof)[] Dyes =
        {
            (new Vector3(.55f, .52f, .45f), new Vector3(.045f, .085f, .14f)),  // coast: limewash and slate
            (new Vector3(.07f, .17f, .15f), new Vector3(.23f, .04f, .025f)),   // islands: sea green and red
            (new Vector3(.028f, .017f, .011f), new Vector3(.045f, .08f, .02f)),// mountains: tar and moss
            (new Vector3(.32f, .18f, .045f), new Vector3(.10f, .03f, .02f))    // river: ochre and brick
        };

        /// <summary>The valley's cabin, and one on a map made before (Look 0), keep their own colours.</summary>
        private static void Dye(GameObject shell, int look)
        {
            int i = look - 2;
            if (shell == null || i < 0 || i >= Dyes.Length) return;
            var paint = new MaterialPropertyBlock();
            paint.SetVector("_DyeWall", new Vector4(Dyes[i].wall.x, Dyes[i].wall.y, Dyes[i].wall.z, 1f));
            paint.SetVector("_DyeRoof", new Vector4(Dyes[i].roof.x, Dyes[i].roof.y, Dyes[i].roof.z, 1f));
            foreach (Renderer renderer in shell.GetComponentsInChildren<Renderer>(true)) renderer.SetPropertyBlock(paint);
        }

        private GameObject Show(string name, Transform under, Vector3 at = default, float yaw = 0f)
        {
            Model model = name != null ? Models.Get(name) : null;
            if (model == null) return null;
            GameObject made = Models.Spawn(model, under);
            made.transform.localPosition = at;
            made.transform.localRotation = Quaternion.Euler(0, yaw, 0) * made.transform.localRotation;
            return made;
        }

        /// <summary>A room's model is made the first time it is wanted and hidden when it is not.</summary>
        private void Shown(string name, bool on, Transform under)
        {
            if (name == null) return;
            if (!shown.TryGetValue(name, out GameObject made))
            {
                if (!on) return;
                shown[name] = made = Show(name, under);
            }
            if (made != null) made.SetActive(on);
        }

        /// <summary>What the main plan says besides its boxes: the door, the stove, the beds and nooks.</summary>
        private void Furnish()
        {
            Dictionary<string, object> d = Map(main.All, "door");
            if (d != null)
            {
                hasDoor = true;
                Vector3 hinge = Point(d);
                doorOpenYaw = Plan.Number(d, "openYawDegrees", -100f);
                Dictionary<string, object> box = Map(d, "closedBox");
                var handle = new Vector3(hinge.x, hinge.y + 1.05f, hinge.z - Plan.Number(d, "width", .95f) * .5f);
                if (box != null)
                {
                    house.Door = new PlanPiece
                    {
                        Name = "door", X0 = Plan.Number(box, "x0"), X1 = Plan.Number(box, "x1"), Y0 = Plan.Number(box, "y0"),
                        Y1 = Plan.Number(box, "y1"), Z0 = Plan.Number(box, "z0"), Z1 = Plan.Number(box, "z1"),
                    };
                    handle = new Vector3((house.Door.X0 + house.Door.X1) * .5f, house.Door.Y0 + 1.05f, (house.Door.Z0 + house.Door.Z1) * .5f);
                }
                doorAt = house.Out(handle);
                GameObject leaf = Show(Plan.Text(d, "model") ?? "CabinDoor", root, hinge);
                if (leaf != null)
                {
                    door = leaf.transform;
                    doorRest = door.localRotation;
                }
            }

            Dictionary<string, object> stove = Map(main.All, "stove");
            if (stove != null)
            {
                hasStove = true;
                Vector3 at = Point(stove);
                stoveAt = house.Out(at);
                List<object> top = Row(stove, "chimneyTop");
                smokeAt = house.Out(top != null && top.Count > 2 ? new Vector3((float)(double)top[0], (float)(double)top[1], (float)(double)top[2]) : at + Vector3.up * 5f);
            }

            List<object> names = Row(main.All, "placeModels");
            if (names != null)
                foreach (object name in names)
                    if (name is string word)
                        placeModels.Add(word);
            int players = Play.State.Players.Count, index = 0;
            List<object> places = Row(main.All, "places");
            if (places == null) return;
            foreach (object one in places)
            {
                if (!(one is Dictionary<string, object> p) || index > 3) continue;
                Vector3 at = Point(p);
                float yaw = Plan.Number(p, "yaw");
                Show(CabinBeds.Model(index, players, placeModels), inner, at, yaw);
                // One stands beside it, towards the middle of the house, and looks at it.
                float side = at.x < 0f ? 1f : -1f;
                stations.Add(new StationAt
                {
                    Kind = CabinBeds.Kind(index, players), Room = CabinRooms.Main, Name = Plan.Text(p, "name") ?? "place_" + index,
                    At = house.Out(new Vector3(at.x + side * .9f, at.y, at.z)), Yaw = Mathf.Repeat((side > 0f ? 270f : 90f) + Yaw, 360f),
                });
                Dictionary<string, object> lying = Map(p, "lie");
                if (lying != null && index < CabinBeds.Count(players)) beds.Add(Lying(lying));
                index++;
            }
        }

        /// <summary>The first <see cref="StationAt"/> entries are the beds and nooks of the main house; they stay.</summary>
        private int fixedStations = -1;

        /// <summary>Put there what is built now: plans to walk, models, plugs, lamps and stations.</summary>
        private void Raise()
        {
            ICollection<string> built = Play.State.Built;
            house.Grow(built, room => room == CabinRooms.Main ? main : Plan.Load(CabinRooms.PlanFile(room)));
            foreach (string room in CabinRooms.All)
            {
                int step = CabinRooms.Step(built, room);
                Shown(CabinRooms.Shell(room), step > 0, root);
                for (int s = 1; s <= 3; s++) Shown(CabinRooms.Inside(room, s), s == step, room == "pier" ? root : inner);
            }
            foreach ((string model, string owner, string _, string opens) in CabinRooms.Plugs)
                Shown(model, CabinRooms.Plugged(built, owner, opens), root);
            roofed.Clear();
            foreach (string room in CabinRooms.All)
                if (room != "pier" && CabinRooms.Step(built, room) > 0)
                    roofed.Add((room, Plan.Load(CabinRooms.PlanFile(room))));
            Gather();
        }

        private void Gather()
        {
            var before = new Dictionary<string, float>();
            foreach (Lamp lamp in lamps) before[lamp.Key] = lamp.Glow;
            lamps.Clear();
            LampsOf(CabinRooms.Main, main, 1);
            foreach (string room in CabinRooms.All)
            {
                int step = CabinRooms.Step(Play.State.Built, room);
                if (step > 0) LampsOf(room, Plan.Load(CabinRooms.PlanFile(room)), step);
            }
            int row = 0;
            foreach (Lamp lamp in lamps)
            {
                lamp.On = !off.Contains(lamp.Key);
                bool known = before.TryGetValue(lamp.Key, out float glow);
                // The lamps of a new room wait in the dark for their turn.
                if (!known && lamp.Room == growing && !lamp.Fire) lamp.Row = row++;
                lamp.Glow = known ? glow : 0f;
            }

            if (fixedStations < 0) fixedStations = stations.Count;
            stations.RemoveRange(fixedStations, stations.Count - fixedStations);
            if (fixedBeds < 0) fixedBeds = beds.Count;
            beds.RemoveRange(fixedBeds, beds.Count - fixedBeds);
            foreach (string room in CabinRooms.All) BedsOf(Plan.Load(CabinRooms.PlanFile(room)), CabinRooms.Step(Play.State.Built, room));
            bool cook = false, store = false;
            foreach ((string room, PlanPlace place) in house.Each(p => p.Stations))
            {
                cook |= room == CabinRooms.Main && place.Kind == "cook";
                store |= room == CabinRooms.Main && place.Kind == "store";
                stations.Add(new StationAt { Kind = place.Kind, Room = room, Name = place.Name, At = place.At, Yaw = place.Yaw, Pots = place.Pots });
            }
            if (main == null) return;
            // Until the plan names them itself: one cooks at the stove, and the chest stores.
            if (!cook && hasStove)
            {
                Vector3 at = house.In(stoveAt);
                stations.Add(new StationAt { Kind = "cook", Room = CabinRooms.Main, Name = "stove", At = house.Out(new Vector3(at.x + .9f, .6f, at.z)), Yaw = Mathf.Repeat(270f + Yaw, 360f) });
            }
            if (!store)
                foreach (PlanPiece box in main.Furniture)
                {
                    if (box.Name != "chest") continue;
                    var middle = new Vector3((box.X0 + box.X1) * .5f, box.Y0, (box.Z0 + box.Z1) * .5f);
                    Vector3 to = new Vector3(-middle.x, 0f, -middle.z).normalized;
                    stations.Add(new StationAt
                    {
                        Kind = "store", Room = CabinRooms.Main, Name = "chest", At = house.Out(middle + to * .9f),
                        Yaw = Mathf.Repeat(Mathf.Atan2(-to.x, -to.z) * Mathf.Rad2Deg + Yaw, 360f),
                    });
                }
        }

        private Bed Lying(Dictionary<string, object> lying)
        {
            Vector3 middle = Point(lying);
            var head = new Vector3(Plan.Number(lying, "headX", middle.x), middle.y, Plan.Number(lying, "headZ", middle.z));
            Vector3 along = middle - head;
            return new Bed
            {
                At = house.Out(middle),
                Eye = house.Out(Vector3.Lerp(middle, head, .6f) + Vector3.up * .28f),
                Yaw = Mathf.Repeat(Mathf.Atan2(along.x, along.z) * Mathf.Rad2Deg + Yaw, 360f),
            };
        }

        /// <summary>The beds of a room: its stations that carry a place to lie.</summary>
        private void BedsOf(Plan plan, int step)
        {
            List<object> all = step > 0 && plan != null ? Row(plan.All, "stations") : null;
            if (all == null) return;
            foreach (object one in all)
            {
                if (!(one is Dictionary<string, object> station) || !(Map(station, "lie") is Dictionary<string, object> lying)) continue;
                int only = (int)Plan.Number(station, "step");
                if (only == 0 || only == step) beds.Add(Lying(lying));
            }
        }

        /// <summary>The lamps of one plan at one step, each with its switch; the bedside lamps of the places too.</summary>
        private void LampsOf(string room, Plan plan, int step)
        {
            if (plan == null) return;
            void Add(Dictionary<string, object> from, string name)
            {
                if (from == null) return;
                int only = (int)Plan.Number(from, "step");
                if (only != 0 && only != step) return;
                Vector3 at = Point(from);
                Dictionary<string, object> s = Map(from, "switch");
                lamps.Add(new Lamp
                {
                    Key = room + "/" + name, Room = room, At = house.Out(at), Switch = house.Out(s != null ? Point(s) : at),
                    Fire = name.Contains("fire") || name.Contains("stove"),
                });
            }
            List<object> all = Row(plan.All, "lamps");
            if (all != null)
                for (int i = 0; i < all.Count; i++)
                    if (all[i] is Dictionary<string, object> one)
                        Add(one, Plan.Text(one, "name") ?? "lamp_" + i);
            List<object> places = Row(plan.All, "places");
            if (places == null) return;
            for (int i = 0; i < places.Count && i < 4; i++)
                if (places[i] is Dictionary<string, object> place && Map(place, "lamp") is Dictionary<string, object> beside)
                {
                    // The switch is written beside the lamp, not in it.
                    var whole = new Dictionary<string, object>(beside);
                    if (Map(place, "switch") is Dictionary<string, object> s) whole["switch"] = s;
                    Add(whole, (Plan.Text(place, "name") ?? "place_" + i) + "_lamp");
                }
        }

        public override void Heard(in Happening what)
        {
            if (!there) return;
            if (what.What == "morning")
            {
                // Nobody fed it through the night: the morning finds it cold. Before open eyes it burns down.
                if (Play.Studio.Asleep) fire.Out();
                else fire.Low();
            }
            // A pot on a cold stove: a handful of twigs burns under it.
            if (what.What == "lit" && what.Which == "stove") fire.Kindle();
            // A real bed: the mornings begin lighter.
            if (what.What == "slept")
            {
                if (lay && Play.State.Known.Contains("rested")) CabinBeds.Rested(Play.State, Play.Hour);
            }
            if (what.What != "built") return;
            string room = CabinRooms.Of(what.Which);
            if (room == null) return;
            growing = room;
            int count = 0;
            Plan plan = Plan.Load(CabinRooms.PlanFile(room));
            if (plan != null)
                foreach (PlanPlace lamp in plan.Lamps)
                    if (lamp.Step == 0 || lamp.Step == CabinRooms.Step(Play.State.Built, room))
                        count++;
            growth.Begin(count);
            // Close by one waits in the soft dark; from far away the room is simply there on coming home.
            if (near < 60f && !Play.Walker.Rooted && !Play.HearingAfar)
            {
                Play.Walker.Rooted = true;
                holding = true;
            }
            if (near < 60f) Play.Say("tok   tok   tok", 2.2f);
        }

        public override void Tick(float step)
        {
            if (!there) return;
            fire.Tick(step);
            if (!Play.Studio.Asleep)
            {
                // Only in these beds, and by the hour it is now: a tent, or the bear, knows no naps.
                lay &= Play.Walker.Abed;
                WakeHour = CabinBeds.Wake(Play.Hour, lay && Play.State.Known.Contains("sleep_any"));
            }
            Vector3 me = Play.Walker.Position;
            look -= step;
            if (look <= 0f)
            {
                look = .2f;
                near = (me - At).magnitude;
                bool now = house.Indoors(me);
                if (now != inside)
                {
                    inside = now;
                    Play.Tell(now ? "entered" : "left", "cabin", 1f, me);
                }
                // A phone leaves the furniture out from further off: a few points behind a pane.
                float shownWithin = PhoneLook.On ? PhoneDetail.Inside(PhoneDetail.Tier) : 140f;
                if (inner.gameObject.activeSelf != near < shownWithin) inner.gameObject.SetActive(near < shownWithin);
            }
            if (growing != null || holding) Growing(step, me);
            if (near > 120f) return;
            RoomLightTick();
            Door(step);
            Glows(step);
            Rooms();
            Breathe(step);
        }

        private void Growing(float step, Vector3 me)
        {
            if (growth.Tick(step))
            {
                Raise();
                // Never left standing in a wall that was not there a moment ago.
                if (house.Blocked(me, Girth, false))
                    Play.Walker.Put(house.Free(me, Girth, Play.World.Height), Play.Walker.Yaw, Play.Walker.Pitch, false);
            }
            if (holding && !growth.Holds)
            {
                Play.Walker.Rooted = false;
                holding = false;
                if (growing != null) Play.Say(growing == "pier" ? "The pier reaches out over the water" : "The " + (growing == "reading" ? "reading room" : growing) + " is ready");
            }
            if (growth.Running) return;
            foreach (Lamp lamp in lamps) lamp.Row = -1;
            growing = null;
        }

        private void Door(float step)
        {
            if (!hasDoor) return;
            doorTurn = Mathf.MoveTowards(doorTurn, doorOpen ? 1f : 0f, step / .9f);
            float eased = doorTurn * doorTurn * (3f - 2f * doorTurn);
            if (door != null) door.localRotation = Quaternion.Euler(0, doorOpenYaw * eased, 0) * doorRest;
            bool shut = doorTurn < .5f;
            if (!shut) house.DoorShut = false;
            else if (!house.DoorShut)
            {
                // It only counts as shut once nobody stands in the doorway.
                bool stuck = house.Blocked(Play.Walker.Position, Girth, false);
                house.DoorShut = true;
                if (!stuck && house.Blocked(Play.Walker.Position, Girth, false)) house.DoorShut = false;
            }
        }

        private float Wanted(Lamp lamp) => lamp.Fire ? fire.Glow : !lamp.On ? 0f : lamp.Row >= 0 ? growth.Lamp(lamp.Row) : 1f;

        /// <summary>Lamps come and go softly; the two nearest that are lit shine as real lights, the others only glow.</summary>
        private void Glows(float step)
        {
            Vector3 eye = Play.Walker.Eye;
            Lamp first = null, second = null;
            float firstFar = float.PositiveInfinity, secondFar = float.PositiveInfinity;
            bool stale = glowMesh == null || Mathf.Abs(fire.Glow - smokeDrawn) > .05f;
            foreach (Lamp lamp in lamps)
            {
                lamp.Glow = Mathf.MoveTowards(lamp.Glow, Wanted(lamp), step * 2.5f);
                stale |= Mathf.Abs(lamp.Glow - lamp.Drawn) > .04f || lamp.Glow <= 0f != lamp.Drawn <= 0f;
                if (lamp.Glow < .03f) continue;
                float far = (lamp.At - eye).sqrMagnitude;
                if (far < firstFar)
                {
                    second = first;
                    secondFar = firstFar;
                    first = lamp;
                    firstFar = far;
                }
                else if (far < secondFar)
                {
                    second = lamp;
                    secondFar = far;
                }
            }
            if (first != null) Shine(first);
            if (second != null) Shine(second);
            if (stale) Wisps();
        }

        /// <summary>Every room that stands, for the light in it: warm by its brightest lamp or its fire.</summary>
        private void Rooms()
        {
            Play.Lamps.Room(house, main, Warmth(CabinRooms.Main));
            for (int i = 0; i < roofed.Count; i++) Play.Lamps.Room(house, roofed[i].plan, Warmth(roofed[i].room));
        }

        /// <summary>The rooms with a roof that stand, kept from Raise: asking the cards for them made new words in every frame.</summary>
        private readonly List<(string room, Plan plan)> roofed = new List<(string, Plan)>();

        private float Warmth(string room)
        {
            float most = 0f;
            foreach (Lamp lamp in lamps)
                if (lamp.Room == room && lamp.Glow > most)
                    most = lamp.Glow;
            return Mathf.Clamp01(most);
        }

        private void Shine(Lamp lamp) =>
            Play.Lamps.Shine(lamp.At, lamp.Fire ? Warm : Bulb, lamp.Fire ? 6.5f : 4.5f, (lamp.Fire ? 1.5f : .9f) * lamp.Glow, lamp.Fire);

        /// <summary>The soft glow round every lit lamp, and the smoke over the chimney. Made again only when a light changed.</summary>
        private void Wisps()
        {
            wisps.Clear();
            foreach (Lamp lamp in lamps)
            {
                lamp.Drawn = lamp.Glow;
                if (lamp.Glow <= 0f) continue;
                // Dreamy paints the pools itself, and a halo laid over the blue turns pink.
                if (PcLook.Dreaming && FineModels.On) continue;
                float size = lamp.Fire ? 1.6f : 1.1f;
                wisps.Add(new Wisp { X = lamp.At.x, Y = lamp.At.y, Z = lamp.At.z, Width = size, Height = size, R = 1f, G = .55f, B = .22f, A = (lamp.Fire ? .55f : .35f) * lamp.Glow });
            }
            Fresh(ref glowMesh, ref glowShown, "Cabin glow", Play.Kit.Glow);

            smokeDrawn = fire.Glow;
            wisps.Clear();
            if (hasStove && fire.Glow > 0f)
                for (int i = 0; i < 5; i++)
                {
                    float up = i / 4f, size = Mathf.Lerp(.7f, 2.4f, up);
                    wisps.Add(new Wisp
                    {
                        X = smokeAt.x + .35f * up * up, Y = smokeAt.y + .3f + 3.6f * up, Z = smokeAt.z + .2f * up, Width = size, Height = size,
                        R = .82f, G = .8f, B = .78f, A = Mathf.Lerp(.3f, .06f, up) * fire.Glow,
                    });
                }
            Fresh(ref smokeMesh, ref smokeShown, "Cabin smoke", Play.Kit.Smoke);
        }

        private void Fresh(ref Mesh mesh, ref MeshFilter filter, string name, Material material)
        {
            if (mesh != null) UnityEngine.Object.Destroy(mesh);
            mesh = Meshes.Wisps(wisps);
            if (filter == null) filter = Kit.Show(Play.Root, name, mesh, material).GetComponent<MeshFilter>();
            else filter.sharedMesh = mesh;
        }

        /// <summary>Sitting by the lit stove the view breathes slowly, a little deeper with a mug in the hand. Nothing else.</summary>
        private void Breathe(float step)
        {
            bool rest = fire.Burning && Play.Walker.Seated && !Play.Walker.Abed && ByFire(Play.Walker.Eye);
            calm = Mathf.MoveTowards(calm, rest ? 1f : 0f, step / 3f);
            if (calm <= 0f) return;
            breath += step;
            float deep = calm * ((Play.Get<IHands>()?.Held ?? Play.Me.Held) == "mug" ? 1f : .6f);
            Transform eye = Play.Camera.transform;
            eye.position += Vector3.up * (Mathf.Sin(breath * 1.15f) * .011f * deep);
            eye.rotation *= Quaternion.Euler(Mathf.Sin(breath * 1.15f - .6f) * .35f * deep, 0f, 0f);
        }

        private bool ByFire(Vector3 eye)
        {
            foreach (Lamp lamp in lamps)
                if (lamp.Fire && (lamp.At - eye).sqrMagnitude < 14f)
                    return true;
            return false;
        }

        public override bool Offers(out Offer offer)
        {
            offer = new Offer { Far = float.PositiveInfinity };
            if (!there || near > 30f || growth.Holds || Play.Walker.Seated) return false;
            if (hasDoor) Better(ref offer, doorAt, doorOpen ? "close the door" : "open the door", swing);
            bool log = fire.Takes && Play.State.Have(Play.Me, "wood") > 0;
            foreach (Lamp lamp in lamps)
                if (lamp.Fire)
                {
                    // Every stove of the house is fed by the same logs and burns as one fire.
                    if (Better(ref offer, lamp.At, log ? "add a log" : fire.Burning ? "warm your hands" : "light the stove", log ? feed : fire.Burning ? warm : wants))
                        fireAt = lamp.At;
                }
                else if (Better(ref offer, lamp.Switch, lamp.On ? "lamp off" : "lamp on", flick, 2.2f)) aimedLamp = lamp;
            foreach (Bed bed in beds)
                if (Better(ref offer, bed.At, "lie down", lie))
                    aimedBed = bed;
            return offer.Do != null;
        }

        private bool Better(ref Offer offer, Vector3 at, string words, Action act, float within = 2.6f)
        {
            float far = Play.Aim(at, within);
            if (!(far < offer.Far)) return false;
            offer = new Offer { At = at, Words = words, Do = act, Far = far };
            return true;
        }

        /// <summary>With the hands when there are hands; a part left out never stops the cabin.</summary>
        private void Hands(string deed, Vector3 at, Action touch, string with = null)
        {
            IHands hands = Play.Get<IHands>();
            if (hands == null) touch?.Invoke();
            else hands.Do(deed, at, touch, null, with);
        }

        private void Swing() => Hands("opendoor", doorAt, () =>
        {
            doorOpen = !doorOpen;
            Play.Say(doorOpen ? "creak" : "clack", 1.2f);
        });

        private void Feed() => Hands("stoke", fireAt, () =>
        {
            if (!fire.Takes || !Play.State.Pay(Play.Me, OneLog, false)) return;
            bool lights = fire.Sunk;
            fire.Add();
            // On a fire that burns it is just a log, but whoever keeps a fire has one: that goal is met either way.
            Play.Tell(lights ? "lit" : "stoked", "stove", 1f, fireAt);
            Play.Say("crackle", 1.6f);
        }, "wood");

        /// <summary>One switch may serve several lamps: all at that switch go the way of the one aimed at.</summary>
        private void Flick()
        {
            Lamp aimed = aimedLamp;
            if (aimed == null) return;
            Hands("pickup", aimed.Switch, () =>
            {
                bool on = !aimed.On;
                foreach (Lamp lamp in lamps)
                {
                    if (lamp.Fire || (lamp.Switch - aimed.Switch).sqrMagnitude > .05f) continue;
                    lamp.On = on;
                    if (on) off.Remove(lamp.Key);
                    else off.Add(lamp.Key);
                }
                Play.Say("click", 1f);
            });
        }

        /// <summary>Into the bed, as the screen does it for its own: E again then sleeps until morning.</summary>
        private void Lie()
        {
            if (aimedBed == null) return;
            lay = true;
            Play.Walker.SitAt(aimedBed.Eye, aimedBed.Yaw, 12f, bed: true);
        }

        /// <summary>The soft dark while a room comes.</summary>
        public override void Draw()
        {
            if (!there || !growth.Holds || near > 60f || Event.current.type != EventType.Repaint) return;
            float veil = growth.Veil;
            if (veil > 0f) Ui.Fill(new Rect(-64f, -64f, 8192f, 8192f), new Color(.06f, .045f, .035f, veil * .94f));
        }

        public override void Write(BinaryWriter to)
        {
            to.Write((byte)1);
            to.Write(doorOpen);
            to.Write(fire.Wood);
            to.Write(off.Count);
            foreach (string key in off) to.Write(key);
        }

        public override void Read(BinaryReader from)
        {
            if (from.ReadByte() != 1) return;
            doorOpen = from.ReadBoolean();
            fire = new StoveFire(from.ReadSingle());
            int count = Mathf.Clamp(from.ReadInt32(), 0, 256);
            for (int i = 0; i < count; i++) off.Add(from.ReadString());
        }

        public override void End()
        {
            if (holding && Play.Walker != null) Play.Walker.Rooted = false;
            if (glowMesh != null) UnityEngine.Object.Destroy(glowMesh);
            if (smokeMesh != null) UnityEngine.Object.Destroy(smokeMesh);
        }
    }
}
