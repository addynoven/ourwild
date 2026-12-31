using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// One meal on the hands: the dish level on the left one, and in the right a spoon, or a bite of what is eaten
    /// with the fingers. <see cref="Root"/> is what the body holds, so the meal is seen and put away with it.
    /// tools/models/hands/eating.py lays it the same way for its pictures.
    /// </summary>
    internal sealed class Meal
    {
        /// <summary>Metres the palm is over the dish's lowest point.</summary>
        private const float Sunk = .012f;
        /// <summary>Where the right fist is when the bite is at the mouth, as the eye sees it, and the mouth itself.</summary>
        private static readonly Vector3 Raised = new Vector3(.02f, -.2f, .33f), Mouth = new Vector3(0f, -.16f, .1f);
        private const float Near = .14f;

        public readonly GameObject Root;
        private readonly Transform dish, bite;
        private readonly Mesh mesh;
        private readonly Bounds size;
        private readonly bool spooned;

        /// <summary>Whether this is eaten with a spoon; everything else goes by hand.</summary>
        public static bool Spooned(string id) => id == "mushroom_soup" || id == "fish_stew" || id == "salad" || id == "berry_jam";

        public Meal(string id, GameObject shape, Bounds size, Transform parent)
        {
            this.size = size;
            spooned = Spooned(id);
            Root = new GameObject("Meal " + id);
            Root.transform.SetParent(parent, false);
            dish = new GameObject("Dish").transform;
            dish.SetParent(Root.transform, false);
            shape.transform.SetParent(dish, false);
            mesh = spooned ? Spoon() : Morsel();
            var held = new GameObject(spooned ? "Spoon" : "Bite", typeof(MeshFilter), typeof(MeshRenderer));
            held.GetComponent<MeshFilter>().sharedMesh = mesh;
            held.GetComponent<MeshRenderer>().sharedMaterial = Models.Material("Solid");
            bite = held.transform;
            bite.SetParent(Root.transform, false);
        }

        /// <summary>After the arms have their pose.</summary>
        public void Place(Transform eye, Transform left, Transform right)
        {
            // Level, its longer side across the view.
            Quaternion level = Quaternion.Euler(0f, eye.eulerAngles.y + (size.size.z > size.size.x ? 90f : 0f), 0f);
            dish.SetPositionAndRotation(left.position - level * new Vector3(size.center.x, size.min.y + Sunk, size.center.z), level);
            // The spoon points into the dish when low and turns to the mouth on the way up.
            float up = Mathf.Clamp01(1f - Vector3.Distance(right.position, eye.position + eye.rotation * Raised) / Near);
            Vector3 toDish = (left.position + Vector3.up * .05f - right.position).normalized;
            Vector3 toMouth = (eye.position + eye.rotation * Mouth - right.position).normalized;
            bite.SetPositionAndRotation(right.position, Quaternion.LookRotation(Vector3.Slerp(toDish, toMouth, up), Vector3.up));
        }

        /// <summary>Wood, from the fist along +z: a handle and a shallow bowl.</summary>
        private static Mesh Spoon()
        {
            var made = new Faces();
            var wood = new Color(.77f, .63f, .42f);
            made.Lump(new Vector3(0f, 0f, .03f), new Vector3(.005f, .004f, .055f), wood);
            made.Lump(new Vector3(0f, 0f, .093f), new Vector3(.014f, .006f, .018f), wood);
            return made.Done("Spoon");
        }

        /// <summary>A golden piece between finger and thumb.</summary>
        private static Mesh Morsel()
        {
            var made = new Faces();
            made.Lump(new Vector3(0f, 0f, .012f), new Vector3(.016f, .012f, .02f), new Color(.87f, .57f, .24f));
            return made.Done("Bite");
        }

        /// <summary>Flat-shaded eight-sided lumps with their colour in the points, as our models have it.</summary>
        private sealed class Faces
        {
            private readonly List<Vector3> points = new List<Vector3>();
            private readonly List<Color> colours = new List<Color>();
            private readonly List<int> corners = new List<int>();

            public void Lump(Vector3 at, Vector3 half, Color colour)
            {
                for (int i = 0; i < 8; i++)
                {
                    float x = (i & 1) == 0 ? 1f : -1f, y = (i & 2) == 0 ? 1f : -1f, z = (i & 4) == 0 ? 1f : -1f;
                    Vector3 a = at + new Vector3(x * half.x, 0f, 0f), b = at + new Vector3(0f, y * half.y, 0f), c = at + new Vector3(0f, 0f, z * half.z);
                    // The front of a face is the side from which its corners go clockwise.
                    Add(a, x * y * z > 0f ? b : c, x * y * z > 0f ? c : b, colour.linear);
                }
            }

            private void Add(Vector3 a, Vector3 b, Vector3 c, Color colour)
            {
                foreach (Vector3 point in new[] { a, b, c })
                {
                    corners.Add(points.Count);
                    points.Add(point);
                    colours.Add(colour);
                }
            }

            public Mesh Done(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(points);
                mesh.SetColors(colours);
                mesh.SetUVs(0, new Vector2[points.Count]);
                mesh.SetTriangles(corners, 0);
                mesh.RecalculateNormals();
                return mesh;
            }
        }

        public void Destroy() => Object.Destroy(mesh);
    }
}
