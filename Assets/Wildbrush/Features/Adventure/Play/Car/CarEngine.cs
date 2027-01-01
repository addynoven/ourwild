using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A quiet engine made in code: one second that loops, faster and higher with the speed.</summary>
    internal sealed class CarEngine
    {
        private const int Rate = 22050;
        private const float Loudest = .14f;
        private readonly AudioSource source;
        private readonly AudioClip clip;

        public CarEngine(Transform car)
        {
            var data = new float[Rate];
            var random = new System.Random(4);
            float rough = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                double t = i / (double)Rate * System.Math.PI * 2;
                // Whole numbers of turns in the second, so the loop has no seam.
                rough = Mathf.Lerp(rough, (float)random.NextDouble() * 2f - 1f, .08f);
                float beat = .65f + .35f * (float)System.Math.Sin(t * 14);
                data[i] = ((float)(System.Math.Sin(t * 42) * .5 + System.Math.Sin(t * 84) * .25 + System.Math.Sin(t * 126) * .12) + rough * .25f) * beat * .7f;
            }
            clip = AudioClip.Create("old engine", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            source = car.gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.volume = 0f;
            source.spatialBlend = 1f;
            source.minDistance = 3f;
            source.maxDistance = 70f;
            source.rolloffMode = AudioRolloffMode.Linear;
        }

        public void Run(bool on, float speed, bool muted, float step)
        {
            float wanted = on && !muted && !Application.isBatchMode ? Loudest * (.55f + .45f * Mathf.Abs(speed) / CarRules.Fastest) : 0f;
            source.volume = Mathf.MoveTowards(source.volume, wanted, step * .25f);
            source.pitch = 1f + Mathf.Abs(speed) / CarRules.Fastest * .9f;
            if (source.volume > 0f && !source.isPlaying) source.Play();
            else if (source.volume <= 0f && source.isPlaying) source.Stop();
        }

        public void End() => Object.Destroy(clip);
    }
}
