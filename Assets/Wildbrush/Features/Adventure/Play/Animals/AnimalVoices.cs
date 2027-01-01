using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Sound;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>What animals sound like, all made here in code, played from the side they are on and duller from afar.</summary>
    internal sealed class AnimalVoices : IDisposable
    {
        private const int Rate = 22050;

        private readonly Soundscape mix;
        private readonly System.Random random;
        private readonly List<AudioClip> made = new List<AudioClip>();
        private readonly AudioClip hoot, growl, huff, wings, flutter, yip, quack, splash, hooves, patter, munch;
        private readonly AudioClip[] songs;

        public AnimalVoices(System.Random random)
        {
            this.random = random;
            mix = UnityEngine.Object.FindAnyObjectByType<Soundscape>();
            songs = Array.FindAll(Array.ConvertAll(new[] { "bird_1", "bird_2", "bird_3", "bird_4" }, n => Resources.Load<AudioClip>("Sound/" + n)), c => c != null);
            hoot = Make("owl call", 2.4f, (data, noise) =>
            {
                foreach ((float start, float length) in new[] { (0f, .5f), (.95f, .24f), (1.3f, .8f) })
                    Sing(data, start, length, a => 335f - 25f * a, a => Swell(a), .1f);
            });
            // Low and far down in the chest, more a rumble than a roar.
            growl = Make("bear", 2.3f, (data, noise) =>
            {
                float low = 0f;
                double phase = 0;
                for (int i = 0; i < data.Length; i++)
                {
                    float t = i / (float)Rate, a = t / 2.3f;
                    low += ((float)(noise.NextDouble() * 2 - 1) - low) * .06f;
                    phase += 2 * Math.PI * (58f - 10f * a) / Rate;
                    float beat = .65f + .35f * (float)Math.Sin(2 * Math.PI * 23f * t);
                    data[i] = (low * 2.2f + .5f * (float)Math.Sin(phase) + .22f * (float)Math.Sin(phase * 2)) * beat * Swell(a);
                }
            });
            huff = Make("huff", .7f, (data, noise) => Breath(data, noise, .16f, a => Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Sqrt(a)), 2f)));
            wings = Make("wings", 1.3f, (data, noise) => Breath(data, noise, .2f, a => Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a * 1.3f * 9f * Mathf.PI * 2f)), 2f) * (1f - a)));
            flutter = Make("flutter", .55f, (data, noise) => Breath(data, noise, .4f, a => Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a * .55f * 19f * Mathf.PI * 2f)), 2f) * (1f - a)));
            yip = Make("fox", .5f, (data, noise) =>
            {
                Sing(data, 0f, .13f, a => 760f + 260f * Mathf.Sin(a * Mathf.PI), a => Swell(a), .35f);
                Sing(data, .22f, .17f, a => 700f + 330f * Mathf.Sin(a * Mathf.PI), a => Swell(a) * .8f, .35f);
            });
            quack = Make("duck", .75f, (data, noise) =>
            {
                foreach (float start in new[] { 0f, .26f, .5f })
                    Sing(data, start, .16f, a => 290f - 70f * a, a => Swell(a) * (1f - start * .7f), .9f);
            });
            splash = Make("splash", .8f, (data, noise) => Breath(data, noise, .3f, a => Mathf.Min(1f, a * 30f) * Mathf.Exp(-a * 6f)));
            hooves = Make("hooves", 1.5f, (data, noise) => Steps(data, noise, new[] { 0f, .09f, .33f, .43f, .66f, .75f, 1f, 1.09f }, 95f, 1f));
            patter = Make("patter", .8f, (data, noise) => Steps(data, noise, new[] { 0f, .06f, .2f, .27f, .41f, .47f, .6f }, 170f, .6f));
            munch = Make("munch", 1.4f, (data, noise) => Breath(data, noise, .5f, a => Mathf.Pow(Mathf.Max(0f, Mathf.Sin(a * 5f * Mathf.PI * 2f)), 4f) * (1f - .5f * a)));
        }

        private static float Swell(float a) => Mathf.Sin(Mathf.PI * a) * Mathf.Sin(Mathf.PI * a);

        private static void Sing(float[] data, float start, float length, Func<float, float> pitch, Func<float, float> loud, float rough)
        {
            double phase = 0;
            for (int i = 0; i < (int)(length * Rate); i++)
            {
                int at = (int)(start * Rate) + i;
                if (at >= data.Length) return;
                float a = i / (length * Rate);
                phase += 2 * Math.PI * pitch(a) / Rate;
                data[at] += (float)(Math.Sin(phase) + rough * .5 * Math.Sin(2 * phase) + rough * .35 * Math.Sin(3 * phase)) * loud(a);
            }
        }

        private static void Breath(float[] data, System.Random noise, float open, Func<float, float> loud)
        {
            float low = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                low += ((float)(noise.NextDouble() * 2 - 1) - low) * open;
                data[i] = low * loud(i / (float)data.Length);
            }
        }

        private static void Steps(float[] data, System.Random noise, float[] starts, float pitch, float weight)
        {
            float low = 0f;
            foreach (float start in starts)
                for (int i = 0; i < Rate / 8; i++)
                {
                    int at = (int)(start * Rate) + i;
                    if (at >= data.Length) break;
                    float t = i / (float)Rate;
                    low += ((float)(noise.NextDouble() * 2 - 1) - low) * .12f;
                    data[at] += ((float)Math.Sin(2 * Math.PI * pitch * t * (1f - t)) * weight + low) * Mathf.Exp(-t * 45f) * (1f - start * .35f);
                }
        }

        private AudioClip Make(string name, float seconds, Action<float[], System.Random> fill)
        {
            var data = new float[(int)(seconds * Rate)];
            fill(data, new System.Random(name.Length * 17));
            float top = .001f;
            foreach (float v in data) top = Mathf.Max(top, Mathf.Abs(v));
            int soft = Rate / 200;
            for (int i = 0; i < data.Length; i++) data[i] *= .5f / top * Mathf.Min(1f, Mathf.Min(i, data.Length - 1 - i) / (float)soft);
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            made.Add(clip);
            return clip;
        }

        /// <summary>The sound of this piece of news, or nothing.</summary>
        public void Hear(string what, Beast who, Vector3 at, Vector3 ear, float yaw, bool inside)
        {
            Species kind = who.Species;
            switch (what)
            {
                case "hoot": Play(hoot, .4f, 95f); break;
                case "sing": if (songs.Length > 0) Play(songs[random.Next(songs.Length)], .3f, 45f); break;
                case "growl": Play(growl, .55f, 60f); break;
                case "rumble": Play(growl, .6f, 170f); break;
                case "stood":
                case "came": Play(huff, .45f, 60f); break;
                case "yip": Play(yip, .22f, 60f); break;
                case "quack": Play(quack, .16f, 60f); break;
                case "flew": Play(kind == Species.Duck ? wings : flutter, kind == Species.Duck ? .4f : .22f, 45f); break;
                case "landed": if (kind == Species.Duck) Play(splash, .32f, 60f); break;
                case "ran": Play(kind == Species.Deer ? hooves : patter, kind == Species.Deer ? .4f : .16f, 50f); break;
                case "ate": Play(munch, .2f, 16f); break;
            }

            void Play(AudioClip clip, float loud, float carries)
            {
                if (mix == null || clip == null) return;
                Vector3 to = at - ear;
                float far = Mathf.Clamp01(to.magnitude / carries);
                if (far >= 1f) return;
                var side = new Vector2(Mathf.Cos(yaw * Mathf.Deg2Rad), -Mathf.Sin(yaw * Mathf.Deg2Rad));
                float pan = Vector2.Dot(new Vector2(to.x, to.z).normalized, side) * .75f * Mathf.Clamp01(to.magnitude / 3f);
                float near = 1f - far;
                mix.Play(clip, loud * near * near * (inside ? .35f : 1f), .94f + .12f * (float)random.NextDouble(), pan, Soundscape.Layer.Nature, Mathf.Clamp01(far * .8f + (inside ? .3f : 0f)));
            }
        }

        public void Dispose()
        {
            foreach (AudioClip clip in made) UnityEngine.Object.Destroy(clip);
        }
    }
}
