using System;
using UnityEngine;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What a friend's body does, as plain sums (docs/adventure-together.md, section 4).</summary>
    public static class FriendsPersonSums
    {
        /// <summary>The movements every person's file has (tools/models/people/build.py).</summary>
        public static readonly string[] Moves = { "Stand", "Walk", "Run", "Sit", "Chop", "PickUp", "Warm", "Fish", "Eat", "Drink", "Knock", "Sleep" };
        public const int Stand = 0, Walk = 1, Run = 2, Sit = 3, Chop = 4, PickUp = 5, Warm = 6, Fish = 7,
            Eat = 8, Drink = 9, Knock = 10, Sleep = 11;

        /// <summary>Four persons to be: two men, two women (tools/models/people/folk.py, in this order).</summary>
        public static readonly string[] People = { "Hiker", "Fisherman", "Explorer", "Pilot" };

        /// <summary>Each model is built with its eyes at one height; this takes it back to its own.</summary>
        public static readonly float[] Sizes = { 1f, .952f, .9136f, .944f };

        /// <summary>The jacket or shirt of the later one of two who chose the same person, by seat.</summary>
        public static readonly string[] Spare = { "#2f5f9e", "#4d7a3a", "#6e3566", "#d8702a" };

        /// <summary>
        /// Metres a second at which the feet of the two gaits stand still on the ground, at the building size, as
        /// build.py prints them.
        /// </summary>
        private static readonly float[] WalkPaces = { 1.145f, 1.088f, 1.214f, 1.187f }, RunPaces = { 3.822f, 3.633f, 4.053f, 3.96f };

        /// <summary>The person who is asked for, or the seat's own when that is none of the four.</summary>
        public static int Person(int asked, int seat) => asked >= 0 && asked < People.Length ? asked : seat % People.Length;

        /// <summary>Past this many metres the coarse body is drawn.</summary>
        public const float Far = 18f;

        /// <summary>How much of the body moves along, by metres a second.</summary>
        public static float Going(float speed) => Smooth(.1f, .7f, speed);

        /// <summary>How much of the going is a run. The game's walk (2.8) is more run than walk.</summary>
        public static float Running(float speed) => Smooth(1.6f, 3.4f, speed);

        /// <summary>Metres of one whole stride of the blend, from the two clips' lengths.</summary>
        public static float Stride(int person, float speed, float walkSeconds, float runSeconds)
        {
            float walk = WalkPaces[person] * Sizes[person] * walkSeconds, run = RunPaces[person] * Sizes[person] * runSeconds;
            return walk + (run - walk) * Running(speed);
        }

        /// <summary>
        /// The movement for a deed, how fast it is played so that its blow falls when the doer's does
        /// (Deed's Hits and Speed), and whether it goes round.
        /// </summary>
        public static (int Move, float Rate, bool Loops) Deed(string deed)
        {
            switch (deed)
            {
                case "chop": return (Chop, 1.35f, true);
                case "mine": return (Chop, 1.3f, true);
                case "pickup": return (PickUp, 1.55f, false);
                case "stoke": return (PickUp, 1.3f, false);
                case "water": return (PickUp, 1.1f, false);
                case "pet": return (PickUp, 1.55f, false);
                case "castrod":
                case "reelrod": return (Fish, 1f, true);
                case "eat": return (Eat, .57f, false); // their two seconds over one's own three and a half
                case "drink": return (Drink, 1f, false);
                case "knock": return (Knock, 1f, false);
                case null:
                case "": return (-1, 1f, true);
                default: return (Warm, 1f, true); // hands held out: warming, and the nearest for the rest
            }
        }

        /// <summary>Which movement, when not going: the flags first, then the deed, then the rod in the hand.</summary>
        public static int Resting(TogetherFlags flags, string deed, string held)
        {
            if ((flags & TogetherFlags.Asleep) != 0) return Sleep;
            if ((flags & (TogetherFlags.Sitting | TogetherFlags.Boat)) != 0) return Sit;
            int move = Deed(deed).Move;
            return move >= 0 ? move : held == "rod" ? Fish : Stand;
        }

        /// <summary>
        /// Where a fist at <paramref name="grip"/> may be beside a head whose middle is at <paramref name="head"/>:
        /// there, or pushed straight out until it is <paramref name="keep"/> metres off.
        /// </summary>
        public static Vector3 KeptOff(Vector3 grip, Vector3 head, float keep, Vector3 front)
        {
            Vector3 off = grip - head;
            float far = off.magnitude;
            if (far >= keep) return grip;
            return head + (far > .001f ? off / far : front) * keep;
        }

        /// <summary>Metres over the feet at which the name stands.</summary>
        public static float NameHeight(TogetherFlags flags) =>
            (flags & TogetherFlags.Asleep) != 0 ? .8f
            : (flags & (TogetherFlags.Sitting | TogetherFlags.Boat)) != 0 ? 1.6f
            : 2.05f;

        private static float Smooth(float from, float to, float value)
        {
            float t = Math.Max(0f, Math.Min(1f, (value - from) / (to - from)));
            return t * t * (3f - 2f * t);
        }
    }
}
