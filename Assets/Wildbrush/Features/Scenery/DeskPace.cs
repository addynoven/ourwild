using System;

namespace Wildbrush.Scenery
{
    /// <summary>
    /// How fine a PC draws, by the time its graphics card needs for a frame: at 60 frames a second the card is to
    /// be at work at most about 60 % of the time. Steps count from 0, the finest. First the picture gets smaller,
    /// then shadows, fog layers and grass reach less far, and last comes a steady 30. The band between stepping
    /// down and up is wide, and a step that was too much is left alone for a good while, so that nothing flickers.
    /// </summary>
    public sealed class DeskPace
    {
        /// <summary><c>scale</c> is of the finest picture allowed (at most 1440 lines); shadows in metres.</summary>
        public static readonly (float scale, float shadow, bool layers, float grass, int quality)[] Steps =
        {
            (1f, 140f, true, 62f, 3), (.85f, 140f, true, 62f, 3), (.72f, 140f, true, 62f, 3), (.6f, 140f, true, 62f, 3),
            (.6f, 90f, true, 62f, 2), (.6f, 90f, false, 62f, 2), (.6f, 60f, false, 44f, 1),
            // The same as the one before, at 30.
            (.6f, 60f, false, 44f, 1)
        };
        /// <summary>"Light": for the graphics built into an old laptop; its picture has at most 720 lines.</summary>
        public static readonly (float scale, float shadow, bool layers, float grass, int quality) Light = (1f, 40f, false, 34f, 1);
        public const int FineLines = 1440, LightLines = 720;

        private const float Most = .65f, Least = .42f, Hopeless = 1.2f;
        private const float FirstWait = 60f, LongestWait = 480f;
        private int over, under, barred = -1;
        private float until, wait = FirstWait;

        public int Step { get; private set; }
        public int Frames => Step == Steps.Length - 1 ? 30 : 60;

        /// <summary>
        /// Take a stretch of two seconds: the card's milliseconds a frame (under 0: not known), the frames a
        /// second reached and aimed at, the player's 30 or 60, and the time now. True if the step moved.
        /// </summary>
        public bool Measured(float card, float rate, float aim, int chosen, float now)
        {
            bool known = card >= 0f;
            // Going down it is judged at the rate it draws; coming back up from 30, at what 60 would ask.
            float busy = card * Math.Min(chosen, Frames) / 1000f, finer = card * chosen / 1000f;
            bool slow = known ? busy > Most : rate < aim * .85f;
            // Without the card's word only a long stretch at the full rate says there may be room.
            bool easy = known ? finer < Least : rate >= aim * .97f && aim >= chosen;
            over = slow ? over + 1 : 0;
            under = easy ? under + 1 : 0;
            int last = chosen > 30 ? Steps.Length - 1 : Steps.Length - 2;
            if (over >= 2 && Step < last)
            {
                // The same step too much a second time: wait longer before it is tried again.
                wait = Step == barred ? Math.Min(wait * 2f, LongestWait) : FirstWait;
                barred = Step;
                until = now + wait;
                Step = Math.Min(last, Step + (known && busy > Hopeless ? 2 : 1));
                over = under = 0;
                return true;
            }
            if (under >= (known ? 5 : 15) && Step > 0 && (Step - 1 > barred || now >= until))
            {
                Step--;
                over = under = 0;
                return true;
            }
            return false;
        }
    }
}
