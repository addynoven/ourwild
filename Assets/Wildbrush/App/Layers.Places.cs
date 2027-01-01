#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Adventure.Play;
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
            /// <summary>The part of the day's film, by its name.</summary>
            public string Part;
            /// <summary>Cuts in metres, nearest first, in place of those found from the distances.</summary>
            public float[] Cuts, UprightCuts;
        }

        // Made anew for every run: the switches change the one asked for.
        private static readonly Dictionary<string, Spec> Places = new Dictionary<string, Spec>
        {
            // Mist and morning: as near as the game now goes to the picture that was approved.
            ["forest"] = new Spec { Seed = 4821, Hour = 7f, Weather = "mist", Stage = (l, s, n) => l.Season(s, n, false, Wildbrush.World.Season.Summer) },
            ["lake"] = new Spec { Seed = 2, Moment = 3.2f, Holds = 2.4f, Stage = (l, s, n) => l.Scene(s, n, AdRules.BoatRow) },
            ["cabin"] = new Spec { Seed = 4821, Part = "into the cabin", Moment = 5f, Turn = 11f, Tall = 1.4f, Stage = (l, s, n) => l.Day(s, n, false) },
            // The daily run's fourth picture of that day.
            ["hut"] = new Spec { Seed = 20270101, Turn = 3f, Tall = 1.35f, Stage = (l, s, n) => l.Day(s, n, true) },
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
            director.Run();
        }

        private bool played;

        public bool Rolling => day == null ? played : rolling;
        public float Clip => frames / 30f;

        public void Roll(string name)
        {
            if (day != null)
            {
                RollPart(name);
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
