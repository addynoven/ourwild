#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;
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
                own = new Spec { Moment = one.moment, Holds = .8f, Weather = one.stage == "ad" ? null : one.weather };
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

        private IEnumerator Staged(Job one)
        {
            AdventurePlay play = null;
            int seed = one.seed;
            try
            {
                seed = SceneStage.SeedFor(one.seed, one.land);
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
            try { stage.Set(one.stage, one.arg).MoveNext(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                Fail(e.Message);
                yield break;
            }
            // Land, lamps and levels of detail come up round the new spot.
            yield return Seconds(8f);
            while (studio.View.Waiting > 0) yield return null;
            yield return Take(own);
        }

        /// <summary>How much of the picture shows its subject, and how much stands right before the eye.</summary>
        private void Seen(View shape, in Sight sight, float[] distance)
        {
            Vector3 middle = default;
            float size = 0f;
            if (stage != null)
            {
                middle = stage.Subject;
                size = stage.SubjectSize;
            }
            var feet = new List<Vector3>();
            if (job != null && job.stage == "ad") friends?.Stood(feet);
            int on = 0, near = 0, all = 0;
            for (int i = 0; i < distance.Length; i += 3)
            {
                // Only the part asked for, not the margin round it.
                int x = i % shape.width - shape.innerX, y = i / shape.width - shape.innerY;
                if (x < 0 || y < 0 || x >= shape.innerWidth || y >= shape.innerHeight) continue;
                all++;
                if (distance[i] < LayerRules.Near) near++;
                if (distance[i] >= LayerRules.Sky * .5f || size <= 0f && feet.Count == 0) continue;
                Vector3 point = sight.At(i, distance[i]);
                if (size > 0f && (point - middle).sqrMagnitude < size * size) on++;
                else
                    foreach (Vector3 at in feet)
                        if ((point - at - Vector3.up * .9f).sqrMagnitude < 1f && point.y > at.y + .15f)
                        {
                            on++;
                            break;
                        }
            }
            shape.near = all == 0 ? 0f : near / (float)all;
            shape.subject = size <= 0f && feet.Count == 0 ? -1f : all == 0 ? 0f : on / (float)all;
        }
    }
}
#endif
