using System;

namespace Wildbrush.Scenery
{
    public enum PhoneTier { Low, Middle, High }

    /// <summary>
    /// What a phone draws at each of the three steps, in plain numbers. <see cref="PhonePace"/> moves
    /// <see cref="Tier"/>; views ask only while <see cref="PhoneLook.On"/>, so a computer never changes.
    /// </summary>
    public static class PhoneDetail
    {
        public static PhoneTier Tier { get; set; } = PhoneTier.Middle;

        /// <summary>Only what stands lower than this ends nearer: houses, rocks and trees keep their reach.</summary>
        public const float Small = 2f;
        /// <summary>What is lower than this takes its coarser model sooner.</summary>
        public const float Middling = 6f;
        /// <summary>The share of a shortened reach over which a copy grows out of the ground.</summary>
        public const float Grow = .2f;
        /// <summary>A cave further off than this has nothing inside that can be seen.</summary>
        public const float CaveWithin = 90f;

        public static PhoneTier Of(int step) =>
            step <= 0 ? PhoneTier.High : step >= PhonePace.Steps.Length - 1 ? PhoneTier.Low : PhoneTier.Middle;

        /// <summary>How far a copy this tall is drawn, of the reach it was given.</summary>
        public static float Reach(float reach, float tall, PhoneTier tier) =>
            tier == PhoneTier.High || tall >= Small ? reach : Math.Min(reach, tier == PhoneTier.Middle ? 60f : 40f);

        /// <summary>The distance counts this many times when the level of detail is chosen.</summary>
        public static float Coarser(float tall, PhoneTier tier) =>
            tier == PhoneTier.High || tall >= Middling ? 1f : tier == PhoneTier.Middle ? 1.35f : 1.8f;

        /// <summary>Within how many metres the cabin's inside is drawn.</summary>
        public static float Inside(PhoneTier tier) => tier == PhoneTier.High ? 140f : 60f;

        /// <summary>Pieces of rain, of as many as a computer draws.</summary>
        public static int Rain(int pieces) => pieces * 2 / 3;
    }
}
