using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Who takes the pictures and the film of <c>-daily</c>; the player only goes, looks and does.</summary>
    public interface IDailyCrew
    {
        int Seed { get; }
        /// <summary>A picture of what the camera sees now, without words.</summary>
        IEnumerator Picture(string sees, float hour, int faults);
        /// <summary>A part of the film begins with this frame.</summary>
        void Roll(string what);
        bool Rolling { get; }
        /// <summary>While true no frame goes into the film.</summary>
        bool Paused { get; set; }
        /// <summary>Seconds of film in the part now rolling, and in all parts kept.</summary>
        float Clip { get; }
        float Kept { get; }
        /// <summary>The part is over; one that did not go well is thrown away.</summary>
        void Cut(bool keep);
        void Note(string what);
        /// <summary>Sound may be let into the mix: it is being written down and not played.</summary>
        bool Listening { get; }
        /// <summary>All is done.</summary>
        void Wrap();
    }

    /// <summary>Where the start of <c>-daily</c> says who films.</summary>
    public static class DailyRun
    {
        public static IDailyCrew Crew;
    }

    /// <summary>The way of <c>-daily</c>: pictures over the hours of a day, then a short film of a walk and a few deeds.</summary>
    internal sealed partial class AutoPlayer
    {
        private static IDailyCrew Crew => DailyRun.Crew;

        private const int Pictures = 12;
        /// <summary>Seconds of the film: the end view, the least and the most of all.</summary>
        private const float EndLong = 6f, Shortest = 31f, Most = 44f;
        /// <summary>Real seconds since the start after which no new picture, or no new part of the film, is begun.</summary>
        private const float NoMorePictures = 360f, NoMoreDeeds = 660f;

        /// <summary>The clock of the steps is the game's, not the wall's: a film is drawn as slowly as it must be.</summary>
        private bool staged;
        private System.Random dice;
        private float yawSpeed, pitchSpeed, dayHour;

        private static float Real => Time.realtimeSinceStartup;

        private IEnumerator Daily()
        {
            dice = new System.Random(unchecked(Crew.Seed * 31 + 7));
            dayHour = World.Hour;
            yield return Wait(2f);
            Bare(true);
            yield return Photographs();
            Bare(false);
            yield return Film();
            Hour(dayHour);
            Crew.Wrap();
        }

        /// <summary>No arms and legs of one's own: in a picture, and in a view from high up.</summary>
        private static void Bare(bool hidden)
        {
            WalkerBody body = Play.Root.GetComponentInChildren<WalkerBody>(true);
            if (body != null) body.gameObject.SetActive(!hidden);
        }

        // ---- pictures ----

        /// <summary>Something to be photographed.</summary>
        private struct Subject
        {
            public string Sees;
            public Vector3 At;
            /// <summary>How far one stands from it.</summary>
            public float Near, Far;
            public bool Above, Anywhere;
        }

        private IEnumerator Photographs()
        {
            var hours = new List<float> { 6.3f, 7.2f, 8.4f, 9.8f, 11.3f, 13f, 14.6f, 16.2f, 17.4f, 18.4f, 19.4f, 21.6f };
            Shuffle(hours);
            List<Subject> subjects = Subjects();
            int taken = 0;
            for (int i = 0; i < subjects.Count && taken < Pictures && Real < NoMorePictures; i++)
            {
                var trial = new Trial(Photograph(subjects[i], hours[taken], taken), 40f);
                while (trial.Next(Real)) yield return trial.Current;
                if (trial.Thrown != null) Debug.LogException(trial.Thrown);
                if (trial.Ok && lastOk) taken++;
                else Crew.Note($"no picture of {subjects[i].Sees}: {trial.Why}");
            }
            Play.Camera.targetTexture = null;
        }

        private List<Subject> Subjects()
        {
            var first = new List<Subject>();
            var more = new List<Subject>();
            MapPlace home = CabinPlace;
            var cabin = new Vector3(home.X, World.Height(home.X, home.Z), home.Z);
            first.Add(new Subject { Sees = "cabin", At = cabin + Vector3.up * 2.5f, Near = 14f, Far = 26f });
            first.Add(new Subject { Sees = "woods", At = Thicket(), Anywhere = true });
            if (Shore(out Vector3 water)) first.Add(new Subject { Sees = "shore", At = water, Near = 5f, Far = 22f });
            var seen = new HashSet<PlaceType>();
            var places = new List<MapPlace>(World.Spots);
            Shuffle(places);
            foreach (MapPlace place in places)
            {
                if (place.Type == PlaceType.Start || place.Type == PlaceType.Cabin || place.Type == PlaceType.Cave && seen.Contains(place.Type)) continue;
                bool tall = place.Type == PlaceType.Lighthouse || place.Type == PlaceType.RadioTower;
                var one = new Subject
                {
                    Sees = place.Type.ToString().ToLowerInvariant(), At = Ground(place.X, place.Z) + Vector3.up * (tall ? 8f : 1.2f),
                    Near = tall ? 28f : place.Radius + 4f, Far = tall ? 55f : place.Radius + 18f
                };
                (seen.Add(place.Type) && (place.Type == PlaceType.Lighthouse || place.Type == PlaceType.Camp) ? first : more).Add(one);
            }
            // An animal is looked for near where one lives.
            first.Add(new Subject { Sees = "animal" });
            first.Add(new Subject { Sees = "cabin from above", At = cabin, Above = true });
            Vector3 lake = Spots.First(World, PlaceType.Lake, out MapPlace at) ? Ground(at.X, at.Z) : Thicket();
            first.Add(new Subject { Sees = "water and woods from above", At = lake, Above = true });
            first.Add(new Subject { Sees = "the land from above", At = Somewhere(), Above = true });
            first.Add(new Subject { Sees = "woods", At = Somewhere(), Anywhere = true });
            Shuffle(first);
            first.AddRange(more);
            // What the map lacks, the woods make up for.
            for (int i = 0; i < 12; i++) first.Add(new Subject { Sees = "woods", At = Somewhere(), Anywhere = true });
            return first;
        }

        private Vector3 Somewhere()
        {
            for (int i = 0; i < 100; i++)
            {
                float a = Roll(0f, 6.2832f), far = Mathf.Sqrt(Roll(0f, 1f)) * Mathf.Min(World.WalkRadius * .6f, 350f);
                float x = Mathf.Cos(a) * far, z = Mathf.Sin(a) * far;
                if (World.Height(x, z) > Water + .5f) return Ground(x, z);
            }
            return Ground(0f, 0f);
        }

        /// <summary>The thickest wood of a coarse grid.</summary>
        private static Vector3 Thicket()
        {
            Vector3 best = Ground(0f, 0f);
            float most = -1f;
            for (float x = -240f; x <= 240f; x += 24f)
                for (float z = -240f; z <= 240f; z += 24f)
                {
                    if (Spots.Free(World, x, z, 8f) || World.Height(x, z) < Water + .5f) continue;
                    float thick = World.Sample("forest", x, z) - (Mathf.Abs(x) + Mathf.Abs(z)) * .0005f;
                    if (thick <= most) continue;
                    most = thick;
                    best = Ground(x, z);
                }
            return best;
        }

        private bool Shore(out Vector3 water)
        {
            MapPlace home = CabinPlace;
            bool found = AutoRules.Shore(new Vector2(home.X, home.Z), Water, World.Height, Toil, out _, out Vector2 over);
            water = new Vector3(over.x, Water, over.y);
            return found;
        }

        private IEnumerator Photograph(Subject subject, float hour, int index)
        {
            lastOk = false;
            Play.Get<IHands>()?.Hold(null);
            Hour(hour);
            if (subject.Sees == "animal")
            {
                yield return Beside();
                if (beast == null) yield return new Trial.Failed("none is near");
                subject.At = beast.At + Vector3.up * .5f;
                subject.Sees = "animal: " + beast.Species.ToString().ToLowerInvariant();
                subject.Near = 7f;
                subject.Far = 13f;
            }
            if (!Stand(subject, out TitleView view, out Vector3 eye, out float yaw, out float pitch)) yield return new Trial.Failed("nowhere to stand");
            Vector3 feet = eye - Vector3.up * Explorer.EyeHeight;
            Walker.Put(feet, yaw, pitch, subject.Above);
            yield return Wait(.5f);
            for (float until = Now + 10f; studio.View.Waiting > 0 && Now < until;)
            {
                Walker.Put(feet, yaw, pitch, subject.Above);
                yield return null;
            }
            // An animal does not wait long.
            float settle = subject.Sees.StartsWith("animal") ? .3f : 1.5f;
            for (float until = Now + settle; Now < until;)
            {
                Walker.Put(feet, yaw, pitch, subject.Above);
                yield return null;
            }
            yield return Crew.Picture(subject.Sees, hour, subject.Above ? 0 : TitleView.Faults(World, view));
            lastOk = true;
        }

        private Wild.Beast beast;

        /// <summary>Go where animals live and see whether one is about.</summary>
        private IEnumerator Beside()
        {
            beast = null;
            var animals = Play.Get<IAnimals>() as Wild.AnimalsPart;
            if (animals == null) yield break;
            foreach (PlaceType type in new[] { PlaceType.Clearing, PlaceType.FoxDen, PlaceType.Lake })
            {
                if (!Spots.First(World, type, out MapPlace place)) continue;
                float off = type == PlaceType.Lake ? place.Radius + 8f : 25f;
                Walker.Put(Ground(place.X + off, place.Z), 270f, 0f, false);
                yield return Wait(3f);
                float best = 45f;
                IReadOnlyList<Wild.Beast> all = animals.All;
                if (all != null)
                    foreach (Wild.Beast one in all)
                    {
                        float far = Vector3.Distance(one.At, Walker.Position);
                        if (one.Gone || one.Air > 0f || one.At.y < Water - .1f || far >= best) continue;
                        best = far;
                        beast = one;
                    }
                if (beast != null) yield break;
            }
        }

        /// <summary>A place to take it from, by the title's rules: not inside anything, the least faults of those tried.</summary>
        private bool Stand(in Subject subject, out TitleView chosen, out Vector3 eye, out float yaw, out float pitch)
        {
            chosen = default;
            eye = default;
            yaw = pitch = 0f;
            int least = int.MaxValue, good = 0;
            for (int i = 0; i < 400 && good < 24; i++)
            {
                float turn = Roll(0f, 360f);
                var view = new TitleView { Low = !subject.Above, Yaw = turn };
                if (subject.Above)
                {
                    view.X = subject.At.x;
                    view.Z = subject.At.z;
                    view.Pitch = Roll(18f, 36f);
                    view.Distance = Roll(40f, 110f);
                }
                else if (subject.Anywhere)
                {
                    view.X = subject.At.x + Roll(-20f, 20f);
                    view.Z = subject.At.z + Roll(-20f, 20f);
                    view.Pitch = Roll(-5f, 2f);
                }
                else
                {
                    float far = Roll(subject.Near, subject.Far), a = turn * Mathf.Deg2Rad;
                    view.X = subject.At.x - Mathf.Sin(a) * far;
                    view.Z = subject.At.z - Mathf.Cos(a) * far;
                }
                view.Where(World, out float x, out float y, out float z);
                var from = new Vector3(x, y, z);
                float look = view.Yaw, down = view.Pitch;
                if (!subject.Above && !subject.Anywhere)
                {
                    AutoRules.LookAt(from, subject.At, out look, out down);
                    view.Pitch = down;
                }
                if (!subject.Above && World.Height(x, z) < Water + .15f) continue;
                if (!TitleView.Free(World, x, y, z) || view.Low && !TitleView.Clear(World, view)) continue;
                if (!subject.Anywhere && !Sighted(from, subject.At)) continue;
                int faults = view.Low ? TitleView.Faults(World, view) : 0;
                if (view.Low)
                {
                    // Walls of cabins and other buildings: the walker knows them.
                    Walker.Put(from - Vector3.up * Explorer.EyeHeight, look, down, false);
                    float room = subject.Anywhere ? 8f : 3f;
                    if (Walker.Ahead(room) < room) continue;
                }
                good++;
                if (faults >= least) continue;
                least = faults;
                chosen = view;
                eye = from;
                yaw = look;
                pitch = down;
                if (faults == 0) break;
            }
            return least < int.MaxValue;
        }

        /// <summary>No land between the eye and most of the way to the thing.</summary>
        private static bool Sighted(Vector3 eye, Vector3 at)
        {
            for (int i = 1; i < 16; i++)
            {
                Vector3 p = Vector3.Lerp(eye, at, i / 20f);
                if (World.Height(p.x, p.z) > p.y - .2f) return false;
            }
            return true;
        }

        // ---- the film ----

        private IEnumerator Film()
        {
            staged = true;
            Time.captureFramerate = 30;
            Report.Note("the film begins");
            yield return InFilm("a walk in the woods", 90f, Walk(10f));
            var deeds = new List<(string what, Func<IEnumerator> body)>
            {
                ("cutting wood", Cut), ("lighting a fire", Fire), ("fishing", Angle),
                ("rowing", Boat), ("driving the old 4x4", Drive), ("into the cabin", IntoCabin)
            };
            Shuffle(deeds);
            int done = 0;
            foreach ((string what, Func<IEnumerator> body) in deeds)
            {
                if (done >= 3 || Crew.Kept + 10f + EndLong > Most || Real > NoMoreDeeds) break;
                float before = Crew.Kept;
                yield return InFilm(what, 90f, body());
                if (Crew.Kept > before) done++;
            }
            for (int i = 0; i < 3 && Crew.Kept + EndLong < Shortest && Real < NoMoreDeeds; i++)
                yield return InFilm("a walk", 60f, Walk(Mathf.Clamp(Shortest - EndLong - Crew.Kept + 1f, 4f, 10f)));
            yield return InFilm("a wide view", 60f, End());
            staged = false;
            Time.captureFramerate = 0;
        }

        /// <summary>One part of the film: kept only when all of it went well.</summary>
        private IEnumerator InFilm(string what, float limit, IEnumerator body)
        {
            Debug.Log("daily: " + what);
            Bare(false);
            yield return Free();
            var trial = new Trial(body, limit);
            float until = Real + 150f;
            while (Real < until && trial.Next(Now)) yield return trial.Current;
            if (trial.Thrown != null) Debug.LogException(trial.Thrown);
            if (!trial.Ok) Crew.Note($"left out {what}: {trial.Why}");
            if (Crew.Rolling) Crew.Cut(trial.Ok);
            Crew.Paused = false;
            yield return Free();
        }

        /// <summary>Hands off the keys, out of boat and seat, nothing in the hand, no page.</summary>
        private IEnumerator Free()
        {
            yield return Calm();
            if (Play.Get<IWheel>()?.Aboard ?? false) yield return Tap(Key.E);
            if (Walker.Rowing > 0 && !Walker.Disembark()) Walker.Put(Ground(CabinPlace.X, CabinPlace.Z), 0f, 0f, false);
            Walker.Rooted = false;
            Play.Get<IHands>()?.Hold(null);
            yawSpeed = pitchSpeed = 0f;
        }

        private IEnumerator Settle(float seconds = 1f)
        {
            yield return Wait(.3f);
            for (float until = Now + 20f; studio.View.Waiting > 0 && Now < until;) yield return null;
            yield return Wait(seconds);
        }

        /// <summary>One frame of turning softly towards this, with the feet as told.</summary>
        private IEnumerator Ease(float yaw, float pitch, Vector2 stick = default, float most = 40f)
        {
            float dt = Mathf.Min(Time.deltaTime, .05f);
            float next = Mathf.SmoothDampAngle(Walker.Yaw, yaw, ref yawSpeed, .7f, most, dt);
            float up = Mathf.SmoothDamp(Walker.Pitch, pitch, ref pitchSpeed, .6f, 30f, dt);
            studio.Drive = new Controls { Look = AutoRules.Turn(Walker.Yaw, Walker.Pitch, next, up, 30f), Stick = stick };
            yield return null;
            studio.Drive = default(Controls);
        }

        /// <summary>Stand and turn towards this for so long.</summary>
        private IEnumerator Gaze(float yaw, float pitch, float seconds)
        {
            for (float until = Now + seconds; Now < until;) yield return Ease(yaw, pitch);
        }

        private IEnumerator GazeAt(Vector3 at, float seconds)
        {
            AutoRules.LookAt(Walker.Eye, at, out float yaw, out float pitch);
            yield return Gaze(yaw, pitch, seconds);
        }

        private IEnumerator Walk(float seconds)
        {
            Play.Get<IHands>()?.Hold(dayHour < 6.5f || dayHour > 19f ? "lantern" : "axe");
            Vector3 wood = Thicket();
            List<Vector3> way = null;
            for (int i = 0; i < 12 && way == null; i++)
            {
                Vector3 from = Ground(wood.x + Roll(-35f, 35f), wood.z + Roll(-35f, 35f));
                if (from.y < Water + .5f) continue;
                Walker.Put(from, 0f, 0f, false);
                yield return Wait(.3f);
                float a = Roll(0f, 6.2832f);
                Vector3 to = Ground(from.x + Mathf.Sin(a) * 36f, from.z + Mathf.Cos(a) * 36f);
                if (to.y < Water + .3f) continue;
                var path = new Pathfinder(Walker.Position, to, 3f, Probe, 3000);
                yield return Search(path);
                List<Vector3> found = path.Way();
                if (found.Count > 1 && Pathfinder.Flat(from, found[found.Count - 1]) > 22f) way = found;
            }
            if (way == null) yield return new Trial.Failed("no way through the woods");
            AutoRules.LookAt(way[0], way[Mathf.Min(way.Count - 1, 8)], out float yaw, out _);
            Walker.Put(way[0], yaw, 0f, false);
            yield return Settle();
            Crew.Roll("a walk through the woods");
            int next = 0;
            float moved = Now;
            Vector3 last = Walker.Position, began = last;
            while (Crew.Clip < seconds && next < way.Count)
            {
                Vector3 here = Walker.Position;
                if (Pathfinder.Flat(here, way[next]) < .5f)
                {
                    next++;
                    continue;
                }
                // Look a few metres on, so that the head does not follow every bend of the way.
                int ahead = next;
                while (ahead < way.Count - 1 && Pathfinder.Flat(here, way[ahead]) < 3.5f) ahead++;
                AutoRules.LookAt(here, way[next], out float toNext, out _);
                AutoRules.LookAt(here, way[ahead], out float toFar, out _);
                float aim = Mathf.LerpAngle(toNext, toFar, .5f);
                bool facing = Mathf.Abs(Mathf.DeltaAngle(Walker.Yaw, toNext)) < 50f;
                yield return Ease(aim, 4f, facing ? Vector2.up * .8f : Vector2.zero, 60f);
                if (Pathfinder.Flat(Walker.Position, last) > .3f)
                {
                    last = Walker.Position;
                    moved = Now;
                }
                else if (Now - moved > 1.2f) break;
            }
            if (Crew.Clip < seconds * .7f || Pathfinder.Flat(began, Walker.Position) < 6f) yield return new Trial.Failed("came to a stop");
        }

        private IEnumerator Cut()
        {
            Gathering gathering = Play.Get<IPlants>() as Gathering;
            Lying tree = null;
            MapPlace home = CabinPlace;
            for (int i = 0; i < 60 && tree == null; i++)
            {
                float a = i * 2.4f, far = 30f + i * 4f;
                float x = home.X + Mathf.Sin(a) * far, z = home.Z + Mathf.Cos(a) * far;
                if (World.Height(x, z) < Water + .3f) continue;
                Walker.Put(Ground(x, z), 0f, 0f, false);
                yield return Wait(.6f);
                tree = gathering?.StandingDead(Walker.Position);
            }
            if (tree == null) yield return new Trial.Failed("no dead tree");
            if (Play.Me.Bag.Count("axe") == 0) Play.Me.Bag.Add("axe");
            Play.Get<IHands>()?.Hold("axe");
            bool offered = false;
            for (int i = 0; i < 12 && !offered; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                Vector3 feet = Ground(tree.At.x + Mathf.Sin(a) * 1.9f, tree.At.z + Mathf.Cos(a) * 1.9f);
                Walker.Put(feet, i * 30f + 180f, 5f, false);
                yield return Wait(i == 0 ? 3f : .5f);
                if (Pathfinder.Flat(Walker.Position, feet) > .5f) continue;
                yield return FaceAt(tree.Point(Walker.Position));
                yield return Wait(.3f);
                offered = Says(new[] { "chop" });
            }
            if (!offered) yield return new Trial.Failed("the axe was not offered");
            yield return Settle();
            float yaw = Walker.Yaw, pitch = Walker.Pitch;
            Walker.Put(Walker.Position, yaw - 25f, pitch, false);
            yield return Wait(.2f);
            Crew.Roll("chopping wood");
            yield return Gaze(yaw, pitch, 1.8f);
            int was = tree.Used;
            yield return Tap(Key.E);
            for (float until = Now + 9f; tree.Used == was && Now < until;) yield return null;
            if (tree.Used == was) yield return new Trial.Failed("the axe did nothing");
            yield return Wait(1f);
        }

        private IEnumerator Fire()
        {
            Supply("the fire", false, new Need("wood", 3), new Need("stick", 3));
            Vector3 spot = default;
            float yaw = 0f, pitch = 0f;
            bool found = false;
            foreach (Vector3 one in FireSpots())
            {
                foreach (float down in new[] { 25f, 45f })
                    for (int turn = 0; turn < 360 && !found; turn += 30)
                    {
                        Walker.Put(one, turn, down, false);
                        yield return null;
                        yield return null;
                        if (!Says(new[] { "light" })) continue;
                        found = true;
                        spot = Walker.Position;
                        yaw = turn;
                        pitch = down;
                    }
                if (found) break;
            }
            if (!found) yield return new Trial.Failed("no fire to light");
            // The middle of all the ways it is offered is the fire itself: the first one has it at the picture's edge.
            float side = 0f, low = 0f, ways = 0f;
            for (int down = 10; down <= 60; down += 10)
                for (int turn = -60; turn <= 60; turn += 12)
                {
                    Walker.Put(spot, yaw + turn, down, false);
                    yield return null;
                    yield return null;
                    if (!Says(new[] { "light" })) continue;
                    side += turn;
                    low += down;
                    ways++;
                }
            if (ways > 0f)
            {
                yaw += side / ways;
                pitch = Mathf.Clamp(low / ways, 12f, 38f);
            }
            Walker.Put(spot, yaw - 30f, 8f, false);
            yield return Settle();
            Crew.Roll("lighting a fire");
            yield return Gaze(yaw, pitch, 2f);
            int before = Heard("lit");
            yield return Tap(Key.E);
            for (float until = Now + 6f; Heard("lit") == before && Now < until;) yield return null;
            if (Heard("lit") == before) yield return new Trial.Failed("it did not light");
            yield return Gaze(yaw, pitch - 8f, 3f);
        }

        private IEnumerator Angle()
        {
            if (Play.Me.Bag.Count("rod") == 0) Play.Me.Bag.Add("rod");
            MapPlace home = CabinPlace;
            if (!AutoRules.Shore(new Vector2(home.X, home.Z), Water, World.Height, Toil, out Vector2 shore, out Vector2 over))
                yield return new Trial.Failed("no shore");
            var water = new Vector3(over.x, Water, over.y);
            Walker.Put(Ground(shore.x, shore.y), 0f, 0f, false);
            Play.Get<IHands>()?.Hold("rod");
            yield return Settle();
            yield return FaceAt(water);
            yield return Wait(.5f);
            if (!Says(new[] { "cast" })) yield return new Trial.Failed("no cast offered");
            float yaw = Walker.Yaw, pitch = Walker.Pitch;
            int before = Heard("caught");
            Crew.Roll("fishing");
            yield return Gaze(yaw, pitch, .8f);
            yield return Tap(Key.E, .9f);
            yield return Wait(2f);
            // The wait for a bite is left out of the film.
            Crew.Paused = true;
            for (float until = Now + 60f; !Says(new[] { "lift" }) && Now < until;) yield return null;
            Crew.Paused = false;
            if (!Says(new[] { "lift" })) yield return new Trial.Failed("no bite");
            yield return Tap(Key.E);
            float played = Crew.Clip;
            for (float until = Now + 40f; Heard("caught") == before && Now < until;)
            {
                Crew.Paused = Crew.Clip - played > 4f;
                if (Says(new[] { "lift" })) yield return Tap(Key.E);
                else if (Says(new[] { "reel" }))
                {
                    yield return Tap(Key.E, .9f);
                    yield return Wait(.25f);
                }
                else yield return Wait(.15f);
            }
            Crew.Paused = false;
            if (Heard("caught") == before) yield return new Trial.Failed("it got away");
            yield return Wait(2f);
            yield return Tap(Key.E);
        }

        /// <summary>The heading with the most open water from a boat, and how far it is open.</summary>
        private static float OpenWater(in Thing boat, out float open)
        {
            float best = boat.Yaw;
            open = 0f;
            for (int i = 0; i < 24; i++)
            {
                // The nearest to the bow first, so that of equals the least turn wins.
                float yaw = boat.Yaw + (i % 2 == 0 ? 15f : -15f) * ((i + 1) / 2);
                Things.Way(yaw, out float ax, out float az);
                float far = 0f;
                while (far < 25f && Things.Floats(World, boat.X + ax * (far + 1f), boat.Z + az * (far + 1f), yaw)) far += 1f;
                if (far <= open) continue;
                open = far;
                best = yaw;
            }
            return best;
        }

        private IEnumerator Boat()
        {
            int boat = 0;
            for (int i = 0; i < World.Things.Count && boat == 0; i++)
                if (World.Things[i].Kind == ThingKind.Boat && Walker.Board(i + 1))
                    boat = i + 1;
            if (boat == 0) yield return new Trial.Failed("no boat on open water");
            yield return Settle();
            float heading = OpenWater(World.Things[boat - 1], out float open);
            if (open < 6f) yield return new Trial.Failed("no room to row");
            Thing was = World.Things[boat - 1];
            Crew.Roll("rowing");
            while (Crew.Clip < 7f && Walker.Rowing > 0)
            {
                float off = Mathf.DeltaAngle(World.Things[boat - 1].Yaw, heading);
                studio.Drive = new Controls { Stick = new Vector2(Mathf.Clamp(off / 40f, -1f, 1f), 1f) };
                yield return null;
            }
            studio.Drive = default(Controls);
            Thing now = World.Things[boat - 1];
            if (new Vector2(now.X - was.X, now.Z - was.Z).magnitude < 3f) yield return new Trial.Failed("the boat hardly moved");
        }

        private IEnumerator Drive()
        {
            if (!(Play.Get<IWheel>() is CarPart)) yield return new Trial.Failed("no car part");
            // Mended for the film: the finding of its parts is a story of its own.
            Play.State.Numbers["car.mended"] = CarRepair.Steps;
            for (float until = Now + 30f; !Play.State.Numbers.ContainsKey("car.x") && Now < until;) yield return null;
            if (!Play.State.Numbers.ContainsKey("car.x")) yield return new Trial.Failed("no car on this map");
            var car = new Vector2((float)Play.State.Number("car.x"), (float)Play.State.Number("car.z"));
            bool offered = false;
            for (int i = 0; i < 8 && !offered; i++)
            {
                float a = i * 45f * Mathf.Deg2Rad;
                Vector3 feet = Ground(car.x + Mathf.Sin(a) * 2.6f, car.y + Mathf.Cos(a) * 2.6f);
                Walker.Put(feet, i * 45f + 180f, 10f, false);
                yield return Wait(.5f);
                yield return FaceAt(new Vector3(car.x, feet.y + 1f, car.y));
                yield return Wait(.2f);
                offered = Says(new[] { "drive" });
            }
            if (!offered) yield return new Trial.Failed("the wheel was not offered");
            yield return Settle();
            Crew.Roll("driving the old 4x4");
            yield return Wait(.8f);
            yield return Tap(Key.E);
            if (!Play.Get<IWheel>().Aboard) yield return new Trial.Failed("did not get in");
            yield return Gaze((float)Play.State.Number("car.yaw"), 6f, 1f);
            var land = new CarLand(Play);
            var began = new Vector2((float)Play.State.Number("car.x"), (float)Play.State.Number("car.z"));
            var keep = new CarState { X = began.x, Z = began.y, Yaw = (float)Play.State.Number("car.yaw") };
            float steer = 0f, think = 0f;
            while (Crew.Clip < 9f)
            {
                if (Now >= think)
                {
                    think = Now + .5f;
                    // Where the car is comes back from the state once a second.
                    keep.X = (float)Play.State.Number("car.x");
                    keep.Z = (float)Play.State.Number("car.z");
                    keep.Yaw = (float)Play.State.Number("car.yaw");
                    steer = Steering(land, keep);
                }
                InputSystem.QueueStateEvent(keys, steer < 0f ? new KeyboardState(Key.W, Key.A)
                    : steer > 0f ? new KeyboardState(Key.W, Key.D) : new KeyboardState(Key.W));
                yield return null;
            }
            InputSystem.QueueStateEvent(keys, new KeyboardState());
            yield return Wait(1.2f);
            var end = new Vector2((float)Play.State.Number("car.x"), (float)Play.State.Number("car.z"));
            if (Vector2.Distance(began, end) < 8f) yield return new Trial.Failed("it did not get far");
        }

        /// <summary>Which way of the wheel gets furthest in the next seconds.</summary>
        private static float Steering(CarLand land, CarState from)
        {
            float best = 0f, most = -1f;
            foreach (float steer in new[] { 0f, -1f, 1f })
            {
                CarState car = from;
                for (int i = 0; i < 90; i++) car = CarRules.Step(land, car, 1f, i < 20 ? steer : 0f, 1f / 30f);
                float gone = new Vector2(car.X - from.X, car.Z - from.Z).magnitude + (steer == 0f ? 1f : 0f);
                if (gone <= most) continue;
                most = gone;
                best = steer;
            }
            return best;
        }

        private IEnumerator IntoCabin()
        {
            if (Play.Get<ICabin>() == null) yield return new Trial.Failed("no cabin");
            Vector3 door = Home(4.6f, .56f, 1.97f), knob = Home(3.9f, 1.6f, 1.97f);
            Walker.Put(door, 0f, 0f, false);
            yield return Wait(.5f);
            yield return FaceAt(knob);
            yield return Wait(.3f);
            // Shut it first, so that it is seen to open.
            if (Says(new[] { "close the door" }))
            {
                yield return Tap(Key.E);
                yield return Wait(1.5f);
            }
            if (!Says(new[] { "open the door" })) yield return new Trial.Failed("the door was not offered");
            yield return Settle();
            float yaw = Walker.Yaw, pitch = Walker.Pitch;
            Walker.Put(Walker.Position, yaw - 20f, pitch, false);
            Crew.Roll("into the cabin");
            yield return Gaze(yaw, pitch, 1.5f);
            yield return Tap(Key.E);
            yield return Wait(1.3f);
            foreach (Vector3 goal in new[] { Home(2.6f, .6f, 1.97f), Home(.2f, .6f, 1.2f) })
                for (float until = Now + 5f; Pathfinder.Flat(Walker.Position, goal) > .5f && Now < until;)
                {
                    AutoRules.LookAt(Walker.Position, goal, out float to, out _);
                    bool facing = Mathf.Abs(Mathf.DeltaAngle(Walker.Yaw, to)) < 35f;
                    yield return Ease(to, 6f, facing ? Vector2.up * .6f : Vector2.zero, 70f);
                }
            if (!Play.Get<ICabin>().Inside) yield return new Trial.Failed("did not get in");
            yield return Gaze(Walker.Yaw - 50f, 6f, 2f);
        }

        /// <summary>Over the cabin and its land, rising slowly.</summary>
        private IEnumerator End()
        {
            MapPlace home = CabinPlace;
            var at = new Vector3(home.X, World.Height(home.X, home.Z) + 2f, home.Z);
            Vector3 from = default;
            float side = 0f;
            bool found = false;
            for (int i = 0; i < 200 && !found; i++)
            {
                side = Roll(0f, 6.2832f);
                float far = Roll(35f, 60f);
                from = new Vector3(at.x + Mathf.Sin(side) * far, 0f, at.z + Mathf.Cos(side) * far);
                from.y = Mathf.Max(World.Height(from.x, from.z), Water) + Roll(10f, 16f);
                found = TitleView.Free(World, from.x, from.y, from.z) && Sighted(from, at);
            }
            if (!found) from = at + new Vector3(0f, 45f, -55f);
            Vector3 away = from - at;
            Vector3 Eye(float t) => at + Quaternion.Euler(0f, 18f * t, 0f) * away * (1f + .7f * t) + Vector3.up * (10f * t);
            void Aim(float t)
            {
                Vector3 eye = Eye(t);
                AutoRules.LookAt(eye, at, out float yaw, out float pitch);
                Walker.Put(eye - Vector3.up * Explorer.EyeHeight, yaw, pitch, true);
            }
            Bare(true);
            Aim(0f);
            yield return Settle(2f);
            Crew.Roll("a wide view");
            while (Crew.Clip < EndLong)
            {
                Aim(Mathf.SmoothStep(0f, 1f, Crew.Clip / EndLong));
                yield return null;
            }
        }

        private float Roll(float from, float to) => from + (to - from) * (float)dice.NextDouble();

        private void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = dice.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }
    }
}
