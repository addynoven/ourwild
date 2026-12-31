using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Wildbrush.Explore
{
    /// <summary>A model's actions mixed by weight, without an animator controller. The caller sets the time on.</summary>
    public sealed class ActionMixer : IDisposable
    {
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private readonly List<string> names = new List<string>();
        private readonly List<AnimationClipPlayable> clips = new List<AnimationClipPlayable>();

        private float[] weights = Array.Empty<float>();

        /// <param name="byHand">The pose is made by <see cref="Pose"/>, at once, and not by Unity later in the
        /// frame: for hands, so that what they hold does not lag behind them.</param>
        public ActionMixer(GameObject model, IReadOnlyDictionary<string, AnimationClip> actions, bool byHand = false)
        {
            if (actions == null || actions.Count == 0) return;
            if (!model.TryGetComponent(out Animator animator)) animator = model.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create("Actions");
            graph.SetTimeUpdateMode(byHand ? DirectorUpdateMode.Manual : DirectorUpdateMode.GameTime);
            mixer = AnimationMixerPlayable.Create(graph, actions.Count);
            AnimationPlayableOutput.Create(graph, "Actions", animator).SetSourcePlayable(mixer);
            foreach (KeyValuePair<string, AnimationClip> action in actions)
            {
                var clip = AnimationClipPlayable.Create(graph, action.Value);
                graph.Connect(clip, 0, mixer, clips.Count);
                names.Add(action.Key);
                clips.Add(clip);
            }
            weights = new float[clips.Count];
            graph.Play();
        }

        /// <summary>The first action whose name holds one of these words, the words in order of liking.</summary>
        public int Find(params string[] words)
        {
            foreach (string word in words)
                for (int i = 0; i < names.Count; i++)
                    if (names[i].IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0) return i;
            return -1;
        }

        /// <summary>This action from this far into it, in seconds; -1 for none is ignored.</summary>
        public void At(int action, float seconds)
        {
            if (graph.IsValid() && action >= 0) clips[action].SetTime(seconds);
        }

        public float Length(int action) => graph.IsValid() && action >= 0 ? clips[action].GetAnimationClip().length : 0f;

        /// <summary>Weights by index; they are made to add up to one.</summary>
        public void Set(params (int action, float weight)[] wanted)
        {
            if (!graph.IsValid()) return;
            float total = 0f;
            foreach (var (action, weight) in wanted)
                if (action >= 0) total += weight;
            for (int i = 0; i < clips.Count; i++)
            {
                float own = 0f;
                foreach (var (action, weight) in wanted)
                    if (action == i) own += weight;
                mixer.SetInputWeight(i, total > 0f ? own / total : i == 0 ? 1f : 0f);
            }
        }

        /// <summary>So much more of this action in the next <see cref="Pose"/>; -1 for none is ignored.</summary>
        public void Weigh(int action, float weight)
        {
            if (action >= 0 && action < weights.Length) weights[action] += Mathf.Max(0f, weight);
        }

        /// <summary>Take the pose of all that was weighed since the last time, now.</summary>
        public void Pose()
        {
            if (!graph.IsValid()) return;
            float total = 0f;
            foreach (float weight in weights) total += weight;
            for (int i = 0; i < weights.Length; i++)
            {
                mixer.SetInputWeight(i, total > 0f ? weights[i] / total : i == 0 ? 1f : 0f);
                weights[i] = 0f;
            }
            graph.Evaluate(0f);
        }

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
