using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The few real lights all parts share: say every frame which lamps there are, and the nearest four are lit.
    /// Lamps come and go softly and flicker when they are fire. The game's own shaders take the nearest eight
    /// (Scenery/Resources/Light.hlsl): ground, grass, trunks and tents are lit warm, and a fire glows in the fog.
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
        private readonly Vector4[] spots = new Vector4[Painted], colours = new Vector4[Painted];
        private const int Painted = 8;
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
            wishes.Sort(Nearer);
            Paint();
            for (int i = 0; i < Most; i++)
            {
                float fade = i < wishes.Count ? Look.Fade(wishes[i].Far) : 0f;
                bool on = fade > 0f;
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
                lights[i].intensity = w.Strength * shake * fade;
            }
            wishes.Clear();
        }

        private static readonly System.Comparison<Wish> Nearer = (a, b) => a.Far.CompareTo(b.Far);

        /// <summary>The same lamps for the painted world. A fire reaches at least the look's metres and glows in the fog.</summary>
        private void Paint()
        {
            Look look = Atmosphere.Look;
            // By day a lamp is a small thing; in the dark it carries the picture.
            float dark = Mathf.Lerp(.55f, 1f, Atmosphere.Night);
            int n = 0;
            for (int i = 0; i < wishes.Count && n < Painted; i++)
            {
                Wish w = wishes[i];
                float fade = Look.Fade(w.Far);
                if (fade <= 0f) break;
                float shake = w.Fire ? .87f + .08f * Mathf.Sin(Time.time * 11f + w.At.x) + .05f * Mathf.Sin(Time.time * 23f + w.At.z) : 1f;
                float strength = w.Strength * (w.Fire ? look.Get("lamps.fire") : look.Get("lamps.lamp")) * dark * shake * fade;
                spots[n] = new Vector4(w.At.x, w.At.y, w.At.z, w.Fire ? Mathf.Max(w.Reach, look.Get("fire.reach")) : w.Reach);
                colours[n++] = new Vector4(w.Colour.r * strength, w.Colour.g * strength, w.Colour.b * strength, w.Fire ? 1f : .2f);
            }
            Shader.SetGlobalVectorArray("_SpotLights", spots);
            Shader.SetGlobalVectorArray("_SpotColours", colours);
            Shader.SetGlobalFloat("_SpotCount", n);
        }
    }
}
