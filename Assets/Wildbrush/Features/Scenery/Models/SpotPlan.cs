using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    public enum SpotKind { Pine, Grass, Bush, Rock, Log, Tent, Campfire }

    public struct SpotThing
    {
        public SpotKind Kind;
        public Vector3 At;
        public float Yaw, Scale;
        public int Look; // which of the models of this kind
    }

    /// <summary>
    /// The proof spot: 100 m from a fixed seed. A lake to the south, the cabin with its deck at the water, camp
    /// to its left, a clearing of high grass behind to the right, forest thickening to the north.
    /// </summary>
    public sealed class SpotPlan
    {
        public const float Half = 50f, Water = WorldData.WaterLevel;
        public static readonly Vector2 Cabin = new Vector2(4f, -3.5f), Fire = new Vector2(-8f, -2f),
            Tent = new Vector2(-12f, 2f), Clearing = new Vector2(16f, 14f);
        public const float ClearingRadius = 11f;

        public readonly List<SpotThing> Things = new List<SpotThing>();

        /// <summary>Where the lake begins: water is south of this.</summary>
        public static float Shore(float x) => -9f + (Noise.Value(x * .11f, 3.7f) - .5f) * 4f * Mathf.Clamp01((Mathf.Abs(x - Cabin.x) - 5f) / 8f);

        /// <summary>The land, the lake's bed included.</summary>
        public static float Height(float x, float z)
        {
            float inland = z - Shore(x);
            if (inland < 0f) return Water - Mathf.Min(1.3f, -inland * .22f) - .05f;
            float bank = Water + .45f * Mathf.SmoothStep(0f, 1f, inland / 2.5f);
            // Gentle swells, flat under the cabin and the camp.
            float calm = Mathf.Clamp01((Vector2.Distance(new Vector2(x, z), Cabin) - 7f) / 8f);
            float far = Mathf.SmoothStep(0f, 1f, (z - 14f) / 34f);
            return bank - .05f + ((Noise.Value(x * .07f + 11f, z * .07f) - .35f) * .9f * calm + far * 3.2f) * Mathf.Clamp01(inland / 6f);
        }

        /// <summary>Room kept free round the built things.</summary>
        private static bool Taken(float x, float z, float margin)
        {
            if (Mathf.Abs(x - Cabin.x) < 4f + margin && z > Cabin.y - 7f - margin && z < Cabin.y + 3f + margin) return true;
            var p = new Vector2(x, z);
            return Vector2.Distance(p, Fire) < 2.5f + margin || Vector2.Distance(p, Tent) < 2.5f + margin;
        }

        public static SpotPlan Make(int seed = 7)
        {
            var plan = new SpotPlan();
            var random = new System.Random(seed);
            float Next(float from, float to) => from + (float)random.NextDouble() * (to - from);
            void Put(SpotKind kind, float x, float z, float yaw, float scale, float sink = 0f) => plan.Things.Add(new SpotThing
            {
                Kind = kind, At = new Vector3(x, Height(x, z) - sink, z), Yaw = yaw, Scale = scale, Look = random.Next(1000)
            });

            Put(SpotKind.Campfire, Fire.x, Fire.y, 0f, 1f);
            Put(SpotKind.Tent, Tent.x, Tent.y, 120f, 1f);
            Put(SpotKind.Log, Fire.x - .4f, Fire.y + 1.7f, 8f, .7f);
            Put(SpotKind.Log, 9f, 21f, 63f, 1.2f);
            Put(SpotKind.Log, -17f, 17f, 140f, 1f);
            Put(SpotKind.Log, 24f, 2f, 20f, .9f);

            // The forest: a jittered grid, fuller the further back, with the camp, the cabin and the clearing open.
            for (float gz = -6f; gz < Half; gz += 3.4f)
            for (float gx = -Half; gx < Half; gx += 3.4f)
            {
                float x = gx + Next(-1.4f, 1.4f), z = gz + Next(-1.4f, 1.4f);
                float depth = Mathf.Max(Mathf.SmoothStep(0f, 1f, (z - 2f) / 26f), Mathf.Clamp01((Mathf.Abs(x) - 17f) / 14f));
                float chance = Next(0f, 1f), yaw = Next(0f, 360f), scale = Next(.7f, 1.3f);
                if (z < Shore(x) + 1.5f || chance > .08f + depth * .85f || Taken(x, z, 2.5f)) continue;
                if (Vector2.Distance(new Vector2(x, z), Clearing) < ClearingRadius + Next(0f, 2f)) continue;
                // The path to the clearing from the cabin stays open.
                if (x > 8f && x < 13f && z < 10f) continue;
                Put(SpotKind.Pine, x, z, yaw, scale, .1f);
                if (random.Next(4) == 0) Put(SpotKind.Bush, x + Next(-1.6f, 1.6f), z + Next(-1.6f, 1.6f), Next(0f, 360f), Next(.7f, 1.2f), .05f);
            }
            // Grass: thick and high in the clearing, tufts elsewhere.
            for (int i = 0; i < 2600; i++)
            {
                float x = Clearing.x + Next(-13f, 13f), z = Clearing.y + Next(-13f, 13f);
                float from = Vector2.Distance(new Vector2(x, z), Clearing);
                if (from < ClearingRadius + 2f) Put(SpotKind.Grass, x, z, Next(0f, 360f), Next(.8f, 1.35f), .03f);
            }
            for (int i = 0; i < 1800; i++)
            {
                float x = Next(-30f, 30f), z = Next(-9f, 24f), scale = Next(.35f, .7f), yaw = Next(0f, 360f);
                if (z < Shore(x) + .4f || Taken(x, z, 0f)) continue;
                Put(SpotKind.Grass, x, z, yaw, scale, .03f);
            }
            for (int i = 0; i < 130; i++)
            {
                float x = Next(-35f, 35f), off = Next(-1.2f, .9f), z = Shore(x) + off, scale = Next(.3f, 1.3f);
                if (Mathf.Abs(x - Cabin.x) < 4.5f) continue;
                Put(SpotKind.Rock, x, z, Next(0f, 360f), scale, .15f * scale);
            }
            return plan;
        }

        /// <summary>
        /// The shade map Air.hlsl reads over the whole spot: r = under trees and roof, g = golden meadow,
        /// b = bare ground, a = water near.
        /// </summary>
        public Color32[] Shade(int size)
        {
            var map = new Color32[size * size];
            var dark = new float[size * size];
            float cell = 2f * Half / size;
            void Blob(Vector2 at, float radius, float strength)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((at.x - radius + Half) / cell)), x1 = Mathf.Min(size - 1, Mathf.CeilToInt((at.x + radius + Half) / cell));
                int z0 = Mathf.Max(0, Mathf.FloorToInt((at.y - radius + Half) / cell)), z1 = Mathf.Min(size - 1, Mathf.CeilToInt((at.y + radius + Half) / cell));
                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    float d = Vector2.Distance(new Vector2((x + .5f) * cell - Half, (z + .5f) * cell - Half), at);
                    float a = strength * Mathf.Clamp01(1f - d / radius);
                    dark[z * size + x] = 1f - (1f - dark[z * size + x]) * (1f - a);
                }
            }
            foreach (SpotThing t in Things)
            {
                var at = new Vector2(t.At.x, t.At.z);
                if (t.Kind == SpotKind.Pine) Blob(at, 3.2f * t.Scale, .7f);
                else if (t.Kind == SpotKind.Bush || t.Kind == SpotKind.Log || t.Kind == SpotKind.Rock) Blob(at, 1.3f * t.Scale, .6f);
                else if (t.Kind == SpotKind.Tent) Blob(at, 2.2f, .8f);
            }
            for (float x = -3f; x <= 3f; x += 1f) Blob(Cabin + new Vector2(x, 0), 3.6f, .7f);
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                float wx = (x + .5f) * cell - Half, wz = (z + .5f) * cell - Half;
                var p = new Vector2(wx, wz);
                float meadow = Mathf.Clamp01((ClearingRadius + 3f - Vector2.Distance(p, Clearing)) / 5f);
                float bare = Mathf.Clamp01((3f - Vector2.Distance(p, Fire)) / 1.5f);
                float water = Mathf.Clamp01((Shore(wx) + 1.5f - wz) / 3f);
                map[z * size + x] = new Color32((byte)(dark[z * size + x] * 255), (byte)(meadow * 255), (byte)(bare * 255), (byte)(water * 255));
            }
            return map;
        }

        /// <summary>The nearest free place outside every trunk, rock and tent.</summary>
        public Vector3 PushOut(Vector3 p)
        {
            foreach (SpotThing t in Things)
            {
                float keep = t.Kind == SpotKind.Pine ? .45f * t.Scale : t.Kind == SpotKind.Rock && t.Scale > .7f ? .6f * t.Scale
                    : t.Kind == SpotKind.Tent ? 1.5f : t.Kind == SpotKind.Campfire ? .6f : 0f;
                if (keep <= 0f) continue;
                var away = new Vector2(p.x - t.At.x, p.z - t.At.z);
                float d = away.magnitude;
                if (d >= keep) continue;
                away = d > .001f ? away / d : Vector2.right;
                p.x = t.At.x + away.x * keep;
                p.z = t.At.z + away.y * keep;
            }
            p.x = Mathf.Clamp(p.x, -Half + 3f, Half - 3f);
            p.z = Mathf.Clamp(p.z, -18f, Half - 3f);
            return p;
        }
    }

    /// <summary>
    /// The cabin as the walker needs it, in metres round its origin, front (deck and door) towards -z. The
    /// cabin part's plan.json gives the numbers; these are used without one.
    /// </summary>
    [System.Serializable]
    public sealed class CabinShape
    {
        public float floor = .45f, halfWidth = 3f, halfDepth = 2.2f, wall = .2f, height = 2.6f;
        public float doorX = -1f, doorWidth = 1.1f, deck = 3f, deckHalfWidth = 3.2f;

        public static CabinShape Read(string json)
        {
            var shape = new CabinShape();
            if (!string.IsNullOrEmpty(json))
            {
                try { JsonUtility.FromJsonOverwrite(json, shape); }
                catch (System.Exception e)
                {
                    Debug.LogWarning("cabin plan not read: " + e.Message);
                    return new CabinShape();
                }
            }
            return shape;
        }

        public bool Indoors(float x, float z) => Mathf.Abs(x) < halfWidth && Mathf.Abs(z) < halfDepth;

        /// <summary>The floor inside and the deck outside; below any land elsewhere.</summary>
        public float Support(float x, float z)
        {
            if (Indoors(x, z)) return floor;
            return Mathf.Abs(x) < deckHalfWidth && z <= -halfDepth && z > -halfDepth - deck ? floor : float.NegativeInfinity;
        }

        public bool Blocked(float x, float z, float girth)
        {
            float ax = Mathf.Abs(x), az = Mathf.Abs(z);
            if (ax > halfWidth + girth || az > halfDepth + girth) return false;
            if (ax < halfWidth - wall - girth && az < halfDepth - wall - girth) return false;
            // The doorway, in the front wall.
            return !(z < 0f && ax < halfWidth - wall - girth && Mathf.Abs(x - doorX) < doorWidth / 2f - girth * .5f);
        }
    }
}
