using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    // The car seen from outside: V (or "View" on a phone) switches, and one's own person sits in the seat.
    public sealed partial class CarPart
    {
        private const string OutsidePref = "car.outside";

        private bool outside = PlayerPrefs.GetInt(OutsidePref, 0) == 1;
        /// <summary>For the pictures: somebody sits at the wheel and the lamps are lit, and nobody plays.</summary>
        private bool posed;
        private CarCam cam;
        private FriendsPerson own;
        private int ownWho = -1;

        bool IWheel.Outside => outside && seat >= 0;

        private void Switch()
        {
            outside = !outside;
            PlayerPrefs.SetInt(OutsidePref, outside ? 1 : 0);
            PlayerPrefs.Save();
            cam?.Reset();
            // Looking out starts from straight behind.
            if (outside) Play.Walker.Put(Play.Walker.Position, car.Yaw, 4f, false);
        }

        /// <summary>After the walker is in the seat: the camera behind the car, if that is the view.</summary>
        private void Look(float step)
        {
            if (!outside) return;
            cam ??= new CarCam(Play, land);
            cam.Follow(view.Root, Play.Walker.Yaw, Play.Walker.Pitch, step);
        }

        /// <summary>One's own body, only while it is looked at from outside: inside there are the hands already.</summary>
        private void Own(float step)
        {
            bool shown = posed || outside && seat >= 0;
            if (!shown)
            {
                own?.Show(false);
                return;
            }
            int slot = Mathf.Max(0, room?.Slot ?? 0);
            int who = FriendsPersonSums.Person(Valley.Session?.Person ?? Together.PlayerPerson, slot);
            if (who != ownWho)
            {
                own?.Destroy();
                own = FriendsPerson.Make(who, slot, false, Play.Root, Play.Kit);
                ownWho = who;
            }
            if (own == null) return;
            Sitter sitter = SitterAt(Mathf.Max(0, seat), car.Steer);
            Vector3 eye = Play.Camera.transform.position;
            own.Show(true);
            own.Place(sitter.Cushion, view.Root.eulerAngles.y, 0f, TogetherFlags.Sitting, "", "", eye, step, (x, z) => view.Root.position.y);
            own.Seat(sitter, eye);
        }

        private Sitter SitterAt(int sits, float steer)
        {
            Vector3 seat_ = view.Seats[sits];
            Transform root = view.Root;
            // Ankles so high that the boots stand on the floor (tools/models/hands/driving.py).
            var feet = new Vector3(seat_.x, CarView.FloorTop + .16f, seat_.z + .52f);
            var sitter = new Sitter
            {
                Cushion = root.TransformPoint(seat_), Turn = root.rotation, Drives = sits == 0,
                FootL = root.TransformPoint(feet + Vector3.left * .11f), FootR = root.TransformPoint(feet + Vector3.right * .11f),
            };
            if (!sitter.Drives) return sitter;
            float turned = steer / CarRules.MostSteer * CarView.WheelTurn;
            // The wrist is a little on the near side of the rim.
            var wrist = new Vector3(0f, -.01f, -.07f);
            sitter.HandL = root.TransformPoint(CarView.OnRim(-70f + turned) + wrist);
            sitter.HandR = root.TransformPoint(CarView.OnRim(70f + turned) + wrist);
            return sitter;
        }

        /// <summary>For the pictures: mended, standing here, driver in, lamps on.</summary>
        internal void StagePose(float x, float z, float yaw)
        {
            Play.State.Numbers[Mended] = CarRepair.Steps;
            var at = new CarState { X = x, Z = z, Yaw = yaw };
            if (view == null) Stand(at);
            else car = at;
            Keep();
            view.Place(land, car, 0f);
            view.Hinges(false, 0f);
            posed = true;
        }

        private void EndOutside() => own?.Destroy();
    }
}
