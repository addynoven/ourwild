using System;
using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Sound;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The adventure's own audio sources: a few one-shot voices and the loops. Volume and mute are the
    /// studio's, which rule the listener.
    /// </summary>
    internal sealed class Voices
    {
        private sealed class Voice
        {
            public AudioSource Source;
            public AudioLowPassFilter Tone;
            public bool On;
        }

        private readonly Voice[] shots = new Voice[Mix.Shots];
        private readonly Voice[] beds = new Voice[Mix.Beds], spots = new Voice[Mix.Spots];
        private readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        private readonly System.Random random = new System.Random(19);
        private int playing;

        public Voices(Transform root)
        {
            for (int i = 0; i < shots.Length; i++) shots[i] = Make(root, "AdventureShot", null);
            for (int i = 0; i < beds.Length; i++) beds[i] = Make(root, Mix.BedClips[i], Clip(Mix.BedClips[i]));
            for (int i = 0; i < spots.Length; i++) spots[i] = Make(root, Mix.SpotClips[i], Clip(Mix.SpotClips[i]));
        }

        public AudioClip Clip(string name)
        {
            if (!clips.TryGetValue(name, out AudioClip clip)) clips[name] = clip = Resources.Load<AudioClip>("AdventureSounds/" + name);
            return clip;
        }

        private static Voice Make(Transform root, string name, AudioClip clip)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var voice = new Voice { Source = go.AddComponent<AudioSource>(), Tone = go.AddComponent<AudioLowPassFilter>() };
            voice.Source.playOnAwake = false;
            voice.Source.clip = clip;
            voice.Source.loop = clip != null;
            voice.Source.volume = 0f;
            voice.Tone.cutoffFrequency = 22000f;
            return voice;
        }

        /// <summary>Once. <paramref name="far"/> above 0 takes the edge off; a full house drops the new one.</summary>
        public void Play(AudioClip clip, float volume, float pitch = 1f, float side = 0f, float far = 0f)
        {
            if (clip == null || volume <= .005f) return;
            foreach (Voice voice in shots)
            {
                if (voice.Source.isPlaying) continue;
                voice.Source.clip = clip;
                voice.Source.volume = volume;
                voice.Source.pitch = pitch;
                voice.Source.panStereo = side;
                voice.Tone.cutoffFrequency = Mathf.Lerp(22000f, 900f, far);
                voice.Source.Play();
                return;
            }
        }

        /// <summary>Move every loop a step towards its level; silent ones stop.</summary>
        public void Loops(float step, float[] bedLevels, float[] spotLevels, float cutoff)
        {
            float ease = 1f - Mathf.Exp(-1.5f * step);
            for (int i = 0; i < beds.Length; i++) Loop(beds[i], bedLevels[i], cutoff, ease, step);
            // Spots are where one is: no walls between, only the fire outside is dulled by them.
            for (int i = 0; i < spots.Length; i++) Loop(spots[i], spotLevels[i], i == (int)Spot.Fire ? cutoff : 22000f, ease, step);
        }

        private void Loop(Voice voice, float level, float cutoff, float ease, float step)
        {
            AudioSource source = voice.Source;
            if (!source.isPlaying)
            {
                if (level <= 0f || source.clip == null || (!voice.On && playing >= Mix.MostLayers * 2)) return;
                source.volume = 0f;
                source.time = (float)random.NextDouble() * source.clip.length * .95f;
                source.Play();
                if (!voice.On) playing++;
                voice.On = true;
            }
            // The exponential way there, and a little straight way so that silence is reached.
            source.volume = Mathf.MoveTowards(Mathf.Lerp(source.volume, level, ease), level, step * .02f);
            voice.Tone.cutoffFrequency = Mathf.Lerp(voice.Tone.cutoffFrequency, cutoff, ease);
            if (level > 0f || source.volume > .002f) return;
            source.Stop();
            if (voice.On) playing--;
            voice.On = false;
        }
    }

    /// <summary>
    /// The studio knows no caves: this takes the edge off its forest, water, wind and birds after it has set
    /// them, deeper in the more. Outside a cave it does nothing, and the studio's own values come back.
    /// </summary>
    internal sealed class Dull : MonoBehaviour
    {
        public float Cutoff = 22000f;
        private readonly List<AudioLowPassFilter> filters = new List<AudioLowPassFilter>();
        private readonly List<AudioSource> sources = new List<AudioSource>();
        private readonly HashSet<AudioClip> outside = new HashSet<AudioClip>();
        private Soundscape studio;
        private bool dulled;

        public void Watch(Soundscape sound)
        {
            studio = sound;
            foreach (string name in new[]
                     {
                         "forest_loop", "river_loop", "crickets_loop", "sea_loop", "wind_balcony",
                         "bird_1", "bird_2", "bird_3", "bird_4", "creak1", "creak2", "creak3"
                     })
            {
                AudioClip clip = Resources.Load<AudioClip>("Sound/" + name);
                if (clip != null) outside.Add(clip);
            }
        }

        private void LateUpdate()
        {
            bool deep = Cutoff < 20000f;
            if (studio == null || (!deep && !dulled)) return;
            studio.GetComponentsInChildren(filters);
            studio.GetComponentsInChildren(sources);
            foreach (AudioSource source in sources)
            {
                // The wind's source sits on the mixer itself and was made there.
                bool wind = source.gameObject == studio.gameObject;
                if (!wind && !outside.Contains(source.clip)) continue;
                if (!source.TryGetComponent(out AudioLowPassFilter tone)) continue;
                // The studio sets some of its loops only once, so coming out they are opened again here.
                tone.cutoffFrequency = deep ? Mathf.Min(tone.cutoffFrequency, Cutoff) : 22000f;
            }
            dulled = deep;
        }

        private void OnDestroy()
        {
            Cutoff = 22000f;
            LateUpdate();
        }
    }
}
