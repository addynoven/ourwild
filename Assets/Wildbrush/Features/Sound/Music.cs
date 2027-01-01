using System.Collections.Generic;
using UnityEngine;
using Random = System.Random;

namespace Wildbrush.Sound
{
    /// <summary>
    /// A few soft piano and pad notes: about forty seconds of them, then forty to ninety of none,
    /// never the same order. Runs on game time, so a recorded run hears the same as a played one.
    /// </summary>
    internal sealed class Music
    {
        private const int Low = 5, High = 14;
        private readonly Soundscape sound;
        private readonly Random random;
        private readonly Dictionary<int, AudioClip> piano = new Dictionary<int, AudioClip>();
        private readonly AudioClip[] pads = new AudioClip[4];
        /// <summary>The notes while they are worked out; null once they are clips.</summary>
        private System.Threading.Tasks.Task<Synth.Wave[]> coming;
        private float next, ends, nextPad;
        private bool playing;
        private int degree = 9;

        public Music(Soundscape sound, int seed)
        {
            this.sound = sound;
            random = new Random(seed);
            // Most of a second of sums: beside the game, which plays its first note two seconds in.
            coming = Synth.Beside(Notes);
            next = Time.time + 2f;
        }

        /// <summary>The pianos from <see cref="Low"/> to <see cref="High"/>, then open chords inside the key.</summary>
        private static Synth.Wave[] Notes()
        {
            var waves = new List<Synth.Wave>();
            for (int d = Low; d <= High; d++) waves.Add(Synth.PianoWave(d));
            foreach (int[] chord in new[] { new[] { 0, 3, 7 }, new[] { -1, 4, 6 }, new[] { 1, 4, 8 }, new[] { -2, 3, 5 } })
                waves.Add(Synth.PadWave(chord));
            return waves.ToArray();
        }

        private bool Come()
        {
            if (coming == null) return true;
            // A recorded run goes by its own clock: it waits, so that it hears the same every time.
            if (!coming.IsCompleted && Time.captureDeltaTime <= 0f) return false;
            Synth.Wave[] waves = coming.GetAwaiter().GetResult();
            coming = null;
            for (int d = Low; d <= High; d++) piano[d] = waves[d - Low].Clip();
            for (int i = 0; i < pads.Length; i++) pads[i] = waves[High - Low + 1 + i].Clip();
            return true;
        }

        public void Tick()
        {
            if (!Come()) return;
            float now = Time.time;
            if (!playing)
            {
                if (now < next) return;
                playing = true;
                ends = now + Between(34f, 46f);
                nextPad = now;
                next = now + Between(1.5f, 3f);
            }
            if (now >= ends)
            {
                // The last notes ring out by themselves.
                playing = false;
                next = now + Between(40f, 90f);
                return;
            }
            if (now >= nextPad && now < ends - 6f)
            {
                sound.PlayMusic(pads[random.Next(pads.Length)], 0.32f);
                nextPad = now + Between(7f, 9f);
            }
            if (now < next) return;
            // Mostly small steps up and down, now and then a second note with it.
            degree = Mathf.Clamp(degree + random.Next(-3, 4), Low, High);
            sound.PlayMusic(piano[degree], Between(0.3f, 0.55f));
            if (random.NextDouble() < 0.25) sound.PlayMusic(piano[Mathf.Max(Low, degree - 3)], 0.25f);
            next = now + (random.NextDouble() < 0.2 ? Between(3.5f, 5f) : Between(0.9f, 2.4f));
        }

        private float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);
    }
}
