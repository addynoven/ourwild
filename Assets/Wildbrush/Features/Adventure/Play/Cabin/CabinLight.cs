using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    // The PC look's room light (Scenery/Resources/PcRoom.hlsl): where the cabin stands and how low the sun is,
    // and the faint beams in its windows.
    public sealed partial class CabinHome
    {
        private GameObject shafts;

        // As PcRoom.hlsl has the windows: the way out, how far out the wall is, across (from, to), up (from, to).
        private static readonly (Vector3 outward, float wall, float from, float to, float low, float top, int slices)[] Windows =
        {
            (Vector3.forward, 2.9f, -3.75f, 3.75f, .7f, 2.95f, 5),
            (Vector3.left, 3.8f, 1.95f, 2.6f, 1.5f, 2.85f, 2),
            (Vector3.right, 3.8f, -2.1f, -.9f, 1.75f, 2.6f, 2),
            (Vector3.back, 2.8f, 1.4f, 2.4f, 3.3f, 3.95f, 2),
            (Vector3.back, 2.8f, -3.62f, -3.14f, 3.15f, 3.62f, 1),
        };

        private void RoomLightTick()
        {
            // Where the house stands: for every look, as winter lays snow on its roof (PcRoom.hlsl, RoofSnow).
            // z = 1: there is a house.
            Shader.SetGlobalVector("_CabinAt", new Vector4(At.x, At.y, At.z, Yaw * Mathf.Deg2Rad));
            Shader.SetGlobalVector("_CabinTurn", new Vector4(Mathf.Sin(Yaw * Mathf.Deg2Rad), Mathf.Cos(Yaw * Mathf.Deg2Rad), 1f, 0f));
            // Dreamy's light in a room; Classic's cabin has its own.
            if (!PcLook.Dreaming || !FineModels.On)
            {
                if (shafts != null) shafts.SetActive(false);
                Shader.SetGlobalVector("_CabinSky", Vector4.zero);
                return;
            }
            // The same hours as the light worker's rows (Scenery/PcLook.cs).
            float night = Atmosphere.Night, hour = Atmosphere.Hour;
            float low = (1f - night) * Mathf.Clamp01(Mathf.Max((hour - 15.5f) / 2.5f, (9f - hour) / 2f));
            Shader.SetGlobalVector("_CabinSky", new Vector4(low, 1f, Warmth(CabinRooms.Main), 0f));
            if (shafts == null) shafts = Shafts();
            if (shafts != null) shafts.SetActive(inside);
        }

        private GameObject Shafts()
        {
            Shader shader = Resources.Load<Shader>("PcShaft");
            if (shader == null) return null;
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            var sides = new List<Vector2>();
            var indices = new List<int>();
            for (int k = 0; k < Windows.Length; k++)
            {
                var w = Windows[k];
                for (int s = 0; s < w.slices; s++)
                {
                    float u = Mathf.Lerp(w.from, w.to, (s + .5f) / w.slices);
                    Vector3 across = Mathf.Abs(w.outward.x) > .5f ? new Vector3(w.outward.x * w.wall, 0f, u) : new Vector3(u, 0f, w.outward.z * w.wall);
                    int n = points.Count;
                    for (int c = 0; c < 4; c++)
                    {
                        bool up = c == 1 || c == 2, far = c >= 2;
                        points.Add(across + Vector3.up * (up ? w.top : w.low));
                        uvs.Add(new Vector2(k, far ? 1f : 0f));
                        sides.Add(new Vector2(up ? 1f : 0f, 0f));
                    }
                    indices.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                }
            }
            var mesh = new Mesh { name = "Cabin beams" };
            mesh.SetVertices(points);
            mesh.SetUVs(0, uvs);
            mesh.SetUVs(1, sides);
            mesh.SetTriangles(indices, 0);
            mesh.bounds = new Bounds(new Vector3(0f, 2f, 0f), new Vector3(9f, 5f, 8f));
            var made = Kit.Show(root, "Cabin beams", mesh, new Material(shader));
            return made.gameObject;
        }

        /// <summary>For the pictures: <c>dark</c> puts out every lamp and the stove; <c>stove</c> leaves the stove.</summary>
        internal void StageLights(string which)
        {
            bool dark = which == "dark";
            if (dark) fire = new StoveFire();
            foreach (Lamp lamp in lamps)
            {
                if (!lamp.Fire) lamp.On = false;
                lamp.Glow = Wanted(lamp);
            }
            Wisps();
        }
    }
}
