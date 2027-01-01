#if !UNITY_WEBGL || UNITY_EDITOR
using System.Collections;
using UnityEngine;
using Wildbrush.Adventure.Play;

namespace Wildbrush.App
{
    // The places out of the daily run: the self-playing player plays the day, and nothing of it is recorded.
    internal sealed partial class Layers : IDailyCrew
    {
        private Spec day;
        private bool fromPicture, rolling, wanted;
        private int pictures, parts;

        private void Day(Spec spec, int seed, bool picture)
        {
            day = spec;
            fromPicture = picture;
            if (picture) place.moment = 0f;
            var (season, hour, weather) = Daily.Sky(seed);
            if (spec.Hour.HasValue) hour = spec.Hour.Value;
            if (spec.Weather != null) weather = spec.Weather;
            WeatherPart.Forced = weather == "clear" ? null : weather;
            Daily.Play(studio, kit, work, seed, season, hour, this);
            StartCoroutine(Filmed());
        }

        public int Seed => place.seed;
        public bool Paused { get; set; }
        public float Kept { get; private set; }
        public bool Listening => false;

        public IEnumerator Picture(string sees, float hour, int faults)
        {
            // The fourth picture of the day.
            if (++pictures == 4 && fromPicture)
            {
                Debug.Log("layers: picture 4 sees " + sees);
                // On its own: the player's time limit must not end it. Taking it halts the player, and this with it.
                StartCoroutine(Take(day));
                while (true) yield return null;
            }
            // As long as taking one lasts.
            for (int i = 0; i < 3; i++) yield return null;
            yield return new WaitForEndOfFrame();
        }

        // Roll, Clip and Rolling are shared with the ad's crew: see there.
        private void RollPart(string what)
        {
            frames = 0;
            Paused = false;
            rolling = true;
            wanted = !fromPicture && what == day.Part;
            Time.captureFramerate = 30;
        }

        private IEnumerator Filmed()
        {
            var end = new WaitForEndOfFrame();
            while (!capturing && !over)
            {
                yield return end;
                if (!rolling || Paused) continue;
                frames++;
                // The part asked for, by what it is: one left out before it moves its number.
                if (wanted && Clip >= day.Moment)
                {
                    rolling = false;
                    StartCoroutine(Take(day));
                }
            }
        }

        public void Cut(bool keep)
        {
            if (!rolling) return;
            rolling = false;
            if (!keep) return;
            parts++;
            Kept += Clip;
        }

        public void Note(string what) => Debug.Log("layers: " + what);

        void IDailyCrew.Wrap()
        {
            if (!capturing) Fail(fromPicture ? $"the day gave only {pictures} pictures" : $"of {parts} parts of film none was \"{day.Part}\" for {day.Moment} s");
        }
    }
}
#endif
