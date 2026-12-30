using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.App
{
    /// <summary>
    /// <c>-proof -stage all -shots folder</c>: every new model in the game's own light, before the game uses it.
    /// Rooms stand at the cabin, animals play each action, small things stand in rows. Instead of "all" some
    /// names, or beginnings of names, with commas.
    /// </summary>
    internal sealed partial class ProofSpot
    {
        /// <summary>What to show, or null: then this is the plain spot.</summary>
        public static string stage;
        private readonly List<GameObject> house = new List<GameObject>();
        private Vector3[] stageLamps;
        private Quaternion? lookAt;
        private static readonly Vector2 Middle = new Vector2(5f, 9f);
        private static readonly string[] Rooms = { "Kitchen", "Workshop", "Greenhouse", "Reading", "Bedroom", "Pier" };

        /// <summary>The place behind the cabin is kept open: rooms and models stand there.</summary>
        private static bool OnStage(in SpotThing thing) =>
            thing.At.x > -9f && thing.At.x < 19f && thing.At.z > -1.5f && thing.At.z < 18f && thing.Kind != SpotKind.Tuft
            || thing.At.x > -3f && thing.At.x < 13f && thing.At.z > -1.5f && thing.At.z < 7f;

        private bool Asked(string name)
        {
            if (stage == "all") return true;
            foreach (string part in stage.Split(','))
                if (part.Length > 0 && name.StartsWith(part.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private void Watch(Vector3 from, Vector3 at)
        {
            eyeAt = from;
            lookAt = Quaternion.LookRotation(at - from);
        }

        private IEnumerator Take(string folder, string name, int frames = 6)
        {
            for (int i = 0; i < frames; i++) yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), shot.EncodeToJPG(88));
            Destroy(shot);
        }

        private IEnumerator Stage(string folder)
        {
            Directory.CreateDirectory(folder);
            scripted = true;
            AudioListener.volume = 0f;
            AudioListener.pause = true;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 30;
#if !UNITY_WEBGL || UNITY_EDITOR
            Scripted.TakeOver();
#endif
            body.gameObject.SetActive(false);
            if (deerRoot != null) deerRoot.gameObject.SetActive(false);
            hour = 17.6f;
            for (int i = 0; i < 20; i++) yield return null;

            List<string> names = Models.Names().FindAll(n => Asked(n) && !n.StartsWith("Player", StringComparison.Ordinal));
            foreach (string room in Rooms)
                if (names.Exists(n => n.StartsWith(room, StringComparison.Ordinal))) yield return RoomStage(folder, room, names);
            names.RemoveAll(n => n.StartsWith("Cabin", StringComparison.Ordinal) || Array.Exists(Rooms, r => n.StartsWith(r, StringComparison.Ordinal)));

            hour = 10.5f; // full light: at dusk one sees only outlines
            var small = new List<Model>();
            var middle = new List<Model>();
            foreach (string name in names)
            {
                Model model = Models.Get(name);
                if (model == null) continue;
                float size = Mathf.Max(model.Bounds.size.x, model.Bounds.size.y, model.Bounds.size.z);
                Debug.Log($"stage {name}: {model.Bounds.size.x:F2} x {model.Bounds.size.y:F2} x {model.Bounds.size.z:F2} m, middle {model.Bounds.center}, triangles {Triangles(model)}, actions {string.Join(" ", model.Actions.Keys)}");
                if (model.Skinned && model.Actions.Count > 0) yield return Animal(folder, model, size);
                else if (name.Contains("Inside") || name.EndsWith("Water", StringComparison.Ordinal)) continue;
                else if (size > 2.5f) yield return Large(folder, model, size);
                else (size > .55f ? middle : small).Add(model);
            }
            yield return Rows(folder, "row-middle", middle, 4, 1.5f, false);
            yield return Rows(folder, "row-small", small, 6, .34f, true);
            Application.Quit();
        }

        private static string Triangles(Model model)
        {
            var said = new List<string>();
            for (int i = 0; i < model.Lods.Count; i++) said.Add(model.Triangles(i).ToString());
            return string.Join("/", said);
        }

        /// <summary>One room at its place, in each step, seen from its door and from outside behind the house.</summary>
        private IEnumerator RoomStage(string folder, string room, List<string> names)
        {
            var views = new List<(string, Vector3, Vector3)>();
            switch (room)
            {
                case "Kitchen": views.Add(("in", new Vector3(.6f, 2.25f, -3.4f), new Vector3(-2.5f, 1.5f, -6.4f))); views.Add(("in2", new Vector3(-3.5f, 2.25f, -3.6f), new Vector3(.2f, 1.5f, -6.4f))); break;
                case "Workshop": views.Add(("in", new Vector3(1.4f, 2.25f, -3.5f), new Vector3(4.8f, 1.5f, -6.4f))); break;
                case "Greenhouse": views.Add(("in", new Vector3(-4.4f, 2.25f, -3.5f), new Vector3(-7.4f, 1.5f, -6.4f))); break;
                case "Reading": views.Add(("in", new Vector3(-4.4f, 2.25f, .8f), new Vector3(-7.6f, 1.6f, -2f))); break;
                case "Bedroom": views.Add(("in", new Vector3(0f, 4.5f, -3.3f), new Vector3(-.4f, 3.8f, -6.8f))); break;
                default: views.Add(("in", new Vector3(3.6f, 2.3f, 6.2f), new Vector3(-.8f, 1f, 12.5f))); break;
            }
            views.Add(room == "Pier" ? ("out", new Vector3(9f, 2.6f, 21f), new Vector3(0f, 1.2f, 7f)) : ("out", new Vector3(room == "Workshop" ? 13f : -13f, 4f, -15f), new Vector3(-1f, 2f, -5f)));

            var shown = new List<GameObject>();
            GameObject Put(string name)
            {
                if (!Models.Names().Contains(name)) return null;
                GameObject one = Models.Spawn(Models.Get(name), transform);
                one.transform.SetPositionAndRotation(CabinAt, CabinTurn * one.transform.rotation);
                shown.Add(one);
                return one;
            }
            Put(room + "Shell");
            Plan made = Plan.Load("Plan" + room);
            if (made == null) Debug.LogWarning($"stage: no plan for {room}");
            for (int step = 1; step <= 3; step++)
            {
                GameObject set = Put(room + step);
                if (set == null) continue;
                var lamps = new List<Vector3>();
                if (made != null)
                    foreach (PlanPlace lamp in made.Lamps)
                        if (lamp.Step == 0 || lamp.Step == step) lamps.Add(OfCabin(lamp.At.x, lamp.At.y, lamp.At.z));
                stageLamps = lamps.Count > 7 ? lamps.GetRange(0, 7).ToArray() : lamps.ToArray();
                hour = 18.6f;
                foreach ((string which, Vector3 from, Vector3 at) in views)
                {
                    Watch(OfCabin(from.x, from.y, from.z), OfCabin(at.x, at.y, at.z));
                    yield return Take(folder, $"room-{room}-{step}-{which}", 10);
                }
                set.SetActive(false);
            }
            foreach (GameObject one in shown) Destroy(one);
            stageLamps = null;
            hour = 17.6f;
        }

        private IEnumerator Animal(string folder, Model model, float size)
        {
            GameObject one = Models.Spawn(model, transform);
            Quaternion own = one.transform.rotation;
            Vector3 at = Ground(Middle) + (model.Name.StartsWith("Fish", StringComparison.Ordinal) ? Vector3.up * 1.2f : Vector3.zero);
            one.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 125f, 0) * own);
            using (var actions = new ActionMixer(one, model.Actions))
            {
                float far = Mathf.Max(.45f, size * 1.25f);
                Vector3 look = at + Vector3.up * model.Bounds.size.y * .5f;
                foreach (string name in new List<string>(model.Actions.Keys))
                {
                    int action = actions.Find(name);
                    actions.Set((action, 1f));
                    for (int part = 1; part <= 2; part++)
                    {
                        actions.At(action, actions.Length(action) * (part == 1 ? .25f : .7f));
                        Watch(look + new Vector3(.25f * far, .25f * far, -far), look);
                        yield return Take(folder, $"animal-{model.Name}-{name.Replace("|", "_")}-{part}", 3);
                    }
                }
                // As one meets it: ten metres off, in the grass.
                actions.Set((Mathf.Max(0, actions.Find("walk", "swim", "idle")), 1f));
                Watch(at + new Vector3(1.5f, 1.65f, -Mathf.Min(9f, size * 5f)), at + Vector3.up * model.Bounds.size.y * .5f);
                yield return Take(folder, $"animal-{model.Name}-far", 5);
            }
            Destroy(one);
        }

        /// <summary>Ruins, rocks, the tower and cave mouths: where the cabin stands, seen from over the lake and from near.</summary>
        private IEnumerator Large(string folder, Model model, float size)
        {
            foreach (GameObject part in house) part.SetActive(false);
            stageLamps = new Vector3[0];
            GameObject one = Models.Spawn(model, transform);
            Vector3 at = Ground(new Vector2(4f, 2f));
            one.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 165f, 0) * one.transform.rotation);
            Vector3 look = at + Vector3.up * model.Bounds.size.y * .45f;
            Watch(at + new Vector3(-size * .5f, Mathf.Max(1.8f, size * .18f), -size * 1.35f), look);
            yield return Take(folder, "large-" + model.Name, 8);
            Watch(at + new Vector3(size * .25f, 1.7f, -Mathf.Max(3f, model.Bounds.size.z * .5f + 2.5f)), at + Vector3.up * Mathf.Min(2.2f, model.Bounds.size.y * .5f));
            yield return Take(folder, "large-" + model.Name + "-near", 5);
            Destroy(one);
            stageLamps = null;
            foreach (GameObject part in house) part.SetActive(true);
        }

        private IEnumerator Rows(string folder, string name, List<Model> models, int each, float gap, bool raised)
        {
            GameObject board = null;
            float up = raised ? 1.15f : 0f;
            if (raised)
            {
                var mesh = new Mesh();
                var points = new[] { new Vector3(-1.3f, 0, -.3f), new Vector3(1.3f, 0, -.3f), new Vector3(1.3f, 0, .3f), new Vector3(-1.3f, 0, .3f), new Vector3(-1.3f, -.08f, -.3f), new Vector3(1.3f, -.08f, -.3f) };
                mesh.vertices = points;
                mesh.triangles = new[] { 0, 3, 2, 0, 2, 1, 4, 0, 1, 4, 1, 5 };
                mesh.colors = Array.ConvertAll(points, _ => new Color(.13f, .075f, .04f, 0f));
                mesh.RecalculateNormals();
                board = new GameObject("Board", typeof(MeshFilter), typeof(MeshRenderer));
                board.transform.SetParent(transform, false);
                board.GetComponent<MeshFilter>().sharedMesh = mesh;
                board.GetComponent<MeshRenderer>().sharedMaterial = Models.Material("Solid");
                board.transform.position = Ground(Middle) + Vector3.up * up;
            }
            for (int first = 0; first < models.Count; first += each)
            {
                var row = new List<GameObject>();
                var said = new List<string>();
                for (int i = 0; i < each && first + i < models.Count; i++)
                {
                    Model model = models[first + i];
                    GameObject one = Models.Spawn(model, transform);
                    Vector3 at = Ground(Middle) + new Vector3((i - (each - 1) * .5f) * gap, up - (raised ? model.Bounds.min.y : 0f), 0f);
                    one.transform.SetPositionAndRotation(at, Quaternion.Euler(0, 200f, 0) * one.transform.rotation);
                    row.Add(one);
                    said.Add(model.Name);
                }
                Debug.Log($"stage {name}-{first / each:00}: {string.Join(", ", said)}");
                Vector3 look = Ground(Middle) + Vector3.up * (up + (raised ? .08f : .5f));
                Watch(look + new Vector3(0, raised ? .45f : 1.1f, raised ? -1.35f : -4.2f), look);
                yield return Take(folder, $"{name}-{first / each:00}", 6);
                foreach (GameObject one in row) Destroy(one);
            }
            if (board != null) Destroy(board);
        }
    }
}
