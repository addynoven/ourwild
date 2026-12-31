using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Wildbrush.Sound;
using Wildbrush.Studio;

namespace Wildbrush.Adventure.Play.PaperPages
{
    internal enum Leaf { Bag, Make, Store, Build }

    /// <summary>One leaf of the pages: draws itself and answers what is pressed on it.</summary>
    internal abstract class PageLeaf
    {
        protected Satchel Page { get; private set; }
        protected Sheet Sheet => Page.Sheet;
        protected AdventurePlay Play => Page.Play;
        protected AdventureState State => Page.Play.State;
        protected Bag Bag => Page.Play.Me.Bag;

        public void Join(Satchel page) => Page = page;
        /// <summary>Every time one turns to it.</summary>
        public virtual void Turned() { }
        public abstract void Draw();
        /// <param name="all">With Shift: the whole pile.</param>
        public abstract void Press(string group, string what, bool all);
        /// <summary>The arrow keys have come to this spot.</summary>
        public virtual void Came(string group, string what) { }
        public virtual void Wheel(float up) { }
        /// <summary>A finger that began at <paramref name="from"/> has slid on, <paramref name="up"/> paper units upward.</summary>
        public virtual void Drag(Vector2 from, float up) { }
        /// <summary>What the foot of the page says about the keys.</summary>
        public virtual string Foot => "";
    }

    /// <summary>
    /// The page all leaves share: the softened world behind, the paper, the words on top, pointer and keys.
    /// Mouse, or arrows and Enter; Tab turns the leaf.
    /// </summary>
    internal sealed class Satchel : IStudioPage, IPaperPage
    {
        private const float Opens = .18f, Turns = .12f, Closes = .13f, Flies = .22f, FirstRepeat = .34f, Repeat = .09f;

        private struct Flight
        {
            public string Item;
            public Rect From;
            public string Group, What;
            public Rect Else;
            public float Began;
        }

        public readonly AdventurePlay Play;
        public readonly Sheet Sheet = new Sheet();
        private readonly Dictionary<Leaf, PageLeaf> leaves = new Dictionary<Leaf, PageLeaf>();
        private readonly List<Leaf> tabs = new List<Leaf>();
        private readonly List<Flight> flights = new List<Flight>();
        private readonly Screens part;
        private Leaf leaf;
        private RenderTexture still, soft;
        private float opened, turned, closed, repeatAt, saidAt = -99f;
        private Vector2 pointer = new Vector2(-1f, -1f);
        private bool close;
        private int openedIn;
        private string said;
        private Soundscape sound;
        private static AudioClip pick, put, ready;
        private float heardDone;

        /// <summary>Where one makes things.</summary>
        public Station Station { get; }
        public Work Work { get; }
        /// <summary>The store is at hand.</summary>
        public bool Home { get; private set; }

        public bool Typing => false;

        public Satchel(AdventurePlay play, Leaf first, Station station = Station.Hands)
        {
            Play = play;
            Station = station;
            leaf = first;
            part = play.Get<Screens>();
            Work = part?.Work ?? new Work(play);
        }

        public void Open(StudioScreen studio)
        {
            Home = leaf == Leaf.Store || Station != Station.Hands && Station != Station.Campfire || (Play.Get<ICabin>()?.Inside ?? false);
            Add(Leaf.Bag, new BagLeaf());
            Add(Leaf.Make, new MakeLeaf());
            if (Home) Add(Leaf.Store, new StoreLeaf());
            Add(Leaf.Build, new BuildLeaf());
            still = Ui.Shot(Play.Camera, Mathf.Min(1600, Screen.width));
            soft = Ui.Soften(still);
            opened = turned = Time.unscaledTime;
            openedIn = Time.frameCount;
            sound = Object.FindAnyObjectByType<Soundscape>();
            heardDone = Work.FinishedAt;
            Work.Watched = true;
            leaves[leaf].Turned();
        }

        private void Add(Leaf which, PageLeaf one)
        {
            one.Join(this);
            leaves[which] = one;
            tabs.Add(which);
        }

        public void Close()
        {
            Work.Watched = false;
            closed = Time.unscaledTime;
            if (part != null && !Ui.Still) part.Fade(this);
            else Free();
        }

        /// <summary>Let go of the pictures.</summary>
        public void Free()
        {
            if (soft != null && soft != still) Object.Destroy(soft);
            if (still != null) Object.Destroy(still);
            still = soft = null;
        }

        public void Shut() => close = true;

        public void Say(string words)
        {
            said = words;
            saidAt = Time.unscaledTime;
        }

        // ---- small sounds of paper ----

        public void HearPick() => sound?.Play(pick ??= Synth.Plop(430f), .12f, .96f + .08f * Random.value);
        public void HearPut() => sound?.Play(put ??= Synth.Plop(300f), .16f, .96f + .08f * Random.value);
        private void HearReady() => sound?.Play(ready ??= Synth.Chime(9), .22f);

        // ---- pointer and keys ----

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            if (Work.FinishedAt > heardDone)
            {
                heardDone = Work.FinishedAt;
                HearReady();
            }
            if (mouse != null) Point(mouse, keys != null && keys.shiftKey.isPressed);
            if (keys != null && !close) Keys(keys);
            return !close;
        }

        private void Point(Mouse mouse, bool all)
        {
            Vector2 p = mouse.position.ReadValue();
            var at = new Vector2(p.x, Screen.height - p.y);
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f) leaves[leaf].Wheel(Mathf.Sign(wheel));
            bool pressed = mouse.leftButton.wasPressedThisFrame;
            // A finger that rested before it lifted means the whole pile, as Shift does.
            if (StudioScreen.Touching)
            {
                pressed = Finger(mouse, at);
                all |= pressed && Time.unscaledTime - beganAt >= Rests;
            }
            // A pointer that lies still does not take the mark from the keys.
            if (pressed || wheel != 0f || (at - pointer).sqrMagnitude > 2f)
            {
                bool first = pointer.x < 0f;
                pointer = at;
                if (Sheet.Under(at, out string group, out string what)) Sheet.Mark(group, what, false);
                else if (!first && !Sheet.ByKeys) Sheet.Mark(null, null, false);
            }
            if (pressed && Sheet.Under(at, out string onto, out string thing)) Press(onto, thing, all);
        }

        private Vector2 began, last;
        private bool down, slid;
        private float beganAt;
        private const float Rests = .45f;

        /// <summary>A finger that slides moves the list; only one that lifts where it came down presses.</summary>
        private bool Finger(Mouse mouse, Vector2 at)
        {
            if (mouse.leftButton.wasPressedThisFrame)
            {
                began = last = at;
                beganAt = Time.unscaledTime;
                down = true;
                slid = false;
                return false;
            }
            if (!down) return false;
            slid |= Vector2.Distance(began, at) > TouchMath.Finger / 4f;
            if (slid) leaves[leaf].Drag(began, (last.y - at.y) / Sheet.Scale);
            last = at;
            if (mouse.leftButton.isPressed) return false;
            down = false;
            return !slid;
        }

        private static bool Down(KeyControl a, KeyControl b, out bool fresh)
        {
            fresh = a.wasPressedThisFrame || b.wasPressedThisFrame;
            return a.isPressed || b.isPressed;
        }

        private void Keys(Keyboard keys)
        {
            // The station's own key closes it again.
            if (keys.eKey.wasPressedThisFrame && Time.frameCount > openedIn + 1)
            {
                close = true;
                return;
            }
            if (keys.tabKey.wasPressedThisFrame)
            {
                int by = keys.shiftKey.isPressed ? tabs.Count - 1 : 1;
                Turn(tabs[(tabs.IndexOf(leaf) + by) % tabs.Count], true);
                return;
            }
            if (keys.iKey.wasPressedThisFrame) To(Leaf.Bag);
            else if (keys.uKey.wasPressedThisFrame) To(Leaf.Build);
            if (close) return;

            int right = 0, down = 0;
            if (Down(keys.leftArrowKey, keys.aKey, out bool fresh)) right = -1;
            else if (Down(keys.rightArrowKey, keys.dKey, out fresh)) right = 1;
            else if (Down(keys.upArrowKey, keys.wKey, out fresh)) down = -1;
            else if (Down(keys.downArrowKey, keys.sKey, out fresh)) down = 1;
            if ((right != 0 || down != 0) && (fresh || Time.unscaledTime >= repeatAt))
            {
                repeatAt = Time.unscaledTime + (fresh ? FirstRepeat : Repeat);
                if (Sheet.Step(right, down)) leaves[leaf].Came(Sheet.Group, Sheet.What);
            }
            if ((keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame) &&
                Sheet.Group != null && Sheet.Has(Sheet.Group, Sheet.What))
                Press(Sheet.Group, Sheet.What, keys.shiftKey.isPressed);
        }

        /// <summary>I and U go to their leaf, and close it when it is open.</summary>
        private void To(Leaf which)
        {
            if (leaf == which) close = true;
            else Turn(which, true);
        }

        private static readonly string[] tabNames = { "Bag", "Make", "Store", "Build" };

        private void Press(string group, string what, bool all)
        {
            if (group == "tab") Turn((Leaf)System.Array.IndexOf(tabNames, what), false);
            else leaves[leaf].Press(group, what, all);
        }

        private void Turn(Leaf to, bool byKeys)
        {
            if (to == leaf) return;
            leaf = to;
            turned = Time.unscaledTime;
            said = null;
            flights.Clear();
            if (byKeys) Sheet.Mark(null, null, true);
            leaves[leaf].Turned();
            HearPick();
        }

        public void TurnToMake() => Turn(Leaf.Make, Sheet.ByKeys);

        /// <summary>The meal is eaten with the hands when the page is gone.</summary>
        public void EatSoon(string meal) => part?.EatSoon(meal);

        /// <summary>A thing glides from its spot to another; to <paramref name="otherwise"/> while that is not there.</summary>
        public void Fly(string item, Rect from, string group, Rect otherwise)
        {
            if (Ui.Still || flights.Count > 40) return;
            flights.Add(new Flight { Item = item, From = from, Group = group, What = item, Else = otherwise, Began = Time.unscaledTime });
        }

        // ---- drawing ----

        private static float Ease(float t) => 1f - (1f - t) * (1f - t) * (1f - t);

        public void Draw()
        {
            if (Event.current.type != EventType.Repaint) return;
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            float come = Ease(Ui.Come(Time.unscaledTime - opened, Opens));
            // The first picture is the world as it was, so nothing jumps; then it softens and darkens.
            Ui.Picture(screen, still, Color.white);
            Paint(screen, come, (1f - come) * 16f);
        }

        /// <summary>From the part, over the world, after closing. False when it is over.</summary>
        public bool DrawLeaving()
        {
            float gone = (Time.unscaledTime - closed) / Closes;
            if (gone >= 1f || soft == null) return false;
            if (Event.current.type == EventType.Repaint) Paint(new Rect(0f, 0f, Screen.width, Screen.height), (1f - gone) * (1f - gone), 0f);
            return true;
        }

        private void Paint(Rect screen, float shown, float rise)
        {
            float before = Ui.Alpha;
            try
            {
                Ui.Alpha = shown;
                Ui.Picture(screen, soft, Color.white);
                Ui.Fill(screen, new Color(Ui.Night.r, Ui.Night.g, Ui.Night.b, .5f));
                Sheet.Lay(rise);
                Tabs();
                float turn = Ease(Ui.Come(Time.unscaledTime - turned, Turns));
                Ui.Alpha = shown * turn;
                leaves[leaf].Draw();
                Ui.Alpha = shown;
                Sheet.Underline();
                Foot();
                Flying();
            }
            finally
            {
                Ui.Alpha = before;
            }
        }

        private void Tabs()
        {
            float x = Sheet.Left;
            float come = Ease(Ui.Come(Time.unscaledTime - turned, .16f));
            foreach (Leaf one in tabs)
            {
                string id = tabNames[(int)one];
                string words = one == Leaf.Make && Station != Station.Hands ? MakeLeaf.NameOf(Station) : id;
                x += Sheet.Word("tab", id, x, 34f, words, 32f, one == leaf, come) + 52f;
            }
            Sheet.Line(Sheet.Left, 98f, Sheet.Right, 98f, Sheet.Thin);
        }

        private void Foot()
        {
            Sheet.Line(Sheet.Left, 822f, Sheet.Right, 822f, Sheet.Thin);
            // The foot is about keys: fingers need none of it.
            if (!StudioScreen.Touching)
            {
                Sheet.Text(Sheet.Left, 832f, 700f, 30f, leaves[leaf].Foot, 17f, Sheet.Soft, TextAnchor.MiddleLeft);
                Sheet.Text(Sheet.Right - 500f, 832f, 500f, 30f, "Tab turns the page, Esc closes", 17f, Sheet.Soft, TextAnchor.MiddleRight);
            }
            float age = Time.unscaledTime - saidAt;
            if (said == null || age > 3f) return;
            float shown = Ui.Still ? 1f : Mathf.Clamp01(age / .12f) * Mathf.Clamp01((3f - age) / .5f);
            Color ink = Sheet.Ink;
            ink.a = shown;
            Sheet.Name(Sheet.Wide / 2f - 350f, 832f, said, 21f, ink, TextAnchor.MiddleCenter);
        }

        private void Flying()
        {
            for (int i = flights.Count - 1; i >= 0; i--)
            {
                Flight one = flights[i];
                float t = (Time.unscaledTime - one.Began) / Flies;
                if (t >= 1f)
                {
                    flights.RemoveAt(i);
                    continue;
                }
                float way = Ease(t);
                Rect to = Sheet.Where(one.Group, one.What, one.Else);
                float size = Mathf.Lerp(Mathf.Min(one.From.width, one.From.height), Mathf.Min(to.width, to.height), way) * .8f;
                Vector2 at = Vector2.Lerp(one.From.center, to.center, way);
                at.y -= Mathf.Sin(way * Mathf.PI) * 26f * Sheet.Scale;
                Sheet.Icon(one.Item, new Rect(at.x - size / 2f, at.y - size / 2f, size, size), 1f - Mathf.Clamp01((t - .7f) / .3f));
            }
        }
    }
}
