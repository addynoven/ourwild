using System;
using System.Collections.Generic;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// One thing hands can do, as the arms' action has it. All times but <see cref="Length"/> are seconds of
    /// that action; <see cref="Speed"/> is how fast it is played.
    /// </summary>
    public sealed class Deed
    {
        public string Id;
        /// <summary>The arms' actions for it, in order of liking.</summary>
        public string[] Actions;
        public float From, End, Speed = 1f;
        /// <summary>When the hand or the blade meets the thing.</summary>
        public float[] Hits;
        /// <summary>Seconds of one stroke, for a deed of several that strong arms do with fewer; else 0.</summary>
        public float Stroke;
        /// <summary>What must be in the hand for it; null: the right hand has to be free.</summary>
        public string Tool;
        /// <summary>That tool stays in the hand afterwards. Else what was held before comes back.</summary>
        public bool Keeps;
        /// <summary>Begun again right after itself it goes on without a seam.</summary>
        public bool Loops;
        /// <summary>One stands still meanwhile.</summary>
        public bool Roots;
        /// <summary>Walking away or taking something else ends it early.</summary>
        public bool Leaves;
        /// <summary>The hand stays at the thing from the hit to the end, and does not only touch it.</summary>
        public bool Stays;
        /// <summary>Told as "noise" with every hit, so loud; null for a quiet deed.</summary>
        public string Noise;
        public float Loud;
        /// <summary>Degrees the camera nods with a hit, and metres it bends down to something low.</summary>
        public float Nod, Bend;
        /// <summary>Where the hand or blade is when it meets the thing: metres right, up and ahead of the eye.</summary>
        public Vector3 Meets;
        /// <summary>The arm turns at most so many degrees towards the thing.</summary>
        public float Aims;

        /// <summary>Real seconds from its first frame to its last, without taking a tool out or away.</summary>
        public float Length => (End - From) / Speed;

        /// <summary>Strokes for arms so much stronger than always (.25: a quarter), at least one.</summary>
        public int Strokes(float strong) => Stroke > 0f ? Mathf.Clamp(Mathf.FloorToInt(Hits.Length * (1f - strong) + .001f), 1, Hits.Length) : Hits.Length;

        private static readonly Vector3 Grab = new Vector3(.07f, -.42f, .55f), Knob = new Vector3(.07f, -.20f, .53f),
            Blade = new Vector3(-.13f, .03f, .63f), Sheet = new Vector3(0f, -.2f, .43f);
        // A swing of the axe takes 1.33 s of its action and meets the wood at 0.84.
        private const float Swing = 1.3333f, Strike = .84f;
        private static readonly float[] Three = { Strike, Strike + Swing, Strike + 2f * Swing };

        private static readonly Dictionary<string, Deed> all = new Dictionary<string, Deed>(StringComparer.Ordinal);

        static Deed()
        {
            Add(new Deed { Id = "pickup", Actions = new[] { "PickUp" }, End = 1.45f, Speed = 1.35f, Hits = new[] { .80f }, Meets = Grab, Aims = 30f, Bend = .24f });
            Add(new Deed { Id = "chop", Actions = new[] { "Chop" }, End = 3f * Swing, Speed = 1.15f, Hits = Three, Stroke = Swing, Tool = "axe", Keeps = true, Loops = true, Roots = true, Noise = "chop", Loud = .8f, Nod = 1.5f, Meets = Blade, Aims = 16f });
            Add(new Deed { Id = "mine", Actions = new[] { "Mine", "Chop" }, End = 3f * Swing, Speed = 1.05f, Hits = Three, Stroke = Swing, Tool = "pick", Keeps = true, Loops = true, Roots = true, Noise = "mine", Loud = .8f, Nod = 1.9f, Meets = Blade, Aims = 16f });
            Add(new Deed { Id = "castrod", Actions = new[] { "CastRod" }, End = 1.6f, Hits = new[] { .86f }, Tool = "rod", Keeps = true, Nod = .5f });
            Add(new Deed { Id = "reelrod", Actions = new[] { "ReelRod" }, End = .8f, Hits = new[] { .4f }, Tool = "rod", Keeps = true, Loops = true });
            Add(new Deed { Id = "warmhands", Actions = new[] { "WarmHands" }, End = 4f, Hits = new[] { .5f }, Leaves = true, Stays = true, Loops = true, Meets = new Vector3(0f, -.17f, .46f), Aims = 18f, Bend = .1f });
            Add(new Deed { Id = "opendoor", Actions = new[] { "OpenDoor" }, From = .1f, End = 1.65f, Speed = 1.3f, Hits = new[] { .78f }, Meets = Knob, Aims = 28f });
            Add(new Deed { Id = "drink", Actions = new[] { "Drink", "HoldMug" }, From = 1.7f, End = 4.2f, Hits = new[] { 3f }, Tool = "mug" });
            Add(new Deed { Id = "readmap", Actions = new[] { "HoldMap", "ReadMap" }, End = 4f, Hits = new[] { .3f }, Tool = "map", Leaves = true, Stays = true, Loops = true, Meets = Sheet });
            Add(new Deed { Id = "water", Actions = new[] { "Water", "PickUp" }, End = 1.45f, Hits = new[] { .80f }, Meets = Grab, Aims = 28f, Bend = .15f });
        }

        private static void Add(Deed deed) => all.Add(deed.Id, deed);

        public static IEnumerable<Deed> All => all.Values;

        /// <summary>By its word in <see cref="IHands.Do"/>; an unknown one is done as "pickup".</summary>
        public static Deed Of(string id) => id != null && all.TryGetValue(id, out Deed deed) ? deed : all["pickup"];
    }
}
