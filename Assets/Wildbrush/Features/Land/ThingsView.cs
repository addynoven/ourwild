using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.World;

namespace Wildbrush.Land
{
    /// <summary>The piers, boats and lighthouses on stage: boats bob and row, lamps turn.</summary>
    public sealed class ThingsView
    {
        private sealed class Shown
        {
            public GameObject Root;
            public Transform OarLeft, OarRight, Beam;
            public GameObject Glow;
            public int At;
        }

        private readonly Kit kit;
        private readonly Transform root;
        private readonly List<Shown> shown = new List<Shown>();
        private readonly List<Mesh> own = new List<Mesh>();

        public ThingsView(Kit kit, Transform root)
        {
            this.kit = kit;
            this.root = root;
        }

        public void Build(WorldData world)
        {
            foreach (Shown s in shown) Object.Destroy(s.Root);
            shown.Clear();
            foreach (Mesh mesh in own) Object.Destroy(mesh);
            own.Clear();
            for (int i = 0; i < world.Things.Count; i++)
            {
                Thing t = world.Things[i];
                var s = new Shown { At = i, Root = new GameObject(t.Kind.ToString()) };
                Transform at = s.Root.transform;
                at.SetParent(root, false);
                shown.Add(s);
                switch (t.Kind)
                {
                    case ThingKind.Pier:
                        at.SetPositionAndRotation(new Vector3(t.X, Things.DeckHeight, t.Z), Quaternion.Euler(0, t.Yaw, 0));
                        Things.Way(t.Yaw, out float wx, out float wz);
                        Thing pier = t;
                        Mesh deck = ThingModels.Pier(t.Length, z => world.Height(pier.X + wx * z, pier.Z + wz * z) - Things.DeckHeight, 510 + i);
                        own.Add(deck);
                        Kit.Show(at, "Deck", deck, kit.Timber);
                        Glow(at, ThingModels.PierLamp(t.Length), 1.3f, .55f);
                        break;
                    case ThingKind.Boat:
                        Kit.Show(at, "Hull", kit.Boat, kit.Timber);
                        s.OarRight = Kit.Show(at, "Oar", kit.Oar, kit.Timber).transform;
                        s.OarLeft = Kit.Show(at, "Oar", kit.Oar, kit.Timber).transform;
                        break;
                    case ThingKind.Lighthouse:
                        float ground = Mathf.Max(world.Height(t.X, t.Z), WorldData.WaterLevel);
                        at.SetPositionAndRotation(new Vector3(t.X, ground, t.Z), Quaternion.Euler(0, t.Yaw, 0));
                        Kit.Show(at, "Rock", kit.LighthouseRock, kit.Stone);
                        Kit.Show(at, "Tower", kit.Tower, kit.Paintwork);
                        Kit.Show(at, "Lamp", kit.Lamp, kit.LampGlass);
                        s.Beam = Kit.Show(at, "Beam", kit.Beams, kit.Beam).transform;
                        s.Glow = Glow(at, Vector3.up * ThingModels.LampHeight, 7.5f, .45f);
                        break;
                }
            }
        }

        private GameObject Glow(Transform parent, Vector3 at, float size, float strength)
        {
            var wisps = new List<Wisp>
            {
                new Wisp { X = at.x, Y = at.y, Z = at.z, Width = size, Height = size, R = 1f, G = .72f, B = .42f, A = strength },
                new Wisp { X = at.x, Y = at.y, Z = at.z, Width = size * .35f, Height = size * .35f, R = 1f, G = .92f, B = .70f, A = Mathf.Min(1f, strength * 1.8f) }
            };
            Mesh mesh = Meshes.Wisps(wisps);
            own.Add(mesh);
            return Kit.Show(parent, "Glow", mesh, kit.Glow);
        }

        /// <summary>Once a frame. <paramref name="rowing"/> is the boat being rowed (number plus one).</summary>
        public void Live(WorldData world, int rowing, float stroke, float pull, float beacon)
        {
            Shader.SetGlobalFloat("_Beacon", beacon);
            float now = Time.time;
            foreach (Shown s in shown)
            {
                if (s.At >= world.Things.Count) continue;
                Thing t = world.Things[s.At];
                if (t.Kind == ThingKind.Boat)
                {
                    float seed = s.At * 2.1f;
                    s.Root.transform.SetPositionAndRotation(
                        new Vector3(t.X, WorldData.WaterLevel + .07f + Mathf.Sin(now * 1.3f + seed) * .03f, t.Z),
                        Quaternion.Euler(Mathf.Sin(now * .9f + seed) * .9f, t.Yaw, Mathf.Sin(now * 1.1f + seed * 3f) * 1.6f));
                    bool held = rowing == s.At + 1;
                    float turn = stroke * Mathf.PI * 2f;
                    // At rest the oars lie back along the sides.
                    float swing = held ? Mathf.Lerp(62f, -Mathf.Cos(turn) * 34f, pull) : 74f;
                    float dip = held ? Mathf.Lerp(-2f, 8f + Mathf.Sin(turn) * 12f, pull) : -3f;
                    Vector3 lock_ = ThingModels.Oarlock;
                    s.OarRight.localPosition = lock_;
                    s.OarRight.localRotation = Quaternion.Euler(0, swing, -dip);
                    s.OarLeft.localPosition = new Vector3(-lock_.x, lock_.y, lock_.z);
                    s.OarLeft.localRotation = Quaternion.Euler(0, 180f - swing, -dip);
                }
                else if (t.Kind == ThingKind.Lighthouse)
                {
                    s.Beam.gameObject.SetActive(beacon > .01f);
                    s.Beam.localRotation = Quaternion.Euler(0, now * 14f % 360f, 0);
                    s.Glow.SetActive(beacon > .5f);
                }
            }
        }
    }
}
