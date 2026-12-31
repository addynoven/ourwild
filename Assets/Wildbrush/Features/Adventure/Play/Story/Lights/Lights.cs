using System.Collections.Generic;
using UnityEngine;
using Wildbrush.Scenery;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// "The five lights": Ida's voice on the radio, written on the screen with a crackle, and the chapter at
    /// hand (<see cref="Chapters"/>). Whoever never answers plays as before.
    /// </summary>
    public sealed class Lights : Part
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("lights", 72, () => new Lights());

        private const float Fade = .6f, Thickening = .08f, Lifting = .04f;

        private readonly List<LightChapter> chapters = new List<LightChapter>();
        private readonly Queue<string> words = new Queue<string>();
        private AudioSource ear;
        private AudioClip crackle;
        private string line;
        private float now, from, length, fog;
        private bool first = true;

        /// <summary>The fog on the way: 1 closed, 0 when on no way. It comes over some seconds.</summary>
        internal float Way { get; set; }
        /// <summary>What the lit lamps take away here, below 0: it holds whenever one is on no way.</summary>
        internal float Lift { get; set; }

        /// <summary>The long night is on: set each frame by the last chapter.</summary>
        internal bool Storm { get; set; }

        /// <summary>The lamp that gutters in the long night, by its chapter; 0 for none.</summary>
        internal int Guttering { get; set; }

        /// <summary>Where the lamp of a chapter hangs.</summary>
        internal Vector3 LampOf(int number) => ((WayChapter)chapters[number - 1]).Lamp;

        internal Vector3 NextOf(int number) => ((WayChapter)chapters[number - 1]).Next;

        internal void Sound(AudioClip clip, float loud) => ear.PlayOneShot(clip, loud);

        /// <summary>Is she still talking?</summary>
        internal bool Talking => line != null || words.Count > 0;

        public override void Begin()
        {
            var heard = new GameObject("Radio");
            heard.transform.SetParent(Play.Root, false);
            ear = heard.AddComponent<AudioSource>();
            ear.playOnAwake = false;
            crackle = Crackle.Make();
            foreach (var make in Chapters.All)
            {
                LightChapter chapter = make();
                chapter.Join(this);
                chapters.Add(chapter);
            }
        }

        /// <summary>Lines of hers, one after the other.</summary>
        internal void Say(params string[] said)
        {
            foreach (string one in said) words.Enqueue(one);
        }

        /// <summary>What she was about to say is old news.</summary>
        internal void Hush() => words.Clear();

        internal void Hiss(float loud) => ear.PlayOneShot(crackle, loud);

        public override void Tick(float step)
        {
            now += step;
            Way = Lift = 0f;
            foreach (LightChapter chapter in chapters)
            {
                chapter.Tick(step);
                // The next one waits for this one's lamp.
                if (!chapter.Done) break;
            }
            // A game that is taken up again does not watch the fog come or go a second time.
            float wanted = Way > 0f ? Way : Lift;
            fog = first ? wanted : Mathf.MoveTowards(fog, wanted, step * (wanted < 0f ? Lifting : Thickening));
            first = false;
            Atmosphere.Closed(fog);

            if (line != null && now - from >= length) line = null;
            if (line == null && words.Count > 0)
            {
                line = words.Dequeue();
                from = now;
                length = 2.6f + line.Length * .055f;
                Hiss(.22f);
            }
        }

        public override bool Offers(out Offer offer)
        {
            offer = new Offer { Far = float.PositiveInfinity };
            foreach (LightChapter chapter in chapters)
            {
                if (chapter.Offers(out Offer one) && one.Far < offer.Far) offer = one;
                if (!chapter.Done) break;
            }
            return offer.Do != null;
        }

        /// <summary>A deed of the hands, when there are hands.</summary>
        internal Offer Deed(Vector3 at, string what, float far, System.Action done, bool afloat = false) => new Offer
        {
            At = at, Words = what, Far = far, Afloat = afloat,
            Do = () =>
            {
                // In a boat the hands are at the oars.
                IHands hands = afloat ? null : Play.Get<IHands>();
                if (hands == null) done();
                else hands.Do("pickup", at, done);
            }
        };

        public override void Draw()
        {
            if (line == null) return;
            float high = Screen.height, wide = Screen.width;
            Ui.Alpha = Mathf.Clamp01(Mathf.Min(now - from, length - (now - from)) / Fade);
            // Under the line of what E does; fingers have buttons for that, and thumbs down there.
            float top = StudioScreen.Touching ? .715f : .845f;
            Ui.Label(new Rect(wide * .1f, high * top, wide * .8f, high * .04f), "on the radio", Mathf.Max(11f, high / 62f), Ui.Gold);
            Ui.Label(new Rect(wide * .08f, high * (top + .03f), wide * .84f, high * .065f), line, Mathf.Max(13f, high / 44f), Ui.Cream);
            Ui.Alpha = 1f;
        }

        public override void End()
        {
            foreach (LightChapter chapter in chapters) chapter.End();
            Atmosphere.Closed(0f);
            if (crackle != null) Object.Destroy(crackle);
        }
    }

    /// <summary>A radio finding its station, made here: hiss, pops and a thin whistle. No sound file.</summary>
    internal static class Crackle
    {
        public static AudioClip Make()
        {
            const int rate = 22050;
            var data = new float[(int)(rate * .9f)];
            var random = new System.Random(5);
            float low = 0f, pop = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)rate, noise = (float)random.NextDouble() * 2f - 1f;
                low += (noise - low) * .35f;
                if (random.NextDouble() < .0016) pop = noise;
                pop *= .97f;
                float whistle = Mathf.Sin(t * (5200f + 2600f * Mathf.Sin(t * 9f))) * .05f * Mathf.Exp(-t * 4f);
                float shape = Mathf.Clamp01(t / .03f) * Mathf.Clamp01((.9f - t) / .25f);
                data[i] = ((noise - low) * .16f * Mathf.Exp(-t * 2.2f) + pop * .7f + whistle) * shape;
            }
            AudioClip clip = AudioClip.Create("radio crackle", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
