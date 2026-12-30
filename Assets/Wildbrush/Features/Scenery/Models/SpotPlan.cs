using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Scenery
{
    public enum SpotKind { Pine, Grass, Bush, Rock, Log, Tent, Campfire, Tuft, Reed, Flower, Mushroom, Seat }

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
        public static readonly Vector2 Cabin = new Vector2(4f, -4f), Fire = new Vector2(-8f, -2f),
            Tent = new Vector2(-12f, 2f), Clearing = new Vector2(16f, 14f);
        public const float ClearingRadius = 11f;

        public readonly List<SpotThing> Things = new List<SpotThing>();

        /// <summary>Where the lake begins: water is south of this.</summary>
        public static float Shore(float x) => -9f + (Noise.Value(x * .11f, 3.7f) - .5f) * 4f * Mathf.Clamp01((Mathf.Abs(x - Cabin.x) - 7f) / 8f);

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

        /// <summary>Room kept free round the built things; the cabin looks south, its deck over the water.</summary>
        private static bool Taken(float x, float z, float margin)
        {
            if (Mathf.Abs(x - Cabin.x) < 6f + margin && z > Cabin.y - 7f - margin && z < Cabin.y + 3f + margin) return true;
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
            Put(SpotKind.Seat, Fire.x - .4f, Fire.y + 1.7f, 8f, .7f);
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
                Put(SpotKind.Tuft, x, z, yaw, scale * 1.5f, .03f);
            }
            for (int i = 0; i < 260; i++)
            {
                float x = Next(-32f, 32f), off = Next(-.6f, .7f), scale = Next(.7f, 1.2f), yaw = Next(0f, 360f);
                // In clumps, and none before the deck.
                if (Mathf.Abs(x - Cabin.x) < 6.5f || Noise.Value(x * .3f, 9f) < .5f) continue;
                Put(SpotKind.Reed, x, Shore(x) + off, yaw, scale, .08f);
            }
            for (int i = 0; i < 140; i++)
            {
                float x = Clearing.x + Next(-12f, 12f), z = Clearing.y + Next(-12f, 12f);
                Put(SpotKind.Flower, x, z, Next(0f, 360f), Next(.8f, 1.2f), .02f);
            }
            int trees = plan.Things.FindAll(t => t.Kind == SpotKind.Pine).Count, mushrooms = 0;
            for (int i = 0; i < plan.Things.Count && mushrooms < 40 && trees > 0; i += 7)
            {
                SpotThing tree = plan.Things[i];
                if (tree.Kind != SpotKind.Pine) continue;
                Put(SpotKind.Mushroom, tree.At.x + Next(-1f, 1f), tree.At.z + Next(-1f, 1f), Next(0f, 360f), Next(.7f, 1.3f), .01f);
                mushrooms++;
            }
            for (int i = 0; i < 130; i++)
            {
                float x = Next(-35f, 35f), off = Next(-1.2f, .9f), z = Shore(x) + off, scale = Next(.3f, 1.3f);
                if (Mathf.Abs(x - Cabin.x) < 6f) continue;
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
                else if (t.Kind == SpotKind.Bush || t.Kind == SpotKind.Log || t.Kind == SpotKind.Seat || t.Kind == SpotKind.Rock) Blob(at, 1.3f * t.Scale, .6f);
                else if (t.Kind == SpotKind.Tent) Blob(at, 2.2f, .8f);
            }
            for (float x = -3.5f; x <= 3.5f; x += 1f) Blob(Cabin + new Vector2(x, 0), 4.2f, .7f);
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

    /// <summary>A box of the cabin's plan, in its own metres.</summary>
    [System.Serializable]
    public struct PlanBox
    {
        public string name;
        public float x0, x1, y0, y1, z0, z1, y; // a floor has only its height y

        public PlanBox(float x0, float x1, float z0, float z1, float y0, float y1) : this()
        {
            this.x0 = x0; this.x1 = x1; this.z0 = z0; this.z1 = z1; this.y0 = y0; this.y1 = y1; y = y1;
        }

        public bool Over(float x, float z) => x >= x0 && x <= x1 && z >= z0 && z <= z1;
    }

    [System.Serializable]
    public struct PlanSpot
    {
        public string name;
        public float x, y, z, yaw, openYawDegrees;
    }

    /// <summary>
    /// The cabin as the walker needs it, read from the cabin part's plan.json: metres round its origin on the
    /// ground, z towards the lake. The walking rule is the plan's: a floor or box more than a step above the
    /// feet and lower than the eye blocks. Without a plan a plain room with the same walls is used.
    /// </summary>
    [System.Serializable]
    public sealed class CabinShape
    {
        public const float MaxStep = .42f, Eye = 1.65f;
        public PlanBox[] floors, walls, furniture;
        public PlanSpot[] sit, lamps, places, stools;
        public PlanSpot door;

        public static CabinShape Read(string json)
        {
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    CabinShape read = JsonUtility.FromJson<CabinShape>(json);
                    if (read?.floors != null && read.floors.Length > 0) return read.Whole();
                    Debug.LogWarning("cabin plan has no floors: left out");
                }
                catch (System.ArgumentException e) { Debug.LogWarning("cabin plan not read: " + e.Message); }
            }
            return Plain();
        }

        private CabinShape Whole()
        {
            walls ??= new PlanBox[0];
            furniture ??= new PlanBox[0];
            sit ??= new PlanSpot[0];
            lamps ??= new PlanSpot[0];
            places ??= new PlanSpot[0];
            stools ??= new PlanSpot[0];
            return this;
        }

        private static CabinShape Plain() => new CabinShape
        {
            floors = new[] { new PlanBox(-3.8f, 3.8f, -2.8f, 2.8f, .5f, .6f), new PlanBox(3.6f, 4.1f, 1.5f, 2.45f, .5f, .6f),
                new PlanBox(-4.2f, 5.4f, 3.03f, 6.8f, .46f, .56f), new PlanBox(4.03f, 5.4f, 0f, 3.03f, .46f, .56f) },
            walls = new[] { new PlanBox(-4.03f, 4.03f, 2.8f, 3.03f, 0f, 3.2f), new PlanBox(-4f, 4f, -3.03f, -2.8f, 0f, 3.2f),
                new PlanBox(-4.03f, -3.8f, -3f, 3f, 0f, 3.2f), new PlanBox(3.8f, 4.03f, -3f, 1.5f, 0f, 3.2f),
                new PlanBox(3.8f, 4.03f, 2.45f, 3f, 0f, 3.2f) },
            furniture = new[] { new PlanBox(-2f, .12f, -.48f, .48f, .6f, 1.5f) },
            sit = new[] { new PlanSpot { name = "sofa", x = -1f, y = 1.05f, z = .1f } },
            lamps = new[] { new PlanSpot { name = "kitchen", x = 2.2f, y = 2.27f, z = -1.95f }, new PlanSpot { name = "door", x = 4.2f, y = 2.47f, z = 1.28f } },
            places = new PlanSpot[0], stools = new PlanSpot[0],
            door = new PlanSpot { x = 4f, y = .6f, z = 2.435f, openYawDegrees = -100f }
        };

        public bool Indoors(float x, float z) => Mathf.Abs(x) < 3.8f && Mathf.Abs(z) < 2.8f;

        /// <summary>The highest floor here that feet at this height can stand on; below any land where none.</summary>
        public float Support(float x, float z, float feet)
        {
            float best = float.NegativeInfinity;
            foreach (PlanBox f in floors)
                if (f.y <= feet + MaxStep + 1e-4f && f.y > best && f.Over(x, z)) best = f.y;
            return best;
        }

        /// <summary>The lowest floor overhead, or infinity.</summary>
        public float Ceiling(float x, float z, float feet)
        {
            float best = float.PositiveInfinity;
            foreach (PlanBox f in floors)
                if (f.y > feet + MaxStep && f.y < best && f.Over(x, z)) best = f.y;
            return best;
        }

        public bool Blocked(float x, float z, float feet, float girth)
        {
            foreach (PlanBox f in floors)
                if (f.y > feet + MaxStep && f.y < feet + Eye && f.Over(x, z)) return true;
            return Hits(walls, x, z, feet, girth) || Hits(furniture, x, z, feet, girth);
        }

        private static bool Hits(PlanBox[] boxes, float x, float z, float feet, float girth)
        {
            foreach (PlanBox b in boxes)
            {
                if (b.y1 <= feet + MaxStep || b.y0 >= feet + Eye) continue;
                float dx = x - Mathf.Clamp(x, b.x0, b.x1), dz = z - Mathf.Clamp(z, b.z0, b.z1);
                if (dx * dx + dz * dz < girth * girth) return true;
            }
            return false;
        }
    }
}
