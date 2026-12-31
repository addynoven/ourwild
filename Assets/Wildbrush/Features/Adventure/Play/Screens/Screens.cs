using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play.PaperPages
{
    /// <summary>
    /// The paper pages of the adventure: bag, making, store and building. This part opens them at the
    /// stations of the cabin and keeps the one thing being made going when its page is closed.
    /// </summary>
    public sealed class Screens : Part
    {
        private const float LookEvery = .2f, StandBefore = .7f, HandHigh = 1.05f, Reach = 1.9f, ChairBehind = .3f;
        private const byte Version = 1;

        private Work work;
        private Satchel leaving;
        private Action openStove, openBench, openDesk, openStore;
        private Vector3 stationAt;
        private string stationWords;
        private Action stationDo;
        private Station bench;
        private float lookAt, stationBehind;
        private string eating;
        private (string recipe, float left, int waiting) saved;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Join()
        {
            Parts.Add("screens", 90, () => new Screens());
            Pages.Add("bag", Key.I, (play, about) => new Satchel(play, Leaf.Bag), true);
            Pages.Add("craft", Key.None, (play, about) => new Satchel(play, Leaf.Make, about is Station at ? at : Station.Hands));
            Pages.Add("store", Key.None, (play, about) => new Satchel(play, Leaf.Store));
            Pages.Add("build", Key.U, (play, about) => new Satchel(play, Leaf.Build), true);
        }

        internal Work Work => work ??= new Work(Play);

        public override void Begin()
        {
            openStove = () => Play.Open("craft", Station.Stove);
            openBench = () => Play.Open("craft", bench);
            openDesk = () => Play.Open("craft", Station.Desk);
            openStore = () => Play.Open("store");
            if (saved.recipe != null) Work.Now.Resume(saved.recipe, saved.left, saved.waiting);
        }

        public override void Tick(float step)
        {
            Work.Tick(step);
            if (eating != null) Eat();
            lookAt -= step;
            if (lookAt > 0f) return;
            lookAt = LookEvery;
            Look();
        }

        /// <summary>The station best aimed at, a few times a second.</summary>
        private void Look()
        {
            stationDo = null;
            IReadOnlyList<StationAt> all = Play.Get<ICabin>()?.Stations;
            if (all == null) return;
            float best = float.PositiveInfinity;
            for (int i = 0; i < all.Count; i++)
            {
                StationAt one = all[i];
                string words;
                Action act;
                switch (one.Kind)
                {
                    case "cook": words = "cook"; act = openStove; break;
                    case "craft": words = "make something"; act = openBench; break;
                    case "store": words = "open the store"; act = openStore; break;
                    // The nook in the main house is a desk only for whoever has learned to draw.
                    case "read" when Play.State.Learned(Book.Brings(Station.Desk)): words = "draw at the desk"; act = openDesk; break;
                    default: continue;
                }
                float turn = one.Yaw * Mathf.Deg2Rad;
                var at = new Vector3(one.At.x + Mathf.Sin(turn) * StandBefore, one.At.y + HandHigh, one.At.z + Mathf.Cos(turn) * StandBefore);
                // In a chair to read in, whoever has a book for it goes first.
                float behind = one.Kind == "read" && one.Name != "desk" ? ChairBehind : 0f;
                float far = Play.Aim(at, Reach) + behind;
                if (!(far < best)) continue;
                stationBehind = behind;
                best = far;
                stationAt = at;
                stationWords = words;
                stationDo = act;
                if (one.Kind == "craft") bench = one.Room == "greenhouse" ? Station.Greenhouse : Station.Workbench;
            }
        }

        public override bool Offers(out Offer offer)
        {
            offer = default;
            if (stationDo == null) return false;
            // Before an armchair E sits down first, and in it one draws.
            if (stationBehind > 0f && !Play.Walker.Seated && Play.Walker.BuildingHint != null) return false;
            float far = Play.Aim(stationAt, Reach);
            if (float.IsInfinity(far)) return false;
            offer = new Offer { At = stationAt, Words = stationWords, Do = stationDo, Far = far + stationBehind };
            return true;
        }

        public override void Heard(in Happening what) => Work.Heard(what);

        // ---- eating: chosen on the page, done with the hands when it is closed ----

        internal void EatSoon(string meal) => eating = meal;

        private void Eat()
        {
            string meal = eating;
            eating = null;
            // At the mouth, or at once where there are no hands to be seen.
            if (Play.Get<IHands>()?.Do(meal == "herb_tea" ? "drink" : "eat", Play.Walker.Eye, () => Eaten(meal), with: meal) ?? false) return;
            Eaten(meal);
        }

        private void Eaten(string meal)
        {
            Kindness good = Play.State.Eat(Play.Me, meal, Play.Hour);
            if (good != null) Play.Say(good.Words, 3.5f);
        }

        // ---- a closed page fades over the world ----

        internal void Fade(Satchel page)
        {
            leaving?.Free();
            leaving = page;
        }

        public override void Draw()
        {
            if (leaving == null || leaving.DrawLeaving()) return;
            leaving.Free();
            leaving = null;
        }

        public override void Write(BinaryWriter to)
        {
            // Only what is paid for here.
            Making now = Work.Now;
            if (now.By != Making.Hand.Ours) return;
            to.Write(Version);
            to.Write(now.Recipe.Id);
            to.Write(now.Left);
            to.Write(now.Waiting);
        }

        public override void Read(BinaryReader from)
        {
            if (from.ReadByte() != Version) return;
            saved = (from.ReadString(), from.ReadSingle(), from.ReadInt32());
        }

        public override void End()
        {
            leaving?.Free();
            leaving = null;
        }
    }

    /// <summary>The one thing being made, joined to the game: it goes on under a page and without one, by the part's own Tick.</summary>
    internal sealed class Work
    {
        private const float TryEvery = 1f;

        private readonly AdventurePlay play;
        private float tryAt;
        private bool saidFull;

        public readonly Making Now;
        /// <summary>A page is open: it shows what happens, so no line is said over it.</summary>
        public bool Watched;
        /// <summary>The words told under a page reach the parts while it is open. Seen by our own "opened".</summary>
        public bool WordsArrive { get; private set; }
        /// <summary>What was finished last and when, for the page.</summary>
        public string Finished { get; private set; }
        public float FinishedAt { get; private set; } = -99f;
        /// <summary>Why the last one was not begun, for the page; null when it was.</summary>
        public string Refusal { get; private set; }

        public Work(AdventurePlay play)
        {
            this.play = play;
            Now = new Making(play.State, play.Me);
        }

        public bool Begin(Recipe recipe, bool home)
        {
            // While nobody can hear, do not ask: a word that arrives late would be paid a second time.
            if (!Now.Begin(recipe, home, WordsArrive, play.Kind("hands"))) return false;
            if (WordsArrive) play.Tell("make", recipe.Id);
            saidFull = false;
            Refusal = null;
            // Whoever cooks on the stove has lit it.
            if (Now.By == Making.Hand.Ours && recipe.At == Station.Stove) play.Tell("lit", "stove");
            return true;
        }

        public void Heard(in Happening what)
        {
            if (what.What == "opened") WordsArrive = Watched;
            else if (what.What == "refused")
            {
                if (Now.Refused()) Refusal = what.Which;
            }
            else if (what.What == "crafted" || what.What == "cooked")
            {
                if (Now.By == Making.Hand.Theirs && Now.Recipe.Id == what.Which)
                {
                    Finished = what.Which;
                    FinishedAt = Time.unscaledTime;
                }
                Now.Done(what.Which);
            }
        }

        public void Tick(float step)
        {
            if (Now.Tick(step))
            {
                Recipe done = Now.Recipe;
                Finished = done.Id;
                FinishedAt = Time.unscaledTime;
                play.Tell(done.At == Station.Campfire || done.At == Station.Stove ? "cooked" : "crafted", done.Id);
                if (!Watched) play.Say(done.Name + (done.Count > 1 ? " are ready" : " is ready"));
                play.State.Made(done);
                if (Now.Waiting <= 0) Now.Placed(0);
                tryAt = 0f;
            }
            if (!Now.Ready) return;
            tryAt -= step;
            if (tryAt > 0f) return;
            tryAt = TryEvery;
            Place();
        }

        /// <summary>What is ready goes into the bag, at home also into the store; the rest waits for a place.</summary>
        private void Place()
        {
            string item = Now.Recipe.Gives;
            int count = Now.Waiting;
            bool inside = play.Get<ICabin>()?.Inside ?? false;
            int fits = Mathf.Min(count, play.Me.Bag.Room(item) + (inside ? play.State.Store.Room(item) : 0));
            if (fits <= 0)
            {
                if (!saidFull && !Watched) play.Say("It waits for a free place in the bag", 3.5f);
                saidFull = true;
                return;
            }
            Now.Placed(play.Gain(item, fits));
        }
    }
}
