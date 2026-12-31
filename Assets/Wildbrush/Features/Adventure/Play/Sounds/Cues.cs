using System;
using System.Collections.Generic;

namespace Wildbrush.Adventure.Play
{
    /// <summary>A sound to play once: the file's name, how loud, and how much its pitch may wander.</summary>
    public readonly struct Sfx
    {
        public readonly string Name;
        public readonly float Volume, Wander;

        public Sfx(string name, float volume, float wander = .05f)
        {
            Name = name;
            Volume = volume;
            Wander = wander;
        }
    }

    /// <summary>Which sound answers which deed. No scene, no sound.</summary>
    public static class Cues
    {
        /// <summary>What a gained thing sounds like, by what it is made of.</summary>
        public static Sfx Gained(string item)
        {
            switch (item)
            {
                case "wood": case "stick": case "reed": case "resin": case "plank": case "carving":
                    return new Sfx("gain_wood", .45f, .08f);
                case "stone": case "clay": case "iron":
                    return new Sfx("gain_stone", .4f, .08f);
                case "crystal": case "glass": case "lamp_oil": case "nail":
                    return new Sfx("gain_glass", .28f);
                case "moss": case "feather": case "cloth": case "rope":
                    return new Sfx("gain_plant", .4f, .08f);
            }
            switch (Items.Of(item).Kind)
            {
                case ItemKind.Plant: case ItemKind.Mushroom: case ItemKind.Seed: case ItemKind.Food:
                    return new Sfx("gain_plant", .4f, .08f);
                case ItemKind.Tool:
                    return new Sfx("tool_out", .35f);
                case ItemKind.Find:
                    return new Sfx("find", .4f, 0f);
                default:
                    return new Sfx("gain_soft", .3f);
            }
        }

        /// <summary>The sound of something told (docs/adventure-code.md). False: it has none of its own.</summary>
        public static bool Of(string what, string which, float amount, Random random, out Sfx cue)
        {
            string two = random.Next(2) == 0 ? "_1" : "_2";
            float loud = amount < 0f ? 0f : amount > 1f ? 1f : amount;
            switch (what)
            {
                case "gained": cue = Gained(which); break;
                case "noise":
                    cue = which == "chop" ? new Sfx("chop" + two, .65f * loud, .07f)
                        : which == "mine" ? new Sfx("mine" + two, .55f * loud, .07f) : default;
                    break;
                case "caught": cue = new Sfx("splash", .55f); break;
                case "cooked": cue = new Sfx("cook", .45f, .02f); break;
                case "crafted": cue = new Sfx("craft", .5f, .02f); break;
                case "built": cue = new Sfx("build", .6f, 0f); break;
                case "found": cue = new Sfx("find", .5f, 0f); break;
                case "goal": cue = new Sfx("find", .3f, 0f); break;
                case "planted": cue = new Sfx("sow", .5f); break;
                case "harvested": cue = new Sfx("harvest", .5f); break;
                case "tool": cue = string.IsNullOrEmpty(which) ? new Sfx("tool_in", .3f) : new Sfx("tool_out", .35f); break;
                case "lit": cue = new Sfx("lit", .5f); break;
                case "eat": cue = new Sfx("gain_soft", .2f); break;
                default: cue = default; break;
            }
            return cue.Name != null;
        }

        /// <summary>The voice of an animal that was met or fed, or null.</summary>
        public static string Voice(string animal)
        {
            switch (animal)
            {
                case "fox": return "fox_yip";
                case "deer": case "stag": return "deer_snort";
                case "duck": return "duck";
                case "owl": return "owl";
                case "bear": return "bear_growl";
                case "rabbit": return "harvest";
                case "songbird": return "bird";
                default: return null;
            }
        }
    }

    /// <summary>The same sound asked for twice in the same breath is played once.</summary>
    public sealed class Throttle
    {
        private readonly Dictionary<string, double> last = new Dictionary<string, double>(StringComparer.Ordinal);

        public bool Pass(string name, double now, double apart = .15)
        {
            if (last.TryGetValue(name, out double then) && now - then < apart) return false;
            last[name] = now;
            return true;
        }
    }

    /// <summary>Nobody tells that a tree falls: it is when the axe has stopped after some strokes.</summary>
    public sealed class ChopEar
    {
        /// <summary>Longer than the time between two strokes of one deed.</summary>
        private const float Silence = 1.45f;
        private int strokes;
        private float since;

        public void Hit()
        {
            strokes++;
            since = 0f;
        }

        /// <summary>The strokes so far brought nothing down.</summary>
        public void Hush() => strokes = 0;

        /// <summary>True once, when the wood gives way.</summary>
        public bool Tick(float step)
        {
            if (strokes == 0 || (since += step) < Silence) return false;
            bool falls = strokes >= 2;
            strokes = 0;
            return falls;
        }
    }

    /// <summary>
    /// Nor are cast and reel told: with the rod in busy hands the first deed throws the line, the next ones
    /// wind it in, until a fish is landed or the rod is put away.
    /// </summary>
    public sealed class RodEar
    {
        /// <summary>A cast is over after this long; hands still busy then are reeling.</summary>
        private const float Cast = 1.7f, Turn = .8f, Forgotten = 45f;
        private bool was, out_;
        private float busy, next, idle;

        /// <summary>The line is in: landed, lost or put away.</summary>
        public void In() => out_ = false;

        /// <summary>"cast", "reel" or null for this frame.</summary>
        public string Tick(float step, bool rod, bool hands)
        {
            if (!rod) out_ = false;
            bool now = rod && hands, began = now && !was;
            was = now;
            // A line nobody has wound for so long is in again: nothing tells an empty one coming back.
            idle = now ? 0f : idle + step;
            if (idle > Forgotten) out_ = false;
            if (!now) return null;
            if (began)
            {
                busy = 0f;
                next = Cast;
                if (!out_)
                {
                    out_ = true;
                    return "cast";
                }
                next = Turn;
                return "reel";
            }
            if ((busy += step) < next) return null;
            next += Turn;
            return "reel";
        }
    }
}
