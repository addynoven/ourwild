using System;

namespace Wildbrush.Scenery
{
    /// <summary>The player's choice on a phone.</summary>
    public enum FrameRate { Automatic, Smooth, SaveBattery }

    /// <summary>
    /// How fine a phone draws and at what rate. Steps count from 0, the finest. Automatic tries for 60 from
    /// the middle step; where even a little coarser cannot hold it, the phone gets a steady 30 at the finest
    /// step, and stays with that: it does not swing between the two.
    /// </summary>
    public sealed class PhonePace
    {
        // Downwards the picture gets smaller first; what is drawn goes only with the step after.
        /// <summary>Rows drawn (never more than about 720), how far the grass goes, and <see cref="Quality"/>.</summary>
        public static readonly (int rows, float grass, int quality)[] Steps =
        {
            (720, 40f, 1), (640, 40f, 1), (560, 32f, 1), (480, 32f, 1), (400, 24f, 0)
        };

        public const int Middle = 2, Fast = 60, Calm = 30;
        private const int Patience = 6;

        private readonly FrameRate choice;
        private int good, slow, finest;

        public int Step { get; private set; }
        /// <summary>The frames a second now aimed at.</summary>
        public int Target { get; private set; }

        public PhonePace(FrameRate choice = FrameRate.Automatic)
        {
            this.choice = choice;
            Target = choice == FrameRate.SaveBattery ? Calm : Fast;
            Step = choice == FrameRate.SaveBattery ? 0 : Middle;
            PhoneDetail.Tier = PhoneDetail.Of(Step);
        }

        /// <summary>Take the rate of the last few seconds; true if the step or the target moved.</summary>
        public bool Measured(float rate)
        {
            bool moved = Weigh(rate);
            PhoneDetail.Tier = PhoneDetail.Of(Step);
            return moved;
        }

        private bool Weigh(float rate)
        {
            int was = Step, aimed = Target;
            bool fast = Target == Fast;
            // Under this it is too slow; one slow stretch may be a passing thing, so two are asked: five seconds.
            float under = fast ? 55f : 27f, steady = fast ? 58f : 29f;
            good = rate >= steady ? good + 1 : 0;
            slow = rate < under ? slow + 1 : 0;
            if (rate < 15f) Step = Steps.Length - 1;
            else if (slow >= 2) Step = Math.Min(Step + 1, Steps.Length - 1);
            else if (good >= Patience && Step > finest) Step--;

            // Automatic gives 60 up for good: hopeless, or slow even one step coarser than the middle.
            if (fast && choice == FrameRate.Automatic && (rate < Calm || Step > Middle + 1))
            {
                Target = Calm;
                Step = rate < 15f ? Steps.Length - 1 : 0;
                finest = 0;
                good = slow = 0;
                return true;
            }
            if (Step == was && Target == aimed) return false;
            // A step that was too slow is not tried again, so that the picture does not swing to and fro.
            if (Step > was) finest = Math.Min(was + 1, Steps.Length - 1);
            good = slow = 0;
            return true;
        }
    }
}
