using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.Scenery;
using Wildbrush.Sound;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>For whoever makes weather: a part with this is heard on the roof and all around.</summary>
    public interface IRain
    {
        /// <summary>0 dry to 1 pouring.</summary>
        float Rain { get; }
    }

    /// <summary>
    /// What an adventure sounds like on top of the studio's own forest, water, wind, steps and birds: the
    /// deeds, the places, animals afar, loops of the hour, and music now and then. All sounds are made by
    /// Make~/make.py (docs/sounds.md); the rules are in Mix, Cues and Timing.
    /// </summary>
    public sealed class Sounds : Part
    {
        private struct Later
        {
            public float In, Volume;
            public string Name;
            public Vector3 At;
        }

        private const float None = 100f;
        private static Sounds current;

        private readonly float[] bedLevels = new float[Mix.Beds], spotLevels = new float[Mix.Spots];
        private readonly List<Later> later = new List<Later>(16);
        private readonly List<Plant> trees = new List<Plant>(256);
        private readonly Throttle throttle = new Throttle();
        private readonly ChopEar chop = new ChopEar();
        private readonly RodEar rod = new RodEar();
        private readonly Rare rare = new Rare();
        private readonly System.Random random = new System.Random();
        private Calls calls;
        private Voices voices;
        private Soundscape studio;
        private Dull dull;
        private Music music;
        private AudioClip[] birds;
        private Surroundings around = Surroundings.Open(12f);
        private Vector3 campfire, stove, chopAt, waterWay, knob;
        private System.Action turnOn;
        private bool campfireLit, stoveLit, cabinSeen, paged, sang;
        private int nightDay;
        private float look, listen, drip, musicWait, radioWait;
        private double clock;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("sounds", 80, () => new Sounds());

        /// <summary>
        /// For a part whose deed is not told: "cast", "splash", "reel", "fish_on", "line_gone", "water",
        /// "log_fall", "cook",
        /// "tree_crack", "tree_thump", "wood_holds". Nothing happens without an adventure; twice in one breath plays once.
        /// </summary>
        public static void Cue(string name, Vector3? at = null, float loud = .5f)
        {
            if (current == null) return;
            if (name == "line_gone") current.rod.In();
            // Strokes after which nothing gave way: no log falls. It makes no sound of its own.
            if (name == "wood_holds")
            {
                current.chop.Hush();
                return;
            }
            current.Now(name, loud, .05f, at ?? current.Play.Walker.Position);
        }

        public override void Begin()
        {
            var root = new GameObject("Sounds").transform;
            root.SetParent(Play.Root, false);
            voices = new Voices(root);
            calls = new Calls(Play.Random.Next());
            birds = new AudioClip[4];
            for (int i = 0; i < birds.Length; i++) birds[i] = Resources.Load<AudioClip>("Sound/bird_" + (i + 1));
            studio = Object.FindAnyObjectByType<Soundscape>();
            if (studio != null)
            {
                // The studio's music comes every minute or two; here it waits for its moments.
                studio.Fade(Soundscape.Layer.Music, 0f, 2f);
                music = new Music(studio, Play.Random.Next());
                dull = root.gameObject.AddComponent<Dull>();
                dull.Watch(studio);
            }
            turnOn = Radio;
            current = this;
        }

        public override void End()
        {
            if (current == this) current = null;
            if (studio != null) studio.Fade(Soundscape.Layer.Music, 1f, 4f);
        }

        public override void Tick(float step)
        {
            clock += step;
            rare.Tick(step);
            if (radioWait > 0f) radioWait -= step;
            Vector3 at = Play.Walker.Position;
            if ((listen -= step) <= 0f)
            {
                listen = 1.2f;
                Listen(at);
            }
            if ((look -= step) <= 0f)
            {
                look = .2f;
                Look(at);
            }
            around.Hour = Play.Hour;
            Mix.BedLevels(around, bedLevels);
            Mix.SpotLevels(around, spotLevels);
            voices.Loops(step, bedLevels, spotLevels, Mix.Cutoff(around));
            Deeds(step);
            Afar(step, at);
            Song(step);
        }

        private void Deeds(float step)
        {
            IHands hands = Play.Get<IHands>();
            if (hands != null)
            {
                string cue = rod.Tick(step, Play.Me.Held == "rod", hands.Busy);
                if (cue == "cast")
                {
                    Now("cast", .4f, .05f, hands.Tip);
                    After(1.05f, "splash", .3f, hands.Tip + Ahead(Play.Walker.Yaw) * 5f);
                }
                else if (cue == "reel") Now("reel", .25f, .08f, hands.Tip);
            }
            if (chop.Tick(step)) Now("log_fall", .55f, .06f, chopAt);
            for (int i = later.Count - 1; i >= 0; i--)
            {
                Later one = later[i];
                one.In -= step;
                later[i] = one;
                if (one.In > 0f) continue;
                later.RemoveAt(i);
                Now(one.Name, one.Volume, .05f, one.At);
            }
        }

        /// <summary>Animals a way off, and the drops of a cave.</summary>
        private void Afar(float step, Vector3 at)
        {
            if (around.Cave > .1f)
            {
                if ((drip -= step) > 0f) return;
                drip = Between(1.2f, 4.5f);
                voices.Play(voices.Clip("drop"), Between(.08f, .22f), Between(.8f, 1.25f), Between(-.8f, .8f), Between(0f, .3f));
                return;
            }
            Vector3 bear = default;
            bool growls = Play.Get<IAnimals>()?.BearNear(out bear) ?? false;
            Calls.Who? who = calls.Tick(step, around.Hour, around.Water, around.Woods, growls);
            if (!who.HasValue) return;
            float outside = Mix.Outside(around);
            Vector3 from = at + Ahead(Between(0f, 360f)) * Between(10f, 26f);
            switch (who.Value)
            {
                case Calls.Who.Owl: Now("owl", .3f * outside, .04f, from); break;
                case Calls.Who.Songbird: Now("bird", .4f * outside, .07f, from); break;
                case Calls.Who.Duck: Now("duck", .3f * outside, .08f, at + waterWay); break;
                case Calls.Who.Deer:
                    Now("deer_step", .3f * outside, .08f, from);
                    After(2.2f, "deer_snort", .25f * outside, from);
                    break;
                case Calls.Who.Fox: Now("fox_yip", .22f * outside, .06f, from); break;
                case Calls.Who.Bear: Now("bear_growl", .45f, .05f, bear); break;
            }
        }

        private void Song(float step)
        {
            if (music == null) return;
            if (rare.Playing)
            {
                if (!sang) studio.Fade(Soundscape.Layer.Music, 1f, 2f);
                sang = true;
                if (musicWait > 0f) musicWait -= step;
                else music.Tick();
            }
            else if (sang)
            {
                sang = false;
                studio.Fade(Soundscape.Layer.Music, 0f, 8f);
            }
        }

        /// <summary>Five times a second: what is close.</summary>
        private void Look(Vector3 at)
        {
            ICabin cabin = Play.Get<ICabin>();
            ICaves caves = Play.Get<ICaves>();
            around.Cave = caves != null && caves.Inside ? Mathf.Max(.15f, Mathf.Clamp01(caves.Depth)) : 0f;
            around.Indoors = around.Cave <= 0f && Play.Walker.Indoors;
            around.Rain = Play.Get<IRain>()?.Rain ?? 0f;
            around.Fire = campfireLit ? Vector3.Distance(campfire, at) : None;
            around.Stove = stoveLit ? Vector3.Distance(stove, at) : None;
            around.Clock = around.Greenhouse = around.Pier = None;
            if (Spots.Nearest(World, PlaceType.Pier, at.x, at.z, out _, out float boards)) around.Pier = boards;
            if (cabin != null)
            {
                if (cabin.Inside) around.Clock = Vector3.Distance(at, cabin.Out(new Vector3(0f, .6f, 0f)));
                if (cabin.Step("greenhouse") > 0) around.Greenhouse = Vector3.Distance(at, cabin.Out(new Vector3(-6f, .6f, -5f)));
                if (cabin.Step("pier") > 0)
                {
                    Vector3 from = cabin.Out(new Vector3(0f, .56f, 7f)), along = cabin.Out(new Vector3(0f, .56f, 14f)) - from;
                    float t = Mathf.Clamp01(Vector3.Dot(at - from, along) / along.sqrMagnitude);
                    around.Pier = Mathf.Min(around.Pier, Vector3.Distance(at, from + along * t));
                }
                if (!cabinSeen && around.Cave <= 0f && Sees(cabin.At + Vector3.up * 2f, 8f, 70f) && rare.Try()) cabinSeen = true;
            }
            if (Play.Night && around.Fire < 4.5f && nightDay != Play.State.Day && rare.Try()) nightDay = Play.State.Day;
            if (dull != null) dull.Cutoff = around.Cave > 0f ? Mix.Cutoff(new Surroundings { Cave = around.Cave }) : 22000f;
        }

        private bool Sees(Vector3 thing, float least, float most)
        {
            Transform eye = Play.Camera.transform;
            Vector3 to = thing - eye.position;
            float far = to.magnitude;
            return far > least && far < most && Vector3.Angle(eye.forward, to) < 30f;
        }

        private WorldData World => Play.World;

        /// <summary>Now and then: how far the water is, and how much wood stands around.</summary>
        private void Listen(Vector3 at)
        {
            around.Water = None;
            for (float far = 0f; far <= 32f && around.Water >= None; far += 4f)
                for (int i = 0; i < 8; i++)
                {
                    Vector3 way = Ahead(i * 45f) * far;
                    if (!World.Underwater(at.x + way.x, at.z + way.z)) continue;
                    around.Water = far;
                    waterWay = way;
                    break;
                }
            trees.Clear();
            Scatter.Trees(World, at.x - 16f, at.z - 16f, 32f, trees);
            around.Woods = Mathf.Clamp01(trees.Count / 28f);
            around.Clearing = Spots.Nearest(World, PlaceType.Clearing, at.x, at.z, out MapPlace glade, out float off)
                              && off < glade.Radius + 4f;
            around.Winter = World.Season == Season.Winter;
        }

        public override void Heard(in Happening what)
        {
            switch (what.What)
            {
                case "lit":
                    if (what.Which == "stove")
                    {
                        stove = what.At;
                        stoveLit = true;
                    }
                    else
                    {
                        campfire = what.At;
                        campfireLit = true;
                    }
                    break;
                case "morning": campfireLit = stoveLit = false; break;
                case "noise":
                    if (what.Which == "chop")
                    {
                        chop.Hit();
                        chopAt = what.At;
                    }
                    break;
                case "caught":
                    rod.In();
                    After(.6f, "find", .3f, what.At);
                    break;
                case "met":
                case "fed":
                    string voice = Cues.Voice(what.Which);
                    if (voice != null) After(.25f, voice, .35f, what.At);
                    break;
                case "built":
                    // The chord of the last nail first.
                    if (rare.Try()) musicWait = 6f;
                    break;
            }
            if (Cues.Of(what.What, what.Which, what.Amount, random, out Sfx cue))
                Now(cue.Name, cue.Volume, cue.Wander, what.At);
        }

        public override void Draw()
        {
            // Pages are told late (the parts rest under them), so paper is heard as the page comes.
            bool open = Play.Studio.PageOpen;
            if (open && !paged) voices.Play(voices.Clip("paper"), .4f, Between(.95f, 1.05f));
            paged = open;
        }

        public override bool Offers(out Offer offer)
        {
            offer = default;
            ICabin cabin = Play.Get<ICabin>();
            if (radioWait > 0f || cabin == null || !cabin.Inside || !Play.State.Known.Contains("radio")) return false;
            IReadOnlyList<StationAt> stations = cabin.Stations;
            for (int i = 0; i < stations.Count; i++)
            {
                StationAt one = stations[i];
                if (one.Kind != "read" || one.Room != "reading") continue;
                knob = one.At + Vector3.up * 1f + Ahead(one.Yaw) * .6f;
                offer = new Offer { At = knob, Words = "listen to the radio", Far = Play.Aim(knob), Do = turnOn };
                return !float.IsPositiveInfinity(offer.Far);
            }
            return false;
        }

        private void Radio()
        {
            radioWait = 60f;
            IHands hands = Play.Get<IHands>();
            if (hands == null || !hands.Do("opendoor", knob, Tones)) Tones();
            string tomorrow = (Play.State.Day % 3) == 0 ? "a light wind off the lake"
                : (Play.State.Day % 3) == 1 ? "mist early, then clear" : "still and mild";
            Play.Say("Tomorrow, " + tomorrow, 5f);
            rare.Force();
            musicWait = 5f;
        }

        private void Tones() => Now("radio", .4f, 0f, knob);

        public override void Write(BinaryWriter to)
        {
            to.Write((byte)1);
            to.Write(cabinSeen);
            to.Write(nightDay);
            Put(to, campfireLit, campfire);
            Put(to, stoveLit, stove);
        }

        public override void Read(BinaryReader from)
        {
            if (from.ReadByte() != 1) return;
            cabinSeen = from.ReadBoolean();
            nightDay = from.ReadInt32();
            campfireLit = Take(from, out campfire);
            stoveLit = Take(from, out stove);
        }

        private static void Put(BinaryWriter to, bool lit, Vector3 at)
        {
            to.Write(lit);
            to.Write(at.x);
            to.Write(at.y);
            to.Write(at.z);
        }

        private static bool Take(BinaryReader from, out Vector3 at)
        {
            bool lit = from.ReadBoolean();
            at = new Vector3(from.ReadSingle(), from.ReadSingle(), from.ReadSingle());
            return lit;
        }

        private float Between(float a, float b) => a + (float)random.NextDouble() * (b - a);

        private static Vector3 Ahead(float yaw) => new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));

        private void After(float seconds, string name, float volume, Vector3 at) =>
            later.Add(new Later { In = seconds, Name = name, Volume = volume, At = at });

        /// <summary>One sound from where it happens: softer and duller from afar, from its side.</summary>
        private void Now(string name, float volume, float wander, Vector3 at)
        {
            if (!throttle.Pass(name, clock)) return;
            Vector3 to = at - Play.Walker.Eye;
            float far = Mathf.Clamp01((to.magnitude - 3f) / 40f);
            var flat = new Vector3(to.x, 0f, to.z);
            float side = flat.magnitude > 1.5f ? Vector3.Dot(flat.normalized, Ahead(Play.Walker.Yaw + 90f)) * .7f : 0f;
            AudioClip clip = name == "bird" ? birds[random.Next(birds.Length)] : voices.Clip(name);
            voices.Play(clip, volume * (1f - .75f * far), 1f + Between(-wander, wander), side, far);
        }
    }
}
