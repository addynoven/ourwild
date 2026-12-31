using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// Things that lie and grow about: berries, mushrooms, sticks, stones, dead wood. Where they are says
    /// <see cref="Growth"/>, what was taken <see cref="Picks"/>, how they look <see cref="GatherView"/>.
    /// </summary>
    public sealed partial class Gathering : Part, IPlants, ISharing, ITimeAway
    {
        private const byte Version = 1;
        private const int MostDrops = 5000;
        private const float LookEvery = .1f, GlintReach = 28f;
        /// <summary>This one hint was given (State.Numbers).</summary>
        private const string DeadOnly = "gather.deadwood";

        private readonly Picks picks = new Picks();
        private readonly List<Dropped> drops = new List<Dropped>();
        private readonly GatherNotes notes = new GatherNotes();
        private readonly GatherSolids solids = new GatherSolids();
        private readonly List<Plant> living = new List<Plant>();
        private readonly List<Lying> glinting = new List<Lying>();
        private GatherView view;
        private GatherChips chips;
        private Func<Vector3, float, float> aim;
        private Lying looked;
        private bool newDay;
        private float lookIn, now, quake;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join() => Parts.Add("gathering", 30, () => new Gathering());

        public override void Begin()
        {
            aim = Play.Aim;
            chips = new GatherChips(Play.Random);
            view = new GatherView(new Growth(Play.World), picks, drops) { Ground = Play.World.Height, Cracks = Cracks, Lands = Lands };
            Play.Walker.Add(solids);
            Morning();
        }

        /// <summary>What is due has come back, and rain has moved the mushrooms.</summary>
        private void Morning()
        {
            newDay = false;
            looked = null;
            work = null;
            glinting.Clear();
            view.Day = Play.State.Day;
            view.Rain = Growth.LastRain(Play.World.Seed, view.Day, Play.State.Number("rain"));
            picks.Tidy(view.Day);
            view.Reset(Play.Walker.Position);
        }

        /// <summary>As after a slept night: what is due is back, and the next look lays it out anew.</summary>
        public void Pass(float hours, int dawns)
        {
            if (dawns <= 0) return;
            picks.Tidy(Play.State.Day);
            newDay = true;
        }

        public override void Tick(float step)
        {
            now += step;
            // Not under a hand that is picking or chopping: it would hold a thing of yesterday, and the same lie there again.
            if (newDay && work == null && !(Play.Get<IHands>()?.Busy ?? false)) Morning();
            Vector3 feet = Play.Walker.Position;
            Work(step, feet);
            lookIn -= step;
            if (lookIn <= 0f)
            {
                lookIn = LookEvery;
                Look(feet);
            }
            view.Tick(step, feet, Hand(), Play.Camera, now);
            chips.Tick(step);
            Quake(step);
            if (looked != null && work == null && looked.By == GrownBy.Hand)
                chips.Glint(looked.Point(feet) + Vector3.up * .05f, Play.Walker.Eye, looked.Look, now);
            Glints();
            notes.Tick(step);
        }

        private void Cracks(Lying one) => Sounds.Cue("tree_crack", one.Foot + Vector3.up, .7f);

        /// <summary>The thump: dust and needles all along the trunk, a jolt, and the animals hear it.</summary>
        private void Lands(Lying one)
        {
            Vector3 along = Quaternion.Euler(0f, one.FallYaw, 0f) * Vector3.forward, side = Vector3.Cross(Vector3.up, along);
            Sounds.Cue("tree_thump", one.At, .9f);
            for (float far = 1f; far <= one.Long; far += 1.4f)
            {
                Vector3 at = one.Foot + along * far;
                float floor = Play.World.Height(at.x, at.z);
                at.y = floor + .2f;
                chips.Burst(ChipKind.Dust, at, side, floor, 4);
                chips.Burst(ChipKind.Dust, at, -side, floor, 4);
                chips.Burst(ChipKind.Needle, at + Vector3.up * .4f, Vector3.zero, floor, 6);
            }
            // Gone by twenty metres. The game has no setting for calm pictures yet.
            quake = Mathf.Max(quake, Mathf.Clamp01(1.3f - Vector3.Distance(one.At, Play.Walker.Position) / 16f));
            if (one.Mine) Play.Tell("noise", "fall", 1f, one.At);
        }

        /// <summary>The walker sets the camera anew in every frame, so this only jolts and leaves nothing behind.</summary>
        private void Quake(float step)
        {
            if (quake <= 0f) return;
            Transform eye = Play.Camera.transform;
            eye.position += (eye.up * Mathf.Sin(now * 47f) + eye.right * (.5f * Mathf.Sin(now * 31f))) * (.035f * quake * quake);
            quake = Mathf.Max(0f, quake - step * 2.2f);
        }

        /// <summary>After a meal that is good for the eyes, berries and mushrooms glint from afar.</summary>
        private void Glints()
        {
            Vector3 eye = Play.Walker.Eye;
            foreach (Lying one in glinting)
                if (one != looked && one.Shown && !one.Empty)
                    chips.Glint(one.At + Vector3.up * Mathf.Min(.8f, one.High), eye, 1f + Vector3.Distance(eye, one.At) * .12f, now + one.At.x * .37f + one.At.z * .61f);
        }

        private Vector3 Hand() => Play.Walker.Eye + Play.Camera.transform.rotation * new Vector3(.18f, -.38f, .45f);

        private void Look(Vector3 feet)
        {
            Lying best = work != null || (Play.Get<ICabin>()?.Inside ?? false) && !AnyDropNear(feet) ? null : view.Best(feet, aim, out _);
            if (best != looked)
            {
                if (looked != null) view.Look(looked, false);
                looked = best;
                if (looked != null) view.Look(looked, true);
            }
            // Its count or the tool in the hand may have changed: the words are made anew.
            offered = null;
            view.Solids(feet, solids.Near);
            glinting.Clear();
            if (Play.Kind("eyes") > 0f) view.Eatable(feet, GlintReach, glinting);
            if (looked == null) LivingTree(feet);
        }

        private bool AnyDropNear(Vector3 feet)
        {
            foreach (Dropped drop in drops)
                if ((drop.At - feet).sqrMagnitude < 9f)
                    return true;
            return false;
        }

        /// <summary>With the axe before a living tree, once in an adventure: that is not what it is for.</summary>
        private void LivingTree(Vector3 feet)
        {
            if (Play.State.Number(DeadOnly) > 0 || Play.Get<IHands>()?.Held != "axe") return;
            Vector3 ahead = feet + Quaternion.Euler(0f, Play.Walker.Yaw, 0f) * Vector3.forward * 1.3f;
            living.Clear();
            Scatter.Trees(Play.World, ahead.x - 3.5f, ahead.z - 3.5f, 7f, living);
            foreach (Plant tree in living)
                if (new Vector2(tree.X - ahead.x, tree.Z - ahead.z).sqrMagnitude < 1.2f)
                {
                    TellDeadOnly();
                    return;
                }
        }

        private bool TellDeadOnly()
        {
            if (Play.State.Number(DeadOnly) > 0) return false;
            Play.State.Numbers[DeadOnly] = 1;
            Play.Say("Dead wood only. The living trees stay.", 3.5f);
            return true;
        }

        // ---- E ----

        public override bool Offers(out Offer offer)
        {
            offer = default;
            if (work != null || looked == null || looked.Empty || !looked.Shown) return false;
            Lying one = looked;
            Vector3 at = one.Point(Play.Walker.Position);
            float far = Play.Aim(at, one.By == GrownBy.Hand ? 2.6f : 3f);
            if (float.IsInfinity(far)) return false;
            // The words and the deed are made when the look goes to another thing, ten times a second at most,
            // not in every frame one looks at it.
            if (offered != one)
            {
                offered = one;
                offeredWords = Words(one);
                offeredDo = () => Press(one);
            }
            offer = new Offer { At = at, Far = one.By == GrownBy.Hand ? far : far + .6f, Words = offeredWords, Do = offeredDo };
            return true;
        }

        private Lying offered;
        private string offeredWords;
        private Action offeredDo;

        private string Words(Lying one)
        {
            if (one.By == GrownBy.Axe) return Has("axe") ? "chop dead wood" : "look at the dead wood";
            if (one.By == GrownBy.Pick) return Has("pick") ? "break stone" : "look at the boulder";
            return PickWords(one.Item, one.Count, one.Drop != null);
        }

        /// <summary>"pick chanterelle", "take 3 wood".</summary>
        public static string PickWords(string item, int count, bool dropped)
        {
            ItemInfo info = Items.Of(item);
            string name = info.Name.ToLowerInvariant();
            if (dropped) return count > 1 ? "take " + count + " " + name : "take " + name;
            switch (item)
            {
                case "reed": return "cut reeds";
                case "clay": return "dig clay";
                case "stick": return "take sticks";
            }
            return (info.Kind == ItemKind.Plant || info.Kind == ItemKind.Mushroom || info.Kind == ItemKind.Food ? "pick " : "take ") + name;
        }

        private void Press(Lying one)
        {
            if (one.Empty || work != null) return;
            if (one.By != GrownBy.Hand)
            {
                Begin(one);
                return;
            }
            Vector3 at = one.Point(Play.Walker.Position);
            var hands = Play.Get<IHands>();
            if (hands == null) Take(one);
            else hands.Do("pickup", at, () => Take(one));
        }

        /// <summary>The hand has met it.</summary>
        private void Take(Lying one)
        {
            if (one.Empty) return;
            Vector3 at = one.Point(Play.Walker.Position);
            // What grew here may bring more with better tools; what was put down is what it is.
            int got = one.Drop != null ? Play.Gain(one.Item, one.Count, at) : Play.Gather(one.Item, one.Count, at);
            if (got <= 0)
            {
                view.Shake(one, .6f);
                return;
            }
            int left = Mathf.Max(0, one.Count - got);
            if (one.Drop != null && left > 0)
            {
                one.Count = one.Drop.Count = left;
                view.Shake(one, .6f);
                return;
            }
            if (one.Drop != null) drops.Remove(one.Drop);
            else picks.Take(one.Key, Play.State.Day);
            if (one.Soft) chips.Burst(ChipKind.Leaf, at, Vector3.zero, one.At.y, 5);
            if (looked == one) looked = null;
            view.Leave(one, Leaving.ToHand, Hand());
            // What did not fit stays here.
            if (left > 0) Drop(one.Item, left, new Vector3(one.At.x, Play.World.Height(one.At.x, one.At.z), one.At.z));
            Play.Studio.KeepSoon();
        }

        // ---- IPlants ----

        public void Drop(string item, int count, Vector3 at) => Drop(item, count, at, at + Vector3.up * .55f);

        private void Drop(string item, int count, Vector3 at, Vector3 from)
        {
            if (string.IsNullOrEmpty(item) || count <= 0) return;
            // Out of doors it falls to the ground or a deck, or floats. On a floor or in a cave it lies where it was put.
            float ground = Mathf.Max(Play.World.Height(at.x, at.z), WorldData.WaterLevel + .02f);
            bool roof = (Play.Get<ICabin>()?.Inside ?? false) || (Play.Get<ICaves>()?.Inside ?? false);
            if (!roof) at.y = Mathf.Max(ground, Play.Walker.Floor(at.x, at.z, at.y));
            var drop = new Dropped { Id = Play.Random.Next(1, int.MaxValue), Item = item, Count = count, At = at, Yaw = (float)Play.Random.NextDouble() * 360f };
            drops.Add(drop);
            view?.Put(drop, from);
        }

        public bool Take(string item, Vector3 at)
        {
            Dropped drop = Dropped.TakeOne(drops, item, at);
            if (drop == null) return false;
            if (looked != null && looked.Drop == drop && drop.Count <= 0) looked = null;
            view?.Less(drop);
            Play.Studio.KeepSoon();
            return true;
        }

        public bool Nearest(string item, Vector3 from, float within, out Vector3 at, bool dropped = false)
        {
            if (dropped || view == null || !view.Nearest(item, from, within, out at))
            {
                at = default;
                return NearestDrop(item, from, within, ref at);
            }
            within = new Vector2(at.x - from.x, at.z - from.z).magnitude;
            NearestDrop(item, from, within, ref at);
            return true;
        }

        private bool NearestDrop(string item, Vector3 from, float within, ref Vector3 at)
        {
            Dropped drop = Dropped.Nearest(drops, item, from, within);
            if (drop != null) at = drop.At;
            return drop != null;
        }

        /// <summary>For the test player's film.</summary>
        internal Lying StandingDead(Vector3 from) => view?.StandingDead(from);

        // ---- playing together ----

        private GatherShares shares;

        public IShares Shares => shares ??= new GatherShares(picks, drops, () => Play.State.Day)
        {
            Picked = key =>
            {
                Lying one = view?.Took(key);
                if (one == null || !one.Empty) return;
                if (looked == one) looked = null;
                solids.Near.Remove(one);
            },
            Put = drop => view?.Put(drop, drop.At + Vector3.up * .3f),
            Less = drop =>
            {
                if (looked != null && looked.Drop == drop && drop.Count <= 0) looked = null;
                if (drop.Count > 0) view?.Less(drop);
                else view?.Gone(drop);
            },
            Anew = () =>
            {
                looked = null;
                work = null;
                glinting.Clear();
                view?.Reset(Play.Walker.Position);
            }
        };

        // ---- the rest ----

        public override void Heard(in Happening what)
        {
            if (what.What == "gained") notes.Add(what.Which, Mathf.RoundToInt(what.Amount));
            else if (what.What == "morning") newDay = true;
        }

        public override void Draw() => notes.Draw();

        public override void Write(BinaryWriter to)
        {
            to.Write(Version);
            picks.Tidy(Play.State.Day);
            picks.Write(to);
            // More than anybody carries together; the oldest would be left behind.
            int from = Math.Max(0, drops.Count - MostDrops);
            to.Write(drops.Count - from);
            for (int i = from; i < drops.Count; i++)
            {
                Dropped drop = drops[i];
                to.Write(drop.Item);
                to.Write(drop.Count);
                to.Write(drop.At.x);
                to.Write(drop.At.y);
                to.Write(drop.At.z);
                to.Write(drop.Yaw);
            }
        }

        public override void Read(BinaryReader from)
        {
            if (from.ReadByte() != Version) throw new InvalidDataException("Gathering of another version");
            picks.Read(from);
            drops.Clear();
            int count = from.ReadInt32();
            if (count < 0 || count > MostDrops) throw new InvalidDataException("Bad count of things put down");
            for (int i = 0; i < count; i++)
                drops.Add(new Dropped
                {
                    Id = i + 1, Item = from.ReadString(), Count = Math.Max(1, from.ReadInt32()),
                    At = new Vector3(from.ReadSingle(), from.ReadSingle(), from.ReadSingle()), Yaw = from.ReadSingle()
                });
        }

        public override void End()
        {
            chips?.Free();
            view?.Free();
        }
    }
}
