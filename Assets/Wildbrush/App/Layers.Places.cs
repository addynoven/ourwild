#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Adventure;
using Wildbrush.Adventure.Play;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.App
{
    // The places, each brought to its moment by the scripted run that first made its picture.
    internal sealed partial class Layers : IAdCrew
    {
        private sealed class Spec
        {
            public Action<Layers, Spec, int> Stage;
            /// <summary>The number of the world or adventure when <c>-seed</c> is not given.</summary>
            public int Seed = 1;
            /// <summary>Seconds into the scene.</summary>
            public float Moment;
            /// <summary>Upright: its height against the wide picture's (more is a wider angle), and how far the eye
            /// turns, in degrees to the right.</summary>
            public float Tall = 1.15f, Turn;
            /// <summary>Upright is turned and widened until the friends are all in, each this far to both sides.</summary>
            public float Holds;
            /// <summary>The lighthouse is held too.</summary>
            public bool Tower;
            /// <summary>The place's own hour and weather, when not those of the run that first made it.</summary>
            public float? Hour;
            public string Weather;
            /// <summary>Cuts in metres, nearest first, in place of those found from the distances.</summary>
            public float[] Cuts, UprightCuts;
        }

        // Made anew for every run: the switches change the one asked for.
        private static readonly Dictionary<string, Spec> Places = new Dictionary<string, Spec>
        {
            // Mist and morning: as near as the game now goes to the picture that was approved.
            ["forest"] = new Spec { Seed = 4821, Hour = 7f, Weather = "mist", Stage = (l, s, n) => l.Season(s, n, false, Wildbrush.World.Season.Summer) },
            ["lake"] = new Spec { Seed = 2, Moment = 3.2f, Holds = 2.4f, Stage = (l, s, n) => l.Scene(s, n, AdRules.BoatRow) },
            ["cabin"] = new Spec { Seed = 4821, Turn = 11f, Tall = 1.4f, Stage = (l, s, n) => l.Cabin(s, n) },
            // The daily run's fourth picture of that day.
            ["hut"] = new Spec { Seed = 20270101, Turn = 3f, Tall = 1.35f, Stage = (l, s, n) => l.Day(s, n) },
            ["bay"] = new Spec { Turn = 6f, Stage = (l, s, n) => l.Season(s, n, true, Wildbrush.World.Season.Spring) },
            ["walk"] = new Spec { Seed = 2, Moment = 1.5f, Holds = .7f, Stage = (l, s, n) => l.Scene(s, n, AdRules.WalkHome) },
            ["autumn"] = new Spec { Seed = 4821, Hour = 7f, Weather = "mist", Stage = (l, s, n) => l.Season(s, n, false, Wildbrush.World.Season.Autumn) },
            ["fire"] = new Spec { Seed = 2, Moment = 3.4f, Holds = .8f, Stage = (l, s, n) => l.Scene(s, n, AdRules.Campfire) },
            ["lighthouse"] = new Spec { Moment = 1.2f, Holds = .8f, Tower = true, Stage = (l, s, n) => l.Scene(s, n, AdRules.Lanterns) },
        };

        // ---- the seasons' pictures ----

        private void Season(Spec spec, int seed, bool bay, Wildbrush.World.Season season) => StartCoroutine(Seasons(spec, seed, bay, season));

        /// <summary>As SeasonStills takes it: stepped in at the middle of the afternoon light, the season turned.</summary>
        private IEnumerator Seasons(Spec spec, int seed, bool bay, Wildbrush.World.Season season)
        {
            yield return Seconds(2f);
            studio.Replace(bay ? Bay.Make() : WorldMaker.Make(WorldCode.Of(WorldKind.DeepWoods, seed)));
            studio.World.Hour = 15f;
            studio.World.Stopped = true;
            studio.ShowWorld();
            yield return Seconds(3f);
            studio.StepIn();
            while (studio.Moving) yield return null;
            studio.World.Season = season;
            yield return Seconds(12f);
            while (studio.View.Waiting > 0) yield return null;
            yield return Take(spec);
        }

        private static IEnumerator Seconds(float seconds)
        {
            float until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until) yield return null;
        }

        // ---- inside the cabin ----

        /// <summary>The eye and what it looks at, in the metres of the cabin's plan: as the approved picture has them.</summary>
        private static readonly Vector3 CabinEye = new Vector3(.21f, 2.27f, 1.89f), CabinSeen = new Vector3(-1.97f, 1.72f, -.1f);

        private void Cabin(Spec spec, int seed) => StartCoroutine(Indoors(spec, seed));

        /// <summary>The daily run's day of that number, with nobody playing it: the walker is put where the eye is.</summary>
        private IEnumerator Indoors(Spec spec, int seed)
        {
            var (season, hour, weather) = Daily.Sky(seed);
            if (spec.Hour.HasValue) hour = spec.Hour.Value;
            if (spec.Weather != null) weather = spec.Weather;
            WeatherPart.Forced = weather == "clear" ? null : weather;
            WorldData world = AdventureMaker.Whole(seed);
            world.Season = season;
            world.Hour = hour;
            world.Stopped = true;
            studio.Quiet = true;
            studio.Drive = default(Controls);
            AdventurePlay play = AdventurePlay.New(studio, kit, world, AdventureMaker.Code(seed), 1, System.IO.Path.Combine(work, "adventure.wild"));
            for (float until = Time.unscaledTime + 60f; (studio.Walker == null || studio.Moving || studio.Settling) && Time.unscaledTime < until;) yield return null;
            ICabin cabin = play.Get<ICabin>();
            if (studio.Walker == null || cabin == null)
            {
                Fail("the adventure did not begin");
                yield break;
            }
            WalkerBody body = play.Root.GetComponentInChildren<WalkerBody>(true);
            if (body != null) body.gameObject.SetActive(false);
            play.Get<IHands>()?.Hold(null);
            Vector3 eye = cabin.Out(CabinEye), to = cabin.Out(CabinSeen) - eye;
            studio.Walker.Put(eye - Vector3.up * Explorer.EyeHeight, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg,
                -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, true);
            // The lamps and the stove come up softly, and the land round the house is built.
            yield return Seconds(8f);
            while (studio.View.Waiting > 0) yield return null;
            if (!cabin.Inside) Fail("the eye is not inside the cabin");
            else yield return Take(spec);
        }

        // ---- the ad's scenes ----

        private Spec scene;
        private AdFriends friends;
        private int frames;

        private void Scene(Spec spec, int seed, string name)
        {
            scene = spec;
            Time.captureFramerate = 30;
            AdDirector director = AdDirector.Make(studio.gameObject, this, view, name);
            friends = AdFriends.Add(director, studio, kit, work, seed);
            if (job != null && Enum.TryParse(job.season, true, out Wildbrush.World.Season season)) friends.Season = season;
            director.Run();
        }

        private bool played;

        public bool Rolling => day == null ? played : rolling;
        public float Clip => frames / 30f;

        public void Roll(string name)
        {
            if (day != null)
            {
                RollPart();
                return;
            }
            played = true;
            StartCoroutine(Count());
        }

        private IEnumerator Count()
        {
            var end = new WaitForEndOfFrame();
            while (Clip < scene.Moment - .001f)
            {
                yield return end;
                frames++;
            }
            // Stopped here, the scene goes on showing this one moment.
            StartCoroutine(Take(scene));
        }

        public void Cut(string name, string why)
        {
            if (!capturing) Fail(why ?? "the scene ended before the moment");
        }

        public void Wrap()
        {
            if (!capturing) Fail("the scene did not play");
        }
    }
}
#endif
