using UnityEngine;
using Wildbrush.Sound;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play
{
    // How fishing looks and sounds: the float and its line, the fish, the small words, the pull on the eye.
    public sealed partial class Fishing
    {
        private const int Words = 4, Lessons = 3;
        private const float WordLife = 1.5f;
        /// <summary>How hard it rains, 0 to 1, once a weather sets it; 0 until then.</summary>
        private static readonly int RainId = Shader.PropertyToID("_Rain");

        private struct Said
        {
            public string What;
            public Vector3 At;
            public float Age;
        }

        private FishingLine line;
        private FishBelow below;
        private FishShown shown;
        private Soundscape mix;
        private AudioClip[] plops;
        private AudioClip click, splash, swish, chime, creak;
        private readonly Said[] said = new Said[Words];
        private int nextWord;
        private float dip, bend, slack = .4f, time, nextAim, strained, card, lesson, baitShown;
        private Vector3 hang, swing, bobbed;
        private Vector2 pull;
        private string keepWords = "keep it", cardName = "", cardWeight = "", cardRecord, baitWords = "", lessonWords = "";
        private bool drips;

        private void BeginShow()
        {
            line = new FishingLine(Play.Root);
            below = new FishBelow(Play, waters);
            shown = new FishShown(Play.Root);
            plops = new[] { Synth.Plop(Synth.Note(9)), Synth.Plop(Synth.Note(14)), Synth.Plop(Synth.Note(4)) };
            click = Synth.Plop(1250f);
            chime = Synth.Chime(12);
            swish = MakeSwish();
            splash = Resources.Load<AudioClip>("Sound/oar_1");
            creak = Resources.Load<AudioClip>("Sound/creak2");
            for (int i = 0; i < Words; i++) said[i].Age = WordLife;
            SetBait(bait);
        }

        private void EndShow()
        {
            EndShared();
            line?.End();
            below?.End();
            shown?.End();
            if (plops != null)
                foreach (AudioClip plop in plops) Object.Destroy(plop);
            Object.Destroy(click);
            Object.Destroy(chime);
            Object.Destroy(swish);
        }

        // ---- once a frame, after the rules ----

        private void TickShow(float step, IHands hands)
        {
            time += step;
            Transform eye = Play.Camera.transform;
            Vector3 tip = hands != null ? hands.Tip : eye.position + eye.forward * 1.2f + eye.right * .3f + eye.up * .12f;
            Hang(tip, eye, step);
            switch (now)
            {
                case Now.Idle:
                case Now.Drawing:
                case Now.Casting: floatAt = hang; break;
                // From the fish back under the tip.
                case Now.Caught:
                case Now.Leaving: floatAt = Vector3.Lerp(floatAt, hang, now == Now.Leaving ? 1f : Mathf.Clamp01(since * 2f)); break;
                case Now.Waiting:
                case Now.Bite: Bob(step); break;
                case Now.Fighting: Dragged(step); break;
                case Now.Landing: floatAt = shown.Position + Vector3.up * .05f; break;
                case Now.Returning: Return(); break;
            }
            Fish(eye, step);

            bool any = rod;
            line.Show(any);
            float wantedSlack = now == Now.Waiting ? .55f : now == Now.Flying ? .5f : now == Now.Bite ? .2f : now == Now.Fighting ? .4f * (1f - Mathf.Clamp01(fight.Tension * 2f)) : .08f;
            slack = Mathf.Lerp(slack, wantedSlack, 1f - Mathf.Exp(-4f * step));
            float tension = now == Now.Fighting ? fight.Tension : now == Now.Landing ? .5f : now == Now.Bite ? .35f : 0f;
            if (any)
            {
                bool overWater = Out && now != Now.Landing;
                line.Draw(tip, floatAt, slack, tension, overWater ? level : float.NegativeInfinity, eye.position, step);
                line.Float(floatAt, bobbed, eye.position);
            }
            line.TickRings(step, eye.position);
            bool about = now == Now.Waiting || now == Now.Bite || now == Now.Fighting;
            below.Tick(step, about, now == Now.Fighting && jump < 0f ? fishAt : (Vector3?)null, now == Now.Fighting ? fight.Tension : 0f);

            bend = Mathf.Lerp(bend, Mathf.Clamp01(tension), 1f - Mathf.Exp(-7f * step));
            Pull(eye, step);

            for (int i = 0; i < Words; i++) said[i].Age += step;
            card = Mathf.MoveTowards(card, now == Now.Caught ? 1f : 0f, step * 2.2f);
            baitShown = Mathf.MoveTowards(baitShown, now == Now.Idle && rod && ahead || now == Now.Drawing ? 1f : 0f, step * 2f);
            Teach(step);
        }

        /// <summary>At rest the float hangs a hand under the tip and swings after it.</summary>
        private void Hang(Vector3 tip, Transform eye, float step)
        {
            Vector3 rest = tip + Vector3.down * .38f;
            if (now == Now.Drawing) rest += -eye.forward * (.45f * power) + eye.up * (.3f * power);
            if ((hang - rest).sqrMagnitude > 4f)
            {
                hang = rest;
                swing = Vector3.zero;
            }
            swing += (rest - hang) * (60f * step);
            swing *= Mathf.Exp(-6f * step);
            hang += swing * step;
            Vector3 off = Vector3.ClampMagnitude(hang - rest, .3f);
            hang = rest + off;
        }

        private void Bob(float step)
        {
            dip = Mathf.Lerp(dip, now == Now.Bite ? .3f : 0f, 1f - Mathf.Exp(-(now == Now.Bite ? 11f : 3.5f) * step));
            Vector3 at = Vector3.Lerp(floatAt, target, 1f - Mathf.Exp(-3f * step));
            float seed = target.x + target.z;
            bobbed = new Vector3(Mathf.Sin(time * 1.1f + seed), 0f, Mathf.Cos(time * .83f + seed)) * .16f;
            at.y = waters.Surface(at.x, at.z, level) + .012f * Mathf.Sin(time * 1.7f + seed) + .007f * Mathf.Sin(time * 2.9f) - dip;
            // From the air into its bobbing without a jump.
            floatAt = since < .4f && now == Now.Waiting ? Vector3.Lerp(floatAt, at, since / .4f) : at;
        }

        private void Dragged(float step)
        {
            Vector3 home = Walker.Position - fishAt;
            home.y = 0f;
            home = home.normalized;
            if (atHole)
            {
                floatAt = Vector3.Lerp(floatAt, target + Vector3.down * (.06f * fight.Tension), 1f - Mathf.Exp(-12f * step));
                bobbed = Vector3.zero;
                return;
            }
            Vector3 at = jump >= 0f ? shown.Position : fishAt + home * (.3f + shown.Length * .3f);
            if (jump < 0f) at.y = level - .05f - .12f * fight.Tension + .03f * Mathf.Sin(time * 9f);
            floatAt = Vector3.Lerp(floatAt, at, 1f - Mathf.Exp(-12f * step));
            bobbed = home * (.5f * fight.Tension);
        }

        private void Return()
        {
            float t = Mathf.SmoothStep(0f, 1f, since / ReturnTime);
            floatAt = Vector3.Lerp(from, hang, t);
            // First over the water, then up to the rod.
            float lift = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.35f, 1f, t));
            floatAt.y = Mathf.Lerp(from.y, hang.y, lift);
            bobbed = Vector3.zero;
        }

        /// <summary>The fish seen whole: its leap, its way up to the hand, in the hand, and its way out of it.</summary>
        private void Fish(Transform eye, float step)
        {
            if (jump >= 0f)
            {
                if (jump == 0f)
                {
                    shown.Show(true);
                    from = new Vector3(fishAt.x, level, fishAt.z);
                    Splash(from, 1.2f);
                    Splashing(.45f, from);
                    Word("splash", from);
                }
                jump += step / JumpTime;
                float t = Mathf.Min(1f, jump), high = .55f + shown.Length;
                Vector3 along = Vector3.Cross(Vector3.up, from - Walker.Position).normalized * (fight.Way < 0 ? -1f : 1f);
                Vector3 at = from + along * (1.3f * (t - .5f)) + Vector3.up * (4f * high * t * (1f - t) - .25f);
                Vector3 way = along + Vector3.up * (2.2f * (1f - 2f * t));
                shown.Pose(at, Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(0f, 0f, 50f * Mathf.Sin(t * 6.3f)), false, step);
                if (jump >= 1f)
                {
                    jump = -1f;
                    shown.Show(false);
                    fishAt = new Vector3(at.x, fishAt.y, at.z);
                    Splash(fishAt, 1.4f);
                    Splashing(.5f, fishAt);
                }
                return;
            }
            Vector3 hand = InHand(eye, out Quaternion turn);
            if (now == Now.Landing)
            {
                shown.Show(true);
                float t = Mathf.SmoothStep(0f, 1f, since / LandTime);
                Vector3 at = Vector3.Lerp(from, hand, t) + Vector3.up * (.5f * 4f * t * (1f - t));
                Quaternion hung = Quaternion.LookRotation(Vector3.up + eye.forward * .2f, -eye.forward);
                fishTurn = Quaternion.Slerp(hung, turn, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.45f, 1f, t)));
                shown.Pose(at, fishTurn, false, step);
                // It drips on its way.
                if (!drips && t > .3f)
                {
                    drips = true;
                    Splash(new Vector3(at.x, level, at.z), .3f);
                }
            }
            else if (now == Now.Caught)
            {
                drips = false;
                // Follows the eye softly, as something with a weight does.
                float ease = 1f - Mathf.Exp(-14f * step);
                shown.Pose(Vector3.Lerp(shown.Position, hand, ease), Quaternion.Slerp(shown.Rotation, turn, ease), true, step);
            }
            else if (now == Now.Leaving)
            {
                float t = Mathf.Clamp01(since / LeaveTime);
                if (keeping)
                {
                    Vector3 bag = eye.position - eye.up * .75f + eye.right * .25f + eye.forward * .15f;
                    shown.Pose(Vector3.Lerp(from, bag, t * t), fishTurn, true, step);
                    if (t >= .85f) shown.Show(false);
                    return;
                }
                Vector3 water = target + Vector3.down * .3f;
                Vector3 at = Vector3.Lerp(from, water, t) + Vector3.up * (.35f * 4f * t * (1f - t));
                Vector3 down = (water - from).normalized + Vector3.down * (t * .8f);
                shown.Pose(at, Quaternion.Slerp(fishTurn, Quaternion.LookRotation(down, Vector3.up), t * 1.6f), false, step);
                if (t < .92f || drips) return;
                drips = true;
                shown.Show(false);
                Splash(target, .9f);
                Plop(2, .3f, target);
                Word("plosh", target);
            }
            else drips = false;
        }

        private Vector3 InHand(Transform eye, out Quaternion turn)
        {
            float size = shown.Length, far = Mathf.Clamp(.3f + size * .85f, .34f, 1.25f);
            turn = Quaternion.LookRotation(-eye.right + eye.up * (.22f + .03f * Mathf.Sin(time * 1.3f)) + eye.forward * .12f, eye.up);
            return eye.position + eye.forward * far - eye.up * (.05f + far * .1f + .006f * Mathf.Sin(time * 1.9f)) - eye.right * (size * .12f);
        }

        /// <summary>The fish draws the eye along with it, a degree or so.</summary>
        private void Pull(Transform eye, float step)
        {
            Vector2 wanted = Vector2.zero;
            if (now == Now.Fighting && !Ui.Still)
            {
                Vector3 to = fishAt - Walker.Position;
                float off = Mathf.Clamp(Mathf.DeltaAngle(Walker.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) / 20f, -1f, 1f);
                wanted = new Vector2(off * 1.3f, .8f) * Mathf.Clamp01(fight.Tension);
            }
            pull = Vector2.Lerp(pull, wanted, 1f - Mathf.Exp(-4f * step));
            if (pull.sqrMagnitude > 1e-5f) eye.rotation *= Quaternion.Euler(pull.y, pull.x, -pull.x * .7f);
        }

        // ---- answers ----

        /// <summary>While one draws back, a faint ring shows where the float would fall.</summary>
        private void Aim(Vector3 at)
        {
            if (time < nextAim) return;
            nextAim = time + .42f;
            line.AddRing(at, .1f);
        }

        private void Splash(Vector3 at, float strength)
        {
            if (waters.InCave || atHole) line.AddRing(new Vector3(at.x, level, at.z), strength);
            else Play.Land.Ripple(at.x, at.z, strength);
        }

        private void Word(string what, Vector3 at)
        {
            said[nextWord] = new Said { What = what, At = new Vector3(at.x, level + .25f, at.z) };
            nextWord = (nextWord + 1) % Words;
        }

        private void Sound(AudioClip clip, float volume, float pitch, Vector3? at = null)
        {
            if (mix == null) mix = Object.FindAnyObjectByType<Soundscape>();
            if (mix == null || clip == null) return;
            Vector3 to = at.HasValue ? at.Value - Walker.Eye : Vector3.zero;
            float far = Mathf.Clamp01(to.magnitude / 30f);
            float side = to.sqrMagnitude > .01f ? Vector3.Dot(to.normalized, Play.Camera.transform.right) * .7f : 0f;
            mix.Play(clip, volume * (1f - .6f * far), pitch, side, Soundscape.Layer.Effects, far * .6f);
        }

        private float Vary(float wide = .06f) => 1f + wide * (2f * (float)Play.Random.NextDouble() - 1f);
        private void Plop(int which, float volume, Vector3 at) => Sound(plops[which], volume, Vary(), at);
        private void Splashing(float volume, Vector3 at) => Sound(splash, volume, Vary(.12f), at);
        private void Click(float pitch) => Sound(click, .07f, pitch * Vary());
        private void Swish() => Sound(swish, .22f, Vary());

        /// <summary>The line is too tight: it creaks before it gives.</summary>
        private void Strain()
        {
            if (fight.Strained <= 0f) strained = 0f;
            else if (strained <= 0f && fight.Strained > .2f)
            {
                strained = 1f;
                Sound(creak, .2f, 1.35f);
                Word("creak", floatAt);
            }
        }

        private void Praise(string record)
        {
            cardName = Items.Of(kind.Id).Name;
            cardWeight = FishRecords.Weight(kg);
            cardRecord = record;
            keepWords = "keep the " + kind.Name;
            Sound(chime, record != null ? .24f : .12f, record != null ? 1f : .84f);
        }

        private void SetBait(string next)
        {
            bait = next;
            baitWords = "Bait  " + (next != null ? Items.Of(next).Name : "none") + (StudioScreen.Touching ? "" : "  ·  B");
        }

        /// <summary>A breath of air as the rod comes forward.</summary>
        private static AudioClip MakeSwish()
        {
            var random = new System.Random(4);
            var data = new float[(int)(Synth.Rate * .42f)];
            float low = 0f, lower = 0f;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)data.Length, open = Mathf.Sin(Mathf.PI * Mathf.Sqrt(t));
                low += ((float)random.NextDouble() * 2f - 1f - low) * (.06f + .22f * open);
                lower += (low - lower) * .05f;
                data[i] = (low - lower) * open * open * .9f;
            }
            AudioClip clip = AudioClip.Create("swish", data.Length, 1, Synth.Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        // ---- words on the screen ----

        /// <summary>The first few times a line of help; in a boat always, for there the host shows no offer of ours.</summary>
        private void Teach(float step)
        {
            bool learning = Play.State.Number(FishRecords.Caught) < Lessons, afloat = Walker.Rowing > 0;
            string wanted = null;
            if (now == Now.Fighting && learning) wanted = fight.Running ? "let it run, and lean the other way" : "hold to reel it in";
            else if (now == Now.Waiting && learning && since < 7f) wanted = "wait for the float to go under";
            else if (now == Now.Bite && (learning || afloat)) wanted = "now, lift the rod";
            else if (afloat && now == Now.Idle && rod && ahead && learning) wanted = StudioScreen.Touching ? "hold Cast, then let go" : "hold the left button, let go to cast";
            else if (afloat && now == Now.Caught) wanted = StudioScreen.Touching ? "Keep takes it" : "left button keeps it";
            bool same = wanted == null || wanted == lessonWords;
            lesson = Mathf.MoveTowards(lesson, wanted != null && same ? 1f : 0f, step * 4f);
            // The old line fades before the new one comes.
            if (!same && lesson <= 0f) lessonWords = wanted;
        }

        public override void Draw()
        {
            if (Play.Studio.PageOpen) return;
            float high = Screen.height, wide = Screen.width, big = Mathf.Max(16, high / 40f), little = Mathf.Max(11, high / 80f);
            for (int i = 0; i < Words; i++)
            {
                if (said[i].Age >= WordLife) continue;
                float t = said[i].Age / WordLife;
                Vector3 at = Play.Camera.WorldToScreenPoint(said[i].At + Vector3.up * (.35f * t));
                if (at.z <= 0f) continue;
                float shows = Mathf.Clamp01(t * 8f) * Mathf.Clamp01((1f - t) * 2.2f) * .85f;
                Ui.Name(new Rect(at.x - 100f, high - at.y - big * 2f, 200f, big * 1.4f), said[i].What, big * .85f, Faint(Ui.Cream, shows));
            }
            if (lesson > 0f && lessonWords.Length > 0)
                Ui.Label(new Rect(0f, high * .7f, wide, big * 1.6f), lessonWords, big * .8f, Faint(Ui.Cream, lesson * .9f));
            if (baitShown > 0f) Ui.Caps(wide / 2f, high * .945f, baitWords, little, Faint(Ui.Cream, baitShown * .75f));
            if (card <= 0f) return;
            float come = Mathf.SmoothStep(0f, 1f, card), top = high * .575f + (1f - come) * big * .5f;
            Ui.Name(new Rect(0f, top, wide, big * 2.2f), cardName, big * 1.7f, Faint(Ui.Cream, come));
            Ui.Caps(wide / 2f, top + big * 2.3f, cardWeight, little * 1.25f, Faint(Ui.Cream, come));
            if (cardRecord != null) Ui.Label(new Rect(0f, top + big * 3.2f, wide, big * 1.3f), cardRecord, big * .8f, Faint(Ui.Gold, come));
            Ui.Caps(wide / 2f, high * .76f + big * 3.1f, StudioScreen.Touching ? "Put back lets it go" : "F  let it go", little, Faint(Ui.Cream, come * .85f));
        }

        private static Color Faint(Color colour, float shows) => new Color(colour.r, colour.g, colour.b, colour.a * shows);
    }
}
