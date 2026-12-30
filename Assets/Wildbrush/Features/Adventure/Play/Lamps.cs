using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The few real lights all parts share: say every frame which lamps there are, and the nearest four are lit.
    /// Lamps come and go softly and flicker when they are fire.
    /// </summary>
    public sealed class Lamps
    {
        private const int Most = 4;
        private struct Wish
        {
            public Vector3 At;
            public Color Colour;
            public float Reach, Strength, Far;
            public bool Fire;
        }

        private readonly List<Wish> wishes = new List<Wish>();
        private readonly Light[] lights = new Light[Most];
        private readonly Transform root;

        internal Lamps(Transform root) => this.root = root;

        /// <summary>A lamp here in this frame. <paramref name="reach"/> in metres; <paramref name="fire"/> flickers.</summary>
        public void Shine(Vector3 at, Color colour, float reach, float strength = 1f, bool fire = false) =>
            wishes.Add(new Wish { At = at, Colour = colour, Reach = reach, Strength = strength, Fire = fire });

        internal void Tick(Vector3 eye)
        {
            for (int i = 0; i < wishes.Count; i++)
            {
                Wish w = wishes[i];
                w.Far = (w.At - eye).magnitude - w.Reach;
                wishes[i] = w;
            }
            wishes.Sort((a, b) => a.Far.CompareTo(b.Far));
            for (int i = 0; i < Most; i++)
            {
                bool on = i < wishes.Count && wishes[i].Far < 60f;
                if (lights[i] == null)
                {
                    if (!on) continue;
                    var made = new GameObject("Lamp").AddComponent<Light>();
                    made.transform.SetParent(root, false);
                    made.type = LightType.Point;
                    made.shadows = LightShadows.None;
                    lights[i] = made;
                }
                lights[i].enabled = on;
                if (!on) continue;
                Wish w = wishes[i];
                float shake = w.Fire ? .86f + .14f * Mathf.PerlinNoise(Time.time * 7f, w.At.x + w.At.z) : 1f;
                lights[i].transform.position = w.At;
                lights[i].color = w.Colour;
                lights[i].range = w.Reach;
                lights[i].intensity = w.Strength * shake;
            }
            wishes.Clear();
        }
    }
}
