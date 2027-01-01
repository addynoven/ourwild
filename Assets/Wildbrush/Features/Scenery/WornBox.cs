using UnityEngine;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// The PC's finer plank and beam (<see cref="FineModels"/>): the same box with its edges struck off. The faces'
    /// own normals run across the narrow strips, so an edge reads as round. Its top and sides stay where they were.
    /// </summary>
    internal static class WornBox
    {
        public static void Add(SolidMesh m, Vector3 at, Vector3 size, Quaternion turn, Color color)
        {
            Vector3 h = size * .5f;
            float r = Mathf.Min(.035f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * .5f);

            // The corner (x, y, z) of the box as it lies on the face across `axis`: drawn in along the other two.
            int Put(int x, int y, int z, int axis)
            {
                var sign = new Vector3(x, y, z);
                Vector3 p = Vector3.Scale(sign, h - Vector3.one * r), normal = Vector3.zero;
                p[axis] = sign[axis] * h[axis];
                normal[axis] = sign[axis];
                m.Add(at + turn * p, turn * normal, color, new Vector2(p[(axis + 1) % 3], p[(axis + 2) % 3]) * .5f);
                return m.Vertices - 1;
            }

            int Corner(int axis, int along, int first, int second, int face)
            {
                var s = new int[3];
                s[axis] = along;
                s[(axis + 1) % 3] = first;
                s[(axis + 2) % 3] = second;
                return Put(s[0], s[1], s[2], face);
            }

            void Quad(int a, int b, int c, int d)
            {
                m.Triangle(a, b, c);
                m.Triangle(a, c, d);
            }

            for (int axis = 0; axis < 3; axis++)
            {
                int second = (axis + 1) % 3, third = (axis + 2) % 3;
                for (int side = -1; side <= 1; side += 2)
                    Quad(Corner(axis, side, -1, -1, axis), Corner(axis, side, 1, -1, axis), Corner(axis, side, 1, 1, axis), Corner(axis, side, -1, 1, axis));
                // The four edges that run along this axis, each between the two faces beside it.
                for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                    Quad(Corner(axis, -1, a, b, second), Corner(axis, 1, a, b, second), Corner(axis, 1, a, b, third), Corner(axis, -1, a, b, third));
            }
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
                m.Triangle(Put(x, y, z, 0), Put(x, y, z, 1), Put(x, y, z, 2));
        }
    }
}
