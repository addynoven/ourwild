using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Scenery;
using Wildbrush.Studio;
using Wildbrush.World;

namespace Wildbrush.Adventure.Play
{
    /// <summary>
    /// The maker's page (G while painting): posts, what they ask and what they bring, the things that lie
    /// about, ready examples, and a walk to try it all. The words are on the left, the land is the rest:
    /// a click there puts down what is in the hand.
    /// </summary>
    internal sealed class CardsPage : IStudioPage, ITouchTyping, IPaperPage
    {
        private enum Tab { Posts, Finds, Examples }
        private enum Aim { Nothing, NewPost, MovePost, Thing, Find, Example }

        private const string NameBox = "card name", WalkName = "cards-try.wild";
        private const float Reach = 28f; // pixels within which a click means a mark on the land

        /// <summary>The walk now on was begun here: Tab leads back to painting.</summary>
        internal static bool Trying;

        private StudioScreen studio;
        private CardBook book;
        private Transform shown;
        private Transform turning;
        private MakerCard card;
        private int at; // the step
        private Tab tab;
        private Aim aim;
        private CardExample example;
        private bool adding, typing, close;
        private string findItem = "wood", said = "";
        private int findCount = 2, findDays = 1;
        private float yaw, size;
        private Rect panel;
        // What a word on the page asked for: done in Tick, not in the middle of drawing.
        private Action later;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Fill() => StudioPages.Cards = () => new CardsPage();

        public bool Typing => typing;

        // On a phone the line up top opens its keyboard.
        string ITouchTyping.Field => Editable && tab == Tab.Posts && card != null ? "Card name" : null;
        string ITouchTyping.FieldValue => card?.Name ?? "";
        float ITouchTyping.FieldLine => 0f;

        void ITouchTyping.Typed(string words)
        {
            if (card == null) return;
            card.Name = CardBook.Short(words);
            Store();
        }

        private CardStep Step => card == null || card.Steps.Count == 0 ? null : card.Steps[Mathf.Clamp(at, 0, card.Steps.Count - 1)];
        private static string WalkPath => Path.Combine(Application.persistentDataPath, WalkName);
        private bool Editable => !book.Foreign;

        public void Open(StudioScreen screen)
        {
            studio = screen;
            book = CardShelf.Load(studio.World, CardShelf.Folder);
            Show();
        }

        public void Close()
        {
            if (shown != null) UnityEngine.Object.Destroy(shown.gameObject);
            shown = turning = null;
            GUI.FocusControl(null);
        }

        private void Keep()
        {
            Store();
            Show();
        }

        private void Store()
        {
            if (!CardShelf.Save(book, studio.World, CardShelf.Folder)) said = "Could not keep the cards";
            studio.Edited();
        }

        /// <summary>The things of the chosen card stand where they will, and the chosen one turns beside the words.</summary>
        private void Show()
        {
            if (shown != null) UnityEngine.Object.Destroy(shown.gameObject);
            shown = new GameObject("cards page").transform;
            turning = null;
            if (tab == Tab.Posts && card != null)
            {
                foreach (CardStep step in card.Steps)
                {
                    CardThing thing = CardThings.Of(step.Thing);
                    GameObject made = step == Step ? CardLooks.Thing(thing, shown) : CardLooks.Ghost(thing, shown);
                    if (made != null)
                        made.transform.SetPositionAndRotation(CardLooks.Stand(studio.World, thing, step.X, step.Z, step.Yaw), Quaternion.Euler(0f, step.Yaw, 0f));
                }
                CardThing chosen = CardThings.Of(Step?.Thing);
                if (chosen != null) Turntable(Models.Get(chosen.Model), 1.8f);
            }
            if (tab == Tab.Finds)
            {
                Turntable(Models.Get(Items.Of(findItem).Model), 1.2f);
            }
        }

        private void Turntable(Model model, float wanted)
        {
            GameObject made = CardLooks.Held(model, shown);
            if (made == null) return;
            turning = made.transform;
            turning.localScale = Vector3.one * (wanted / Mathf.Max(.05f, model.Bounds.size.magnitude));
        }

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            later?.Invoke();
            later = null;
            // Starting a walk shuts this page on the way.
            if (shown == null) return false;
            if (keys != null && !typing) Keys(keys);
            if (mouse != null) Pointer(mouse);
            Look();
            return !close;
        }

        private void Keys(Keyboard keys)
        {
            var slide = new Vector2(
                (keys.dKey.isPressed || keys.rightArrowKey.isPressed ? 1 : 0) - (keys.aKey.isPressed || keys.leftArrowKey.isPressed ? 1 : 0),
                (keys.wKey.isPressed || keys.upArrowKey.isPressed ? 1 : 0) - (keys.sKey.isPressed || keys.downArrowKey.isPressed ? 1 : 0));
            if (slide != Vector2.zero) studio.Orbit.Pan(slide * (500f * Time.unscaledDeltaTime));
            if (!keys.rKey.wasPressedThisFrame || !Editable) return;
            float by = keys.shiftKey.isPressed ? -22.5f : 22.5f;
            yaw = Mathf.Repeat(yaw + by, 360f);
            if (tab != Tab.Posts || Step == null) return;
            Step.Yaw = Mathf.Repeat(Step.Yaw + by, 360f);
            Keep();
        }

        private void Pointer(Mouse mouse)
        {
            Vector2 pointer = mouse.position.ReadValue();
            if (mouse.rightButton.isPressed) studio.Orbit.Turn(mouse.delta.ReadValue());
            if (mouse.middleButton.isPressed) studio.Orbit.Pan(-mouse.delta.ReadValue());
            float wheel = mouse.scroll.ReadValue().y;
            if (wheel != 0f) studio.Orbit.Zoom(Mathf.Sign(wheel));
            var onScreen = new Vector2(pointer.x, Screen.height - pointer.y);
            if (!mouse.leftButton.wasPressedThisFrame || panel.Contains(onScreen) || !Editable) return;
            if ((aim == Aim.Nothing || aim == Aim.Find) && Pick(onScreen)) return;
            if (aim != Aim.Nothing && studio.OnLand(pointer, out Vector3 land)) Put(land.x, land.z);
        }

        /// <summary>A click on a mark: choose that post, or take that find away.</summary>
        private bool Pick(Vector2 on)
        {
            if (tab == Tab.Posts)
                foreach (MakerCard one in book.Cards)
                    if (Marked(one.X, one.Z, out Vector2 mark) && (mark - on).magnitude < Reach)
                    {
                        card = one;
                        at = 0;
                        adding = false;
                        Show();
                        return true;
                    }
            if (tab == Tab.Finds)
                for (int i = 0; i < book.Finds.Count; i++)
                    if (Marked(book.Finds[i].X, book.Finds[i].Z, out Vector2 mark) && (mark - on).magnitude < Reach)
                    {
                        book.Finds.RemoveAt(i);
                        Keep();
                        return true;
                    }
            return false;
        }

        private void Put(float x, float z)
        {
            switch (aim)
            {
                case Aim.NewPost:
                    card = book.Add("Card " + (book.Cards.Count + 1), x, z);
                    at = 0;
                    said = card == null ? "This world has all the posts it can hold" : "";
                    aim = Aim.Nothing;
                    break;
                case Aim.MovePost when card != null:
                    card.X = x;
                    card.Z = z;
                    aim = Aim.Nothing;
                    break;
                case Aim.Thing when Step != null:
                    Step.X = x;
                    Step.Z = z;
                    aim = Aim.Nothing;
                    break;
                case Aim.Find:
                    // The hand stays full: one click, one more.
                    said = book.Drop(findItem, findCount, findDays, x, z) == null ? "No more can lie about here" : "";
                    break;
                case Aim.Example:
                    bool put = CardExamples.Put(book, example, x, z, yaw);
                    said = put ? "Set down. Choose its post to change it" : "There is no room left for this one";
                    aim = Aim.Nothing;
                    if (put)
                    {
                        tab = Tab.Posts;
                        card = book.Cards[book.Cards.Count - 1];
                        at = 0;
                    }
                    break;
                default:
                    return;
            }
            Keep();
        }

        private void Look()
        {
            OrbitCamera orbit = studio.Orbit;
            Camera view = studio.View3;
            orbit.Target.y = Mathf.Max(studio.World.Height(orbit.Target.x, orbit.Target.z), 0f);
            orbit.Tick(Time.unscaledDeltaTime);
            orbit.Pose(out Vector3 position, out Quaternion look);
            view.transform.SetPositionAndRotation(position, look);
            Atmosphere.Fog(1f, orbit.Distance);
            if (turning == null) return;
            // Low on the right, out of the way of the middle where one clicks.
            Ray ray = view.ViewportPointToRay(new Vector3(.86f, .2f));
            turning.SetPositionAndRotation(ray.GetPoint(8f), Quaternion.Euler(0f, Time.unscaledTime * 35f, 0f));
        }

        private bool Marked(float x, float z, out Vector2 on)
        {
            Vector3 p = studio.View3.WorldToScreenPoint(new Vector3(x, Mathf.Max(studio.World.Height(x, z), WorldData.WaterLevel) + .5f, z));
            on = new Vector2(p.x, Screen.height - p.y);
            return p.z > 0f;
        }

        // ---- drawing ----

        public void Draw()
        {
            if (shown == null) return;
            typing = false;
            size = Mathf.Max(13f, Screen.height / 52f);
            float wide = size * 21f;
            panel = new Rect(0f, 0f, wide + size * 3f, Screen.height);
            Ui.Fill(panel, new Color(Ui.Night.r, Ui.Night.g, Ui.Night.b, .72f));
            Marks();
            float x = size * 1.5f, y = size * 1.2f;
            Ui.Name(new Rect(x, y, wide, size * 2.2f), "Cards", size * 2f, Ui.Cream, TextAnchor.MiddleLeft);
            y += size * 2.8f;
            if (!Editable)
            {
                Ui.Label(new Rect(x, y, wide, size * 7f), "These cards were made with a newer Wildbrush. They are left as they are.", size, Ui.Cream, TextAnchor.UpperLeft);
                return;
            }
            string[] tabs = { "Posts", "Finds", "Examples" };
            for (int i = 0; i < tabs.Length; i++)
            {
                var one = (Tab)i;
                if (Word(new Rect(x + i * wide / 3f, y, wide / 3f, size * 1.8f), tabs[i], tab == one, 1.25f))
                    later = () =>
                    {
                        tab = one;
                        aim = one == Tab.Finds ? Aim.Find : Aim.Nothing;
                        said = "";
                        adding = false;
                        Show();
                    };
            }
            y += size * 2.8f;
            if (tab == Tab.Finds) FindsSide(x, y, wide);
            else if (tab == Tab.Examples) ExamplesSide(x, y, wide);
            else if (card == null) List(x, y, wide);
            else CardSide(x, y, wide);
            Foot(x, wide);
        }

        private bool Word(Rect at_, string what, bool chosen = false, float scale = 1.1f, TextAnchor align = TextAnchor.MiddleLeft)
        {
            Ui.Word(at_, what, size * scale, chosen, align);
            return GUI.Button(at_, GUIContent.none, GUIStyle.none);
        }

        private void Line(float x, ref float y, float wide, string what, Action press, bool chosen = false)
        {
            if (Word(new Rect(x, y, wide, size * 1.7f), what, chosen)) later = press;
            y += size * 1.9f;
        }

        private void List(float x, float y, float wide)
        {
            Line(x, ref y, wide, "New post", () => aim = Aim.NewPost, aim == Aim.NewPost);
            y += size * .6f;
            for (int i = 0; i < book.Cards.Count; i++)
            {
                MakerCard one = book.Cards[i];
                var box = new Rect(x + i % 2 * wide / 2f, y + i / 2 * size * 1.55f, wide / 2f - size * .5f, size * 1.4f);
                if (Word(box, one.Name.Length > 0 ? one.Name : "Card", false, .85f))
                    later = () =>
                    {
                        card = one;
                        at = 0;
                        studio.Orbit.Target = new Vector3(one.X, 0f, one.Z);
                        Show();
                    };
            }
        }

        private void CardSide(float x, float y, float wide)
        {
            MakerCard now = card;
            CardStep step = Step;
            var box = new Rect(x, y, wide, size * 1.8f);
            // A click elsewhere or Enter lets go of the name, and the keys are the page's again.
            Event e = Event.current;
            if (e.type == EventType.MouseDown && !box.Contains(e.mousePosition) || e.type == EventType.KeyDown && (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
                GUI.FocusControl(null);
            if (StudioScreen.Touching) Ui.Word(box, now.Name.Length > 0 ? now.Name : "Card", size * 1.2f, false, TextAnchor.MiddleLeft);
            else
            {
                GUI.SetNextControlName(NameBox);
                string name = Ui.Field(box, now.Name, CardBook.LongestName, size * 1.2f);
                typing = GUI.GetNameOfFocusedControl() == NameBox;
                if (name != now.Name)
                {
                    now.Name = name;
                    Store();
                }
            }
            y += size * 2.4f;
            for (int i = 0; i < now.Steps.Count; i++)
            {
                int n = i;
                if (Word(new Rect(x + i * size * 4.5f, y, size * 4f, size * 1.6f), "Step " + (i + 1), n == at))
                    later = () => { at = n; adding = false; Show(); };
            }
            if (now.Steps.Count < CardBook.MostSteps && Word(new Rect(x + now.Steps.Count * size * 4.5f, y, size * 4f, size * 1.6f), "+ step"))
                later = () =>
                {
                    CardStep last = now.Steps[now.Steps.Count - 1];
                    now.Steps.Add(new CardStep { Thing = last.Thing, X = last.X, Z = last.Z, Yaw = last.Yaw });
                    at = now.Steps.Count - 1;
                    Keep();
                };
            y += size * 2.3f;
            if (step == null) return;

            Ui.Caps(x, y, "needs", size * .75f, Ui.Gold, false);
            y += size * 1.3f;
            foreach (Need need in step.Needs)
            {
                Need one = need;
                Ui.Picture(new Rect(x, y, size * 1.7f, size * 1.7f), CardLooks.Icon(one.Item), Color.white);
                Ui.Label(new Rect(x + size * 2.2f, y, size * 10f, size * 1.7f), Items.Of(one.Item).Name, size, Ui.Cream, TextAnchor.MiddleLeft);
                Count(x + wide - size * 7f, y, one.Count, n => { CardBook.Want(step, one.Item, n); Keep(); });
                y += size * 2f;
            }
            if (adding)
            {
                y = Grid(x, y, wide, null, item =>
                {
                    CardBook.Want(step, item, 1);
                    adding = false;
                    Keep();
                });
                return;
            }
            if (step.Needs.Count < CardBook.MostNeeds) Line(x, ref y, wide, "Add a thing", () => adding = true);
            MakerCard first = step.After == 0 ? null : book.Card(step.After);
            Line(x, ref y, wide, "After: " + (first == null ? "no other card" : first.Name), () =>
            {
                // Round the cards it may wait for, and back to none.
                int from = book.Cards.FindIndex(c => c.Id == step.After);
                step.After = 0;
                for (int i = from + 1; i < book.Cards.Count; i++)
                    if (book.MayAfter(now, book.Cards[i].Id))
                    {
                        step.After = book.Cards[i].Id;
                        break;
                    }
                Keep();
            });
            y += size * .5f;
            Ui.Caps(x, y, "brings", size * .75f, Ui.Gold, false);
            y += size * 1.3f;
            for (int i = 0; i < CardThings.All.Count; i++)
            {
                CardThing thing = CardThings.All[i];
                if (Word(new Rect(x + i % 3 * wide / 3f, y + i / 3 * size * 1.6f, wide / 3f, size * 1.5f), thing.Words, step.Thing == thing.Key, .9f))
                    later = () => { step.Thing = thing.Key; Keep(); };
            }
            y += (CardThings.All.Count + 2) / 3 * size * 1.6f + size * .6f;
            Line(x, ref y, wide, "Set where it stands", () => aim = Aim.Thing, aim == Aim.Thing);
            Line(x, ref y, wide, "Move the post", () => aim = Aim.MovePost, aim == Aim.MovePost);
            if (now.Steps.Count > 1)
                Line(x, ref y, wide, "Remove this step", () =>
                {
                    now.Steps.Remove(step);
                    at = 0;
                    Keep();
                });
            Line(x, ref y, wide, "Take the post away", () =>
            {
                book.Remove(now);
                card = null;
                aim = Aim.Nothing;
                Keep();
            });
            Line(x, ref y, wide, "All posts", () => { card = null; aim = Aim.Nothing; Show(); });
        }

        private void Count(float x, float y, int count, Action<int> set)
        {
            if (Word(new Rect(x, y, size * 2f, size * 1.7f), "−", false, 1.4f, TextAnchor.MiddleCenter)) later = () => set(count - 1);
            Ui.Label(new Rect(x + size * 2f, y, size * 3f, size * 1.7f), count.ToString(), size * 1.1f, Ui.Gold);
            if (Word(new Rect(x + size * 5f, y, size * 2f, size * 1.7f), "+", false, 1.4f, TextAnchor.MiddleCenter)) later = () => set(count + 1);
        }

        /// <summary>All things there are, as their pictures; the pointer on one says its name.</summary>
        private float Grid(float x, float y, float wide, string chosen, Action<string> press)
        {
            const int across = 10;
            float each = wide / across;
            string over = null;
            for (int i = 0; i < Items.All.Count; i++)
            {
                ItemInfo item = Items.All[i];
                var box = new Rect(x + i % across * each, y + i / across * each, each, each);
                if (item.Id == chosen) Ui.Panel(box, new Color(Ui.Gold.r, Ui.Gold.g, Ui.Gold.b, .45f), size * .4f);
                Texture2D icon = CardLooks.Icon(item.Id);
                if (icon != null) Ui.Picture(box, icon, Color.white);
                else Ui.Label(box, item.Name, size * .6f, Ui.Cream);
                if (box.Contains(Event.current.mousePosition)) over = item.Name;
                if (GUI.Button(box, GUIContent.none, GUIStyle.none))
                {
                    string id = item.Id;
                    later = () => press(id);
                }
            }
            y += (Items.All.Count + across - 1) / across * each;
            if (over != null) Ui.Label(new Rect(x, y, wide, size * 1.5f), over, size, Ui.Gold, TextAnchor.MiddleLeft);
            return y + size * 1.7f;
        }

        private void FindsSide(float x, float y, float wide)
        {
            y = Grid(x, y, wide, findItem, item =>
            {
                findItem = item;
                aim = Aim.Find;
                Show();
            });
            Ui.Label(new Rect(x, y, size * 12f, size * 1.7f), "How many", size, Ui.Cream, TextAnchor.MiddleLeft);
            Count(x + wide - size * 7f, y, findCount, n => findCount = Mathf.Clamp(n, 1, CardBook.MostCount));
            y += size * 2.2f;
            string back = findDays == 0 ? "Never comes back" : findDays == 1 ? "Back the next day" : "Back after " + findDays + " days";
            Ui.Label(new Rect(x, y, size * 13f, size * 1.7f), back, size, Ui.Cream, TextAnchor.MiddleLeft);
            Count(x + wide - size * 7f, y, findDays, n => findDays = Mathf.Clamp(n, 0, CardBook.MostDays));
            y += size * 2.6f;
            Ui.Label(new Rect(x, y, wide, size * 4f), "Click the land to let it lie there. Click a mark to take it away.", size * .9f, Ui.Cream, TextAnchor.UpperLeft);
        }

        private void ExamplesSide(float x, float y, float wide)
        {
            foreach (CardExample one in (CardExample[])Enum.GetValues(typeof(CardExample)))
            {
                CardExample chosen = one;
                Line(x, ref y, wide, CardExamples.Words(one), () =>
                {
                    example = chosen;
                    aim = Aim.Example;
                    said = "";
                    yaw = studio.Orbit.Yaw;
                }, aim == Aim.Example && example == one);
            }
            Ui.Label(new Rect(x, y + size, wide, size * 5f), "Choose one and click the land. R turns it. All of it can be changed after.", size * .9f, Ui.Cream, TextAnchor.UpperLeft);
        }

        private void Foot(float x, float wide)
        {
            float y = Screen.height - size * 3f;
            string hint = said.Length > 0 ? said
                : aim == Aim.NewPost || aim == Aim.MovePost ? "Click the land for the post"
                : aim == Aim.Thing ? "Click the land for it. R turns"
                : "Esc closes. Right drag looks round";
            Ui.Label(new Rect(x, y - size * 3f, wide, size * 2.4f), hint, size * .9f, Ui.Gold, TextAnchor.LowerLeft);
            if (book.Cards.Count == 0 && book.Finds.Count == 0) return;
            if (Word(new Rect(x, y, wide / 2f, size * 1.8f), "Try it on foot", false, 1.3f)) later = () => Walk(true);
            // Only a wide world's file keeps how far one came.
            if (studio.World.Big && File.Exists(WalkPath) && Word(new Rect(x + wide / 2f, y, wide / 2f, size * 1.8f), "Go on", false, 1.3f)) later = () => Walk(false);
        }

        /// <summary>The marks on the land: posts and what they bring, or what lies about.</summary>
        private void Marks()
        {
            if (book.Foreign) return;
            float s = size;
            if (tab == Tab.Finds)
                foreach (CardFind find in book.Finds)
                {
                    if (!Marked(find.X, find.Z, out Vector2 on) || panel.Contains(on)) continue;
                    Ui.Pool(new Rect(on.x - s * 1.6f, on.y - s * 1.6f, s * 3.2f, s * 3.2f), .7f);
                    Ui.Picture(new Rect(on.x - s, on.y - s, s * 2f, s * 2f), CardLooks.Icon(find.Item), Color.white);
                    Ui.Label(new Rect(on.x - s * 2f, on.y + s * .7f, s * 4f, s * 1.2f), "×" + find.Count, s * .8f, Ui.Cream);
                }
            else
                foreach (MakerCard one in book.Cards)
                {
                    if (!Marked(one.X, one.Z, out Vector2 on) || panel.Contains(on)) continue;
                    Ui.Pool(new Rect(on.x - s * 2f, on.y - s * 2f, s * 4f, s * 4f), .7f);
                    Ui.Name(new Rect(on.x - s * 6f, on.y - s, s * 12f, s * 2f), one.Name, s * 1.1f, one == card ? Ui.Gold : Ui.Cream);
                }
        }

        // ---- trying it ----

        /// <summary>A walk in a copy of the world, so that painting stays as it is. Fresh, or where one was.</summary>
        private void Walk(bool fresh)
        {
            try
            {
                if (fresh)
                {
                    WorldData copy = studio.World.Clone();
                    copy.Blocks.Remove(AdventureState.Block);
                    copy.Blocks.Remove("part.cards");
                    Vector3 from = studio.Orbit.Target;
                    copy.Left = new Departure { X = from.x, Y = copy.Height(from.x, from.z), Z = from.z, Yaw = studio.Orbit.Yaw };
                    Directory.CreateDirectory(Application.persistentDataPath);
                    WorldStore.Save(copy, WalkPath);
                }
                // The studio's own painted kit: painting a second one stops the game for seconds and holds every picture twice.
                Trying = true;
                AdventurePlay.Continue(studio, StartPage.KitOf(studio), WalkPath);
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                Trying = false;
                Debug.LogWarning("Could not set out: " + e.Message);
                said = "Could not set out from here";
            }
        }
    }

    /// <summary>Shown for one frame to end a trying walk: the screen may only be left between its parts' turns.</summary>
    internal sealed class CardsBackPage : IStudioPage
    {
        private StudioScreen studio;
        public bool Typing => false;
        public void Open(StudioScreen screen) => studio = screen;
        public void Close() { }
        public void Draw() { }

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            CardsPage.Trying = false;
            studio.EndAdventure();
            return false;
        }
    }
}
