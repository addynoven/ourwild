using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The car as seen: Models/OldCar, or boxes of the same names while that file is missing.</summary>
    internal sealed class CarView
    {
        private const float WheelRadius = .4f;
        public readonly Transform Root;
        /// <summary>In the car's own metres: where one sits, and the lamps.</summary>
        public readonly Vector3[] Seats =
        {
            new Vector3(-.38f, .95f, .1f), new Vector3(.38f, .95f, .1f), new Vector3(-.38f, .95f, -.85f), new Vector3(.38f, .95f, -.85f)
        };
        public readonly Vector3[] Lamps = { new Vector3(-.6f, .9f, 2.1f), new Vector3(.6f, .9f, 2.1f) };

        private struct Turning
        {
            public Transform Part;
            public Quaternion Rest;
            public Vector3 Up, Right;
            public bool Front;
        }

        private readonly List<Turning> wheels = new List<Turning>();
        private Turning steering;
        private float spin;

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
        }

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
            if (steering.Part != null) steering.Part.localRotation = Quaternion.AngleAxis(-car.Steer * 4f, steering.Up) * steering.Rest;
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

        private void Box(string name, Vector3 at, Vector3 size, Color colour, Material material)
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
            Kit.Show(Root, name, mesh, material).transform.localPosition = at;
        }
    }
}
