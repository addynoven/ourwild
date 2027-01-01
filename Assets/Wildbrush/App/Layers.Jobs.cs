#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.App
{
    // -layers folder -jobs file.json (tools/maker.sh): many scenes in one start of the game, one after another.
    // Each job leaves its entry in layers.json under its id, so that a stopped run shows what is still to make.
    internal sealed partial class Layers
    {
        /// <summary>Real seconds to reach the moment of one job.</summary>
        private const float LongestJob = 420f;

        [Serializable]
        private sealed class Job
        {
            /// <summary>Names the folder and the entry. <c>stage</c> is one of <see cref="SceneStage"/>'s, or
            /// <c>ad</c> for a scene of the ad named by <c>arg</c>, which has its game to itself.</summary>
            public string id, stage, arg, land, season, weather;
            public float hour, moment;
            public int seed;
        }

        [Serializable]
        private sealed class JobList
        {
            public List<Job> jobs = new List<Job>();
        }

        private Job job;
        private SceneStage stage;
        private LayerDepth distances;

        private LayerDepth Depth() => distances ?? (distances = LayerDepth.Attach(view));

        /// <summary>Of the subject drawn by itself, at least this share must be seen with all the rest there.</summary>
        private const float Enough = .6f;

        private IEnumerator Jobs(string file)
        {
            List<Job> jobs = null;
            try { jobs = JsonUtility.FromJson<JobList>(File.ReadAllText(file)).jobs; }
            catch (Exception e) { Debug.LogException(e); }
            foreach (Job one in jobs ?? new List<Job>())
            {
                job = one;
                place = new Place { place = one.id, seed = one.seed, moment = one.moment };
                over = capturing = false;
                framed = null;
                began = Time.realtimeSinceStartup;
                // Written at once, so that a run that dies leaves a reason.
                place.why = "the run did not finish";
                Save();
                place.why = "";
                work = Path.Combine(folder, "work", one.id);
                Directory.CreateDirectory(work);
                own = new Spec { Moment = one.moment, Holds = .8f, Tower = one.arg == AdRules.Lanterns, Weather = one.stage == "ad" ? null : one.weather };
                if (one.stage != "ad") own.Hour = one.hour;

                Coroutine running = null;
                if (one.stage != "ad") running = StartCoroutine(Staged(one));
                else
                    try { Scene(own, one.seed, one.arg); }
                    catch (Exception e)
                    {
                        Debug.LogException(e);
                        Fail(e.Message);
                    }
                while (!over) yield return null;
                if (running != null) StopCoroutine(running);

                stage?.Dispose();
                stage = null;
                framed = null;
                Time.timeScale = 1f;
                Time.captureFramerate = 0;
                WeatherPart.Forced = null;
                studio.EndAdventure();
                yield return null;
                yield return Resources.UnloadUnusedAssets();
            }
            Application.Quit();
        }

        /// <summary>Maps tried for a job before it fails: not every map has a stone circle or a radio tower.</summary>
        private const int Maps = 4;

        private IEnumerator Staged(Job one)
        {
            int seed = one.seed;
            for (int map = 1; ; map++)
            {
                AdventurePlay play = null;
                try
                {
                    seed = SceneStage.SeedFor(seed, one.land);
                    place.seed = seed;
                    WorldData world = AdventureMaker.Whole(seed);
                    if (Enum.TryParse(one.season, true, out Season season)) world.Season = season;
                    world.Hour = one.hour;
                    world.Stopped = true;
                    WeatherPart.Forced = one.weather == "clear" ? null : one.weather;
                    studio.Quiet = true;
                    studio.Drive = default(Controls);
                    play = AdventurePlay.New(studio, kit, world, AdventureMaker.Code(seed), 1, Path.Combine(work, "adventure.wild"));
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Fail(e.Message);
                    yield break;
                }
                for (float until = Time.unscaledTime + 60f; (studio.Walker == null || studio.Moving || studio.Settling) && Time.unscaledTime < until;) yield return null;
                if (studio.Walker == null)
                {
                    Fail("the adventure did not begin");
                    yield break;
                }
                stage = new SceneStage(play, seed);
                bool set = false;
                try
                {
                    stage.Set(one.stage, one.arg).MoveNext();
                    set = true;
                }
                // "No such thing on this map": another map may have it. Any other fault ends the job.
                catch (InvalidOperationException e) when (map < Maps)
                {
                    Debug.Log($"maker: {one.id}: {e.Message}, another map is tried");
                }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    Fail(e.Message);
                    yield break;
                }
                if (set)
                {
                    // Land, lamps and levels of detail come up round the new spot.
                    yield return Seconds(8f);
                    while (studio.View.Waiting > 0) yield return null;
                    if (!stage.Solo) break;
                    yield return CountSeen();
                    if (over || place.seen >= Enough) break;
                    if (map >= Maps) break; // Taken as it is: the sorting says why it fails.
                    Debug.Log($"maker: {one.id}: only {place.seen:P0} of the subject is seen, another place is tried");
                }
                stage.Dispose();
                stage = null;
                studio.EndAdventure();
                seed++;
                yield return null;
            }
            yield return Dump(one.id);
            yield return Walk(one.id);
            yield return Take(own);
        }

        /// <summary>
        /// <c>-pcdump &lt;folder&gt;</c>: one frame of the staged scene before the PC look, with its distances and
        /// sun, as the player's camera sees it.
        /// </summary>
        private IEnumerator Dump(string id)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-pcdump");
            if (at < 0 || at + 1 >= args.Length) yield break;
            PcDump.Wanted = System.IO.Path.Combine(args[at + 1], id);
            for (int i = 0; i < 6; i++) yield return null;
        }

        /// <summary><c>-pcwalk &lt;folder&gt;</c>: ten seconds of turning and walking, a frame every half second.</summary>
        private IEnumerator Walk(string id)
        {
            string[] args = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(args, "-pcwalk");
            if (at < 0 || at + 1 >= args.Length) yield break;
            string folder = Path.Combine(args[at + 1], id);
            Directory.CreateDirectory(folder);
            float next = 0f;
            int shot = 0;
            for (float t = 0f; t < 10f; t += Time.deltaTime)
            {
                stage.Stroll(t);
                if (t >= next)
                {
                    next += .5f;
                    ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{shot++:00}.png"));
                }
                yield return null;
            }
        }

        /// <summary>
        /// The subject drawn by itself against the whole picture: where the whole one is nearer, something hides it.
        /// </summary>
        private IEnumerator CountSeen()
        {
            const int w = 960, h = 540;
            LayerDepth depth = Depth();
            int mask = view.cullingMask;
            var target = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var metres = new Texture2D(w, h, TextureFormat.RFloat, false, true);
            view.targetTexture = target;
            depth.Size(w, h);
            float[] all = null, alone = null;
            for (int pass = 0; pass < 2; pass++)
            {
                view.cullingMask = pass == 0 ? mask : 1 << SceneStage.Alone;
                for (int i = 0; i < 4; i++) yield return null;
                yield return new WaitForEndOfFrame();
                RenderTexture.active = depth.Target;
                metres.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                metres.Apply();
                RenderTexture.active = null;
                float[] got = metres.GetRawTextureData<float>().ToArray();
                if (pass == 0) all = got;
                else alone = got;
            }
            view.cullingMask = mask;
            view.targetTexture = null;
            depth.Size(0, 0);
            target.Release();
            Destroy(target);
            Destroy(metres);
            int own_ = 0, seen = 0;
            for (int i = 0; i < alone.Length; i++)
            {
                if (alone[i] >= LayerRules.Sky * .5f) continue;
                own_++;
                if (all[i] >= alone[i] - Mathf.Max(.06f, alone[i] * .01f)) seen++;
            }
            place.seen = own_ == 0 ? 0f : seen / (float)own_;
        }

        /// <summary>The main thing of the scene, if it has one.</summary>
        private Vector3? Main()
        {
            if (stage != null && stage.SubjectSize > 0f) return stage.Subject;
            var feet = new List<Vector3>();
            friends?.Stood(feet);
            if (feet.Count == 0) return null;
            Vector3 middle = default;
            foreach (Vector3 at in feet) middle += at;
            return middle / feet.Count + Vector3.up;
        }

        /// <summary>
        /// The look turned so that the main thing stands off the middle and the other side is quiet, for words.
        /// </summary>
        private Quaternion Aside(float fov)
        {
            if (!(Main() is Vector3 main)) return look;
            Vector3 to = Quaternion.Inverse(look) * (main - eye);
            float at = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            float wanted = Mathf.Atan(Mathf.Tan(fov * Mathf.Deg2Rad / 2f) * 16f / 9f * .34f) * Mathf.Rad2Deg;
            float side = Mathf.Abs(at) > 2f ? Mathf.Sign(at) : job.seed % 2 == 0 ? 1f : -1f;
            place.quiet = side > 0f ? "left" : "right";
            // Already farther out than asked: left as it is.
            if (Mathf.Abs(at) >= wanted && at * side > 0f) return look;
            return Quaternion.AngleAxis(at - side * wanted, Vector3.up) * look;
        }

        /// <summary>
        /// How much of the picture shows its subject, and how much stands right before the eye that does not go
        /// with it. The flat ground at one's feet stands before nothing.
        /// </summary>
        private void Seen(View shape, Ground ground, in Sight sight, float[] distance)
        {
            var feet = new List<Vector3>();
            if (job != null && job.stage == "ad") friends?.Stood(feet);
            Func<Vector3, bool> belongs = stage?.Belongs, mine = stage?.Own;
            if (feet.Count > 0)
                mine = belongs = point =>
                {
                    foreach (Vector3 at in feet)
                        if ((point - at - Vector3.up * .9f).sqrMagnitude < 1f && point.y > at.y + .15f) return true;
                    return false;
                };
            int on = 0, near = 0, all = 0;
            for (int i = 0; i < distance.Length; i += 3)
            {
                // Only the part asked for, not the margin round it.
                int x = i % shape.width - shape.innerX, y = i / shape.width - shape.innerY;
                if (x < 0 || y < 0 || x >= shape.innerWidth || y >= shape.innerHeight) continue;
                all++;
                if (distance[i] >= LayerRules.Sky * .5f) continue;
                Vector3 point = sight.At(i, distance[i]);
                if (belongs != null && belongs(point)) on++;
                if (distance[i] < LayerRules.Near && !(mine != null && mine(point)) && ground.Over(point) > .15f) near++;
            }
            shape.near = all == 0 ? 0f : near / (float)all;
            shape.subject = belongs == null ? -1f : all == 0 ? 0f : on / (float)all;
        }
    }
}
#endif
