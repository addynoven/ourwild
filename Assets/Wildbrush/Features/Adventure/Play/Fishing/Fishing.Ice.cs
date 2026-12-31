using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    // Winter: with the axe or the pick a hole is cut in the ice, and the line is let down into it.
    public sealed partial class Fishing
    {
        private const float HoleAhead = 1.1f, HoleReach = 2.4f, HoleWide = .34f;

        private readonly IceHoles holes = new IceHoles();
        private readonly Dictionary<(float, float), GameObject> holeShown = new Dictionary<(float, float), GameObject>();
        private readonly Mesh[] holeMeshes = new Mesh[4];
        private GameObject cutting;
        /// <summary>The line is in a hole.</summary>
        private bool atHole;
        private float toldHoles;

        private bool Iced(Vector3 at) => !waters.InCave && Explorer.IceAt(Play.World, at.x, at.z);

        private bool HoleNear(out IceHole hole)
        {
            hole = default;
            Vector3 at = Walker.Position + Flat(Walker.Yaw) * HoleAhead;
            return !waters.InCave && Walker.Rowing == 0 && holes.Near(at.x, at.z, HoleReach - HoleAhead, out hole) && Iced(new Vector3(hole.X, 0f, hole.Z));
        }

        /// <summary>What winter offers in the place of the cast: a hole to cut, the line into one, or why neither.</summary>
        private bool IceOffer(ref Offer offer)
        {
            IHands hands = Play.Get<IHands>();
            string held = hands != null ? hands.Held : Play.Me.Held;
            Vector3 at = Walker.Position + Flat(Walker.Yaw) * HoleAhead;
            at.y = Explorer.IceTop;
            if (rod && HoleNear(out IceHole hole))
            {
                offer = new Offer { At = new Vector3(hole.X, Explorer.IceTop, hole.Z), Words = "let the line down", Do = use, Far = 2.4f };
                return true;
            }
            if ((held == "axe" || held == "pick") && Walker.OnIce && Iced(at) && !holes.Near(at.x, at.z, 1.5f, out _))
            {
                offer = new Offer { At = at, Words = "cut a hole", Do = () => Cut(at, held), Far = 2.5f };
                return true;
            }
            if (rod && !ahead && iceAhead)
            {
                offer = new Offer { At = at, Words = "ice", Do = () => Play.Say("The ice wants a hole first: walk out with the axe or the pick."), Far = 2.6f };
                return true;
            }
            return false;
        }

        private void Cut(Vector3 at, string tool)
        {
            IHands hands = Play.Get<IHands>();
            if (hands?.Busy ?? false) return;
            int strokes = 0;
            void Stroke()
            {
                strokes++;
                ShowCut(at, Mathf.Min(strokes, 2));
                Word("crack", at);
                Sounds.Cue("line_gone", at);
            }
            void Done()
            {
                if (cutting != null) Object.Destroy(cutting);
                // Broken off after one stroke: the ice stays whole. A strong arm needs only two.
                if (strokes < 2) return;
                var hole = new IceHole { X = at.x, Z = at.z, Until = IceHoles.NextMorning(Play.State.Day, Dawn.Hour) };
                if (!holes.Add(hole)) return;
                TellHole(hole);
                Word("plosh", at);
            }
            if (hands != null && hands.Do(tool == "pick" ? "mine" : "chop", at, Stroke, Done)) return;
            strokes = 2;
            Done();
        }

        /// <summary>The line is let down: no draw and no far cast.</summary>
        private void LetDown(IceHole hole)
        {
            stoodAt = Walker.Position;
            rowing = 0;
            atHole = true;
            target = new Vector3(hole.X, WorldData.WaterLevel + .03f, hole.Z);
            level = target.y;
            Become(Now.Casting);
            Walker.Rooted = true;
            Launch();
        }

        // ---- how the holes look ----

        private void ShowCut(Vector3 at, int stage)
        {
            if (cutting != null) Object.Destroy(cutting);
            cutting = Laid(at, stage);
        }

        private GameObject Laid(Vector3 at, int stage)
        {
            if (holeMeshes[stage] == null) holeMeshes[stage] = HoleMesh(stage);
            GameObject go = Kit.Show(Play.Root, "Ice hole", holeMeshes[stage], Models.Material("Solid"));
            go.transform.position = new Vector3(at.x, WorldData.WaterLevel, at.z);
            return go;
        }

        private void TickHoles(float step)
        {
            if (Play.World.Season != World.Season.Winter) holes.All.Clear();
            holes.Freeze(Play.State.Clock(Play.Hour));
            if ((toldHoles -= step) <= 0f)
            {
                // Now and then again: somebody may just have come.
                toldHoles = 5f;
                if (room != null && room.IsHost)
                    foreach (IceHole hole in holes.All) TellHole(hole);
            }
            foreach (IceHole hole in holes.All)
                if (!holeShown.ContainsKey((hole.X, hole.Z)))
                    holeShown[(hole.X, hole.Z)] = Laid(new Vector3(hole.X, 0f, hole.Z), 3);
            if (holeShown.Count == holes.All.Count) return;
            var gone = new List<(float, float)>();
            foreach (KeyValuePair<(float, float), GameObject> one in holeShown)
                if (!holes.All.Exists(hole => hole.X == one.Key.Item1 && hole.Z == one.Key.Item2))
                    gone.Add(one.Key);
            foreach ((float, float) key in gone)
            {
                Object.Destroy(holeShown[key]);
                holeShown.Remove(key);
            }
        }

        private void EndHoles()
        {
            foreach (GameObject go in holeShown.Values) Object.Destroy(go);
            holeShown.Clear();
            if (cutting != null) Object.Destroy(cutting);
            foreach (Mesh mesh in holeMeshes)
                if (mesh != null) Object.Destroy(mesh);
        }

        /// <summary>Flat on the ice. Stage 1 and 2: cracks that grow. 3: dark water in a rim of slush, with bits afloat.</summary>
        private static Mesh HoleMesh(int stage)
        {
            var points = new List<Vector3>();
            var colours = new List<Color>();
            var triangles = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, Color colour)
            {
                int at = points.Count;
                points.Add(a);
                points.Add(b);
                points.Add(c);
                for (int i = 0; i < 3; i++) colours.Add(FishingLine.Paint(colour, 1f));
                triangles.Add(at);
                triangles.Add(at + 1);
                triangles.Add(at + 2);
            }
            // A many-cornered patch, a little ragged, laid at this height.
            void Patch(Vector3 middle, float wide, float y, Color colour)
            {
                const int sides = 14;
                Vector3 Corner(int i)
                {
                    float a = i % sides * Mathf.PI * 2f / sides, r = wide * (1f + .12f * Mathf.Sin(i % sides * 4.7f));
                    return middle + new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
                }
                for (int i = 0; i < sides; i++) Tri(middle + Vector3.up * y, Corner(i), Corner(i + 1), colour);
            }
            var pale = new Color(.88f, .93f, .98f);
            if (stage < 3)
            {
                var crack = new Color(.24f, .36f, .52f);
                for (int i = 0; i < 4 + stage * 2; i++)
                {
                    float a = i * 2.4f, far = (.25f + .03f * (i % 3)) * stage;
                    var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    var side = new Vector3(way.z, 0f, -way.x) * (.012f * stage);
                    Vector3 up = Vector3.up * .006f;
                    Tri(up - side, up + way * far, up + side, crack);
                }
            }
            else
            {
                Patch(Vector3.zero, HoleWide + .12f, .006f, pale);
                Patch(Vector3.zero, HoleWide, .012f, new Color(.03f, .10f, .17f));
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 2.2f;
                    Patch(new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (HoleWide * .62f), .03f + .012f * (i % 3), .018f, pale);
                }
            }
            var made = new Mesh { name = "Ice hole" };
            made.SetVertices(points);
            made.SetColors(colours);
            made.SetTriangles(triangles, 0);
            made.RecalculateNormals();
            made.RecalculateBounds();
            return made;
        }

        // ---- together ----

        private void TellHole(IceHole hole)
        {
            if (room == null || room.Phase != TogetherPhase.Playing) return;
            var bytes = new MemoryStream();
            var to = new BinaryWriter(bytes);
            to.Write(SharedKind.Hole);
            to.Write(hole.X);
            to.Write(hole.Z);
            to.Write(hole.Until);
            to.Flush();
            room.SendPart(room.IsHost ? -1 : 0, bytes.ToArray());
        }

        private void ReceivedHole(byte[] payload)
        {
            if (payload.Length != 17) return;
            var from = new BinaryReader(new MemoryStream(payload, 1, 16));
            var hole = new IceHole { X = from.ReadSingle(), Z = from.ReadSingle(), Until = from.ReadDouble() };
            // The host passes a guest's hole on to all.
            if (holes.Add(hole) && room.IsHost) TellHole(hole);
        }
    }
}
