using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.World;

namespace Wildbrush.Studio
{
    /// <summary>
    /// The brush maker (B): a page of the sketchbook. Left, what grows; middle, the brush growing; right,
    /// a few sliders in words. Its second leaf lists the player's brushes and ours.
    /// Everything is laid out in the page's own units, 1560 by 880.
    /// </summary>
    internal sealed class BrushMakerPage : IStudioPage, ITouchTyping
    {
        private const float PageWide = 1560f, PageTall = 880f, DeskWide = 1776f, DeskTall = 1000f;
        private const string NameField = "brush-name";
        private const int MostUndo = 60, MineShown = 12;

        private enum Leaf
        {
            Make,
            Brushes,
            /// <summary>A brush that came by a link.</summary>
            Arrived
        }

        private static readonly BrushTint[] Tints = (BrushTint[])Enum.GetValues(typeof(BrushTint));
        private static readonly Subject[] Subjects = (Subject[])Enum.GetValues(typeof(Subject));
        private static readonly (Draws Animal, string Words)[] Company =
        {
            (Draws.Deer, "deer"), (Draws.Rabbit, "rabbits"), (Draws.Fox, "foxes"), (Draws.Songbird, "songbirds"),
            (Draws.Duck, "ducks"), (Draws.Squirrel, "squirrels"), (Draws.Owl, "owls"), (Draws.Butterfly, "butterflies"),
            (Draws.Firefly, "fireflies")
        };
        private static readonly string[] Underfoot = { "bare", "forest floor", "meadow", "stony" };

        // What one was making is still there when the page is opened again.
        private static BrushDraft draft = new BrushDraft();
        private static string editing;
        private static int seed = 1;

        private readonly List<BrushDraft> before = new List<BrushDraft>();
        private readonly List<(Rect at, Action press)> presses = new List<(Rect, Action)>();
        private StudioScreen studio;
        private PageArt art;
        private BrushPatch patch;
        private MyBrushes mine;
        private List<BrushRecipe> own;
        private Leaf leaf;
        private BrushRecipe picked, arrived;
        private bool asking, typing, close, unfocus;
        private int selected, mineFrom;
        private string said;
        private float saidUntil, scale;
        private Vector2 origin;
        private GUIStyle serif, sans, field;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Fill() => StudioPages.BrushMaker = () => new BrushMakerPage();

        /// <summary>Another place for the player's brushes: scripted pictures never touch the real ones.</summary>
        internal static string Folder;

        /// <summary>For scripted pictures: this brush on the page, or picked in the list.</summary>
        internal void Show(BrushRecipe recipe, bool list)
        {
            if (list)
            {
                leaf = Leaf.Brushes;
                picked = recipe;
                return;
            }
            Edit(recipe, false);
            editing = null;
        }

        public bool Typing => typing;

        string ITouchTyping.Field => leaf == Leaf.Make ? "Brush name" : null;
        string ITouchTyping.FieldValue => draft.Name;
        float ITouchTyping.FieldLine => 0f;
        void ITouchTyping.Typed(string words) => draft.Name = words.Length > 40 ? words.Substring(0, 40) : words;

        // With fingers the page is drawn large and slid about under them.
        private Vector2 slid, fingerAt, fingerFrom;
        private bool sliding;
        private const float TouchSize = .95f, Slack = 10f;

        public void Open(StudioScreen screen)
        {
            studio = screen;
            art = new PageArt();
            patch = new BrushPatch();
            mine = new MyBrushes(Folder ?? Path.Combine(Application.persistentDataPath, "brushes"));
            own = mine.All();
            arrived = BrushShare.TakeArrival();
            leaf = arrived != null ? Leaf.Arrived : Leaf.Make;
            if (draft.Picks.Count == 0) Surprise();
        }

        public void Close()
        {
            patch.Destroy();
            art.Destroy();
            GUI.FocusControl(null);
        }

        public bool Tick(Keyboard keys, Mouse mouse)
        {
            patch.Tick();
            if (mouse == null) return !close;
            Vector2 p = mouse.position.ReadValue();
            var at = new Vector2(p.x, Screen.height - p.y);
            if (!StudioScreen.Touching)
            {
                if (mouse.leftButton.wasPressedThisFrame) PressAt(at);
                return !close;
            }
            // A finger presses when it lifts where it came down; moved, it slides the page.
            if (mouse.leftButton.wasPressedThisFrame)
            {
                fingerFrom = fingerAt = at;
                sliding = false;
            }
            else if (mouse.leftButton.isPressed)
            {
                sliding |= (at - fingerFrom).magnitude > Slack * StudioScreen.TouchRatio;
                if (sliding) slid -= at - fingerAt;
                fingerAt = at;
            }
            if (mouse.leftButton.wasReleasedThisFrame && !sliding) PressAt(at);
            return !close;
        }

        private void PressAt(Vector2 at)
        {
            // The last drawn lies on top.
            for (int i = presses.Count - 1; i >= 0; i--)
                if (presses[i].at.Contains(at))
                {
                    unfocus = true;
                    presses[i].press();
                    break;
                }
        }

        // ---- what the page does ----

        private void Say(string words)
        {
            said = words;
            saidUntil = Time.unscaledTime + 4f;
        }

        private void Change(Action<BrushDraft> how, bool hear = false)
        {
            before.Add(draft.Clone());
            if (before.Count > MostUndo) before.RemoveAt(0);
            how(draft);
            selected = Mathf.Clamp(selected, 0, Mathf.Max(0, draft.Picks.Count - 1));
            if (hear) studio.HearBrush(draft.Recipe("my-heard"));
        }

        private void Undo()
        {
            if (before.Count == 0) return;
            draft = before[before.Count - 1];
            before.RemoveAt(before.Count - 1);
            selected = 0;
        }

        private void Surprise()
        {
            seed = UnityEngine.Random.Range(1, int.MaxValue);
            Change(d =>
            {
                BrushDraft made = BrushDraft.Surprise(seed);
                made.After = d.After;
                draft = made;
            });
            selected = 0;
        }

        private void Fresh()
        {
            Change(d => draft = new BrushDraft());
            editing = null;
        }

        private string NameNow => draft.Name.Trim().Length > 0 ? draft.Name.Trim() : BrushDraft.Suggest(draft, seed);

        /// <summary>Write what is on the page into the player's brushes. Unchanged, it keeps its id.</summary>
        private BrushRecipe Keep()
        {
            if (draft.Picks.Count == 0)
            {
                Say("Tap something that grows first.");
                return null;
            }
            BrushDraft named = draft.Clone();
            named.Name = NameNow;
            BrushRecipe old = editing == null ? null : own.Find(r => r.Id == editing);
            string id = MyBrushes.NewId();
            if (old != null && BrushFile.Write(named.Recipe(old.Id)) == BrushFile.Write(old)) id = old.Id;
            BrushRecipe kept;
            try
            {
                kept = mine.Save(named.Recipe(id), old?.Id);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                kept = null;
                Debug.LogWarning("Could not keep the brush: " + e.Message);
            }
            if (kept == null)
            {
                Say("This brush could not be kept.");
                return null;
            }
            draft.Name = kept.Name;
            editing = kept.Id;
            own = mine.All();
            WebPage.Flush();
            return kept;
        }

        private void Paint(BrushRecipe recipe)
        {
            if (recipe == null) return;
            studio.Take(Tool.Grow(recipe));
            close = true;
        }

        private void Edit(BrushRecipe recipe, bool remix)
        {
            Change(d =>
            {
                draft = BrushDraft.From(recipe);
                if (!remix) return;
                // A remix remembers the first brush it came from.
                draft.After = recipe.After.Length > 0 ? recipe.After : recipe.Name;
                draft.Name = "";
                draft.Maker = "";
            });
            editing = remix ? null : recipe.Id;
            selected = 0;
            leaf = Leaf.Make;
        }

        private void Copy(BrushRecipe recipe)
        {
            BrushRecipe made = mine.Copy(recipe);
            own = mine.All();
            if (made == null) Say("No room for another brush.");
            else picked = made;
            WebPage.Flush();
        }

        private void Delete(BrushRecipe recipe)
        {
            mine.Delete(recipe.Id);
            own = mine.All();
            if (editing == recipe.Id) editing = null;
            picked = null;
            asking = false;
            WebPage.Flush();
        }

        // ---- drawing ----

        public void Draw()
        {
            if (serif == null)
            {
                serif = new GUIStyle(GUI.skin.label) { font = art.Serif, wordWrap = false, clipping = TextClipping.Overflow };
                sans = new GUIStyle(serif) { font = art.Sans };
                field = new GUIStyle(serif) { alignment = TextAnchor.MiddleLeft };
            }
            scale = Mathf.Min(Screen.height / DeskTall, Screen.width / DeskWide);
            origin = new Vector2((Screen.width - PageWide * scale) / 2f, (Screen.height - PageTall * scale) / 2f);
            if (StudioScreen.Touching)
            {
                scale = Mathf.Max(scale, TouchSize * StudioScreen.TouchRatio);
                // Room above for the page's own buttons over the top of the screen.
                float margin = 56f * StudioScreen.TouchRatio;
                slid.x = Mathf.Clamp(slid.x, 0f, Mathf.Max(0f, PageWide * scale - Screen.width));
                slid.y = Mathf.Clamp(slid.y, 0f, Mathf.Max(0f, PageTall * scale + margin - Screen.height));
                origin = new Vector2(PageWide * scale > Screen.width ? -slid.x : (Screen.width - PageWide * scale) / 2f, margin - slid.y);
            }
            if (Event.current.type == EventType.Repaint) presses.Clear();
            if (unfocus)
            {
                GUI.FocusControl(null);
                unfocus = false;
            }

            Ui.Fill(new Rect(0f, 0f, Screen.width, Screen.height), Ui.Ground);
            Tab(40, "Make", Leaf.Make);
            Tab(200, "Brushes", Leaf.Brushes);
            if (leaf == Leaf.Make) MakeLeaf();
            else if (leaf == Leaf.Brushes) BrushesLeaf();
            else ArrivedLeaf();
            typing = GUI.GetNameOfFocusedControl() == NameField;
            Text(1110, 836, StudioScreen.Touching ? "Slide to see the whole page" : "B or Esc closes", 17, false, PageArt.Faint);
            if (said != null && Time.unscaledTime < saidUntil) Text(450, 842, said, 19, false, PageArt.Brown);
        }

        private Rect At(float x, float y, float w, float h) =>
            new Rect(origin.x + x * scale, origin.y + y * scale, w * scale, h * scale);

        private void Image(Texture picture, float x, float y, float w, float h, Color? tint = null,
            ScaleMode mode = ScaleMode.StretchToFill)
        {
            if (Event.current.type != EventType.Repaint) return;
            GUI.color = tint ?? Color.white;
            GUI.DrawTexture(At(x, y, w, h), picture, mode);
            GUI.color = Color.white;
        }

        private void Press(float x, float y, float w, float h, Action press)
        {
            if (Event.current.type == EventType.Repaint) presses.Add((At(x, y, w, h), press));
        }

        private float Wide(string words, int size, bool heading)
        {
            GUIStyle style = heading ? serif : sans;
            style.fontSize = Mathf.RoundToInt(size * scale);
            return style.CalcSize(new GUIContent(words)).x / scale;
        }

        private void Text(float x, float y, string words, int size, bool heading, Color colour)
        {
            GUIStyle style = heading ? serif : sans;
            style.fontSize = Mathf.RoundToInt(size * scale);
            style.normal.textColor = style.hover.textColor = colour;
            GUI.Label(At(x, y, 600, size * 1.5f), words, style);
        }

        /// <summary>Words wrapped in a column, smaller if one of them alone is too wide. Returns where they end.</summary>
        private float Column(float x, float y, float wide, string words, int size, bool heading, Color colour)
        {
            foreach (string word in words.Split(' '))
                while (size > 12 && Wide(word, size, heading) > wide) size--;
            var style = new GUIStyle(heading ? serif : sans) { wordWrap = true, fontSize = Mathf.RoundToInt(size * scale) };
            style.normal.textColor = style.hover.textColor = colour;
            float tall = style.CalcHeight(new GUIContent(words), wide * scale) / scale;
            GUI.Label(At(x, y, wide, tall), words, style);
            return y + tall;
        }

        /// <summary>Words that can be pressed; the chosen one lies on a brush stroke. Returns their width.</summary>
        private float Word(float x, float y, string words, int size, bool heading, bool chosen, Action press,
            Color? colour = null)
        {
            float wide = Wide(words, size, heading);
            if (chosen) Ui.Stroke(At(x, y, wide, size * 1.35f), words.Length);
            Text(x, y, words, size, heading, chosen ? Ui.Night : colour ?? PageArt.Ink);
            Press(x - 8, y - 6, wide + 16, size * 1.5f + 12, press);
            return wide;
        }

        private void Tab(float x, string words, Leaf to) =>
            Word(x + 22, 28, words, 28, true, leaf == to, () =>
            {
                leaf = to;
                asking = false;
            }, leaf == to ? PageArt.Ink : PageArt.Faint);

        private void Living(float x, float y, BrushRecipe recipe)
        {
            if (Event.current.type == EventType.Repaint) patch.Grow(recipe);
            Image(patch.Picture, x, y, 620, 560);
            Image(art.Window, x - 3, y - 3, 626, 566);
        }

        private void MakeLeaf()
        {
            Text(40, 92, "What grows", 34, true, PageArt.Ink);
            Text(40, 138, "Tap up to four", 18, false, PageArt.Faint);
            for (int i = 0; i < Subjects.Length; i++)
            {
                Subject subject = Subjects[i];
                float x = 40 + i % 3 * 128, y = 170 + i / 3 * 140;
                int at = draft.Picks.FindIndex(p => p.Subject == subject);
                BrushTint tint = at >= 0 ? draft.Picks[at].Tint : BrushTint.None;
                Image(art.Picture(subject, tint), x + 10, y + 2, 92, 98, null, ScaleMode.ScaleToFit);
                if (at >= 0) Ui.Draw(At(x + 2, y - 4, 108, 108), "ring", Ui.Gold);
                Text(x + 56 - Wide(BrushDraft.Words(subject), 18, false) / 2, y + 104, BrushDraft.Words(subject), 18, false,
                    PageArt.Ink);
                Press(x, y, 112, 128, () => Grows(subject));
            }

            Text(40, 610, "In this brush", 26, true, PageArt.Ink);
            for (int i = 0; i < draft.Picks.Count; i++)
            {
                int n = i;
                Pick pick = draft.Picks[i];
                float y = 656 + i * 46;
                Word(40, y, BrushDraft.Words(pick.Subject), 22, false, i == selected, () => selected = n);
                Word(270, y, BrushDraft.ShareWords[pick.Share], 22, false, false, () => Change(d =>
                {
                    Pick p = d.Picks[n];
                    p.Share = (p.Share + 1) % BrushDraft.ShareWords.Length;
                    d.Picks[n] = p;
                    selected = n;
                }), PageArt.Brown);
            }

            Living(450, 70, draft.Recipe("my-preview"));
            NameBox();

            Word(500, 750, "Surprise me", 26, true, false, Surprise);
            Word(690, 750, "Undo", 26, true, false, Undo, before.Count > 0 ? PageArt.Ink : PageArt.Faint);
            Word(800, 750, "New", 26, true, false, Fresh);
            Word(512, 800, "Keep and paint", 28, true, true, () => Paint(Keep()));
            float after = 512 + Wide("Keep and paint", 28, true) + 60;
            after += Word(after, 800, "Keep", 28, true, false, () =>
            {
                if (Keep() != null) Say("Kept in your brushes.");
            }) + 34;
            if (WebPage.InBrowser || Application.isMobilePlatform)
                Word(after, 800, "Share", 28, true, false, () =>
                {
                    BrushRecipe kept = Keep();
                    if (kept != null) BrushShare.Share(kept);
                });

            Sliders();
        }

        private void Grows(Subject subject)
        {
            int at = draft.Picks.FindIndex(p => p.Subject == subject);
            // A first tap on one that is in picks it out for its colour; a second takes it out.
            if (at >= 0 && at != selected)
            {
                selected = at;
                return;
            }
            if (at < 0 && draft.Picks.Count >= BrushDraft.MostPicks)
            {
                Say("Four at most. Tap one in the brush to take it out.");
                return;
            }
            Change(d => d.Toggle(subject), true);
            if (at < 0) selected = draft.Picks.Count - 1;
        }

        private void NameBox()
        {
            field.fontSize = Mathf.RoundToInt(32 * scale);
            field.normal.textColor = field.focused.textColor = field.hover.textColor = PageArt.Ink;
            Rect at = At(500, 646, 520, 46);
            GUI.SetNextControlName(NameField);
            string typed = GUI.TextField(at, draft.Name, 40, field);
            if (typed != draft.Name) draft.Name = typed;
            if (draft.Name.Length == 0 && !typing) Text(500, 648, BrushDraft.Suggest(draft, seed), 32, true, PageArt.Faint);
            Ui.Draw(At(500, 692, 520, 7), "field", PageArt.Faint);
            string under = draft.After.Length > 0 ? "after " + draft.After : "name it";
            Text(500, 700, under, 17, false, PageArt.Faint);
        }

        private void Slider(float y, string words, int at, string[] names, Action<BrushDraft, int> set)
        {
            Text(1110, y, words, 26, true, PageArt.Ink);
            Text(1420, y + 6, names[at], 19, false, PageArt.Brown);
            Ui.Draw(At(1110, y + 48, 410, 8), "line", PageArt.Faint);
            for (int i = 0; i < BrushDraft.Steps; i++)
            {
                int step = i;
                Ui.Draw(At(1115 + i * 98, y + 48, 8, 8), "knob", PageArt.Faint);
                Press(1070 + i * 98, y + 30, 98, 46, () =>
                {
                    if (step != at) Change(d => set(d, step));
                });
            }
            Ui.Draw(At(1105 + at * 98, y + 38, 28, 28), "knob", Ui.Gold);
        }

        private void Words(float y, string title, string[] items, Func<int, bool> on, Action<int> press)
        {
            Text(1110, y, title, 26, true, PageArt.Ink);
            float x = 1110, line = y + 44;
            for (int i = 0; i < items.Length; i++)
            {
                int n = i;
                float wide = Wide(items[i], 19, false) + 26;
                if (x + wide > 1540)
                {
                    x = 1110;
                    line += 34;
                }
                Word(x, line, items[i], 19, false, on(i), () => press(n));
                x += wide;
            }
        }

        private void Sliders()
        {
            Slider(36, "How close", draft.Close, BrushDraft.CloseWords, (d, v) => d.Close = v);
            Slider(124, "How tall", draft.Tall, BrushDraft.TallWords, (d, v) => d.Tall = v);
            Slider(212, "How wild", draft.Wild, BrushDraft.WildWords, (d, v) => d.Wild = v);

            bool has = draft.Picks.Count > 0, colours = has && BrushDraft.Colours(draft.Picks[selected].Subject);
            Text(1110, 306, colours ? "Colour of the " + BrushDraft.Words(draft.Picks[selected].Subject).ToLowerInvariant()
                : "Colour", 26, true, PageArt.Ink);
            if (colours)
                for (int i = 0; i < Tints.Length; i++)
                {
                    BrushTint tint = Tints[i];
                    Image(art.Blot, 1110 + i * 46, 350, 38, 38, PageArt.Swatch(tint));
                    if (draft.Picks[selected].Tint == tint) Ui.Draw(At(1104 + i * 46, 344, 50, 50), "ring", Ui.Gold);
                    Press(1108 + i * 46, 348, 44, 44, () => Change(d =>
                    {
                        Pick p = d.Picks[selected];
                        p.Tint = tint;
                        d.Picks[selected] = p;
                    }));
                }
            else Text(1110, 354, "Grass takes the colour of the ground.", 19, false, PageArt.Faint);

            Words(406, "Underfoot", Underfoot, i => (int)draft.Ground == i, i => Change(d => d.Ground = (GroundLook)i));
            var animals = new string[Company.Length];
            for (int i = 0; i < animals.Length; i++) animals[i] = Company[i].Words;
            Words(500, "Who comes", animals, i => (draft.Animals & Company[i].Animal) != 0,
                i => Change(d => d.Animals ^= Company[i].Animal));
            var sounds = new string[BrushDraft.Sounds.Length];
            for (int i = 0; i < sounds.Length; i++) sounds[i] = BrushDraft.Sounds[i].Name;
            Words(678, "What you hear", sounds, i => draft.Sound == i, i => Change(d => d.Sound = i, true));
        }

        private void Card(BrushRecipe recipe, float x, float y)
        {
            bool chosen = picked != null && picked.Id == recipe.Id;
                        BrushDraft inside = BrushDraft.From(recipe);
            for (int i = inside.Picks.Count - 1; i >= 0; i--)
            {
                Image(art.Picture(inside.Picks[i].Subject, inside.Picks[i].Tint), x + 8 + i * 34, y + 6 + i % 2 * 6, 62, 58, null,
                    ScaleMode.ScaleToFit);
            }
            string name = recipe.Name.Length > 18 ? recipe.Name.Substring(0, 17) + "\u2026" : recipe.Name;
            if (chosen) Ui.Stroke(At(x + 4, y + 68, Wide(name, 18, false), 24), name.Length);
            Text(x + 4, y + 68, name, 18, false, chosen ? Ui.Night : PageArt.Ink);
            Press(x, y, 176, 98, () =>
            {
                picked = recipe;
                asking = false;
                studio.HearBrush(recipe);
            });
        }

        private void BrushesLeaf()
        {
            Text(40, 92, "Ours", 34, true, PageArt.Ink);
            for (int i = 0; i < OurBrushes.All.Count; i++) Card(OurBrushes.All[i], 40 + i % 3 * 188, 146 + i / 3 * 112);

            Text(40, 608, "Yours", 34, true, PageArt.Ink);
            mineFrom = Mathf.Clamp(mineFrom, 0, Mathf.Max(0, (own.Count - 1) / MineShown * MineShown));
            if (own.Count == 0) Text(40, 666, "Nothing yet. Make one and keep it.", 19, false, PageArt.Faint);
            // Two rows of six smaller ones below, a leaf at a time.
            for (int i = 0; i < MineShown && mineFrom + i < own.Count; i++)
                Card(own[mineFrom + i], 40 + i % 6 * 180, 646 + i / 6 * 102);
            if (own.Count > MineShown)
                Word(180, 614, "more \u2192", 22, false, false,
                    () => mineFrom = mineFrom + MineShown >= own.Count ? 0 : mineFrom + MineShown);

            if (picked == null)
            {
                Text(700, 300, "Tap a brush to see it grow.", 26, true, PageArt.Faint);
                return;
            }
            BrushRecipe recipe = picked;
            bool yours = own.Exists(r => r.Id == recipe.Id);
            Living(640, 40, recipe);
            float under = Column(1290, 60, 240, recipe.Name, 30, true, PageArt.Ink);
            if (recipe.After.Length > 0) Column(1290, under + 4, 240, "after " + recipe.After, 16, false, PageArt.Faint);
            Word(1300, 210, "Paint with it", 28, true, true, () => Paint(recipe));
            if (yours) Word(1290, 280, "Edit", 26, true, false, () => Edit(recipe, false));
            else Word(1290, 280, "Remix", 26, true, false, () => Edit(recipe, true));
            Word(1290, 336, "Copy", 26, true, false, () => Copy(recipe));
            if (WebPage.InBrowser || Application.isMobilePlatform) Word(1290, 392, "Share", 26, true, false, () => BrushShare.Share(recipe));
            if (!yours) return;
            if (!asking)
            {
                Word(1290, 448, "Delete", 26, true, false, () => asking = true);
                return;
            }
            Text(1290, 448, "Delete it for good?", 26, true, PageArt.Ink);
            Text(1290, 490, "Worlds painted with it keep it.", 17, false, PageArt.Faint);
            Word(1300, 530, "Yes, delete", 24, true, true, () => Delete(recipe));
            Word(1300, 584, "No, keep it", 24, true, false, () => asking = false);
        }

        private void ArrivedLeaf()
        {
            BrushRecipe recipe = arrived;
            Text(80, 130, "A brush for you", 24, false, PageArt.Brown);
            float named = Column(80, 170, 490, recipe.Name, 44, true, PageArt.Ink);
            string by = recipe.Maker.Length > 0 ? "by " + recipe.Maker : "";
            if (recipe.After.Length > 0) by += (by.Length > 0 ? "  \u00b7  " : "") + "after " + recipe.After;
            Column(80, named + 2, 490, by, 18, false, PageArt.Faint);
            Living(600, 100, recipe);
            Word(92, 330, "Keep it", 34, true, true, () =>
            {
                // It comes in as one's own, under an id of its own.
                if (mine.Copy(recipe) is BrushRecipe copy)
                {
                    copy.Name = recipe.Name;
                    BrushRecipe kept = mine.Save(copy, copy.Id);
                    own = mine.All();
                    picked = kept;
                    leaf = Leaf.Brushes;
                    WebPage.Flush();
                }
                else Say("This brush could not be kept.");
            });
            Word(92, 410, "Remix", 34, true, false, () => Edit(recipe, true));
            if (BrushShare.Arrived != null)
                Word(92, 490, "Report", 22, false, false, BrushShare.Report, PageArt.Faint);
        }
    }
}
