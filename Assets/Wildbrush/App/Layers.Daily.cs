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
        private bool rolling;
        private int pictures;

        private void Day(Spec spec, int seed)
        {
            day = spec;
            place.moment = 0f;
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
            if (++pictures == 4)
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
        private void RollPart()
        {
            frames = 0;
            Paused = false;
            rolling = true;
            Time.captureFramerate = 30;
        }

        private IEnumerator Filmed()
        {
            var end = new WaitForEndOfFrame();
            while (!capturing && !over)
            {
                yield return end;
                if (!rolling || Paused) continue;
                // The player ends a part by its length.
                frames++;
            }
        }

        public void Cut(bool keep)
        {
            if (!rolling) return;
            rolling = false;
            if (keep) Kept += Clip;
        }

        public void Note(string what) => Debug.Log("layers: " + what);

        void IDailyCrew.Wrap()
        {
            if (!capturing) Fail($"the day gave only {pictures} pictures");
        }
    }
}
#endif
