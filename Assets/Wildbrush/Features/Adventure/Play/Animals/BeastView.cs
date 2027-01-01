using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using Wildbrush.Core;
using Wildbrush.Scenery;

namespace Wildbrush.Adventure.Play.Wild
{
    /// <summary>The clips of one animal: each has a time of its own, set by hand, and they fade into one another.</summary>
    internal sealed class ClipPlayer : IDisposable
    {
        private sealed class One
        {
            public AnimationClipPlayable Clip;
            public float Length, Time, Weight, Rate;
            public bool Round;
        }

        private readonly Dictionary<string, One> clips = new Dictionary<string, One>(StringComparer.OrdinalIgnoreCase);
        private readonly List<One> all = new List<One>();
        private PlayableGraph graph;
        private AnimationMixerPlayable mixer;
        private One now;
        private float fade = .25f;

        public ClipPlayer(GameObject shown, Model model)
        {
            if (model.Actions.Count == 0) return;
            Animator animator = shown.GetComponentInChildren<Animator>(true);
            if (animator == null) animator = shown.AddComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create(model.Name);
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            mixer = AnimationMixerPlayable.Create(graph, model.Actions.Count);
            AnimationPlayableOutput.Create(graph, "Beast", animator).SetSourcePlayable(mixer);
            foreach (KeyValuePair<string, AnimationClip> action in model.Actions)
            {
                var one = new One { Clip = AnimationClipPlayable.Create(graph, action.Value), Length = Mathf.Max(.05f, action.Value.length) };
                graph.Connect(one.Clip, 0, mixer, all.Count);
                clips[action.Key] = one;
                all.Add(one);
            }
            graph.Play();
        }

        public bool Has(string clip) => clips.ContainsKey(clip);
        public float Length(string clip) => clips.TryGetValue(clip, out One one) ? one.Length : 1f;

        /// <summary>Round and round at this rate. From its beginning when it was not running, except a gait, which goes on in step.</summary>
        public void Round(string clip, float rate, float over = .25f, bool instep = false)
        {
            if (!clips.TryGetValue(clip, out One one)) return;
            if (one != now)
            {
                if (instep && now != null && now.Round) one.Time = now.Time / now.Length * one.Length;
                else if (one.Weight < .05f) one.Time = 0f;
                now = one;
                fade = over;
            }
            one.Round = true;
            one.Rate = rate;
        }

        /// <summary>Exactly this far into it, 0 to 1.</summary>
        public void At(string clip, float part, float over = .25f)
        {
            if (!clips.TryGetValue(clip, out One one)) return;
            if (one != now)
            {
                now = one;
                fade = over;
            }
            one.Round = false;
            one.Time = Mathf.Clamp01(part) * (one.Length - .001f);
        }

        /// <summary>Its pose at once, without a fade.</summary>
        public void Snap() => fade = 0f;

        /// <summary>Time goes on; <paramref name="show"/> false keeps the bones as they are.</summary>
        public void Tick(float dt, bool show)
        {
            if (!graph.IsValid() || now == null) return;
            float step = fade <= 0f ? 1f : dt / fade, total = 0f;
            foreach (One one in all)
            {
                one.Weight = Mathf.MoveTowards(one.Weight, one == now ? 1f : 0f, step);
                if (one.Round && one.Weight > 0f) one.Time = Mathf.Repeat(one.Time + dt * one.Rate, one.Length);
                total += one.Weight;
            }
            if (!show) return;
            for (int i = 0; i < all.Count; i++)
            {
                all[i].Clip.SetTime(all[i].Time);
                mixer.SetInputWeight(i, total > 0f ? all[i].Weight / total : 0f);
            }
            graph.Evaluate(0f);
        }

        public void Dispose()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }

    /// <summary>One animal on stage. Kept and used again for the next of its kind.</summary>
    internal sealed class BeastView : IDisposable
    {
        private const int Glows = 5;

        public readonly string Name;
        private readonly Transform root;
        private readonly ClipPlayer clips;
        private readonly List<(Renderer renderer, int lod)> renderers = new List<(Renderer, int)>();
        private readonly int lods;
        private readonly Transform head, eyes;
        private readonly Vector3 eyesAt;
        // The cards of a glow have their size and strength in the mesh, not from the transform.
        private readonly Mesh[] glows = new Mesh[Glows];
        private readonly Mesh bright;
        private readonly MeshFilter shines;
        private int gait, level = -1;
        private float shine, blink = 3f, late;
        private bool seen, bodiless;
        // The bear: its neck and head, moved on top of its clips when it takes someone in.
        private readonly Transform neck, neckTip;
        private static Material coat;

        public BeastView(Model model, Transform parent, Kit kit)
        {
            Name = model.Name;
            root = new GameObject(model.Name).transform;
            root.SetParent(parent, false);
            GameObject shown = Models.Spawn(model, root);
            lods = model.Lods.Count;
            foreach (Renderer renderer in shown.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = renderer is SkinnedMeshRenderer skin ? skin.sharedMesh : renderer.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
                if (mesh == null) continue;
                int lod = Mathf.Min(ModelNames.Lod(mesh.name), lods - 1);
                // Models.Spawn dresses only the level it was asked for.
                foreach (ModelPart part in model.Lods[lod])
                    if (part.Mesh == mesh)
                        renderer.sharedMaterials = part.Materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                renderers.Add((renderer, lod));
            }
            clips = new ClipPlayer(shown, model);
            if (model.Name == "Bear")
            {
                Wear();
                foreach (Transform bone in shown.GetComponentsInChildren<Transform>(true))
                    if (bone.name == "Neck1") neck = bone;
                    else if (bone.name == "Neck3") neckTip = bone;
            }

            foreach (Transform bone in shown.GetComponentsInChildren<Transform>(true))
                if (bone.name == "Head")
                    head = bone;
            if (model.Name != "Fox" && model.Name != "Deer" && model.Name != "Stag") return;
            bool fox = model.Name == "Fox";
            for (int i = 0; i < Glows; i++) glows[i] = Glow(fox ? .032f : .06f, .075f, (i + 1f) / Glows);
            bright = Glow(.036f, .12f, 1f);
            eyes = Kit.Show(root, "Eyes", glows[0], kit.Glow).transform;
            shines = eyes.GetComponent<MeshFilter>();
            eyesAt = model.Name == "Fox" ? new Vector3(0f, .025f, .07f) : new Vector3(0f, .05f, .1f);
            eyes.gameObject.SetActive(false);
        }

        /// <summary>The bear's own coat; where that shader cannot be drawn it keeps the plain one.</summary>
        private void Wear()
        {
            if (coat == null)
            {
                Shader own = Resources.Load<Shader>("Bear");
                if (own == null || !own.isSupported) return;
                coat = new Material(own);
            }
            foreach ((Renderer renderer, int _) in renderers)
            {
                var all = new Material[renderer.sharedMaterials.Length];
                for (int i = 0; i < all.Length; i++) all[i] = coat;
                renderer.sharedMaterials = all;
            }
        }

        /// <summary>
        /// Standing and looking, for the first seconds: the head comes up, goes slowly from side to side, and
        /// the nose works in small lifts. Big enough to see across a clearing.
        /// </summary>
        private void TakesIn(Beast b)
        {
            if (neck == null || head == null || neckTip == null || b.Mood != Mood.Look || b.Speed > .1f || b.For > 7f) return;
            float share = Mathf.SmoothStep(0f, 1f, b.For / 1.4f) * Mathf.SmoothStep(0f, 1f, (7f - b.For) / 1.4f);
            float sniff = Mathf.SmoothStep(0f, 1f, b.For - 3f) * Mathf.Max(0f, Mathf.Sin(b.For * 7f));
            Vector3 side = root.right, up = root.up;
            neck.rotation = Quaternion.AngleAxis(-22f * share, side) * Quaternion.AngleAxis(24f * share * Mathf.Sin(b.For * 1.2f), up) * neck.rotation;
            neckTip.rotation = Quaternion.AngleAxis(-8f * share, side) * neckTip.rotation;
            head.rotation = Quaternion.AngleAxis(-(8f + 14f * sniff) * share, side) * head.rotation;
        }

        public void Begin(Beast b)
        {
            gait = 0;
            level = -1;
            shine = 0f;
            late = 1f;
            seen = false;
            root.gameObject.SetActive(true);
            Place(b, 0f);
        }

        public void Hide() => root.gameObject.SetActive(false);

        /// <summary>For staged pictures: drawn on this layer, so that it can be drawn alone.</summary>
        internal void OnLayer(int layer)
        {
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = layer;
        }

        public void Tick(Beast b, float dt, float dark)
        {
            Place(b, dt);
            Choose(b);
            if (!seen) clips.Snap();
            Level(b);
            // Those far off, or behind one, keep their bones still for longer.
            late += dt;
            bool visible = !seen || b.Far < 18f;
            if (!visible)
                foreach ((Renderer renderer, int _) in renderers)
                    visible |= renderer.enabled && renderer.isVisible;
            bool show = !bodiless && visible && late >= (b.Far < 40f ? 0f : b.Far < 80f ? .04f : .09f) || !seen;
            clips.Tick(dt, show);
            if (show)
            {
                late = 0f;
                TakesIn(b);
            }
            seen = true;
            if (eyes != null) Eyes(b, dt, dark);
        }

        private void Place(Beast b, float dt)
        {
            Vector3 at = b.At;
            // Between two of its rarer steps it glides on.
            if (b.Mood != Mood.Fly && b.Speed > 0f && b.Lag > 0f)
                at += new Vector3(Mathf.Sin(b.Yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(b.Yaw * Mathf.Deg2Rad)) * (b.Speed * b.Lag);
            if (b.Species == Species.Duck && b.Mood != Mood.Fly) at.y += Mathf.Sin(Time.time * 2.1f + b.Seed * 9f) * .012f;
            // Low animals lie along the slope, tall ones stand half upright on it.
            float along = b.Species == Species.Deer ? .55f : .9f;
            Quaternion tilt = Quaternion.FromToRotation(Vector3.up, Vector3.Lerp(Vector3.up, b.Up, along));
            float lean = b.Mood == Mood.Fly ? 0f : Mathf.Clamp(-b.Turning * b.Speed * .018f, -9f, 9f);
            Quaternion turn = tilt * Quaternion.Euler(0f, b.Yaw, lean);
            if (dt <= 0f) root.SetPositionAndRotation(at, turn);
            else root.SetPositionAndRotation(at, Quaternion.Slerp(root.rotation, turn, 1f - Mathf.Exp(-16f * dt)));
        }

        /// <summary>The clip for what it does now, played by its speed.</summary>
        private void Choose(Beast b)
        {
            if (b.Mood == Mood.Fly)
            {
                if (b.For < .85f && b.Air < .5f) clips.At("TakeOff", b.For / .87f, .12f);
                else if (b.AirLeft < 1f) clips.At("Land", 1f - b.AirLeft, .2f);
                else clips.Round("Fly", b.Air < .3f ? 1.15f : .95f, .2f);
                return;
            }
            if (b.Mood == Mood.Hop)
            {
                clips.At("Hop", b.For / .6f, .08f);
                return;
            }
            if (b.Species == Species.Duck)
            {
                if (b.Speed > .06f) clips.Round("Swim", .6f + b.Speed);
                else clips.Round("Idle", 1f, .4f);
                return;
            }
            if (b.Species == Species.Owl || b.Species == Species.Songbird)
            {
                clips.Round("Idle", 1f, .2f);
                return;
            }
            if (b.Down > 0f && clips.Has(b.Pose))
            {
                gait = 0;
                if (b.Down >= 1f && b.Mood == Mood.Curl && clips.Has("Curl")) clips.Round("Curl", .7f, 1.1f);
                else if (b.Down >= 1f && b.Mood == Mood.Beg && clips.Has("Beg")) clips.Round("Beg", 1f, .4f);
                else clips.At(b.Pose, b.Down, .35f);
                return;
            }
            // Turning on the spot takes steps too.
            float speed = Mathf.Max(b.Speed, Mathf.Abs(b.Turning) * Mathf.Deg2Rad * b.Nature.Girth * .8f);
            int was = gait;
            gait = b.Nature.Gait(speed, gait, out float rate);
            if (gait > 0)
            {
                string clip = gait == 1 ? "Walk" : gait == 2 && clips.Has("Trot") ? "Trot" : "Run";
                clips.Round(clip, Mathf.Clamp(rate, .4f, 2.2f), .25f, was > 0);
                return;
            }
            switch (b.Mood)
            {
                case Mood.Look: clips.Round("Look", 1f, .4f); break;
                case Mood.Graze:
                case Mood.Drink: clips.Round("Graze", b.Mood == Mood.Drink ? .8f : 1f, .45f); break;
                case Mood.Stand: clips.At("StandUp", b.For / clips.Length("StandUp"), .3f); break;
                case Mood.Growl: clips.At("Growl", b.For / clips.Length("Growl")); break;
                case Mood.Eat: clips.Round(clips.Has("Eat") ? "Eat" : "Graze", 1f, .4f); break;
                case Mood.Sleep: clips.Round(clips.Has("Sleep") ? "Sleep" : "Idle", 1f, 1.4f); break;
                case Mood.Play: clips.Round("Play", 1f, .3f); break;
                default: clips.Round("Idle", 1f, .45f); break;
            }
        }

        private void Level(Beast b)
        {
            bodiless = b.Mood == Mood.Eyes;
            int want = bodiless ? 99 : b.Far < (level == 0 ? 24f : 20f) ? 0 : b.Far < (level == 1 ? 66f : 58f) ? 1 : 2;
            if (!bodiless) want = Mathf.Min(want, lods - 1);
            if (want == level) return;
            level = want;
            foreach ((Renderer renderer, int lod) in renderers) renderer.enabled = lod == level;
        }

        /// <summary>Eyes that catch the last light when they look at one; now and then they close.</summary>
        private void Eyes(Beast b, float dt, float dark)
        {
            bool only = b.Mood == Mood.Eyes;
            float want = only ? b.Timer > .35f ? 1f : 0f
                : b.Down < 1f || b.Mood == Mood.Sit || b.Mood == Mood.Beg ? dark * Mathf.InverseLerp(7f, 16f, b.Far) * Mathf.InverseLerp(60f, 40f, b.Far) * .7f : 0f;
            shine = Mathf.MoveTowards(shine, want, dt * (only ? 2.8f : 1.5f));
            blink -= dt;
            if (blink < -.16f) blink = 2f + 4f * Mathf.PerlinNoise(Time.time, b.Seed * 7f);
            bool on = shine > .02f && blink > 0f;
            if (eyes.gameObject.activeSelf != on) eyes.gameObject.SetActive(on);
            if (!on) return;
            Vector3 at = head != null && !only ? head.position : root.position + root.up * .36f + root.forward * .22f;
            eyes.position = at + root.rotation * eyesAt;
            Mesh now = only && shine > .9f ? bright : glows[Mathf.Clamp(Mathf.CeilToInt(shine * Glows) - 1, 0, Glows - 1)];
            if (shines.sharedMesh != now) shines.sharedMesh = now;
        }

        private static Mesh Glow(float apart, float size, float strength) => Meshes.Wisps(new[]
        {
            new Wisp { X = -apart, Width = size, Height = size * .8f, R = .95f, G = .82f, B = .42f, A = strength },
            new Wisp { X = apart, Width = size, Height = size * .8f, R = .95f, G = .82f, B = .42f, A = strength }
        });

        public void Dispose()
        {
            clips.Dispose();
            foreach (Mesh glow in glows) UnityEngine.Object.Destroy(glow);
            UnityEngine.Object.Destroy(bright);
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
        }
    }
}
