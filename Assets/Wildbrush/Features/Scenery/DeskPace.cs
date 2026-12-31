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
        /// <summary>One picture. <c>Scale</c> is of the finest allowed (at most 1440 lines); shadows: the map's size,
        /// its cascades, how far in metres, and whether their edges are the softer, dearer kind.</summary>
        public readonly struct Drawing
        {
            public readonly float Scale, Shadow, Grass;
            public readonly int Samples, Map, Cascades, Quality;
            public readonly bool Layers, Softest;

            public Drawing(float scale, int samples, int map, int cascades, float shadow, bool layers, float grass, int quality, bool softest = false)
            {
                (Scale, Samples, Map, Cascades, Shadow) = (scale, samples, map, cascades, shadow);
                (Layers, Grass, Quality, Softest) = (layers, grass, quality, softest);
            }
        }

        /// <summary>"Auto", from where it begins.</summary>
        public static readonly Drawing[] Steps =
        {
            new Drawing(1f, 2, 2048, 3, 110f, true, 62f, 3), new Drawing(.85f, 2, 2048, 3, 110f, true, 62f, 3),
            new Drawing(.72f, 2, 2048, 3, 110f, true, 62f, 3), new Drawing(.6f, 2, 2048, 3, 110f, true, 62f, 3),
            new Drawing(.6f, 2, 2048, 2, 80f, true, 62f, 2), new Drawing(.6f, 1, 2048, 2, 80f, false, 50f, 2),
            new Drawing(.6f, 1, 1024, 2, 60f, false, 44f, 1),
            // The same as the one before, at 30.
            new Drawing(.6f, 1, 1024, 2, 60f, false, 44f, 1)
        };
        /// <summary>"Fine": the whole picture, as the game had it before it was paced.</summary>
        public static readonly Drawing Fine = new Drawing(1f, 4, 4096, 4, 140f, true, 62f, 3, true);
        /// <summary>"Light": for the graphics built into an old laptop; its picture has at most 720 lines.</summary>
        public static readonly Drawing Light = new Drawing(1f, 1, 1024, 2, 40f, false, 34f, 1);
        /// <summary>A weak or unknown card begins here and does not have to work its way down to it.</summary>
        public const int WeakStart = 2;

        /// <summary>Graphics built into the processor, under 3 GB, or nothing known of it.</summary>
        public static bool Weak(string name, int megabytes)
        {
            if (string.IsNullOrEmpty(name) || megabytes < 3000) return true;
            // Built-in graphics may call much of the machine's memory its own: told by the name.
            bool intel = name.Contains("Intel") && !name.Contains("Arc");
            return intel || name.Contains("Radeon Graphics") || name.Contains("Radeon(TM) Graphics") || name.EndsWith("Vega Graphics");
        }

        public const int FineLines = 1440, LightLines = 720;
        /// <summary>The most lines for a card that is weak, or that never tells how busy it is.</summary>
        public const int CarefulLines = 1080;

        private const float Most = .60f, Least = .40f, Hopeless = 1.2f;
        private const float FirstWait = 60f, LongestWait = 480f;
        private readonly int floor;
        private int over, under, blind, barred = -1;
        private float until, wait = FirstWait;

        public DeskPace(int start = 0) => Step = floor = start;

        public int Step { get; private set; }
        /// <summary>The card does not tell its time.</summary>
        public bool Blind => blind >= 2;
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
            // Where the card never tells, headroom cannot be seen: a weak one draws no finer than it begins with. A strong
            // one keeps the whole picture as long as it holds the rate (Linux never tells, and looked blurred).
            blind = known ? 0 : blind + 1;
            int finest = blind >= 2 ? floor : 0;
            if (Step < finest)
            {
                Step = finest;
                over = under = 0;
                return true;
            }
            bool slow = known ? busy > Most : rate < aim * .93f;
            // Without the card's word only a long stretch at the full rate says there may be room.
            bool easy = known ? finer < Least : rate >= aim * .97f && aim >= Math.Min(chosen, Frames);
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
            if (under >= (known ? 5 : 15) && Step > finest && (Step - 1 > barred || now >= until))
            {
                Step--;
                over = under = 0;
                return true;
            }
            return false;
        }
    }
}
