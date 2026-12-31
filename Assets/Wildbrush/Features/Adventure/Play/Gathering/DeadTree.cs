using System;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The sums of felling a tree: how deep the cut is, how the trunk goes over, to which side, and what each
    /// press gives. Plain numbers, so that other trees can use them later.
    ///
    /// How far a dead tree is, and which way its cut looks or its trunk lies, is all in the one byte that
    /// <see cref="Picks"/> keeps of it, so it is saved and shared as it was before:
    /// 0 whole; 1 to 3 begun by an older game, which gave wood at every press and is finished that way;
    /// 4 gone by an older game; from 10 the presses done (1 to 4) and the way; 255 gone. It only ever grows,
    /// so of two who chop at once the larger number counts, once.
    /// </summary>
    public static class DeadTree
    {
        public const int Standing = 3, Lying = 2;
        public const int Gone = 255;
        /// <summary>A trunk that lay already, after the first of its two presses.</summary>
        public const int Once = Base + Standing * Ways;
        private const int Base = 10, Ways = 60, OldTimes = 4;
        private const float Step = 360f / Ways;

        /// <summary>The tremble, the moment it lands, and all of it, in seconds.</summary>
        public const float Shake = .5f, Land = 2f, Total = 2.4f;
        private const float Bounce = 4f;

        // ---- the byte ----

        public static bool Old(int used) => used > 0 && used < OldTimes;
        public static bool IsGone(int used) => used >= Gone || (used >= OldTimes && used < Base);
        /// <summary>Presses done, of those that count in all: 0 to 4.</summary>
        public static int Done(int used) => used < Base || used >= Gone ? 0 : (used - Base) / Ways + 1;
        public static bool Felled(int used) => Done(used) >= Standing;
        /// <summary>The way its cut looks while it stands, the way it fell once it lies, degrees.</summary>
        public static float Way(int used) => used < Base || used >= Gone ? 0f : (used - Base) % Ways * Step;

        /// <summary>After one more press. <paramref name="way"/> counts for the first one and the one that fells.</summary>
        public static int Next(int used, float way)
        {
            int done = Done(used);
            if (done >= Standing + Lying - 1) return Gone;
            if (done == 1 || done == Standing) way = Way(used);
            int step = (int)Math.Round(way / Step) % Ways;
            return Base + done * Ways + (step + Ways) % Ways;
        }

        // ---- wood ----

        /// <summary>
        /// The wood of one press on the lying trunk, before it is rounded: all that four presses on a tree that
        /// gave <paramref name="each"/> a time used to bring, shared over the two. The standing presses give none.
        /// </summary>
        public static float Wood(int each, float yield) => each * OldTimes / (float)Lying * yield;

        // ---- the cut ----

        /// <summary>0 untouched to 1 ready to go: the presses done and the strokes into the next one.</summary>
        public static float Depth(int presses, int hits, int strokes, int of = Standing) =>
            Math.Max(0f, Math.Min(1f, (presses + hits / (float)Math.Max(1, strokes)) / of));

        // ---- the fall ----

        /// <summary>Degrees from upright, <paramref name="t"/> seconds after the last stroke; it ends at <paramref name="final"/>.</summary>
        public static float Angle(float t, float final)
        {
            if (t <= Shake) return 0f;
            if (t < Land) return final * (float)Math.Pow((t - Shake) / (Land - Shake), 2.6);
            if (t < Total) return final - Bounce * (float)Math.Sin(Math.PI * (t - Land) / (Total - Land));
            return final;
        }

        /// <summary>The little shiver after the crack, degrees to either side of upright.</summary>
        public static float Tremble(float t) => t <= 0f || t >= Shake ? 0f : (float)Math.Sin(t * 45f) * .8f * (t / Shake);

        // ---- the cut and the two ends it leaves, at scale 1 ----

        /// <summary>Where the axe goes through: the notch, the cut end of the trunk and the top of the stump.</summary>
        public const float CutHeight = 1f;
        /// <summary>The model Stump is this high and is stretched to the cut and to the thickness of the trunk.</summary>
        public const float StumpHigh = .745f, StumpWide = 1.2f;
        /// <summary>How far from the foot the cut end comes to rest, just off the stump, and how high its middle then is.</summary>
        public const float EndOut = .95f, EndRest = .5f;

        /// <summary>
        /// Where the middle of the cut end is while the trunk goes over, <paramref name="over"/> from 0 to 1:
        /// out early, so that it clears the stump, and down late. Other trees are cut at another
        /// <paramref name="height"/> and end nearer to a thinner stump.
        /// </summary>
        public static void CutEnd(float over, float rest, out float out_, out float up, float height = CutHeight, float far = EndOut)
        {
            over = Math.Max(0f, Math.Min(1f, over));
            out_ = far * (float)Math.Sin(over * Math.PI / 2);
            up = height + (rest - height) * over * over * over;
        }

        // ---- the side ----

        private static readonly float[] Aside = { 33f, 37f };

        /// <summary>
        /// Which way it goes: away from the player (<paramref name="away"/>, degrees) and 30 to 40 to one side,
        /// where <paramref name="room"/> says there is more of it. With the same room, <paramref name="left"/> says.
        /// </summary>
        public static float Side(float away, Func<float, float> room, bool left)
        {
            float best = 0f, most = float.NegativeInfinity;
            for (int i = 0; i < 4; i++)
            {
                float off = Aside[i / 2] * ((i % 2 == 0) == left ? -1f : 1f);
                // As the save will keep it, so that what was looked at is where it falls.
                float way = (((float)Math.Round((away + off) / Step) * Step) % 360f + 360f) % 360f;
                float free = room(way);
                if (free <= most) continue;
                most = free;
                best = way;
            }
            return best;
        }

        /// <summary>How far one gets from the foot this way before something is in the way, up to the trunk's length.</summary>
        public static float Free(float x, float z, float way, float length, Func<float, float, bool> blocked)
        {
            double turn = way * Math.PI / 180;
            float ax = (float)Math.Sin(turn), az = (float)Math.Cos(turn);
            for (float far = 1f; far <= length; far += .5f)
                if (blocked(x + ax * far, z + az * far))
                    return far;
            return length + 1f;
        }
    }
}
