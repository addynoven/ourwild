using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The car as seen: Models/OldCar (tools/models/car), or boxes of the same names while that file is missing.</summary>
    internal sealed class CarView
    {
        private const float WheelRadius = .4f, HoodUp = 52f, DoorWide = 62f, DoorTime = 1.3f;
        public const int Logs = 6;
        /// <summary>The steering wheel at full lock, and its rim (tools/models/car): as the arms' action has it (tools/models/hands).</summary>
        public const float WheelTurn = 50f, Rim = .19f, FloorTop = .65f;
        private static readonly Vector3 Hub = new Vector3(-.36f, 1.19f, .40f);

        /// <summary>The rim at so many degrees clockwise from the top, as the driver sees it; in the car's own metres.</summary>
        public static Vector3 OnRim(float clock) =>
            Hub + (Vector3.right * Mathf.Sin(clock * Mathf.Deg2Rad) + new Vector3(0f, .866f, .5f) * Mathf.Cos(clock * Mathf.Deg2Rad)) * Rim;
        public readonly Transform Root;
        /// <summary>In the car's own metres: where one sits, and the lamps.</summary>
        public readonly Vector3[] Seats =
        {
            new Vector3(-.36f, .9f, .02f), new Vector3(.36f, .9f, .02f), new Vector3(-.36f, .9f, -.6f), new Vector3(.36f, .9f, -.6f)
        };
        public readonly Vector3[] Lamps = { new Vector3(-.44f, .93f, 1.85f), new Vector3(.44f, .93f, 1.85f) };

        private struct Turning
        {
            public Transform Part;
            public Quaternion Rest;
            public Vector3 Up, Right;
            public bool Front;
        }

        private readonly List<Turning> wheels = new List<Turning>();
        private Turning steering;
        private float spin, hoodOpen;
        private readonly Transform hood, doorL, doorR;
        private readonly Quaternion hoodRest, doorLRest, doorRRest;
        private float leftSwings, rightSwings;
        private readonly GameObject[] logs = new GameObject[Logs];

        public CarView(Transform parent)
        {
            Root = new GameObject("Old car").transform;
            Root.SetParent(parent, false);
            Model model = Models.Get("OldCar");
            Transform body;
            if (model != null)
            {
                body = Models.Spawn(model, Root).transform;
                for (int i = 0; i < 4; i++) Spot("Seat" + i, ref Seats[i]);
                Spot("LampL", ref Lamps[0]);
                Spot("LampR", ref Lamps[1]);
            }
            else StandIn();
            foreach (string name in new[] { "WheelFL", "WheelFR", "WheelRL", "WheelRR" })
                if (Find(Root, name) is Transform wheel)
                    wheels.Add(Keep(wheel, Vector3.up, name[5] == 'F'));
            if (Find(Root, "Steering") is Transform held) steering = Keep(held, Vector3.forward, false);
            hood = Find(Root, "Hood");
            doorL = Find(Root, "DoorL");
            doorR = Find(Root, "DoorR");
            if (hood != null) hoodRest = hood.localRotation;
            if (doorL != null) doorLRest = doorL.localRotation;
            if (doorR != null) doorRRest = doorR.localRotation;
            Stack();
        }

        /// <summary>The six logs on the back, unseen until laid there: four side by side and two on them.</summary>
        private void Stack()
        {
            Model model = Models.Get("LogLying");
            for (int i = 0; i < Logs; i++)
            {
                var log = new GameObject("Log").transform;
                log.SetParent(Root, false);
                log.localPosition = i < 4 ? new Vector3(-.45f + i * .3f, 1.02f, -1.43f) : new Vector3(-.15f + (i - 4) * .3f, 1.25f, -1.43f);
                if (model != null)
                {
                    // Whichever way the model lies, along the car, as long as the bed.
                    Vector3 size = model.Bounds.size, middle = model.Bounds.center;
                    bool along = size.z >= size.x;
                    var fit = new Vector3(along ? .26f / size.x : .86f / size.x, .24f / size.y, along ? .86f / size.z : .26f / size.z);
                    var turn = Quaternion.Euler(0f, along ? 0f : 90f, 0f);
                    Transform seen = Models.Spawn(model, log).transform;
                    seen.localScale = Vector3.Scale(seen.localScale, fit);
                    seen.localRotation = turn * seen.localRotation;
                    seen.localPosition = turn * -Vector3.Scale(middle, fit) + Vector3.up * .12f;
                }
                else Box("Wood", new Vector3(0f, .12f, 0f), new Vector3(.24f, .22f, .86f), new Color(.3f, .17f, .08f), Models.Material("Solid"), log);
                logs[i] = log.gameObject;
                logs[i].SetActive(false);
            }
        }

        public void Load(int count)
        {
            for (int i = 0; i < Logs; i++)
                if (logs[i].activeSelf != i < count)
                    logs[i].SetActive(i < count);
        }

        /// <summary>The door beside this seat swings open and shut.</summary>
        public void Swing(int seat)
        {
            if (seat % 2 == 0) leftSwings = DoorTime;
            else rightSwings = DoorTime;
        }

        /// <summary>Hood and doors. The hood stands open while the car is broken; <paramref name="step"/> 0 sets it at once.</summary>
        public void Hinges(bool broken, float step)
        {
            hoodOpen = step > 0f ? Mathf.MoveTowards(hoodOpen, broken ? HoodUp : 0f, step * 60f) : broken ? HoodUp : 0f;
            leftSwings = Mathf.Max(0f, leftSwings - step);
            rightSwings = Mathf.Max(0f, rightSwings - step);
            if (hood != null) hood.localRotation = hoodRest * Quaternion.AngleAxis(-hoodOpen, Vector3.right);
            if (doorL != null) doorL.localRotation = doorLRest * Quaternion.AngleAxis(Open(leftSwings), Vector3.up);
            if (doorR != null) doorR.localRotation = doorRRest * Quaternion.AngleAxis(-Open(rightSwings), Vector3.up);
        }

        private static float Open(float left) => Mathf.Sin(Mathf.PI * left / DoorTime) * DoorWide;

        private Turning Keep(Transform part, Vector3 up, bool front) => new Turning
        {
            Part = part, Rest = part.localRotation, Front = front,
            Up = part.parent.InverseTransformDirection(Root.TransformDirection(up)),
            Right = part.parent.InverseTransformDirection(Root.right),
        };

        private void Spot(string name, ref Vector3 at)
        {
            if (Find(Root, name) is Transform found) at = Root.InverseTransformPoint(found.position);
        }

        private static Transform Find(Transform under, string name)
        {
            if (under.name == name) return under;
            for (int i = 0; i < under.childCount; i++)
                if (Find(under.GetChild(i), name) is Transform found)
                    return found;
            return null;
        }

        /// <summary>Set the car down on the land, leaning with it but never far enough to tip.</summary>
        public void Place(ICarLand land, in CarState car, float step)
        {
            CarRules.Way(car.Yaw, out float ax, out float az);
            float half = CarRules.Wheelbase / 2f, side = CarRules.HalfTrack;
            float fl = land.Height(car.X + ax * half - az * side, car.Z + az * half + ax * side);
            float fr = land.Height(car.X + ax * half + az * side, car.Z + az * half - ax * side);
            float rl = land.Height(car.X - ax * half - az * side, car.Z - az * half + ax * side);
            float rr = land.Height(car.X - ax * half + az * side, car.Z - az * half - ax * side);
            float pitch = Mathf.Clamp(Mathf.Atan2((fl + fr - rl - rr) / 2f, CarRules.Wheelbase) * Mathf.Rad2Deg, -30f, 30f);
            float roll = Mathf.Clamp(Mathf.Atan2((fr + rr - fl - rl) / 2f, side * 2f) * Mathf.Rad2Deg, -25f, 25f);
            var wanted = Quaternion.Euler(-pitch, car.Yaw, roll);
            Root.SetPositionAndRotation(new Vector3(car.X, (fl + fr + rl + rr) / 4f, car.Z),
                step > 0f ? Quaternion.Slerp(Root.rotation, wanted, 1f - Mathf.Exp(-10f * step)) : wanted);
            spin = Mathf.Repeat(spin + car.Speed * step / WheelRadius * Mathf.Rad2Deg, 360f);
            foreach (Turning wheel in wheels)
                wheel.Part.localRotation = Quaternion.AngleAxis(wheel.Front ? car.Steer : 0f, wheel.Up) * Quaternion.AngleAxis(spin, wheel.Right) * wheel.Rest;
            // About the column, its own Z, on top of its rest.
            if (steering.Part != null) steering.Part.localRotation = steering.Rest * Quaternion.AngleAxis(-car.Steer / CarRules.MostSteer * WheelTurn, Vector3.forward);
        }

        private void StandIn()
        {
            Material solid = Models.Material("Solid");
            var paint = new Color(.33f, .42f, .3f);
            var dark = new Color(.08f, .08f, .08f);
            Box("Body", new Vector3(0f, .75f, 0f), new Vector3(1.6f, .4f, 3.6f), paint, solid);
            Box("Hood", new Vector3(0f, 1.1f, 1.35f), new Vector3(1.5f, .3f, .9f), paint, solid);
            Box("Back", new Vector3(0f, 1.1f, -1.6f), new Vector3(1.5f, .3f, .3f), paint, solid);
            Box("DoorL", new Vector3(-.78f, 1.1f, -.2f), new Vector3(.08f, .3f, 1.8f), paint, solid);
            Box("DoorR", new Vector3(.78f, 1.1f, -.2f), new Vector3(.08f, .3f, 1.8f), paint, solid);
            Box("Steering", new Vector3(-.38f, 1.3f, .6f), new Vector3(.36f, .36f, .05f), dark, solid);
            for (int i = 0; i < 4; i++)
                Box(new[] { "WheelFL", "WheelFR", "WheelRL", "WheelRR" }[i],
                    new Vector3(i % 2 == 0 ? -CarRules.HalfTrack : CarRules.HalfTrack, WheelRadius, (i < 2 ? 1f : -1f) * CarRules.Wheelbase / 2f),
                    new Vector3(.3f, WheelRadius * 2f, WheelRadius * 2f), dark, solid);
        }

        private void Box(string name, Vector3 at, Vector3 size, Color colour, Material material, Transform under = null)
        {
            var corners = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            Vector3 h = size / 2f;
            for (int face = 0; face < 6; face++)
            {
                var n = Vector3.zero;
                n[face / 2] = face % 2 == 0 ? 1f : -1f;
                var u = Vector3.zero;
                u[(face / 2 + 1) % 3] = 1f;
                Vector3 v = Vector3.Cross(n, u);
                int first = corners.Count;
                foreach (Vector3 corner in new[] { n - u - v, n + u - v, n + u + v, n - u + v })
                {
                    corners.Add(Vector3.Scale(corner, h));
                    colours.Add(colour);
                }
                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(corners);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            Kit.Show(under != null ? under : Root, name, mesh, material).transform.localPosition = at;
        }
    }
}
