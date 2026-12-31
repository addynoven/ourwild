using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;
using UnityEngine;
using Wildbrush.Adventure.Play;

namespace Wildbrush.Tests
{
    /// <summary>
    /// What one sees and what is solid agree: under every floor and step of the plans the models have a level face
    /// at that height, read from the model files' own points.
    /// </summary>
    public sealed class CabinModelFloorsTests
    {
        private const string Models = "Assets/Wildbrush/Features/Scenery/Models/Resources/Models/";

        [Test]
        public void UnderEveryFloorAndStepOfThePlansTheModelsShowOne()
        {
            var wrong = new List<string>();
            foreach (string room in new[] { "main", "kitchen", "workshop", "greenhouse", "reading", "bedroom", "pier" })
                for (int step = 1; step <= (room == "main" ? 1 : 3); step++)
                {
                    Plan plan = Plan.Read(File.ReadAllText(Models + CabinRooms.PlanFile(room) + ".json"));
                    var faces = new List<Vector3[]>();
                    var names = room == "main" ? new[] { "CabinShell", "CabinRoom", "CabinDeck" }
                        : new[] { CabinRooms.Shell(room), CabinRooms.Inside(room, step), "CabinShell", "CabinDeck", "KitchenShell" };
                    foreach (string name in names)
                        if (name != null) Level(Models + name + ".fbx", faces);
                    foreach (PlanPiece floor in plan.Floors)
                    {
                        if (floor.Step != 0 && floor.Step != step) continue;
                        int seen = 0, all = 0;
                        // Not at even shares: those fall on the joints between boards.
                        for (float u = .073f; u < 1f; u += .2f)
                            for (float v = .087f; v < 1f; v += .2f)
                            {
                                float x = Mathf.Lerp(floor.X0, floor.X1, u), z = Mathf.Lerp(floor.Z0, floor.Z1, v);
                                all++;
                                if (faces.Exists(t => Under(t, x, floor.Y1, z))) seen++;
                            }
                        // Boards and planks have joints between them.
                        if (seen < all * .7f) wrong.Add($"{room} {step}: {floor.Name} at {floor.Y1}: {seen} of {all} points");
                    }
                }
            Assert.IsEmpty(wrong, string.Join("\n", wrong));
        }

        private static bool Under(Vector3[] t, float x, float y, float z)
        {
            if (Math.Abs(t[0].y - y) > .035f) return false;
            float Side(Vector3 a, Vector3 b) => (b.x - a.x) * (z - a.z) - (b.z - a.z) * (x - a.x);
            float p = Side(t[0], t[1]), q = Side(t[1], t[2]), r = Side(t[2], t[0]);
            return p >= -1e-5f && q >= -1e-5f && r >= -1e-5f || p <= 1e-5f && q <= 1e-5f && r <= 1e-5f;
        }

        /// <summary>The level triangles of the finest level of a binary FBX, in the plan's metres.</summary>
        private static void Level(string path, List<Vector3[]> into)
        {
            var data = File.ReadAllBytes(path);
            bool wide = BitConverter.ToUInt32(data, 23) >= 7500;
            double[] points = null;
            int[] corners = null;
            bool done = false;
            void Read(long at, long end)
            {
                int head = wide ? 25 : 13;
                while (!done && at + head <= end)
                {
                    long stop = wide ? BitConverter.ToInt64(data, (int)at) : BitConverter.ToUInt32(data, (int)at);
                    if (stop == 0) return;
                    long count = wide ? BitConverter.ToInt64(data, (int)at + 8) : BitConverter.ToUInt32(data, (int)at + 4);
                    int length = data[at + head - 1];
                    string name = System.Text.Encoding.ASCII.GetString(data, (int)at + head, length);
                    long p = at + head + length;
                    for (int i = 0; i < count; i++)
                    {
                        char kind = (char)data[p++];
                        if (kind == 'S' || kind == 'R') p += 4 + BitConverter.ToInt32(data, (int)p);
                        else if ("YCIFDL".IndexOf(kind) >= 0) p += kind == 'Y' ? 2 : kind == 'C' ? 1 : kind == 'I' || kind == 'F' ? 4 : 8;
                        else
                        {
                            int items = BitConverter.ToInt32(data, (int)p), packed = BitConverter.ToInt32(data, (int)p + 4), size = BitConverter.ToInt32(data, (int)p + 8);
                            if (name == "Vertices") points = Numbers(data, (int)p + 12, size, packed != 0, items, 8, BitConverter.ToDouble);
                            if (name == "PolygonVertexIndex") corners = Numbers(data, (int)p + 12, size, packed != 0, items, 4, BitConverter.ToInt32);
                            p += 12 + size;
                        }
                    }
                    Read(p, stop);
                    // The first geometry is the finest level.
                    done |= name == "Geometry";
                    at = stop;
                }
            }
            Read(27, data.Length);
            Assert.IsNotNull(points, path);
            Assert.IsNotNull(corners, path);
            var face = new List<Vector3>();
            foreach (int corner in corners)
            {
                int i = corner < 0 ? ~corner : corner;
                // The file's x runs the other way; Unity turns it back.
                face.Add(new Vector3(-(float)points[i * 3], (float)points[i * 3 + 1], (float)points[i * 3 + 2]));
                if (corner >= 0) continue;
                for (int n = 2; n < face.Count; n++)
                {
                    Vector3 a = face[0], b = face[n - 1], c = face[n];
                    if (Math.Abs(a.y - b.y) < .004f && Math.Abs(a.y - c.y) < .004f) into.Add(new[] { a, b, c });
                }
                face.Clear();
            }
        }

        private static T[] Numbers<T>(byte[] data, int at, int size, bool packed, int count, int each, Func<byte[], int, T> one)
        {
            var bytes = new byte[count * each];
            if (!packed) Array.Copy(data, at, bytes, 0, bytes.Length);
            else
            {
                // Two bytes of zlib's head before the deflate stream.
                using var stream = new DeflateStream(new MemoryStream(data, at + 2, size - 2), CompressionMode.Decompress);
                for (int got = 0, more; got < bytes.Length && (more = stream.Read(bytes, got, bytes.Length - got)) > 0;) got += more;
            }
            var all = new T[count];
            for (int i = 0; i < count; i++) all[i] = one(bytes, i * each);
            return all;
        }
    }
}
