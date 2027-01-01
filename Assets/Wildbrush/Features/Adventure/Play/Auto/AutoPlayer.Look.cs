using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Core;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>The fixed pictures of <c>-look</c> and the way across of <c>-walk</c>.</summary>
    internal sealed partial class AutoPlayer
    {
        private void Hour(float hour)
        {
            World.Hour = hour;
            World.Stopped = true;
        }

        /// <summary>Stand here, wait for the land, note the frames, take the picture.</summary>
        private IEnumerator Shot(string name, Vector3 feet, float yaw, float pitch, float settle = .8f)
        {
            if (Now > end - 5f)
            {
                Report.Note("no time left for the picture " + name);
                yield break;
            }
            Walker.Put(feet, yaw, pitch, false);
            yield return Wait(settle);
            for (float until = Now + 8f; studio.View.Waiting > 0 && Now < until;) yield return null;
            if (studio.View.Waiting > 0) Report.Note($"{name}: land still missing after 8 s");
            for (int i = 0; i < 20; i++)
            {
                yield return null;
                Report.Frame(name, Time.unscaledDeltaTime * 1000f);
            }
            yield return Picture(name);
        }

        /// <summary>From this far before a place, turned a little aside, looking at it.</summary>
        private IEnumerator Before(string name, MapPlace place, float far, float aside, float pitch)
        {
            float a = (place.Yaw + aside) * Mathf.Deg2Rad;
            float x = place.X + Mathf.Sin(a) * far, z = place.Z + Mathf.Cos(a) * far;
            Vector3 at = OpenStand(x, z, Mathf.Atan2(place.X - x, place.Z - z) * Mathf.Rad2Deg, Mathf.Min(9f, far * .7f), new Vector2(place.X, place.Z));
            yield return Shot(name, at, Mathf.Atan2(place.X - at.x, place.Z - at.z) * Mathf.Rad2Deg, pitch);
        }

        /// <summary>Land, cliffs, rocks, boulders, what stands at the places, and buildings.</summary>
        private Hard Rocks()
        {
            const float Room = .25f;
            var walls = new CliffWalls(World);
            var stones = new Boulders(World);
            var scenes = Standpoint.Scenes(World);
            return (x, y, z) =>
                Standpoint.InLand(World, walls, x, y, z, Room) || stones.Covers(x, z, Room) || Standpoint.InScene(World, scenes, x, y, z, Room);
        }

        /// <summary>
        /// The dry stand nearest to this spot that has no trunk within a step and none in the way for so many
        /// metres, and no rock or wall at the eye or right before it: a picture from inside a pine or a boulder
        /// shows nothing. <paramref name="at"/> is what the picture will look at, when that is one point.
        /// </summary>
        private Vector3 OpenStand(float x, float z, float yaw, float open, Vector2? at = null)
        {
            const float Reach = 20f;
            const int Spots = 800;
            Hard rocks = Rocks();
            var trees = new List<Plant>();
            float around = Reach + open + 1f, a = yaw * Mathf.Deg2Rad, sin = Mathf.Sin(a), cos = Mathf.Cos(a);
            Scatter.Trees(World, x - around, z - around, around * 2f, trees);
            for (int i = 0; i < Spots; i++)
            {
                // Sunflower steps: every spot around once, the near ones first.
                float r = Reach * Mathf.Sqrt(i / (float)Spots), turn = i * 2.39996f;
                float px = x + Mathf.Cos(turn) * r, pz = z + Mathf.Sin(turn) * r;
                if (World.Height(px, pz) < Water + .15f) continue;
                // Far out, trees beyond those looked up cannot be told.
                if (r > 7f) Scatter.Trees(World, px - open - 1f, pz - open - 1f, open * 2f + 2f, trees = new List<Plant>());
                float look = yaw;
                if (at.HasValue)
                {
                    look = Mathf.Atan2(at.Value.x - px, at.Value.y - pz) * Mathf.Rad2Deg;
                    a = look * Mathf.Deg2Rad;
                    sin = Mathf.Sin(a);
                    cos = Mathf.Cos(a);
                }
                bool free = true;
                foreach (Plant tree in trees)
                {
                    float dx = tree.X - px, dz = tree.Z - pz, ahead = dx * sin + dz * cos, aside = Mathf.Abs(dx * cos - dz * sin);
                    if (dx * dx + dz * dz > 3.2f && (ahead < 0f || ahead > open || aside > .9f + ahead * .12f)) continue;
                    free = false;
                    break;
                }
                if (!free || !Standpoint.Clear(px, World.Height(px, pz) + Explorer.EyeHeight, pz, look, rocks)) continue;
                // Walls of cabins and other buildings: the walker knows them.
                Walker.Put(Ground(px, pz), look, 0f, false);
                if (Walker.Ahead(Standpoint.Ahead) >= Standpoint.Ahead) return Ground(px, pz);
            }
            Report.Note($"no open stand near {x:F0} {z:F0}");
            return Ground(x, z);
        }

        /// <summary>One group of pictures; what fails in it is noted and the next one is taken.</summary>
        private IEnumerator Group(string name, IEnumerator body)
        {
            var trial = new Trial(body, Mathf.Max(1f, end - Now - 10f));
            while (trial.Next(Now)) yield return trial.Current;
            if (trial.Thrown != null) Debug.LogException(trial.Thrown);
            Report.Steps.Add(new AutoReport.Step { Name = name, Ok = trial.Ok, Note = trial.Why, Seconds = trial.Seconds });
            yield return Calm();
            AutoRun.Save(false);
        }

        private IEnumerator Look()
        {
            yield return Group("first sight", FirstSight());
            yield return Group("forest", Forest());
            yield return Group("lake", LakeHours());
            yield return Group("cabin outside", Outside());
            yield return Group("rooms", RoomSteps());
            yield return Group("caves", Caves());
            yield return Group("animals", Beasts());
            yield return Group("places", Places());
            yield return Group("hands", HandTools());
            yield return Group("pages", EveryPage());
        }

        private IEnumerator FirstSight()
        {
            Hour(DayClock.Start);
            yield return Shot("first-sight", Walker.Position, Walker.Yaw, Walker.Pitch, 2f);
        }

        private IEnumerator Forest()
        {
            // The thickest wood of a coarse grid, the nearest to the middle of equals.
            var best = Vector2.zero;
            float most = -1f;
            for (float x = -400f; x <= 400f; x += 16f)
                for (float z = -400f; z <= 400f; z += 16f)
                {
                    if (Spots.Free(World, x, z, 8f) || World.Height(x, z) < Water + .5f) continue;
                    float thick = 0f;
                    for (int i = 0; i < 5; i++) thick += World.Sample("forest", x + (i == 1 ? 8f : i == 2 ? -8f : 0f), z + (i == 3 ? 8f : i == 4 ? -8f : 0f));
                    thick -= (Mathf.Abs(x) + Mathf.Abs(z)) * .01f;
                    if (thick <= most) continue;
                    most = thick;
                    best = new Vector2(x, z);
                }
            // The walker knows the trunks round it from the next frame on.
            Walker.Put(Ground(best.x, best.y), 0f, 0f, false);
            yield return Wait(.3f);
            Hour(16f);
            yield return Shot("forest-deep", Clear(Ground(best.x, best.y), out float yaw), yaw, 0f, 2f);
            Hour(7f);
            yield return Shot("forest-morning", Clear(Ground(best.x + 14f, best.y + 9f), out yaw), yaw, 0f, 1f);
        }

        /// <summary>Near a spot, where one stands free and looks furthest: not at a trunk before the nose.</summary>
        private Vector3 Clear(Vector3 near, out float yaw)
        {
            Vector3 at = near;
            float most = -1f;
            yaw = 30f;
            for (int i = 0; i < 9; i++)
            {
                float a = i * 2.4f, far = i * .55f;
                Vector3 feet = Ground(near.x + Mathf.Sin(a) * far, near.z + Mathf.Cos(a) * far);
                for (int k = 0; k < 12; k++)
                {
                    Walker.Put(feet, k * 30f, 0f, false);
                    float free = Walker.Ahead(14f);
                    if (free <= most) continue;
                    most = free;
                    at = feet;
                    yaw = k * 30f;
                }
            }
            return at;
        }

        private IEnumerator LakeHours()
        {
            if (!Spots.First(World, PlaceType.Lake, out MapPlace lake)) yield return new Trial.Failed("no lake");
            MapPlace home = CabinPlace;
            // From the shore a quarter round the lake: over the water, the cabin to one side, not from under its deck.
            var towards = (Vector2)(Quaternion.Euler(0f, 0f, 62f) * new Vector2(home.X - lake.X, home.Z - lake.Z).normalized);
            float r = 0f;
            while (r < lake.Radius * 2f && World.Height(lake.X + towards.x * r, lake.Z + towards.y * r) < Water + .1f) r += .5f;
            float x = lake.X + towards.x * (r + 3f), z = lake.Z + towards.y * (r + 3f);
            foreach (float hour in new[] { 6.4f, 12f, 18.6f, 23.5f })
            {
                Hour(hour);
                yield return Shot($"lake-{(int)hour:00}h", Ground(x, z), Mathf.Atan2(-towards.x, -towards.y) * Mathf.Rad2Deg - 18f, 1f);
            }
        }

        private IEnumerator Outside()
        {
            Hour(18.6f);
            yield return Before("cabin-outside-evening", CabinPlace, 19f, 28f, -2f);
            Hour(23.5f);
            yield return Before("cabin-outside-night", CabinPlace, 19f, 28f, -2f);
        }

        private static readonly string[] RoomNames = { "kitchen", "workshop", "greenhouse", "reading", "bedroom", "pier" };

        /// <summary>Where to look from in each room, plans' metres and yaw.</summary>
        private static readonly (string room, Vector3 at, float yaw)[] Views =
        {
            ("main", new Vector3(2.8f, .6f, 2.2f), 235f), ("kitchen", new Vector3(-1.4f, .6f, -3.5f), 190f), ("workshop", new Vector3(1.6f, .6f, -4f), 125f),
            ("greenhouse", new Vector3(-4.6f, .6f, -5f), 270f), ("reading", new Vector3(-4.5f, .6f, -.1f), 265f), ("bedroom", new Vector3(0f, 2.9f, -3.5f), 180f),
            ("pier", new Vector3(.1f, .56f, 6.4f), 0f)
        };

        private IEnumerator RoomSteps()
        {
            Hour(18f);
            for (int step = 1; step <= 3; step++)
            {
                var added = new List<string>();
                foreach (string room in RoomNames)
                    if (Play.State.Built.Add($"{room}_{step}"))
                        added.Add($"{room}_{step}");
                foreach (string card in added) Play.Tell("built", card);
                yield return Wait(4f);
                foreach ((string room, Vector3 at, float yaw) in Views)
                {
                    if (room == "main" && step > 1) continue;
                    yield return Shot(room == "main" ? "room-main" : $"room-{room}-step{step}", Home(at.x, at.y, at.z), HomeYaw + yaw, 12f);
                }
                yield return Before($"cabin-outside-step{step}", CabinPlace, 20f, 140f, -4f);
            }
        }

        private IEnumerator Caves()
        {
            var seen = new HashSet<int>();
            foreach (MapPlace cave in new List<MapPlace>(Spots.Of(World, PlaceType.Cave)))
            {
                if (!seen.Add(cave.Look)) continue;
                PlanBuilding frame = CaveFrame(cave, out Plan plan);
                string name = CaveNames[Mathf.Clamp(cave.Look, 0, 2)].ToLowerInvariant();
                Hour(14f);
                yield return Before(name + "-mouth", cave, 10f, 15f, 2f);
                CavePlan inside = CavePlan.Of(plan);
                if (inside == null)
                {
                    Report.Note(name + ": no plan to stand by, no pictures inside");
                    continue;
                }
                // From a few steps in, out to the wood.
                float floor = inside.FloorNear(0f, -6.5f, 3f);
                if (!float.IsNaN(floor))
                {
                    var stand = new Vector3(0f, floor, -6.5f);
                    AutoRules.LookAt(stand + Vector3.up * Explorer.EyeHeight, new Vector3(0f, 1.3f, 0f), out float outYaw, out float outPitch);
                    yield return Shot(name + "-looking-out", frame.Out(stand), cave.Yaw + outYaw, outPitch, 2f);
                }
                // Where one sees most of it, first with bare eyes and then with the lantern.
                if (!AutoRules.Outlook(inside, 11f, 99f, out Vector3 feet, out Vector3 end))
                {
                    Report.Note(name + ": nowhere to stand inside");
                    continue;
                }
                AutoRules.LookAt(feet + Vector3.up * Explorer.EyeHeight, end, out float yaw, out float pitch);
                yield return Shot(name + "-inside", frame.Out(feet), cave.Yaw + yaw, pitch, 2.5f);
                IHands hands = Play.Get<IHands>();
                if (hands == null) continue;
                if (Play.Me.Bag.Count("lantern") == 0) Play.Me.Bag.Add("lantern");
                hands.Hold("lantern");
                yield return Shot(name + "-lantern", frame.Out(feet), cave.Yaw + yaw, pitch, 2.5f);
                hands.Hold(null);
            }
            if (seen.Count == 0) yield return new Trial.Failed("no cave");
        }

        /// <summary>A flat open spot for things to be looked at.</summary>
        private static Vector3 Stage()
        {
            if (!Spots.First(World, PlaceType.Clearing, out MapPlace at)) Spots.First(World, PlaceType.Start, out at);
            return Ground(at.X, at.Z);
        }

        private IEnumerator Beasts()
        {
            Hour(15f);
            Vector3 from = Stage();
            from = OpenStand(from.x, from.z, 0f, 9f);
            foreach (string name in new[] { "Fox", "Rabbit", "Bear", "Deer", "Stag", "Duck", "Owl", "Songbird" })
            {
                Model model = Models.Get(name);
                GameObject shown = Models.Spawn(model, Play.Root);
                // A bear from six metres, a songbird from one and a half.
                float far = Mathf.Clamp(model.Bounds.size.magnitude * 2.2f, 1.6f, 6f);
                Vector3 at = Ground(from.x, from.z + far);
                shown.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, 125f, 0f));
                using (var pose = new ActionMixer(shown, model.Actions))
                {
                    int idle = pose.Find("Idle", "Stand", "Perch", "Sit");
                    pose.Set((idle, 1f));
                    AutoRules.LookAt(from + Vector3.up * Explorer.EyeHeight, at + Vector3.up * model.Bounds.size.y * .5f, out _, out float down);
                    yield return Shot("animal-" + name.ToLowerInvariant(), from, 0f, down);
                }
                Destroy(shown);
            }
            Report.Note("animals are the models set before the camera, not the ones the animals part moves");
        }

        private IEnumerator Places()
        {
            Hour(16.5f);
            var seen = new HashSet<PlaceType>();
            foreach (MapPlace place in new List<MapPlace>(World.Spots))
            {
                if (place.Type == PlaceType.Start || place.Type == PlaceType.Cabin || !seen.Add(place.Type)) continue;
                float far = place.Type == PlaceType.Lake ? place.Radius + 4f : place.Type == PlaceType.RadioTower || place.Type == PlaceType.Lighthouse ? 42f
                    : Mathf.Clamp(place.Radius + 3f, 7f, 20f);
                yield return Before("place-" + place.Type.ToString().ToLowerInvariant(), place, far, 24f, place.Type == PlaceType.RadioTower ? -14f : 2f);
            }
        }

        private IEnumerator HandTools()
        {
            Hour(17f);
            Vector3 from = Stage();
            from = OpenStand(from.x, from.z, 0f, 9f);
            Walker.Put(from, 0f, 8f, false);
            foreach (string tool in new[] { "axe", "rod", "lantern", "mug", "basket", "pick", "map", "compass" })
            {
                if (Play.Me.Bag.Count(tool) == 0) Play.Me.Bag.Add(tool);
                IHands hands = Play.Get<IHands>();
                if (hands == null) yield return new Trial.Failed("no hands");
                hands.Hold(tool);
                yield return Wait(1.2f);
                if (hands.Held != tool) Report.Note($"the hands did not take the {tool}");
                yield return Shot("hands-" + tool, from, 0f, 8f, .3f);
            }
            Play.Get<IHands>()?.Hold(null);
        }

        private IEnumerator EveryPage()
        {
            var wrong = new List<string>();
            foreach (string name in new List<string>(Pages.All.Keys))
            {
                object about = name == "craft" ? (object)Station.Campfire : name == "letter" ? Blueprints.All[0].Id : null;
                if (!Play.Open(name, about)) continue;
                yield return Wait(1f);
                if (!studio.PageOpen)
                {
                    wrong.Add(name + " did not open");
                    continue;
                }
                yield return Picture("page-" + name);
                yield return Tap(Key.Escape);
                if (studio.PageOpen) wrong.Add(name + " did not close");
            }
            if (wrong.Count > 0) yield return new Trial.Failed(string.Join(", ", wrong));
        }

        // ---- -walk ----

        private IEnumerator Cross()
        {
            const float Speed = 8f, Seconds = 240f;
            Hour(15f);
            float r = World.WalkRadius * .7f;
            var way = new List<Vector2> { new Vector2(-r, -r * .7f), new Vector2(r, r * .7f), new Vector2(r, -r * .7f), new Vector2(-r, r * .7f) };
            Vector2 at = AutoRules.Along(way, 0f, out float yaw);
            Walker.Put(Ground(at.x, at.y), yaw, 0f, false);
            yield return Wait(3f);
            Report.MemoryFirst = UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong();
            Report.ManagedFirst = GC.GetTotalMemory(false);
            float began = Now, mapEnd = end - 15f, last = Now, shot = 0f;
            int slow = 0, missing = 0;
            while (Now - began < Seconds && Now < mapEnd)
            {
                at = AutoRules.Along(way, (Now - began) * Speed, out yaw);
                Walker.Put(Ground(at.x, at.y), yaw, 0f, false);
                yield return null;
                float ms = (Now - last) * 1000f;
                last = Now;
                // The frame a picture was taken in is not the game's.
                if (skip > 0) continue;
                Report.Frame("walk, all", ms);
                Report.Frame(Place(Walker.Position), ms);
                missing = Mathf.Max(missing, studio.View.Waiting);
                if (ms > AutoReport.Slow && ++slow <= 60) Report.Note($"{ms:F0} ms at {at.x:F0} {at.y:F0} ({Place(Walker.Position)}), {(Now - began):F0} s in{(Wildbrush.Studio.Cost.On ? ": " + Wildbrush.Studio.Cost.Dear() : "")}");
                if (Now - began >= shot)
                {
                    shot += 30f;
                    yield return Picture($"walk-{(int)(Now - began):000}s");
                    last = Now;
                }
            }
            Report.Steps.Add(new AutoReport.Step
            {
                Name = "walk across", Ok = Now - began >= Seconds - 1f, Seconds = Now - began,
                Note = $"{(Now - began) * Speed:F0} m, {slow} frames over {AutoReport.Slow:F0} ms, most pieces of land waiting {missing}"
            });
        }
    }
}
