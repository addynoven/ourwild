using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    // The rope and the log as things to see, and the friends' arms for a wave or a pointing finger.
    public sealed partial class DeedsPart
    {
        private readonly List<Mesh> meshes = new List<Mesh>();

        /// <summary>A round bar one metre long along z, to be stretched from end to end.</summary>
        private Transform Shape(string name, float radius, int rgb)
        {
            const int sides = 9;
            Color given = new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0);
            Color colour = given.linear;
            colour.a = 0f;
            var corners = new List<Vector3>();
            var normals = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            void Corner(Vector3 at, Vector3 normal, Color c)
            {
                corners.Add(at);
                normals.Add(normal);
                colours.Add(c);
            }
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var n = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                Corner(n * radius, n, colour);
                Corner(n * radius + Vector3.forward, n, colour);
            }
            for (int i = 0; i < sides; i++)
            {
                int k = i * 2;
                triangles.AddRange(new[] { k, k + 1, k + 3, k, k + 3, k + 2 });
                // Both ends, paler: fresh wood.
                for (int end = 0; end < 2; end++)
                {
                    int first = corners.Count;
                    Vector3 way = end == 0 ? Vector3.back : Vector3.forward;
                    Corner(Vector3.forward * end, way, colour * 1.8f);
                    Corner(corners[k + end], way, colour * 1.8f);
                    Corner(corners[k + 2 + end], way, colour * 1.8f);
                    triangles.AddRange(new[] { first, first + 1, first + 2 });
                }
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(corners);
            mesh.SetNormals(normals);
            mesh.SetColors(colours);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            GameObject shown = Kit.Show(Play.Root, name, mesh, Models.Material("Solid"));
            shown.SetActive(false);
            return shown.transform;
        }

        internal static void Stretch(Transform shown, bool on, Vector3 a, Vector3 b)
        {
            Vector3 way = b - a;
            on &= way.sqrMagnitude > .01f;
            shown.gameObject.SetActive(on);
            if (!on) return;
            shown.SetPositionAndRotation(a, Quaternion.LookRotation(way));
            shown.localScale = new Vector3(1f, 1f, way.magnitude);
        }

        private void EndShapes()
        {
            foreach (Mesh mesh in meshes) Object.Destroy(mesh);
            meshes.Clear();
            System.Array.Clear(gestures, 0, gestures.Length);
        }

        // ---- gestures ----

        private static readonly (byte doing, float until, Vector3 at)[] gestures = new (byte, float, Vector3)[4];

        private void Gestured(in SharedDeed said) =>
            gestures[said.Slot] = (said.Doing, Time.time + (said.Doing == SharedDeed.Point ? 3f : 2.2f), new Vector3(said.X, said.Y, said.Z));

        /// <summary>After a friend's body has its movement for this frame: the right arm does the gesture over it.</summary>
        internal static void Arm(FriendsPerson person, int slot)
        {
            (byte doing, float until, Vector3 at) = gestures[slot];
            if (doing == SharedDeed.None || Time.time > until) return;
            person.Arm(doing == SharedDeed.Point ? at : (Vector3?)null, Time.time);
        }
    }

    internal sealed partial class FriendsPerson
    {
        /// <summary>The right arm straight towards <paramref name="at"/>, or, with none, up and waving.</summary>
        internal void Arm(Vector3? at, float time)
        {
            Transform upper = animator.GetBoneTransform(HumanBodyBones.RightUpperArm), lower = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            Transform hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (upper == null || lower == null || hand == null) return;
            Transform body = root.transform;
            Vector3 high, fore;
            if (at.HasValue) high = fore = (at.Value - upper.position).normalized;
            else
            {
                high = (body.right * .8f + Vector3.up * .5f).normalized;
                fore = (Vector3.up + body.right * (.55f * Mathf.Sin(time * 8f))).normalized;
            }
            // Set towards a direction, not turned by an angle: the same however often it is done.
            upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, high) * upper.rotation;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, fore) * lower.rotation;
        }
    }
}
