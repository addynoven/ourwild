using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Profiling;
using Wildbrush.Explore;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The player's eyes, hands and feet: keys of its own, pictures, frame times, walking.</summary>
    internal sealed partial class AutoPlayer : MonoBehaviour
    {
        /// <summary>Everything stops by itself after this long.</summary>
        private const float Longest = 600f;
        private const float Water = WorldData.WaterLevel;

        public static AutoPlayer Current { get; private set; }

        private StudioScreen studio;
        private Keyboard keys;
        private float end, memoryAt;
        private bool sampling, searching, finished;
        private int skip, number;
        private readonly List<Happening> heard = new List<Happening>();

        private static AutoReport Report => AutoRun.Report;
        private static AdventurePlay Play => AdventurePlay.Current;
        private static Explorer Walker => Play.Walker;
        private static WorldData World => Play.World;
        private static string Hint => ((IAdventure)Play).Hint;
        /// <summary>Longer than this and the whole game stood still: on a hot PC a guard stops it for seconds.</summary>
        private const float Still = .5f;
        private static float lived, frameAt;
        private int stops;
        private float stopped;
        /// <summary>Seconds of this run without such stops, so that no step fails by them.</summary>
        private static float Now => lived + (Current != null && Current.staged ? 0f : Mathf.Min(Time.realtimeSinceStartup - frameAt, Still));

        public void Begin(StudioScreen screen)
        {
            studio = screen;
            Current = this;
            lived = 0f;
            frameAt = Time.realtimeSinceStartup;
            // The daily run keeps its own limits by the wall clock, and its steps count in film time.
            end = Now + (Report.Mode == "daily" ? 100f : Report.Mode == "storyrun" ? 2f : 1f) * Longest;
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60; // as the game itself; more only heats the PC
            // Only these keys count, so a hand on the real keyboard cannot disturb the run.
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            foreach (InputDevice device in InputSystem.devices.ToArray()) InputSystem.DisableDevice(device);
            keys = InputSystem.AddDevice<Keyboard>();
            studio.Drive = default(Controls);
            Report.MemoryFirst = Profiler.GetTotalAllocatedMemoryLong();
            Report.ManagedFirst = GC.GetTotalMemory(false);
            StartCoroutine(Run());
        }

        private IEnumerator Run()
        {
            yield return Wait(2f);
            while (studio.Moving) yield return null;
            IEnumerator run = Report.Mode == "look" ? Look() : Report.Mode == "walk" ? Cross() : Report.Mode == "ways" ? Ways() : Report.Mode == "chop" ? Chop() : Report.Mode == "grass" ? Grass() : Report.Mode == "storyrun" ? StoryRun() : Report.Mode == "daily" ? Daily() : PlayThrough();
#if !UNITY_WEBGL || UNITY_EDITOR
            if (Report.Mode == "pair") run = Pair();
#endif
            yield return run;
            Finish();
        }

        public void Hear(in Happening what) => heard.Add(what);

        private int Heard(string what, string which = null)
        {
            int count = 0;
            foreach (Happening one in heard)
                if (one.What == what && (which == null || one.Which == which))
                    count++;
            return count;
        }

        private void Update()
        {
            float real = Time.realtimeSinceStartup, since = real - frameAt;
            frameAt = real;
            lived += staged ? Time.deltaTime : Mathf.Min(since, Still);
            if (since > Still)
            {
                stops++;
                stopped += since;
            }
            else if (sampling && !searching && skip == 0 && Play != null && Walker != null) Report.Frame(Place(Walker.Position), Time.unscaledDeltaTime * 1000f);
            if (skip > 0) skip--;
            if (Now >= memoryAt)
            {
                memoryAt = Now + 1f;
                Report.MemoryLast = Profiler.GetTotalAllocatedMemoryLong();
                Report.MemoryMost = Math.Max(Report.MemoryMost, Report.MemoryLast);
                Report.ManagedLast = GC.GetTotalMemory(false);
            }
            // Whatever hangs, the run ends.
            if (Now > end + 10f)
            {
                Report.Note("stopped by the limit of 10 minutes");
                Finish();
            }
        }

        private void LateUpdate()
        {
            // Only the film of -daily lets sound into the mix, and only while the mix is written and not played.
            bool heardNow = DailyRun.Crew != null && DailyRun.Crew.Listening;
            AudioListener.volume = heardNow ? 1f : 0f;
            AudioListener.pause = !heardNow;
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            if (stops > 0) Report.Note($"stood still {stops} times for {stopped:F0} s in all (the heat guard, or loading); not counted in the times");
            foreach (string line in Cost.Lines()) Report.Note(line);
            StopAllCoroutines();
            AutoRun.Save(true);
            foreach (string line in Report.Text(true).Split('\n'))
                if (line.StartsWith("result") || line.StartsWith("errors") || line.StartsWith("steps"))
                    Debug.Log("auto " + line.Trim());
            Application.Quit(Report.ExitCode);
        }

        // ---- steps ----

        private bool lastOk;

        /// <summary>A routine with a time limit that does not end the step around it; <see cref="lastOk"/> says how it went.</summary>
        private IEnumerator Attempt(IEnumerator body, float limit)
        {
            var trial = new Trial(body, limit);
            while (trial.Next(Awake)) yield return trial.Current;
            if (trial.Thrown != null) Debug.LogException(trial.Thrown);
            lastOk = trial.Ok;
            why = trial.Why;
        }

        private string why;

        private IEnumerator Step(string name, float limit, IEnumerator body)
        {
            float left = end - Now - (name == "save and load" ? 2f : 20f);
            if (left < 2f)
            {
                Report.Steps.Add(new AutoReport.Step { Name = name, Note = "no time left" });
                yield break;
            }
            Debug.Log("auto step " + name);
            sampling = true;
            var trial = new Trial(body, Mathf.Min(limit, left));
            while (trial.Next(Awake)) yield return trial.Current;
            sampling = false;
            if (trial.Thrown != null) Debug.LogException(trial.Thrown);
            Report.Steps.Add(new AutoReport.Step { Name = name, Ok = trial.Ok, Note = trial.Why, Seconds = trial.Seconds });
            yield return Calm();
            yield return Picture(name);
            AutoRun.Save(false);
        }

        /// <summary>Hands off the keys, no page, standing.</summary>
        private IEnumerator Calm()
        {
            searching = false;
            studio.Quiet = false;
            studio.Drive = default(Controls);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
            if (studio.PageOpen) yield return Tap(Key.Escape);
        }

        // ---- time, keys, pictures ----

        private static IEnumerator Wait(float seconds)
        {
            float until = Now + seconds;
            while (Now < until) yield return null;
        }

        private IEnumerator Tap(Key key, float held = .05f)
        {
            InputSystem.QueueStateEvent(keys, new KeyboardState(key));
            yield return null;
            yield return Wait(held);
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return null;
            yield return null;
        }

        /// <summary>The picture without the line of words about E.</summary>
        private IEnumerator Picture(string name, bool words = false)
        {
            bool quiet = studio.Quiet;
            studio.Quiet = !words;
            yield return null;
            yield return new WaitForEndOfFrame();
            Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Path.Combine(AutoRun.Folder, $"{++number:000}-{name.Replace(' ', '-')}.jpg"), shot.EncodeToJPG(90));
            Destroy(shot);
            studio.Quiet = quiet;
            skip = 3;
        }

        private static string Place(Vector3 at)
        {
            if (Play.Get<ICaves>()?.Inside ?? false) return "cave";
            if (Play.Get<ICabin>()?.Inside ?? false) return "cabin";
            string name = "open land";
            float best = float.PositiveInfinity;
            foreach (MapPlace place in World.Spots)
            {
                if (place.Type == PlaceType.Start) continue;
                float dx = at.x - place.X, dz = at.z - place.Z, far = Mathf.Sqrt(dx * dx + dz * dz) - place.Radius;
                if (far > 12f || far >= best) continue;
                best = far;
                name = place.Type.ToString();
            }
            return name;
        }

        // ---- looking and walking ----

        private static Vector3 Ground(float x, float z) => new Vector3(x, Mathf.Max(World.Height(x, z), Water), z);

        private IEnumerator Face(float yaw, float pitch)
        {
            float until = Now + 1.5f;
            while (Now < until)
            {
                float across = Mathf.DeltaAngle(Walker.Yaw, yaw), up = Mathf.Clamp(pitch, -80f, 80f) - Walker.Pitch;
                if (Mathf.Abs(across) < 1.5f && Mathf.Abs(up) < 1.5f) break;
                studio.Drive = new Controls { Look = AutoRules.Turn(Walker.Yaw, Walker.Pitch, yaw, pitch, 220f * Mathf.Min(Time.deltaTime, .05f)) };
                yield return null;
                // The look of the last frame is taken once only.
                studio.Drive = default(Controls);
            }
        }

        private IEnumerator FaceAt(Vector3 at, float yawOff = 0f, float pitchOff = 0f)
        {
            AutoRules.LookAt(Walker.Eye, at, out float yaw, out float pitch);
            yield return Face(yaw + yawOff, pitch + pitchOff);
        }

        /// <summary>One cell's way with the real walker, for the path search.</summary>
        private static bool Probe(Vector3 from, Vector3 to, out Vector3 landed)
        {
            Explorer walker = Walker;
            float dx = to.x - from.x, dz = to.z - from.z, length = Mathf.Sqrt(dx * dx + dz * dz), last = 0f;
            landed = from;
            if (length < .05f) return false;
            dx /= length;
            dz /= length;
            walker.Put(from, Mathf.Atan2(dx, dz) * Mathf.Rad2Deg, 0f, false);
            var forward = new Controls { Stick = Vector2.up };
            for (int i = 0; i < 24; i++)
            {
                walker.Step(forward, 1f / 30f);
                Vector3 p = walker.Position;
                float gone = (p.x - from.x) * dx + (p.z - from.z) * dz, aside = Mathf.Abs((p.x - from.x) * dz - (p.z - from.z) * dx);
                if (gone >= length - .08f)
                {
                    landed = p;
                    bool drowned = p.y < Water - .9f && World.Height(p.x, p.z) <= p.y + .2f;
                    return aside < .17f && !drowned && walker.Grounded;
                }
                if (i > 2 && gone < last + .004f) break;
                last = gone;
            }
            return false;
        }

        private IEnumerator Search(Pathfinder path)
        {
            searching = true;
            tries++;
            float began = Now;
            while (!path.Done)
            {
                // Probing moves the walker about: put back before anyone sees it.
                Vector3 at = Walker.Position;
                float yaw = Walker.Yaw, pitch = Walker.Pitch;
                bool rooted = Walker.Rooted;
                Walker.Rooted = false;
                float until = Now + .012f;
                while (!path.Work(4) && Now < until) { }
                Walker.Put(at, yaw, pitch, false);
                Walker.Rooted = rooted;
                yield return null;
                looked += Now - began;
                thought += Now - began;
                began = Now;
            }
            searching = false;
        }

        // How often a way was looked for since the last GoTo began, and for how many seconds.
        private int tries;
        private float looked, held;
        /// <summary>All seconds spent looking for ways: a player sees the way at once, so no time limit counts them.</summary>
        private float thought;
        private float Awake => Now - thought;

        private IEnumerator Follow(List<Vector3> way)
        {
            int next = 0;
            float moved = Now;
            Vector3 last = Walker.Position;
            while (next < way.Count)
            {
                Vector3 here = Walker.Position;
                // Beside a stair one is near its points and yet below them: then right onto the point itself.
                float off = Pathfinder.Flat(here, way[next]);
                if (off < (Mathf.Abs(here.y - way[next].y) < .12f ? .25f : .06f))
                {
                    next++;
                    continue;
                }
                AutoRules.LookAt(here, way[next], out float yaw, out _);
                bool ahead = Mathf.Abs(Mathf.DeltaAngle(Walker.Yaw, yaw)) < 35f;
                studio.Drive = new Controls
                {
                    Stick = ahead ? Vector2.up : Vector2.zero,
                    Look = AutoRules.Turn(Walker.Yaw, Walker.Pitch, yaw, 4f, 360f * Mathf.Min(Time.deltaTime, .05f)),
                    Shift = way.Count - next > 14
                };
                yield return null;
                studio.Drive = default(Controls);
                if (Pathfinder.Flat(Walker.Position, last) > .15f)
                {
                    last = Walker.Position;
                    moved = Now;
                }
                else if (Now - moved > 1.5f)
                {
                    Stuck(way[next]);
                    break;
                }
            }
        }

        /// <summary>Where a walk came to a stop that the search had found free, in the cabin's own metres when near it.</summary>
        private static void Stuck(Vector3 next)
        {
            Vector3 here = Walker.Position;
            float yaw = Walker.Yaw, pitch = Walker.Pitch;
            bool free = Probe(here, next, out Vector3 landed);
            Walker.Put(here, yaw, pitch, false);
            string At(Vector3 p)
            {
                ICabin cabin = Play.Get<ICabin>();
                Vector3 zero = Home(0f, 0f, 0f), x = Home(1f, 0f, 0f) - zero, z = Home(0f, 0f, 1f) - zero, d = p - zero;
                return cabin != null && d.magnitude < 14f ? $"home {Vector3.Dot(d, x):F2} {d.y:F2} {Vector3.Dot(d, z):F2}" : $"{p.x:F2} {p.y:F2} {p.z:F2}";
            }
            Report.Note($"stood still at {At(here)} on the way to {At(next)}, turned {Mathf.DeltaAngle(yaw, Mathf.Atan2(next.x - here.x, next.z - here.z) * Mathf.Rad2Deg):F0} off; trying it once more says {(free ? "free" : "not free")}, came to {At(landed)}; ground {World.Height(here.x, here.z) - Home(0f, 0f, 0f).y:F2}");
        }

        private static bool There(Vector3 goal, float near) =>
            Pathfinder.Flat(Walker.Position, goal) <= near && Mathf.Abs(Walker.Position.y - goal.y) < 1.6f;

        private static bool Under(Vector3 at) => at.y < World.Height(at.x, at.z) - .8f;

        /// <summary>From where the walker stands over the land to there.</summary>
        private List<Vector2> RouteTo(Vector3 goal)
        {
            skip = Mathf.Max(skip, 2); // the time this takes is not the game's
            var here = new Vector2(Walker.Position.x, Walker.Position.z);
            List<Vector2> way = AutoRules.Route(here, new Vector2(goal.x, goal.z), Toil);
            way.Insert(0, here);
            return way;
        }

        /// <summary>What a metre on foot costs at a spot: no deeper than the knee, up no cliff, rather not steep.</summary>
        private static float Toil(float x, float z)
        {
            float low = World.Height(x, z);
            if (low < Water - .35f || World.CliffAt(x, z) > .25f) return float.PositiveInfinity;
            float across = World.Height(x + 1.5f, z) - World.Height(x - 1.5f, z), along = World.Height(x, z + 1.5f) - World.Height(x, z - 1.5f);
            float steep = Mathf.Sqrt(across * across + along * along) / 3f;
            return steep > 1.1f ? float.PositiveInfinity : 1f + steep * 1.5f + (low < Water ? 1.5f : 0f);
        }

        /// <summary>On foot to the goal, round what is in the way. Fails when no nearer can be got.</summary>
        private IEnumerator WalkTo(Vector3 goal, float near)
        {
            float[] turns = { 60f, -60f, 110f, -110f };
            int stale = 0;
            float closest = float.PositiveInfinity;
            while (!There(goal, near))
            {
                if (Walker.Rooted)
                {
                    float since = Now;
                    yield return null;
                    held += Now - since;
                    continue;
                }
                Vector3 here = Walker.Position, aim = goal;
                // One stops a quarter metre short of the last point of a way, so that point must lie nearer than asked.
                float far = Pathfinder.Flat(here, goal), reach = Mathf.Max(.2f, near - .25f);
                // Stuck: once round the side, then the goal again.
                bool aside = stale % 2 == 1;
                // Under the ground (a cave) the way is searched whole: points on the surface would mislead.
                bool under = Under(here) || Under(goal);
                bool distant = far > 12f && !under;
                if (distant || aside)
                {
                    // Round lakes and cliffs, ten metres at a time.
                    Vector2 on = distant ? AutoRules.Along(RouteTo(goal), 10f, out _) : new Vector2(goal.x, goal.z);
                    AutoRules.LookAt(here, new Vector3(on.x, here.y, on.y), out float yaw, out _);
                    if (aside) yaw += turns[stale / 2 % turns.Length];
                    float a = yaw * Mathf.Deg2Rad, step = Mathf.Min(10f, Mathf.Max(4f, Pathfinder.Flat(here, new Vector3(on.x, 0f, on.y))));
                    aim = Ground(here.x + Mathf.Sin(a) * step, here.z + Mathf.Cos(a) * step);
                    if (under) aim.y = here.y;
                    reach = 1.5f;
                }
                var path = new Pathfinder(here, aim, reach, Probe, distant ? 2500 : 6000);
                yield return Search(path);
                yield return Follow(path.Way());
                // Round a lake one first goes away from the goal: what counts is the way that is left.
                float now = Pathfinder.Flat(Walker.Position, goal) + Mathf.Abs(Walker.Position.y - goal.y) * .5f;
                if (now > 12f && !under) now = AutoRules.Length(RouteTo(goal));
                if (now < closest - .5f)
                {
                    closest = now;
                    stale = 0;
                }
                else if (++stale > 8)
                    yield return new Trial.Failed($"no way: {Pathfinder.Flat(Walker.Position, goal):F1} m short, {Walker.Position.y - goal.y:F1} m in height, stands at {Walker.Position:F1} on land of {World.Height(Walker.Position.x, Walker.Position.z):F1}, goal {goal:F1}");
            }
        }

        /// <summary>
        /// Something far off: be set down some sixty metres before it, on dry land. The open land between has been
        /// walked often enough, the last stretch is what can fail.
        /// </summary>
        private IEnumerator Nearer(Vector3 goal, string where)
        {
            Vector3 here = Walker.Position;
            if (Pathfinder.Flat(here, goal) < 90f) yield break;
            AutoRules.LookAt(goal, here, out float yaw, out _);
            for (int i = 0; i < 36; i++)
            {
                float a = (yaw + (i % 2 == 0 ? 10f : -10f) * ((i + 1) / 2)) * Mathf.Deg2Rad;
                Vector3 at = Ground(goal.x + Mathf.Sin(a) * 60f, goal.z + Mathf.Cos(a) * 60f);
                if (at.y < Water + .2f || float.IsInfinity(Toil(at.x, at.z))) continue;
                Walker.Put(at, Walker.Yaw, 0f, false);
                Report.Note($"{Pathfinder.Flat(here, goal):F0} m to {where}: only the last 60 m were walked");
                yield return Wait(1f);
                yield break;
            }
        }

        /// <summary>Walk there; when that fails, be set down there so that the rest can be tried, and say so.</summary>
        private IEnumerator GoTo(Vector3 goal, float near, float limit, string where)
        {
            tries = 0;
            looked = held = 0f;
            yield return Attempt(WalkTo(goal, near), limit);
            if (lastOk) yield break;
            studio.Drive = default(Controls);
            searching = false;
            Vector3 here = Walker.Position;
            Report.Note($"could not walk to {where} ({why}): set down there. Stood at {here.x:F1} {here.y:F1} {here.z:F1}, {Pathfinder.Flat(here, goal):F1} m off; "
                + $"looked for a way {tries} times for {looked:F1} s, was held still for {held:F1} s{(Walker.Rooted ? " and still is" : "")}");
            carried = where;
            Walker.Put(goal, Walker.Yaw, 0f, false);
            yield return Wait(.5f);
        }

        /// <summary>Set by <see cref="GoTo"/> when the walking failed.</summary>
        private string carried;

        // ---- E ----

        private static bool Says(string[] words)
        {
            string hint = Hint;
            if (hint == null) return false;
            foreach (string word in words)
                if (hint.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        private bool used;
        /// <summary>What was offered when E was last pressed by <see cref="Use"/>.</summary>
        private string pressed;

        /// <summary>Look about the thing until E offers one of these deeds, then press it.</summary>
        private IEnumerator Use(Vector3 at, params string[] words)
        {
            used = false;
            foreach (float off in new[] { 0f, -18f, 18f, -40f, 40f })
                foreach (float up in new[] { 0f, 16f, -16f })
                {
                    yield return FaceAt(at, off, up);
                    yield return Wait(.25f);
                    if (!Says(words)) continue;
                    pressed = Hint;
                    yield return Tap(Key.E);
                    used = true;
                    yield return Wait(.3f);
                    yield break;
                }
        }

        /// <summary>Go from spot to spot and look round until E offers one of these deeds; then press it.</summary>
        private IEnumerator Seek(List<Vector3> spots, params string[] words)
        {
            used = false;
            foreach (Vector3 spot in spots)
            {
                yield return Attempt(WalkTo(spot, 1.2f), 12f);
                studio.Drive = default(Controls);
                searching = false;
                foreach (float pitch in new[] { 25f, 45f })
                    for (int turn = 0; turn < 360; turn += 30)
                    {
                        yield return Face(turn, pitch);
                        yield return Wait(.08f);
                        if (!Says(words)) continue;
                        yield return Tap(Key.E);
                        used = true;
                        yield return Wait(.5f);
                        yield break;
                    }
            }
        }
    }
}
