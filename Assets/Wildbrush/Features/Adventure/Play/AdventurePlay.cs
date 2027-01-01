using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Explore;
using Wildbrush.Land;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// One adventure being played: the state, the parts, and what they share. Start one with
    /// <see cref="New"/> or <see cref="Continue"/>.
    /// </summary>
    public sealed partial class AdventurePlay : IAdventure
    {
        private readonly List<Part> parts;
        /// <summary>How many of them have begun.</summary>
        private int begun;
        private readonly List<Happening> waiting = new List<Happening>();
        private readonly List<Happening> afar = new List<Happening>();
        private readonly List<(string page, Key key)> pageKeys = new List<(string, Key)>();
        private Offer offer;
        private bool offered;
        private readonly Dawn dawn = new Dawn();
        private float second;

        /// <summary>The adventure now being played, or null.</summary>
        public static AdventurePlay Current { get; private set; }

        public StudioScreen Studio { get; private set; }
        public Kit Kit { get; }
        public AdventureState State { get; }
        public Player Me => State.Me;
        public WorldData World => Studio.World;
        public WorldView Land => Studio.View;
        public Explorer Walker => Studio.Walker;
        public Camera Camera => Studio.View3;
        /// <summary>Everything made in the scene hangs under this and goes with it.</summary>
        public Transform Root { get; private set; }
        /// <summary>Still things drawn in one go, for all parts. A part that takes things away has an Instances of its own.</summary>
        public Instances Props { get; } = new Instances();
        /// <summary>The four real lights all parts share.</summary>
        public Lamps Lamps { get; private set; }
        /// <summary>For anything random that need not be the same twice.</summary>
        public System.Random Random { get; } = new System.Random();
        public float Hour => World.Hour;
        public bool Night => World.Hour < 5.5f || World.Hour >= 20.5f;
        /// <summary>This frame's keys, for a part with a key of its own. Null on a phone.</summary>
        public Keyboard Keys { get; private set; }
        public Mouse Mouse { get; private set; }

        private AdventurePlay(Kit kit, AdventureState state)
        {
            Kit = kit;
            State = state;
            parts = Parts.Make();
            foreach (Part part in parts) part.Play = this;
            foreach (KeyValuePair<string, (Key key, Pages.Maker make, bool turns)> page in Pages.All)
                if (page.Value.key != Key.None)
                    pageKeys.Add((page.Key, page.Value.key));
        }

        /// <summary>Set out in a made world. <paramref name="path"/>: its file, written over.</summary>
        public static AdventurePlay New(StudioScreen studio, Kit kit, WorldData world, string code, int players, string path)
        {
            AdventureState state = AdventureState.Begin(code, players);
            // A new map has its boat where the ferry lamp needs it: nobody who comes in later moors another.
            state.Known.Add("lights_2_boat");
            return Start(studio, kit, world, state, path);
        }

        /// <summary>Go on where it was left. Throws what WorldStore.Load throws for a broken file.</summary>
        private static (string path, DateTime written, Task<WorldData> task) early;

        /// <summary>
        /// Begin to read a kept world on a thread of its own, so that <see cref="Continue"/> need not stand still for
        /// it: a large world takes some 50 to 80 ms. A browser has no threads, and reads when asked.
        /// </summary>
        public static void ReadAhead(string path)
        {
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            early = (path, File.GetLastWriteTimeUtc(path), Task.Run(() => WorldStore.Load(path)));
#endif
        }

        /// <summary>The world read ahead, if it is of this file as it still stands, and only once; else read now.</summary>
        private static WorldData Taken(string path)
        {
            (string read, DateTime written, Task<WorldData> task) = early;
            early = default;
            return task != null && read == path && written == File.GetLastWriteTimeUtc(path)
                ? task.GetAwaiter().GetResult()
                : WorldStore.Load(path);
        }

        public static AdventurePlay Continue(StudioScreen studio, Kit kit, string path)
        {
            WorldData world = Taken(path) ?? throw new FileNotFoundException(path);
            AdventureState state = world.Blocks.TryGetValue(AdventureState.Block, out byte[] block) ? AdventureState.Read(block) : new AdventureState();
            // An adventure from before the ferry had a boat of its own: once, so one carried off stays the only one.
            if (!state.Known.Contains("lights_4_lit") && state.Known.Add("lights_2_boat")) LightWater.Moor(world);
            return Start(studio, kit, world, state, path);
        }

        private static AdventurePlay Start(StudioScreen studio, Kit kit, WorldData world, AdventureState state, string path)
        {
            var play = new AdventurePlay(kit, state);
            studio.BeginAdventure(world, path, play);
            return play;
        }

        /// <summary>Another part by what it can do, or null.</summary>
        public T Get<T>() where T : class
        {
            foreach (Part part in parts)
                if (!part.Off && part is T wanted)
                    return wanted;
            return null;
        }

        /// <summary>Tell all parts. They hear it at the end of this frame, in order.</summary>
        public void Tell(string what, string which = "", float amount = 1f, Vector3? at = null) =>
            waiting.Add(new Happening(what, which, amount, at ?? (Walker != null ? Walker.Position : Vector3.zero)));

        /// <summary>
        /// Something a friend did, when playing together: the parts hear it, but it changes nothing shared (that comes
        /// by itself) and never holds the walker still.
        /// </summary>
        internal void TellAfar(string what, string which, float amount, Vector3 at) => afar.Add(new Happening(what, which, amount, at));

        /// <summary>True while the parts hear what a friend did.</summary>
        public bool HearingAfar { get; private set; }

        /// <summary>Playing together, the night waits until all lie in bed.</summary>
        public bool MaySleep() => Get<Together>()?.MaySleep() ?? true;

        /// <summary>A soft line in the middle of the screen.</summary>
        public void Say(string words, float seconds = 2.5f) => Studio.Tell(words, seconds);

        /// <summary>Open one of <see cref="Pages"/>. <paramref name="about"/>: a <see cref="Station"/> for "craft", an id for others.</summary>
        public bool Open(string page, object about = null)
        {
            if (Studio.PageOpen || Studio.Asleep || !Pages.All.TryGetValue(page, out (Key key, Pages.Maker make, bool turns) one)) return false;
            Studio.Show(() => one.make(this, about), one.turns ? Key.None : one.key);
            Tell("opened", page);
            return true;
        }

        /// <summary>
        /// Into the bag, or what does not fit into the store when at home. Says how many were taken and tells
        /// everyone "gained".
        /// </summary>
        public int Gain(string item, int count = 1, Vector3? at = null)
        {
            int got = Me.Bag.Add(item, count);
            if (got < count && (Get<ICabin>()?.Inside ?? false)) got += State.Store.Add(item, count - got);
            if (got > 0)
            {
                State.Note(item, got);
                Tell("gained", item, got, at);
            }
            if (got < count) Say("The bag is full");
            return got;
        }

        /// <summary>
        /// Gain for what is taken from the land and the water: better tools, the basket and bait bring more
        /// (<see cref="Perks.Yield"/>). Say here what one would get with bare hands.
        /// </summary>
        public int Gather(string item, int count = 1, Vector3? at = null)
        {
            float more = count * Perks.Yield(State, item);
            return Gain(item, Mathf.Max(1, Mathf.FloorToInt(more + (float)Random.NextDouble())), at);
        }

        /// <summary>How much of a meal's kindness there is now: 0, or a share like .1 ("walk", "eyes", "bite", "hands", "strong", "night", "quiet").</summary>
        public float Kind(string id) => State.Kind(id, World.Hour);

        /// <summary>
        /// How well the walker aims at this: metres, plus more the further it is from the middle of the view.
        /// Infinity beyond <paramref name="within"/> or behind.
        /// </summary>
        public float Aim(Vector3 at, float within = 2.6f)
        {
            Vector3 to = at - Walker.Eye;
            float far = to.magnitude;
            if (far > within + 1.2f || new Vector2(at.x - Walker.Position.x, at.z - Walker.Position.z).magnitude > within) return float.PositiveInfinity;
            float off = Vector3.Angle(Camera.transform.forward, to);
            return off > 60f && far > .9f ? float.PositiveInfinity : far + off * .05f;
        }

        /// <summary>Run this for one part; if it fails the part is left out from now on, and only that part.</summary>
        private void Safe(Part part, Action act, string when)
        {
            if (part.Off) return;
            try { act(); }
            catch (Exception e) { Failed(part, when, e); }
        }

        private static void Failed(Part part, string when, Exception e)
        {
            part.Off = true;
            Debug.LogError($"adventure part {part.Name} left out: it failed in {when}: {e}");
        }

        void IAdventure.Begin(StudioScreen studio)
        {
            foreach (float _ in ((IAdventure)this).Beginning(studio)) { }
        }

        /// <summary>One part a step.</summary>
        IEnumerable<float> IAdventure.Beginning(StudioScreen studio)
        {
            Studio = studio;
            Current = this;
            Root = new GameObject("Adventure").transform;
            Lamps = new Lamps(Root);
            for (int i = 0; i < parts.Count; i++)
            {
                if (World.Blocks.TryGetValue("part." + parts[i].Name, out byte[] block)) parts[i] = Parts.Read(parts[i], block);
                Part part = parts[i];
                part.Play = this;
                var clock = System.Diagnostics.Stopwatch.StartNew();
                Safe(part, part.Begin, "Begin");
                begun = i + 1;
                if (clock.ElapsedMilliseconds > 25) Debug.Log($"START: part {part.Name} took {clock.ElapsedMilliseconds} ms to begin");
                yield return (i + 1f) / (parts.Count + 1);
            }
            Goals.Begin(State, World);
            ForestPath way = ForestPath.Of(World);
            if (way != null) Walker.Open = (x, z) => way.Distance(x, z) < ForestRules.PathBare;
            Tell("began", State.Code);
        }

        void IAdventure.Tick(Keyboard keys, Mouse mouse, float step)
        {
            Keys = keys;
            Mouse = mouse;
            State.Played += step;
            if ((second += step) >= 1f)
            {
                second = 0f;
                Walker.Haste = 1f + Kind("walk");
            }
            Live(step);
            offered = false;
            offer = new Offer { Far = float.PositiveInfinity };
            if (Studio.PageOpen) return;
            // From a list of our own: going through the sorted pages makes garbage in every frame.
            if (keys != null)
                for (int i = 0; i < pageKeys.Count; i++)
                    if (keys[pageKeys[i].key].wasPressedThisFrame)
                    {
                        Open(pageKeys[i].page);
                        return;
                    }
            if (Get<IHands>()?.Busy ?? false) return;
            // Written out, not through Safe: a closure for every part in every frame is garbage.
            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                if (part.Off) continue;
                try
                {
                    if (!part.Offers(out Offer one) || !(one.Far < offer.Far)) continue;
                    if (Walker.Rowing > 0 && !one.Afloat) continue;
                    offer = one;
                    offered = true;
                }
                catch (Exception e) { Failed(part, "Offers", e); }
            }
        }

        /// <summary>Under a page and in bed life goes on as always, only nobody acts: no keys, no offers.</summary>
        void IAdventure.Under(float step)
        {
            Keys = null;
            Mouse = null;
            offered = false;
            Live(step);
        }

        /// <summary>One frame of all parts, their things drawn, and what was told passed on.</summary>
        private void Live(float step)
        {
            if (dawn.Runs(World.Hour)) Morning();
            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                if (part.Off) continue;
                long from = Cost.Start();
                try { part.Tick(step); }
                catch (Exception e) { Failed(part, "Tick", e); }
                if (Cost.On) Cost.Stop(part.Name, from);
            }
            long rest = Cost.Start();
            Props.Draw(Camera);
            Lamps.Tick(Camera.transform.position);
            Cost.Stop("props and lamps", rest);
            if (afar.Count > 0) HearAfar();
            // What happens while telling is heard in the next frame.
            if (waiting.Count == 0) return;
            Happening[] now = waiting.ToArray();
            waiting.Clear();
            foreach (Happening one in now)
            {
                if (one.What == "lit" || one.What == "stoked") State.Numbers["fire"] = 1;
                Goals.Heard(State, World, one.What, one.Which, one.At.x, one.At.z);
                for (int i = 0; i < parts.Count; i++)
                {
                    Part part = parts[i];
                    if (part.Off) continue;
                    try { part.Heard(one); }
                    catch (Exception e) { Failed(part, "Heard", e); }
                }
            }
            foreach (Goal goal in Goals.Reach(State)) Tell("goal", goal.Id);
        }

        private void HearAfar()
        {
            Happening[] now = afar.ToArray();
            afar.Clear();
            TogetherShared kept = TogetherShared.Of(State);
            bool rooted = Walker != null && Walker.Rooted;
            HearingAfar = true;
            foreach (Happening one in now)
                for (int i = 0; i < parts.Count; i++)
                    Safe(parts[i], () => parts[i].Heard(one), "Heard");
            HearingAfar = false;
            if (Walker != null) Walker.Rooted = rooted;
            kept.PutInto(State);
        }

        void IAdventure.Draw()
        {
            // OnGUI comes several times a frame: no delegate for each part each time.
            for (int i = 0; i < parts.Count; i++)
            {
                Part part = parts[i];
                if (part.Off || Speaks != null && part != Speaks) continue;
                long from = Cost.Start();
                try { part.Draw(); }
                catch (Exception e) { Failed(part, "Draw", e); }
                if (Cost.On) Cost.Stop(part.Name + ", its words", from);
            }
        }

        bool IAdventure.Press()
        {
            // Hands that are at something do not also open the door behind it.
            // In a boat busy hands hold nothing up: E still gets one out.
            if (Walker.Rowing == 0 && (Get<IHands>()?.Busy ?? false)) return true;
            if (!offered || offer.Do == null) return false;
            offered = false;
            offer.Do();
            return true;
        }

        string IAdventure.Hint => offered && offer.Words != null ? "E  " + offer.Words : null;
        Vector3 IAdventure.HintAt => offer.At;

        /// <summary>A day of forty minutes: 28 of light (6 to 20 o'clock), 12 of dark.</summary>
        float IAdventure.Pace(float hour) => hour >= 6f && hour < 20f ? 120f : 72f;

        void IAdventure.Slept()
        {
            // A nap by day (the cabin's better beds) is no new day.
            float wake = Get<ICabin>()?.WakeHour ?? 7f;
            if (wake != 7f)
            {
                World.Hour = wake;
                if (dawn.Sleeps(wake)) Morning();
                return;
            }
            if (dawn.Sleeps(World.Hour)) Morning();
            Tell("slept", "", State.Day);
        }

        /// <summary>A new day, for whoever slept and whoever sat up.</summary>
        private void Morning()
        {
            // A guest's day is the host's, and comes with its clock.
            if (!(Get<Together>()?.Follows ?? false)) State.Day++;
            Tell("morning", "", State.Day);
        }

        void IAdventure.Keep()
        {
            World.Blocks[AdventureState.Block] = Get<Together>()?.Saved() ?? State.Write();
            foreach (Part part in parts)
                Safe(part, () =>
                {
                    var bytes = new MemoryStream();
                    using (var to = new BinaryWriter(bytes)) part.Write(to);
                    byte[] block = bytes.ToArray();
                    if (block.Length > 0) World.Blocks["part." + part.Name] = block;
                    else World.Blocks.Remove("part." + part.Name);
                }, "Write");
        }

        void IAdventure.End()
        {
            // A part that failed and was left out ends too: what it hung on the engine (a call before every
            // picture, a hole in the ground, a sound) would else stay for the next world.
            // Left while still beginning: what never began has nothing to take down.
            for (int i = 0; i < begun; i++)
            {
                Part part = parts[i];
                try { part.End(); }
                catch (Exception e)
                {
                    if (!part.Off) Failed(part, "End", e);
                }
            }
            if (Root != null) UnityEngine.Object.Destroy(Root.gameObject);
            // Else the last lamps and warm rooms stay lit in the next world, and the holes of its caves stay open.
            Shader.SetGlobalFloat("_SpotCount", 0f);
            Shader.SetGlobalFloat("_RoomCount", 0f);
            Shader.SetGlobalVector("_SpotsAll", Vector4.zero);
            Shader.SetGlobalVector("_RoomsAll", Vector4.zero);
            Shader.SetGlobalFloat("_HoleCount", 0f);
            Current = null;
        }
    }
}
