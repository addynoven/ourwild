using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Where a friend sits, for the one who draws friends.</summary>
    internal interface ISeats
    {
        /// <summary>Where the friend sits; false when not in the car.</summary>
        bool Seat(int slot, out Sitter sitter);
    }

    /// <summary>One in a seat: the top of the cushion, how the car stands, and in world places what the feet and hands meet.</summary>
    public struct Sitter
    {
        public Vector3 Cushion, FootL, FootR, HandL, HandR;
        public Quaternion Turn;
        public bool Drives;
    }

    /// <summary>
    /// One old 4x4, broken in the woods until it is mended in three steps. Then E gets in and out; one drives and
    /// up to three ride along. Where it is and how far it is mended are numbers of the state, so they are saved
    /// and shared as all numbers are.
    /// </summary>
    public sealed partial class CarPart : Part, IJoinsRoom, ISeats, IWheel
    {
        private const string Mended = "car.mended", AtX = "car.x", AtZ = "car.z", AtYaw = "car.yaw", Loaded = "car.logs";
        private const string Wood = "wood";
        private const float Reach = 3.6f, HeadOverSeat = .72f, TellEvery = .1f, StillEvery = 2f;

        private CarLand land;
        private CarView view;
        private CarEngine engine;
        private CarState car;
        /// <summary>The first choosing of its spot, a few tries a frame; null when it stands somewhere.</summary>
        private IEnumerator<CarState?> search;
        private const double SearchTime = 3; // milliseconds of a frame
        private int seat = -1;
        private bool stuck;
        private float keepIn;

        private TogetherSession room;
        private readonly SharedCar[] theirs = new SharedCar[4];
        private readonly bool[] heard = new bool[4];
        private float tellIn, toldAgo;
        private int toldSeat = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("car", 9, () => new CarPart());

        private int Step => (int)Play.State.Number(Mended);
        private bool Runs => Step >= CarRepair.Steps;
        public bool Aboard => seat >= 0;
        public bool Pushes { get; private set; }
        private int Logs => Mathf.Clamp((int)Play.State.Number(Loaded), 0, CarView.Logs);
        private bool Follows => Play.Get<Together>()?.Follows ?? false;

        public override void Begin()
        {
            land = new CarLand(Play);
            if (Play.State.Numbers.ContainsKey(AtX))
            {
                Stand(Kept());
                return;
            }
            if (!Spots.First(Play.World, PlaceType.Cabin, out MapPlace cabin)) return;
            search = CarRules.Choosing(land, Play.World.Seed, cabin.X, cabin.Z, land.Trees, (x, z) => Spots.Free(Play.World, x, z, 4f)).GetEnumerator();
            Search();
        }

        private CarState Kept() =>
            new CarState { X = (float)Play.State.Number(AtX), Z = (float)Play.State.Number(AtZ), Yaw = (float)Play.State.Number(AtYaw) };

        private void Search()
        {
            if (search == null) return;
            // The host may have found it first.
            if (Play.State.Numbers.ContainsKey(AtX))
            {
                Stand(Kept());
                return;
            }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            do
            {
                if (!search.MoveNext()) return;
                if (search.Current is CarState found)
                {
                    Stand(found);
                    if (!Follows) Keep();
                    return;
                }
            } while (clock.Elapsed.TotalMilliseconds < SearchTime);
        }

        private void Stand(CarState at)
        {
            search = null;
            car = at;
            view = new CarView(Play.Root);
            view.Place(land, car, 0f);
            view.Hinges(!Runs, 0f);
            view.Load(Logs);
            engine = new CarEngine(view.Root);
        }

        public override void Tick(float step)
        {
            Search();
            if (view == null) return;
            Friend driver = Driver(out SharedCar said);
            if (seat == 0 && driver == null) Drive(step);
            else if (driver != null) Glide(said.X, said.Z, said.Yaw, said.Speed, said.Steer, step);
            else
            {
                // Nobody at the wheel: it stands where the state says.
                float x = (float)Play.State.Number(AtX), z = (float)Play.State.Number(AtZ);
                if (Follows && Play.State.Numbers.ContainsKey(AtX)) Glide(x, z, (float)Play.State.Number(AtYaw), 0f, 0f, step);
                else car.Speed = 0f;
            }
            view.Place(land, car, step);
            view.Hinges(!Runs, step);
            view.Load(Logs);
            if (seat >= 0) Ride();
            else KeepOut();
            // Asked before the push: the hands come after and must get the same answer.
            Pushes = seat < 0 && Runs && driver == null && Near() < Reach && !(Play.Get<ILine>()?.Holds ?? false);
            if (Pushes && Play.Keys != null && Play.Keys.fKey.wasPressedThisFrame) Push();

            if ((keepIn -= step) <= 0f)
            {
                keepIn = 1f;
                if (!Follows) Keep();
            }
            Lights(seat >= 0 || driver != null);
        }

        private void Lights(bool used)
        {
            if (!used || !Play.Night) return;
            foreach (Vector3 lamp in view.Lamps)
                Play.Lamps.Shine(view.Root.TransformPoint(lamp + Vector3.forward * .15f), new Color(1f, .88f, .62f), 11f, 1f);
        }

        private void Drive(float step)
        {
            Vector2 stick = default;
            Keyboard keys = Play.Keys;
            if (keys != null)
            {
                stick.x = Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed);
                stick.y = Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed);
            }
            // The thumb stick says how much; the W it types along would say all or nothing.
            if (StudioScreen.Touching) stick = Play.Studio.PageOpen ? Vector2.zero : Play.Studio.Stick;
            CarState next = CarRules.Step(land, car, stick.y, stick.x, Mathf.Min(step, 1f / 30f));
            stuck = stick.y != 0f && next.Speed == 0f;
            float turned = next.Yaw - car.Yaw;
            car = next;
            // The head goes round with the car.
            Play.Walker.Put(Play.Walker.Position, Play.Walker.Yaw + turned, Play.Walker.Pitch, false);
        }

        private void Glide(float x, float z, float yaw, float speed, float steer, float step)
        {
            float ease = 1f - Mathf.Exp(-8f * step), was = car.Yaw;
            bool far = (car.X - x) * (car.X - x) + (car.Z - z) * (car.Z - z) > 100f;
            car.X = far ? x : Mathf.Lerp(car.X, x, ease);
            car.Z = far ? z : Mathf.Lerp(car.Z, z, ease);
            car.Yaw = far ? yaw : Mathf.LerpAngle(car.Yaw, yaw, ease);
            car.Speed = speed;
            car.Steer = steer;
            if (seat >= 0) Play.Walker.Put(Play.Walker.Position, Play.Walker.Yaw + Mathf.DeltaAngle(was, car.Yaw), Play.Walker.Pitch, false);
        }

        /// <summary>Hold the walker in the seat and the camera in its head.</summary>
        private void Ride()
        {
            Vector3 eye = view.Root.TransformPoint(view.Seats[seat] + Vector3.up * HeadOverSeat);
            Play.Walker.Put(eye - Vector3.up * Explore.Explorer.EyeHeight, Play.Walker.Yaw, Play.Walker.Pitch, false);
            Play.Walker.Rooted = true;
            // Sitting, as in a chair: no legs of one's own stand through the floor, and friends hear of it.
            Play.Walker.SitAt(eye, Play.Walker.Yaw, Play.Walker.Pitch, false);
            Play.Camera.transform.SetPositionAndRotation(Play.Walker.Eye, Quaternion.Euler(Play.Walker.Pitch, Play.Walker.Yaw, 0f));
        }

        /// <summary>Nobody walks through it: who is inside its outline is set just outside the nearest side.</summary>
        private void KeepOut()
        {
            Explore.Explorer walker = Play.Walker;
            if (walker.Seated || walker.Rowing > 0) return;
            Vector3 feet = walker.Position;
            float up = feet.y - view.Root.position.y;
            if (up < -1.5f || up > 2f) return;
            CarRules.Way(car.Yaw, out float ax, out float az);
            float side = (feet.x - car.X) * az - (feet.z - car.Z) * ax;
            float along = (feet.x - car.X) * ax + (feet.z - car.Z) * az;
            const float wide = 1.15f, front = 2.25f, back = -2.4f;
            if (Mathf.Abs(side) >= wide || along >= front || along <= back) return;
            float out_ = wide - Mathf.Abs(side), ahead = front - along, behind = along - back;
            if (out_ <= Mathf.Min(ahead, behind)) side = side < 0f ? -wide : wide;
            else along = ahead < behind ? front : back;
            float x = car.X + az * side + ax * along, z = car.Z - ax * side + az * along;
            float y = walker.Grounded ? land.Height(x, z) : feet.y;
            walker.Put(new Vector3(x, y, z), walker.Yaw, walker.Pitch, false);
            Play.Camera.transform.position = walker.Eye;
        }

        private bool Behind()
        {
            CarRules.Way(car.Yaw, out float ax, out float az);
            Vector3 feet = Play.Walker.Position;
            return (feet.x - car.X) * ax + (feet.z - car.Z) * az < -1.9f;
        }

        public override bool Offers(out Offer offer)
        {
            offer = default;
            if (view == null || Play.Walker.Rowing > 0) return false;
            if (seat >= 0)
            {
                offer = new Offer { At = Play.Walker.Eye + Play.Camera.transform.forward * 2f, Words = "get out", Do = GetOut, Far = -1f };
                return true;
            }
            if (Near() > Reach) return false;
            // At the tailgate it is about the logs.
            if (Behind())
            {
                bool room_ = Logs < CarView.Logs && Play.Me.Bag.Count(Wood) > 0;
                if (room_ || Logs > 0)
                {
                    Vector3 tail = view.Root.TransformPoint(new Vector3(0f, 1.2f, -1.9f));
                    float aim = Play.Aim(tail, Reach);
                    if (float.IsInfinity(aim)) return false;
                    offer = new Offer { At = tail, Words = room_ ? "load logs" : "unload logs", Do = room_ ? LoadLogs : (System.Action)UnloadLogs, Far = aim };
                    return true;
                }
            }
            Vector3 at = Side();
            float far = Play.Aim(at, Reach);
            if (float.IsInfinity(far)) return false;
            int step = Step;
            if (step < CarRepair.Steps)
                offer = new Offer { At = at, Words = CarRepair.Words(step), Do = () => Mend(step), Far = far };
            // Fingers have no F: there the button pushes, once it would not move.
            else if (stuck && StudioScreen.Touching && Driver(out _) == null)
                offer = new Offer { At = at, Words = "push it free", Do = Push, Far = far };
            else
            {
                int free = FreeSeat();
                if (free < 0) return false;
                offer = new Offer { At = at, Words = free == 0 ? "drive" : "ride along", Do = GetIn, Far = far };
            }
            return true;
        }

        private void LoadLogs()
        {
            int laid = Play.Me.Bag.Take(Wood, CarView.Logs - Logs);
            if (laid > 0) Play.State.Numbers[Loaded] = Logs + laid;
        }

        private void UnloadLogs()
        {
            // Back into the bag as they were: nothing new is gained.
            int got = Play.Me.Bag.Add(Wood, Logs);
            Play.State.Numbers[Loaded] = Logs - got;
            if (Logs > 0) Play.Say("The bag is full");
        }

        private void Mend(int step)
        {
            if (Step != step) return;
            Need[] needs = CarRepair.Needs(step);
            if (!Play.State.Pay(Play.Me, needs, true))
            {
                var words = new System.Text.StringBuilder("To " + CarRepair.Words(step) + " takes ");
                for (int i = 0; i < needs.Length; i++)
                    words.Append(i > 0 ? " and " : "").Append(Play.State.Cost(needs[i])).Append(' ').Append(Items.Of(needs[i].Item).Name.ToLowerInvariant());
                Play.Say(words.ToString(), 3.5f);
                return;
            }
            Play.State.Numbers[Mended] = step + 1;
            Play.Say(CarRepair.Done(step), 3f);
        }

        private void GetIn()
        {
            int free = FreeSeat();
            if (free < 0) return;
            seat = free;
            stuck = false;
            view.Swing(seat);
            Play.Walker.Put(Play.Walker.Position, car.Yaw, 4f, false);
            Ride();
        }

        private void GetOut()
        {
            CarRules.Way(car.Yaw, out float ax, out float az);
            // Left, right, behind, before.
            var sides = new[] { new Vector2(-az, ax) * 1.9f, new Vector2(az, -ax) * 1.9f, new Vector2(-ax, -az) * 3f, new Vector2(ax, az) * 3f };
            var spot = new Vector2(car.X, car.Z) + sides[0];
            foreach (Vector2 side in sides)
            {
                Vector2 at = new Vector2(car.X, car.Z) + side;
                if (land.Depth(at.x, at.y) > CarRules.DeepWater || land.Solid(at.x, at.y, .4f)) continue;
                spot = at;
                break;
            }
            if (seat == 0) car.Speed = car.Steer = 0f;
            view.Swing(seat);
            seat = -1;
            Play.Walker.Rooted = false;
            Play.Walker.Put(new Vector3(spot.x, land.Height(spot.x, spot.y), spot.y), Play.Walker.Yaw, Play.Walker.Pitch, false);
            if (!Follows) Keep();
        }

        private void Push()
        {
            stuck = false;
            if (!CarRules.Push(land, ref car)) return;
            Play.Say("Pushed it free", 2f);
            if (!Follows) Keep();
            // A guest's push reaches the host as the car's place, which then keeps it.
            else Tell((byte)0);
        }

        private void Keep()
        {
            Play.State.Numbers[AtX] = car.X;
            Play.State.Numbers[AtZ] = car.Z;
            Play.State.Numbers[AtYaw] = car.Yaw;
        }

        private float Near()
        {
            Vector3 feet = Play.Walker.Position, at = Side();
            return new Vector2(at.x - feet.x, at.z - feet.z).magnitude;
        }

        /// <summary>The point of the car's middle line nearest to the walker.</summary>
        private Vector3 Side()
        {
            CarRules.Way(car.Yaw, out float ax, out float az);
            Vector3 feet = Play.Walker.Position;
            float along = Mathf.Clamp((feet.x - car.X) * ax + (feet.z - car.Z) * az, -1.4f, 1.4f);
            return new Vector3(car.X + ax * along, view.Root.position.y + 1f, car.Z + az * along);
        }

        private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);

        public override void End() => engine?.End();

        // ---- friends ----

        void IJoinsRoom.Join(TogetherSession session)
        {
            room = session;
            session.Stepped += Stepped;
            session.Part += Received;
        }

        /// <summary>A friend who left takes their seat with them: the next in that slot has said nothing yet.</summary>
        private void Forget()
        {
            for (int slot = 0; slot < 4; slot++)
                if (heard[slot] && Here(slot) == null)
                    heard[slot] = false;
        }

        private Friend Here(int slot)
        {
            if (room == null || !heard[slot]) return null;
            foreach (Friend friend in room.Friends)
                if (friend.Slot == slot)
                    return friend.Here ? friend : null;
            return null;
        }

        /// <summary>The friend at the wheel, or null. Of two who took it at once the lower slot has it.</summary>
        private Friend Driver(out SharedCar said)
        {
            said = default;
            if (room == null) return null;
            for (int slot = 0; slot < 4; slot++)
            {
                if (slot == room.Slot && seat == 0) return null;
                Friend friend = Here(slot);
                if (friend == null || theirs[slot].Seat != 0) continue;
                said = theirs[slot];
                return friend;
            }
            return null;
        }

        private bool Taken(int which, bool lowerOnly)
        {
            for (int slot = 0; slot < 4; slot++)
                if ((!lowerOnly || slot < room.Slot) && Here(slot) != null && theirs[slot].Seat == which)
                    return true;
            return false;
        }

        private int FreeSeat()
        {
            if (room == null) return 0;
            for (int i = 0; i < 4; i++)
                if (!Taken(i, false))
                    return i;
            return -1;
        }

        bool ISeats.Seat(int slot, out Sitter sitter)
        {
            sitter = default;
            if (view == null || slot < 0 || slot > 3 || Here(slot) == null || theirs[slot].Seat >= 4) return false;
            int sits = theirs[slot].Seat;
            Vector3 seat = view.Seats[sits];
            Transform root = view.Root;
            // Ankles so high that the boots stand on the floor (tools/models/hands/driving.py).
            var feet = new Vector3(seat.x, CarView.FloorTop + .16f, seat.z + .52f);
            sitter = new Sitter
            {
                Cushion = root.TransformPoint(seat), Turn = root.rotation, Drives = sits == 0,
                FootL = root.TransformPoint(feet + Vector3.left * .11f), FootR = root.TransformPoint(feet + Vector3.right * .11f),
            };
            if (!sitter.Drives) return true;
            float turned = theirs[slot].Steer / CarRules.MostSteer * CarView.WheelTurn;
            // The wrist is a little on the near side of the rim.
            var wrist = new Vector3(0f, -.01f, -.07f);
            sitter.HandL = root.TransformPoint(CarView.OnRim(-70f + turned) + wrist);
            sitter.HandR = root.TransformPoint(CarView.OnRim(70f + turned) + wrist);
            return true;
        }

        bool IWheel.Holding(out float turn, out Quaternion stands)
        {
            turn = car.Steer / CarRules.MostSteer;
            stands = view != null ? view.Root.rotation : Quaternion.identity;
            return view != null && seat == 0;
        }

        private void Stepped(float step)
        {
            Forget();
            if (view == null) return;
            // Two got into one seat: the higher slot moves along.
            if (seat >= 0 && Taken(seat, true))
            {
                int free = FreeSeat();
                if (free >= 0) seat = free;
                else GetOut();
            }
            toldAgo += step;
            if ((tellIn += step) < TellEvery || room.HereCount < 2) return;
            tellIn = 0f;
            if (seat == toldSeat && !(seat == 0 && car.Speed != 0f) && toldAgo < StillEvery) return;
            Tell(seat < 0 ? SharedCar.NoSeat : (byte)seat);
        }

        private void Tell(byte sits)
        {
            if (room == null || room.Phase != TogetherPhase.Playing) return;
            toldSeat = seat;
            toldAgo = 0f;
            room.SendPart(room.IsHost ? -1 : 0,
                new SharedCar { Slot = room.Slot, Seat = sits, X = car.X, Z = car.Z, Yaw = car.Yaw, Speed = car.Speed, Steer = car.Steer }.Write());
        }

        private void Received(int from, byte[] payload)
        {
            if (payload.Length == 0 || payload[0] != SharedKind.Car || !SharedCar.Receive(room, from, payload, out SharedCar said)) return;
            SharedCar was = theirs[said.Slot];
            bool drove = heard[said.Slot] && was.Seat == 0;
            int sat = heard[said.Slot] ? was.Seat : SharedCar.NoSeat;
            theirs[said.Slot] = said;
            heard[said.Slot] = true;
            if (view != null && sat != said.Seat) view.Swing(said.Seat < 4 ? said.Seat : sat < 4 ? sat : 0);
            // The host keeps where a friend left it, or pushed it to.
            if (view == null || Follows || seat == 0) return;
            if (said.Seat == 0 || drove)
            {
                car = new CarState { X = said.X, Z = said.Z, Yaw = said.Yaw, Speed = said.Seat == 0 ? said.Speed : 0f, Steer = said.Steer };
                Keep();
            }
        }
    }
}
