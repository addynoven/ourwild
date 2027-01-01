#if !UNITY_WEBGL || UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>Who records the scenes of <c>-adfilm</c>.</summary>
    public interface IAdCrew
    {
        /// <summary>Recording of this scene begins with this frame.</summary>
        void Roll(string scene);
        bool Rolling { get; }
        /// <summary>Seconds recorded of the scene now rolling.</summary>
        float Clip { get; }
        /// <summary>The scene is over: kept, or thrown away for this reason.</summary>
        void Cut(string scene, string why);
        /// <summary>All is done.</summary>
        void Wrap();
    }

    /// <summary>
    /// Runs the scenes one after another, each within a time limit, and holds the camera where the scene says
    /// (in <c>LateUpdate</c>, so that it has the last word over the game's own).
    /// </summary>
    public sealed class AdDirector : MonoBehaviour
    {
        private const float Limit = 240f;

        private readonly List<(string name, Func<IEnumerator> body)> scenes = new List<(string, Func<IEnumerator>)>();
        private IAdCrew crew;
        private Camera view;
        private string only;

        /// <summary>Where the camera is, what it looks at and how wide, set by the scene; null leaves it to the game.</summary>
        public Vector3? Eye { get; private set; }
        private Vector3 at;
        private float lens;
        /// <summary>Called after the camera has its place, every frame of the scene.</summary>
        public Action After;

        public float Clip => crew.Clip;

        public static AdDirector Make(GameObject host, IAdCrew crew, Camera view, string only)
        {
            var director = host.AddComponent<AdDirector>();
            director.crew = crew;
            director.view = view;
            director.only = only;
            return director;
        }

        public void Add(string name, Func<IEnumerator> body)
        {
            if (AdRules.Wanted(only, name)) scenes.Add((name, body));
        }

        public static object Failed(string why) => new Trial.Failed(why);

        public void Aim(Vector3 eye, Vector3 lookAt, float field = 45f)
        {
            Eye = eye;
            at = lookAt;
            lens = field;
        }

        public void Roll(string scene) => crew.Roll(scene);

        public void Run(Func<IEnumerator> before = null) => StartCoroutine(All(before));

        private IEnumerator All(Func<IEnumerator> before)
        {
            if (before != null) yield return before();
            foreach ((string name, Func<IEnumerator> body) in scenes)
            {
                Debug.Log("adfilm: " + name);
                Eye = null;
                After = null;
                var trial = new Trial(body(), Limit);
                while (trial.Next(Time.realtimeSinceStartup)) yield return trial.Current;
                if (trial.Thrown != null) Debug.LogException(trial.Thrown);
                string why = !trial.Ok ? trial.Why : !crew.Rolling ? "it never rolled" : !AdRules.Long(crew.Clip) ? $"only {crew.Clip:F1} s" : null;
                crew.Cut(name, why);
                yield return null;
            }
            crew.Wrap();
        }

        private void LateUpdate()
        {
            if (Eye.HasValue)
            {
                view.transform.SetPositionAndRotation(Eye.Value, Quaternion.LookRotation(at - Eye.Value));
                view.fieldOfView = lens;
            }
            After?.Invoke();
        }
    }
}
#endif
