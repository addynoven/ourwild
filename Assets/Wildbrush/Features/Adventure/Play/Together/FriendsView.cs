using System;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The friends in the forest: each a whole person (<see cref="FriendsPerson"/>) with a warm lantern light, the
    /// tool in the hand and the name above; where the model cannot be had, the lantern and the tool alone, as
    /// before. Without a room there is nothing here.
    /// </summary>
    public sealed class FriendsView : Part
    {
        private const float Beside = .24f;
        private static readonly Color Warm = new Color(1f, .72f, .38f);

        private sealed class One
        {
            public Transform Lantern, Tool, Boat;
            public Bounds LanternBox, ToolBox;
            public FriendsPerson Person;
            public int Who;
            public bool Again;
            public string Held = "", Name = "";
            public float Pitch;
            public Vector3 At, Light;
            public float Yaw, Level, Walked, Moving, Far;
            public TogetherFlags Flags;
            public string Deed = "";
            /// <summary>In the old car, and where.</summary>
            public bool InCar;
            public Sitter Sits;
            public bool Seen;
        }

        private readonly One[] all = new One[4];
        private readonly float[] far = new float[4];
        private readonly bool[] near = new bool[4];
        private Func<float, float, float> ground;
        private float look, time;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("friends", 16, () => new FriendsView());

        public override void Begin() => ground = (x, z) => Play.World.Height(x, z);

        public override void Tick(float step)
        {
            time += step;
            foreach (Friend friend in Together.Friends)
                if (friend.Seen && friend.Here && friend.Slot >= 0 && friend.Slot < 4)
                    Follow(friend, step);
            Vector3 eye = Play.Camera.transform.position;
            bool looking = (look -= step) <= 0f;
            if (looking) look = .2f;
            for (int slot = 0; slot < 4; slot++)
            {
                One one = all[slot];
                far[slot] = -1f;
                if (one == null) continue;
                one.Level = FriendsViewSums.Level(one.Level, Present(slot), step);
                if (one.Level <= 0f)
                {
                    Show(one, false);
                    continue;
                }
                Place(one, step, eye);
                far[slot] = one.Far = Vector3.Distance(eye, one.Light);
                if (looking)
                {
                    Vector3 name = Above(one);
                    one.Seen = FriendsViewSums.Seen(eye.x, eye.y, eye.z, name.x, name.y, name.z, ground);
                }
            }
            FriendsViewSums.Nearest(far, FriendsViewSums.Lit, near);
            for (int slot = 0; slot < 4; slot++)
            {
                if (!near[slot]) continue;
                One one = all[slot];
                bool inside = (one.Flags & TogetherFlags.Inside) != 0;
                // Out of doors a fire's kind of lamp: it reaches far enough to be a glow in the fog first.
                Play.Lamps.Shine(one.Light, Warm, 7f, FriendsViewSums.Strength(one.Flags) * one.Level
                    * (inside ? 1f : FriendsViewSums.Found(one.Far, Atmosphere.Dusk)), !inside);
            }
        }

        private static bool Present(int slot)
        {
            foreach (Friend friend in Together.Friends)
                if (friend.Slot == slot)
                    return friend.Here && friend.Seen;
            return false;
        }

        private void Follow(Friend friend, float step)
        {
            One one = all[friend.Slot] ??= Make();
            Become(one, friend);
            var at = new Vector3(friend.X, friend.Y, friend.Z);
            one.InCar = false;
            if (Play.Get<ISeats>() is ISeats seats && seats.Seat(friend.Slot, out one.Sits))
            {
                one.InCar = true;
                at = one.Sits.Cushion - Vector3.up * .45f;
            }
            // Coming anew, or gone through a door or to bed: no walking there.
            float walked = one.InCar || one.Level <= 0f || (at - one.At).sqrMagnitude > 25f ? 0f : new Vector2(at.x - one.At.x, at.z - one.At.z).magnitude;
            one.Walked += walked;
            one.Moving = Mathf.MoveTowards(one.Moving, step > 0f ? Mathf.Clamp01(walked / step / 1.5f) : 0f, step * 3f);
            one.At = at;
            if (!one.InCar && (friend.Flags & TogetherFlags.Boat) == 0) GrassTrail.Follow(1 + friend.Slot, at, .45f, .85f);
            one.Yaw = friend.Yaw;
            one.Pitch = friend.Pitch;
            one.Flags = one.InCar ? friend.Flags & ~TogetherFlags.Boat | TogetherFlags.Sitting : friend.Flags;
            if (one.InCar) one.Yaw = one.Sits.Turn.eulerAngles.y;
            one.Name = friend.Name;
            one.Deed = friend.Deed;
            // Nothing in the hand in the car: an axe would stick through the roof.
            Hold(one, one.InCar ? "" : friend.Held ?? "");
        }

        /// <summary>Which of the four a friend chose; the seat's number while nothing was said.</summary>
        private static int PersonOf(Friend friend) => FriendsPersonSums.Person(friend.Person, friend.Slot);

        /// <summary>One's own person, which no friend's view draws but which counts for who came first.</summary>
        private static int OwnPersonAt(int seat) => FriendsPersonSums.Person(Valley.Session?.Person ?? -1, seat);

        /// <summary>The body of the person chosen; made anew when the seat's player or an earlier one changes.</summary>
        private void Become(One one, Friend friend)
        {
            int who = PersonOf(friend);
            bool again = false;
            int mine = Valley.Session?.Slot ?? -1;
            if (mine >= 0 && mine < friend.Slot) again = OwnPersonAt(mine) == who;
            foreach (Friend other in Together.Friends)
                again |= other.Here && other.Slot < friend.Slot && PersonOf(other) == who;
            if (one.Who == who + 1 && one.Again == again) return;
            one.Person?.Destroy();
            one.Person = FriendsPerson.Make(who, friend.Slot, again, Play.Root, Play.Kit);
            one.Who = who + 1;
            one.Again = again;
        }

        private One Make()
        {
            var one = new One();
            one.Lantern = Spawn("Lantern", out one.LanternBox);
            return one;
        }

        private Transform Spawn(string name, out Bounds box)
        {
            Model model = Models.Get(name);
            box = model != null ? model.Bounds : default;
            return model != null ? Models.Spawn(model, Play.Root).transform : null;
        }

        private void Hold(One one, string held)
        {
            if (held == one.Held) return;
            one.Held = held;
            if (one.Tool != null) UnityEngine.Object.Destroy(one.Tool.gameObject);
            one.Tool = null;
            // The lantern is carried anyway.
            if (held.Length == 0 || held == Tools.Lantern) return;
            one.Tool = Spawn(Items.Of(held).Model, out one.ToolBox);
        }

        private void Place(One one, float step, Vector3 eye)
        {
            float a = one.Yaw * Mathf.Deg2Rad;
            var ahead = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            var right = new Vector3(ahead.z, 0f, -ahead.x);
            bool boat = (one.Flags & TogetherFlags.Boat) != 0, asleep = (one.Flags & TogetherFlags.Asleep) != 0;
            Vector3 light = one.At + Vector3.up * FriendsViewSums.Height(one.Flags);
            // One sits towards the stern.
            if (boat) light -= ahead * .6f;
            Quaternion turn = Quaternion.Euler(0f, one.Yaw, 0f);
            float swing = asleep ? 0f : FriendsViewSums.Sway(one.Walked, one.Moving);
            // Shrinking as it goes out: the flame of the model cannot be dimmed.
            float size = Mathf.Lerp(.6f, 1f, one.Level);
            Quaternion hung = turn * Quaternion.Euler(swing, 0f, swing * .4f);
            if (one.Person != null)
            {
                one.Person.Show(true);
                one.Person.Place(one.At, one.Yaw, one.Pitch, one.Flags, one.Deed, one.Held, eye, step, ground);
                if (one.InCar) one.Person.Seat(one.Sits, eye);
                else DeedsPart.Arm(one.Person, Array.IndexOf(all, one));
                one.Light = asleep ? light : one.Person.Lantern();
                // It hangs by its top from where it is held.
                Hang(one.Lantern, one.LanternBox, one.Light - Vector3.up * (one.LanternBox.extents.y * size), hung, size * .8f);
                // In the car it only shines: the model would hang in the wheel.
                if (one.Lantern != null && (one.Person.Hidden || one.InCar)) one.Lantern.gameObject.SetActive(false);
                if (one.Tool != null)
                {
                    one.Tool.gameObject.SetActive(!asleep && !one.Person.Hidden && !one.Person.Stows(one.Held));
                    one.Person.Hold(one.Tool, one.ToolBox, one.Held);
                }
            }
            else
            {
                one.Light = light;
                Hang(one.Lantern, one.LanternBox, light, hung, size);
                Hang(one.Tool, one.ToolBox, light + right * Beside, turn * Quaternion.Euler(FriendsViewSums.Deed(one.Deed, time) + swing * .3f, 0f, 0f), size);
                if (one.Tool != null) one.Tool.gameObject.SetActive(!asleep);
            }

            if (boat && one.Boat == null) one.Boat = Spawn("Rowboat", out _);
            if (one.Boat == null) return;
            one.Boat.gameObject.SetActive(boat);
            one.Boat.SetPositionAndRotation(one.At, turn);
        }

        /// <summary>The model's middle at this place, swung from its top.</summary>
        private static void Hang(Transform thing, Bounds box, Vector3 at, Quaternion turn, float size)
        {
            if (thing == null) return;
            thing.gameObject.SetActive(true);
            Vector3 top = at + Vector3.up * (box.extents.y * size);
            thing.localScale = Vector3.one * size;
            thing.SetPositionAndRotation(top - turn * ((box.center + Vector3.up * box.extents.y) * size), turn);
        }

        private static void Show(One one, bool on)
        {
            one.Person?.Show(on);
            if (one.Lantern != null) one.Lantern.gameObject.SetActive(on);
            if (one.Tool != null) one.Tool.gameObject.SetActive(on);
            if (one.Boat != null) one.Boat.gameObject.SetActive(on);
        }

        private static Vector3 Above(One one) =>
            one.Person != null ? one.At + Vector3.up * FriendsPersonSums.NameHeight(one.Flags) : one.Light + Vector3.up * .55f;

        public override void End()
        {
            foreach (One one in all) one?.Person?.Destroy();
            Array.Clear(all, 0, all.Length);
        }

        public override void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            float was = Ui.Alpha, size = Mathf.Max(14f, Screen.height / 45f);
            foreach (One one in all)
            {
                if (one == null || one.Level <= 0f || !one.Seen) continue;
                float strength = FriendsViewSums.Name(one.Far) * one.Level;
                if (strength <= 0f) continue;
                Vector3 p = Play.Camera.WorldToViewportPoint(Above(one));
                if (p.z <= 0f) continue;
                Ui.Alpha = was * strength;
                Ui.Name(new Rect(p.x * Screen.width - 150f, (1f - p.y) * Screen.height - size, 300f, size * 1.4f), one.Name, size, Ui.Cream);
            }
            Ui.Alpha = was;
        }
    }
}
