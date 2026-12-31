using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>What a friend's body does, as plain sums (docs/adventure-together.md, section 4).</summary>
    public static class FriendsPersonSums
    {
        /// <summary>The movements of People/Hiker (tools/models/people/build.py).</summary>
        public static readonly string[] Moves = { "Stand", "Walk", "Run", "Sit", "Chop", "PickUp", "Warm", "Fish" };
        public const int Stand = 0, Walk = 1, Run = 2, Sit = 3, Chop = 4, PickUp = 5, Warm = 6, Fish = 7;

        /// <summary>Jacket and hair by seat, the same for all who look.</summary>
        public static readonly (string Jacket, string Hair)[] Looks =
            { ("#b23a2c", "#b4602a"), ("#c4901f", "#4a2c1c"), ("#1f7a78", "#d0a052"), ("#6e3566", "#2b2228") };

        /// <summary>Metres a second at which the feet of the two gaits stand still on the ground, as build.py prints them.</summary>
        public const float WalkPace = 1.145f, RunPace = 3.822f;
        /// <summary>Past this many metres the coarse body is drawn.</summary>
        public const float Far = 18f;

        /// <summary>How much of the body moves along, by metres a second.</summary>
        public static float Going(float speed) => Smooth(.1f, .7f, speed);

        /// <summary>How much of the going is a run. The game's walk (2.8) is more run than walk.</summary>
        public static float Running(float speed) => Smooth(1.6f, 3.4f, speed);

        /// <summary>Metres of one whole stride of the blend, from the two clips' lengths.</summary>
        public static float Stride(float speed, float walkSeconds, float runSeconds)
        {
            float walk = WalkPace * walkSeconds, run = RunPace * runSeconds;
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
                case null:
                case "": return (-1, 1f, true);
                default: return (Warm, 1f, true); // hands held out: warming, and the nearest for the rest
            }
        }

        /// <summary>Which movement, when not going: the flags first, then the deed, then the rod in the hand.</summary>
        public static int Resting(TogetherFlags flags, string deed, string held)
        {
            if ((flags & TogetherFlags.Asleep) != 0) return Stand;
            if ((flags & (TogetherFlags.Sitting | TogetherFlags.Boat)) != 0) return Sit;
            int move = Deed(deed).Move;
            return move >= 0 ? move : held == "rod" ? Fish : Stand;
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
