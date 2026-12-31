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
        /// <summary>What is in the hand is let go of at the last hit, and is not seen after it.</summary>
        public bool Lets;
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

        // Where each action has the hand at its hit (tools/models/hands/motion.py); for a blade, its head.
        private static readonly Vector3 Grab = new Vector3(.07f, -.28f, .45f), Fur = new Vector3(.07f, -.45f, .36f),
            Knob = new Vector3(.06f, -.23f, .44f), Edge = new Vector3(-.08f, -.25f, .86f), Point = new Vector3(-.05f, -.12f, .88f),
            Spout = new Vector3(.13f, -.33f, .55f), Sheet = new Vector3(0f, -.22f, .40f);
        // One swing of the axe and of the pick, and when it meets the wood and the stone.
        private const float Swing = 1.6f, Bites = .93f, Heave = 1.4f, Rings = .82f;

        private static readonly Dictionary<string, Deed> all = new Dictionary<string, Deed>(StringComparer.Ordinal);

        static Deed()
        {
            Add(new Deed { Id = "pickup", Actions = new[] { "PickUp" }, From = .1f, End = 2.25f, Speed = 1.55f, Hits = new[] { 1.02f }, Meets = Grab, Aims = 30f, Bend = .24f });
            Add(new Deed { Id = "chop", Actions = new[] { "Chop" }, End = 3f * Swing, Speed = 1.35f, Hits = Three(Bites, Swing), Stroke = Swing, Tool = "axe", Keeps = true, Loops = true, Roots = true, Noise = "chop", Loud = .8f, Nod = 1.5f, Meets = Edge, Aims = 16f });
            Add(new Deed { Id = "mine", Actions = new[] { "Mine", "Chop" }, End = 3f * Heave, Speed = 1.15f, Hits = Three(Rings, Heave), Stroke = Heave, Tool = "pick", Keeps = true, Loops = true, Roots = true, Noise = "mine", Loud = .8f, Nod = 1.9f, Meets = Point, Aims = 16f });
            Add(new Deed { Id = "castrod", Actions = new[] { "CastRod" }, From = .15f, End = 2.2f, Speed = 1.45f, Hits = new[] { 1.24f }, Tool = "rod", Keeps = true, Nod = .5f });
            Add(new Deed { Id = "reelrod", Actions = new[] { "ReelRod" }, End = .8f, Hits = new[] { .4f }, Tool = "rod", Keeps = true, Loops = true });
            Add(new Deed { Id = "warmhands", Actions = new[] { "WarmHands" }, End = 4f, Hits = new[] { .5f }, Leaves = true, Stays = true, Loops = true, Meets = new Vector3(0f, -.165f, .43f), Aims = 18f, Bend = .1f });
            // A log into the stove.
            Add(new Deed { Id = "stoke", Actions = new[] { "Stoke", "PickUp" }, End = 1.7f, Speed = 1.15f, Hits = new[] { .9f }, Lets = true, Meets = new Vector3(.09f, -.33f, .46f), Aims = 28f, Bend = .2f });
            Add(new Deed { Id = "opendoor", Actions = new[] { "OpenDoor" }, From = .1f, End = 1.9f, Speed = 1.3f, Hits = new[] { .85f }, Meets = Knob, Aims = 28f });
            // The sip out of the five seconds in which a mug is held.
            Add(new Deed { Id = "drink", Actions = new[] { "HoldMug" }, From = 1.8f, End = 4.3f, Hits = new[] { 2.9f }, Tool = "mug" });
            Add(new Deed { Id = "eat", Actions = new[] { "Eat", "HoldMug" }, End = 2f, Speed = .9f, Hits = new[] { .7f } });
            Add(new Deed { Id = "pet", Actions = new[] { "Pet", "PickUp" }, End = 2f, Hits = new[] { .5f }, Stays = true, Loops = true, Roots = true, Meets = Fur, Aims = 30f, Bend = .24f });
            Add(new Deed { Id = "knock", Actions = new[] { "Knock", "OpenDoor" }, End = 1.45f, Hits = new[] { .45f, .69f, .93f }, Meets = new Vector3(.10f, -.12f, .45f), Aims = 28f });
            Add(new Deed { Id = "readmap", Actions = new[] { "HoldMap", "ReadMap" }, End = 4f, Hits = new[] { .3f }, Tool = "map", Leaves = true, Stays = true, Loops = true, Meets = Sheet });
            Add(new Deed { Id = "water", Actions = new[] { "Water", "PickUp" }, End = 3.2f, Speed = 1.3f, Hits = new[] { 1.2f }, Tool = Can, Stays = true, Meets = Spout, Aims = 24f, Bend = .12f });
        }

        /// <summary>What one waters with: only in the hand while one does, never in the bag.</summary>
        public const string Can = "can";

        private static float[] Three(float hit, float stroke) => new[] { hit, hit + stroke, hit + 2f * stroke };

        private static void Add(Deed deed) => all.Add(deed.Id, deed);

        public static IEnumerable<Deed> All => all.Values;

        /// <summary>By its word in <see cref="IHands.Do"/>; an unknown one is done as "pickup".</summary>
        public static Deed Of(string id) => id != null && all.TryGetValue(id, out Deed deed) ? deed : all["pickup"];
    }
}
